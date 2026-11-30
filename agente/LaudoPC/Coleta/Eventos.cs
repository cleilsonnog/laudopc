using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using LaudoPC.Core;

namespace LaudoPC.Coleta;

// Log "Sistema" do Windows nos últimos 30 dias: telas azuis, desligamentos inesperados, erros de disco e de hardware.
public static class Eventos
{
    const long ThirtyDaysMs = 30L * 24 * 60 * 60 * 1000;
    const int MaxPerQuery = 500;

    public static EventosBrutos Collect(Registro log)
    {
        var e = new EventosBrutos();
        string When = $"TimeCreated[timediff(@SystemTime) <= {ThirtyDaysMs}]";

        // Quantos dias o log realmente cobre (logs pequenos apagam os eventos antigos).
        try
        {
            using var reader = new EventLogReader(new EventLogQuery("System", PathType.LogName, "*"));
            using var oldest = reader.ReadEvent();
            if (oldest?.TimeCreated is DateTime t)
            {
                var days = (int)Math.Ceiling((DateTime.Now - t).TotalDays);
                e.Days = Math.Max(1, Math.Min(30, days));
                log.Log($"Evento mais antigo do log Sistema: {t:yyyy-MM-dd HH:mm} ({days} dias)");
            }
        }
        catch (Exception ex) { log.Error("início do log Sistema", ex); }

        // Telas azuis: evento 1001 do "BugCheck" (WER-SystemErrorReporting).
        foreach (var ev in Read($"*[System[EventID=1001 and {When}]]", log))
        {
            if (ev.Provider.IndexOf("BugCheck", StringComparison.OrdinalIgnoreCase) < 0
                && ev.Provider.IndexOf("SystemErrorReporting", StringComparison.OrdinalIgnoreCase) < 0) continue;
            var code = ParseBugCheck(ev.FirstProp);
            if (code.HasValue) e.BlueScreens.Add(new TelaAzul { When = ev.When, Code = code.Value });
        }

        // Kernel-Power 41: reinício sem desligar direito. Com código de tela azul conta como tela azul.
        foreach (var ev in Read($"*[System[Provider[@Name='Microsoft-Windows-Kernel-Power'] and EventID=41 and {When}]]", log))
        {
            uint code = 0;
            try { code = Convert.ToUInt32(ev.FirstProp ?? "0", CultureInfo.InvariantCulture); } catch { }
            if (code != 0)
            {
                if (!e.BlueScreens.Any(b => Math.Abs((b.When - ev.When).TotalMinutes) < 15))
                    e.BlueScreens.Add(new TelaAzul { When = ev.When, Code = code });
                continue;
            }
            e.UnexpectedShutdowns++;
            if (!e.LastUnexpected.HasValue || ev.When > e.LastUnexpected) e.LastUnexpected = ev.When;
        }

        // Disco: 7 setor defeituoso, 11 erro de controladora, 51 erro de paginação, 153 operação repetida.
        // Só dos discos internos: pendrive e HD externo (o próprio pendrive do programa, inclusive) geram esses
        // eventos ao serem tirados ou com mau contato, e não são problema do computador.
        var internas = InternalDiskIndexes(log);
        foreach (var ev in Read($"*[System[Provider[@Name='disk'] and (EventID=7 or EventID=11 or EventID=51 or EventID=153) and {When}]]", log))
        {
            var m = Regex.Match(ev.FirstProp ?? "", @"Harddisk(\d+)", RegexOptions.IgnoreCase);
            if (m.Success && internas != null && !internas.Contains(int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)))
            {
                log.Log($"Evento disk {ev.Id} ignorado (disco {m.Groups[1].Value} não é interno): {ev.When:dd/MM HH:mm}");
                continue;
            }
            switch (ev.Id)
            {
                case 7: e.DiskBadBlocks++; break;
                case 11: e.DiskControllerErrors++; break;
                case 51: e.DiskPagingErrors++; break;
                default: e.DiskRetries++; break;
            }
        }
        // Controladora resetou o disco (storahci, stornvme, iaStor...).
        foreach (var ev in Read($"*[System[EventID=129 and {When}]]", log))
            if (Regex.IsMatch(ev.Provider, "stor|iaStor|nvme", RegexOptions.IgnoreCase)) e.DiskRetries++;

