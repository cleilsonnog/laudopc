using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using LaudoPC.Core;
using Microsoft.Win32;

namespace LaudoPC.Coleta;

// Placa de vídeo: integrada x dedicada, driver (falta, erro, data), memória de vídeo, travamentos do driver
// nos últimos 30 dias e, em placas NVIDIA, temperatura/uso/ventoinha pelo nvidia-smi (vem com o driver).
public static class Video
{
    const long ThirtyDaysMs = 30L * 24 * 60 * 60 * 1000;
    const string DisplayClass = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";

    public static VideoBruto Collect(Registro log)
    {
        var v = new VideoBruto();
        foreach (var o in Wmi.Query(Wmi.Cimv2, "SELECT Name, PNPDeviceID, AdapterRAM, DriverVersion, DriverDate, ConfigManagerErrorCode FROM Win32_VideoController", log))
        {
            var name = Fmt.Clean(Wmi.Str(o, "Name"));
            if (name == null) continue;
            bool basic = Regex.IsMatch(name, "Basic Display|Básico|Basic Render", RegexOptions.IgnoreCase);
            // Fora: adaptadores de acesso remoto e monitores virtuais.
            if (!basic && Regex.IsMatch(name, "Remote|Mirror|Virtual|Parsec|Indirect|DameWare|Citrix|Radmin|DisplayLink|Meta ", RegexOptions.IgnoreCase)) continue;
            var card = new PlacaVideo
            {
                Name = Fmt.CleanCpu(name),
                NoDriver = basic,
                DriverError = Wmi.Int(o, "ConfigManagerErrorCode"),
                DriverVersion = Wmi.Str(o, "DriverVersion"),
                DriverDate = Wmi.Date(o, "DriverDate"),
            };
            card.Dedicated = !basic && IsDedicated(name);
            card.MemoryBytes = RegistryMemory(name) ?? (Wmi.Long(o, "AdapterRAM") is long ram && ram > 0 ? ram : null);
            v.Cards.Add(card);
            log.Log($"Vídeo: {card.Name} dedicada={card.Dedicated} semDriver={basic} erro={card.DriverError} mem={card.MemoryBytes} driver={card.DriverVersion} {card.DriverDate:yyyy-MM-dd}");
        }

        string when = $"TimeCreated[timediff(@SystemTime) <= {ThirtyDaysMs}]";
        var resets = Eventos.Read($"*[System[Provider[@Name='Display'] and EventID=4101 and {when}]]", log);
        v.DriverResets = resets.Count;
        if (resets.Count > 0) v.LastReset = resets.Max(e => e.When);
        v.VendorErrors = Eventos.Read($"*[System[(Provider[@Name='nvlddmkm'] or Provider[@Name='amdkmdag'] or Provider[@Name='amdwddmg']) and (Level=1 or Level=2) and {when}]]", log).Count;

        if (v.Cards.Any(c => c.Name.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0)) NvidiaSmi(v, log);
        return v;
    }

    // Integradas: Intel (menos Arc) e AMD "Radeon Graphics"/Vega dos processadores Ryzen e A-series.
    static bool IsDedicated(string name)
    {
        if (name.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0) return true;
        if (name.IndexOf("Intel", StringComparison.OrdinalIgnoreCase) >= 0) return name.IndexOf("Arc", StringComparison.OrdinalIgnoreCase) >= 0;
        if (Regex.IsMatch(name, "AMD|Radeon|ATI ", RegexOptions.IgnoreCase))
            return !Regex.IsMatch(name, @"Radeon\s*(\(TM\)\s*)?(Graphics|Vega\s*\d*\s*Graphics|R\d Graphics|\d{3,4}M)|Vega \d+ Graphics", RegexOptions.IgnoreCase);
        return false;
    }

    // O WMI informa no máximo 4 GB (campo de 32 bits); o registro do driver tem o valor certo.
    static long? RegistryMemory(string name)
    {
        try
        {
            using var cls = Registry.LocalMachine.OpenSubKey(DisplayClass);
            if (cls == null) return null;
            foreach (var sub in cls.GetSubKeyNames().Where(s => Regex.IsMatch(s, @"^\d{4}$")))
            {
                using var key = cls.OpenSubKey(sub);
                if (!string.Equals(key?.GetValue("DriverDesc") as string, name, StringComparison.OrdinalIgnoreCase)) continue;
                var q = key.GetValue("HardwareInformation.qwMemorySize");
                if (q is long ql && ql > 0) return ql;
                if (q is byte[] qb && qb.Length >= 8) return BitConverter.ToInt64(qb, 0);
                var d = key.GetValue("HardwareInformation.MemorySize");
                if (d is int di && di != 0) return (uint)di;
                if (d is byte[] db && db.Length >= 4) return BitConverter.ToUInt32(db, 0);
            }
        }
        catch { }
        return null;
    }

    static void NvidiaSmi(VideoBruto v, Registro log)
    {
        var exe = new[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "nvidia-smi.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"NVIDIA Corporation\NVSMI\nvidia-smi.exe"),
        }.FirstOrDefault(File.Exists);
        if (exe == null) { log.Log("nvidia-smi não encontrado"); return; }
        try
        {
            using var p = Process.Start(new ProcessStartInfo(exe, "--query-gpu=temperature.gpu,utilization.gpu,fan.speed --format=csv,noheader,nounits")
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                CreateNoWindow = true,
            });
            var output = p.StandardOutput.ReadToEndAsync();
            if (!p.WaitForExit(8000)) { try { p.Kill(); } catch { } log.Log("nvidia-smi demorou demais"); return; }
            var lines = output.Result.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            log.Log("nvidia-smi: " + string.Join(" | ", lines));
            var nvidia = v.Cards.Where(c => c.Name.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            for (int i = 0; i < lines.Length && i < nvidia.Count; i++)
            {
                var f = lines[i].Split(',').Select(x => x.Trim()).ToArray();
                int? N(int idx) => idx < f.Length && int.TryParse(f[idx], NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : null;
                nvidia[i].TempC = N(0) is int t && t is > 0 and < 125 ? t : null;
                nvidia[i].UsagePct = N(1);
                nvidia[i].FanPct = N(2);
            }
        }
        catch (Exception ex) { log.Error("nvidia-smi", ex); }
    }
}