        // Sistema de arquivos corrompido.
        foreach (var ev in Read($"*[System[(Provider[@Name='Ntfs'] or Provider[@Name='Microsoft-Windows-Ntfs']) and EventID=55 and {When}]]", log))
            e.NtfsErrors++;

        // WHEA: erros de hardware (processador, memória, PCIe). Nível 1-2 = grave, 3 = corrigido.
        foreach (var ev in Read($"*[System[Provider[@Name='Microsoft-Windows-WHEA-Logger'] and {When}]]", log))
        {
            if (ev.Level is 1 or 2) e.WheaFatal++;
            else if (ev.Level == 3) e.WheaCorrected++;
        }

        e.BlueScreens.Sort((a, b) => b.When.CompareTo(a.When));
        log.Log($"Eventos: telas azuis={e.BlueScreens.Count} inesperados={e.UnexpectedShutdowns} disco7={e.DiskBadBlocks} disco51={e.DiskPagingErrors} disco11={e.DiskControllerErrors} repetidas={e.DiskRetries} ntfs={e.NtfsErrors} whea={e.WheaFatal}/{e.WheaCorrected}");
        return e;
    }

    // Números (HarddiskN = PhysicalDriveN) dos discos internos ligados agora. Null se o WMI não responder:
    // aí todos os eventos contam (melhor um alerta a mais do que esconder um disco com defeito).
    static HashSet<int> InternalDiskIndexes(Registro log)
    {
        var all = Wmi.Query(Wmi.Cimv2, "SELECT Index, InterfaceType, MediaType, PNPDeviceID FROM Win32_DiskDrive", log);
        if (all.Count == 0) return null;
        var set = new HashSet<int>();
        foreach (var o in all)
        {
            var iface = Wmi.Str(o, "InterfaceType") ?? "";
            var media = Wmi.Str(o, "MediaType") ?? "";
            var pnp = Wmi.Str(o, "PNPDeviceID") ?? "";
            bool external = iface.Equals("USB", StringComparison.OrdinalIgnoreCase) || pnp.StartsWith("USBSTOR", StringComparison.OrdinalIgnoreCase)
                            || media.IndexOf("Removable", StringComparison.OrdinalIgnoreCase) >= 0 || media.IndexOf("External", StringComparison.OrdinalIgnoreCase) >= 0;
            if (!external && Wmi.Int(o, "Index") is int i) set.Add(i);
        }
        return set;
    }

    internal sealed class Ev
    {
        public int Id;
        public string Provider;
        public DateTime When;
        public int? Level;
        public string FirstProp;
    }

    internal static List<Ev> Read(string xpath, Registro log)
    {
        var list = new List<Ev>();
        try
        {
            var query = new EventLogQuery("System", PathType.LogName, xpath) { ReverseDirection = true };
            using var reader = new EventLogReader(query);
            for (int i = 0; i < MaxPerQuery; i++)
            {
                using var rec = reader.ReadEvent();
                if (rec == null) break;
                string first = null;
                try { first = rec.Properties.Count > 0 ? Convert.ToString(rec.Properties[0].Value, CultureInfo.InvariantCulture) : null; } catch { }
                list.Add(new Ev
                {
                    Id = rec.Id,
                    Provider = rec.ProviderName ?? "",
                    When = rec.TimeCreated ?? DateTime.Now,
                    Level = rec.Level,
                    FirstProp = first,
                });
            }
            log.Log($"Eventos \"{xpath}\": {list.Count}");
        }
        catch (Exception ex) { log.Error($"eventos \"{xpath}\"", ex); }
        return list;
    }

    // "0x0000009f (0x0000000000000003, ...)" → 0x9F
    static uint? ParseBugCheck(string s)
    {
        if (s == null) return null;
        var m = Regex.Match(s, @"0x([0-9a-fA-F]{1,16})");
        if (!m.Success) return null;
        var hex = m.Groups[1].Value;
        if (hex.Length > 8) hex = hex.Substring(hex.Length - 8);
        return uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v) ? v : null;
    }
}
