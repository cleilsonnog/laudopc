using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Text.RegularExpressions;
using LaudoPC.Core;

namespace LaudoPC.Coleta;

// Discos internos e saúde (SMART). Três fontes, porque nenhuma cobre tudo:
// - Win32_DiskDrive: lista de discos (todas as versões).
// - MSFT_PhysicalDisk + MSFT_StorageReliabilityCounter (Windows 8+): tipo HD/SSD, saúde, desgaste e temperatura; cobre NVMe.
// - MSStorageDriver_FailurePredict* (root\wmi): SMART dos discos SATA, inclusive no Windows 7. Precisa de administrador.
public static class Discos
{
    public static List<DiscoBruto> List(Registro log, bool smart)
    {
        var disks = new List<DiscoBruto>();
        var pnpByIndex = new Dictionary<int, string>();
        var wmiObjects = new Dictionary<int, ManagementObject>();

        foreach (var o in Wmi.Query(Wmi.Cimv2, "SELECT DeviceID, Index, Model, SerialNumber, Size, InterfaceType, MediaType, PNPDeviceID FROM Win32_DiskDrive", log))
        {
            var iface = Wmi.Str(o, "InterfaceType") ?? "";
            var media = Wmi.Str(o, "MediaType") ?? "";
            var pnp = Wmi.Str(o, "PNPDeviceID") ?? "";
            // Fora: o pendrive do próprio programa, HDs externos e leitores de cartão.
            if (iface.Equals("USB", StringComparison.OrdinalIgnoreCase) || pnp.StartsWith("USBSTOR", StringComparison.OrdinalIgnoreCase)
                || media.IndexOf("Removable", StringComparison.OrdinalIgnoreCase) >= 0 || media.IndexOf("External", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                log.Log($"Disco ignorado (removível/USB): {Wmi.Str(o, "Model")}");
                continue;
            }
            var d = new DiscoBruto
            {
                Index = Wmi.Int(o, "Index") ?? disks.Count,
                Model = CleanModel(Wmi.Str(o, "Model")),
                Serial = Fmt.Clean(Wmi.Str(o, "SerialNumber")),
                SizeBytes = Wmi.Long(o, "Size") ?? 0,
                Bus = iface switch
                {
                    "IDE" => "SATA", // o Windows chama SATA em modo AHCI/IDE de "IDE"
                    "SCSI" => pnp.IndexOf("NVME", StringComparison.OrdinalIgnoreCase) >= 0 ? "NVMe" : null,
                    _ => null,
                },
            };
            if (d.Model != null && Regex.IsMatch(d.Model, "NVMe", RegexOptions.IgnoreCase)) d.Bus = "NVMe";
            disks.Add(d);
            pnpByIndex[d.Index] = pnp;
            wmiObjects[d.Index] = o;
        }

        // Windows 8+: tipo, barramento e saúde. Falha silenciosa no Windows 7 (o namespace não existe).
        var physical = Wmi.Query(Wmi.Storage, "SELECT ObjectId, DeviceId, MediaType, BusType, HealthStatus, FriendlyName FROM MSFT_PhysicalDisk", log);
        foreach (var p in physical)
        {
            if (!int.TryParse(Wmi.Str(p, "DeviceId"), out var id)) continue;
            var d = disks.FirstOrDefault(x => x.Index == id);
            if (d == null) continue;
            d.Media = Wmi.Int(p, "MediaType") switch { 3 => DiskMedia.HD, 4 => DiskMedia.SSD, _ => d.Media };
            d.Bus = Wmi.Int(p, "BusType") switch
            {
                3 => "ATA", 8 => "RAID", 10 => "SAS", 11 => "SATA", 17 => "NVMe", 18 => "SCM", 15 => "eMMC", 12 => "SD",
                _ => d.Bus,
            };
            if (d.Bus == "NVMe") d.Media = DiskMedia.SSD;
            if (smart)
            {
                d.WindowsHealth = Wmi.Int(p, "HealthStatus") switch { 0 => "Healthy", 1 => "Warning", 2 => "Unhealthy", _ => null };
                if (d.WindowsHealth != null) d.SmartRead = true;
                ReadReliability(p, d, log);
            }
        }

        foreach (var d in disks)
        {
            if (d.Media == DiskMedia.Desconhecido) d.Media = GuessMedia(d.Model);
            if (wmiObjects.TryGetValue(d.Index, out var o)) ReadLetters(o, d, log);
        }

        if (smart) ReadAtaSmart(disks, pnpByIndex, log);
        return disks;
    }

    // Contadores de confiabilidade (Windows 8+). Precisa de administrador.
    static void ReadReliability(ManagementObject physicalDisk, DiscoBruto d, Registro log)
    {
        try
        {
            foreach (ManagementObject rc in physicalDisk.GetRelated("MSFT_StorageReliabilityCounter"))
            {
                var temp = Wmi.Int(rc, "Temperature");
                if (temp is > 0 and < 120) d.TemperatureC = temp;
                var wear = Wmi.Int(rc, "Wear");
                // 0 é ambíguo (SSD novo ou contador não suportado): só vale se o mesmo contador trouxe a temperatura.
                if (d.Media != DiskMedia.HD && (wear is > 0 and <= 100 || wear == 0 && d.TemperatureC.HasValue))
                    d.WearPercent = wear;
                var hours = Wmi.Long(rc, "PowerOnHours");
                if (hours > 0) d.PowerOnHours = hours;
                var readErr = Wmi.Long(rc, "ReadErrorsUncorrected");
                if (readErr.HasValue) d.ReadErrorsUncorrected = readErr;
                d.SmartRead = true;
                log.Log($"Confiabilidade disco {d.Index}: temp={temp} wear={wear} horas={hours} errosLeitura={readErr}");
            }
        }
        catch (Exception ex) { log.Error($"contadores de confiabilidade do disco {d.Index}", ex); }
    }

    // SMART ATA: 30 atributos de 12 bytes a partir do byte 2 de VendorSpecific.
    static void ReadAtaSmart(List<DiscoBruto> disks, Dictionary<int, string> pnpByIndex, Registro log)
    {
        DiscoBruto Match(string instance)
        {
            foreach (var kv in pnpByIndex)
                if (kv.Value.Length > 0 && instance.StartsWith(kv.Value, StringComparison.OrdinalIgnoreCase))
                    return disks.FirstOrDefault(d => d.Index == kv.Key);
            return disks.Count == 1 && pnpByIndex.Count == 1 ? disks[0] : null;
        }

        foreach (var o in Wmi.Query(Wmi.RootWmi, "SELECT InstanceName, PredictFailure FROM MSStorageDriver_FailurePredictStatus", log))
        {
            var d = Match(Wmi.Str(o, "InstanceName") ?? "");
            if (d == null) continue;
            d.PredictFailure = Wmi.Bool(o, "PredictFailure");
            d.SmartRead = true;
        }

        foreach (var o in Wmi.Query(Wmi.RootWmi, "SELECT InstanceName, VendorSpecific FROM MSStorageDriver_FailurePredictData", log))
        {
            var d = Match(Wmi.Str(o, "InstanceName") ?? "");
            if (d == null || Wmi.Get(o, "VendorSpecific") is not byte[] data || data.Length < 362) continue;
            d.SmartRead = true;
            var attrs = new Dictionary<byte, SmartAttr>();
            for (int i = 0; i < 30; i++)
            {
                int off = 2 + i * 12;
                byte id = data[off];
                if (id == 0) continue;
                long raw = 0;
                for (int b = 5; b >= 0; b--) raw = (raw << 8) | data[off + 5 + b];
                attrs[id] = new SmartAttr { Value = data[off + 3], Raw = raw };
            }
            log.Log($"SMART disco {d.Index}: " + string.Join(" ", attrs.Select(a => $"{a.Key}={a.Value.Raw}/{a.Value.Value}")));

            long Low32(byte id) => attrs[id].Raw & 0xFFFFFFFF;
            if (attrs.ContainsKey(5)) d.Reallocated = Low32(5) & 0xFFFF;
            if (attrs.ContainsKey(197)) d.Pending = Low32(197) & 0xFFFF;
            if (attrs.ContainsKey(198)) d.Uncorrectable = Low32(198) & 0xFFFF;
            if (attrs.ContainsKey(9) && !d.PowerOnHours.HasValue) d.PowerOnHours = Low32(9);
            if (!d.TemperatureC.HasValue)
                foreach (byte id in new byte[] { 194, 190 })
                    if (attrs.TryGetValue(id, out var t) && (t.Raw & 0xFF) is > 5 and < 100)
                    {
                        d.TemperatureC = (int)(t.Raw & 0xFF);
                        break;
                    }

            if (d.Media == DiskMedia.Desconhecido)
            {
                // Atributos que só existem em disco mecânico (rotação, cabeça) ou em SSD (desgaste).
                if (attrs.ContainsKey(3) && attrs[3].Raw > 0 || attrs.ContainsKey(10) || attrs.ContainsKey(191) || attrs.ContainsKey(193))
                    d.Media = DiskMedia.HD;
                else if (new byte[] { 169, 173, 177, 202, 231, 233 }.Any(attrs.ContainsKey))
                    d.Media = DiskMedia.SSD;
            }
            // Vida útil restante do SSD (valor normalizado, 100 = novo).
            if (d.Media != DiskMedia.HD && !d.WearPercent.HasValue)
                foreach (byte id in new byte[] { 231, 233, 177, 169 })
                    if (attrs.TryGetValue(id, out var w) && w.Value is > 0 and <= 100)
                    {
                        d.WearPercent = 100 - w.Value;
                        break;
                    }
        }
    }

    sealed class SmartAttr
    {
        public byte Value; // normalizado (100 ou 200 = novo, conforme o fabricante)
        public long Raw;
    }

    internal static void ReadLetters(ManagementObject drive, DiscoBruto d, Registro log)
    {
        try
        {
            var system = Environment.GetEnvironmentVariable("SystemDrive") ?? "C:";
            foreach (ManagementObject part in drive.GetRelated("Win32_DiskPartition"))
                foreach (ManagementObject logical in part.GetRelated("Win32_LogicalDisk"))
                {
                    var letter = Wmi.Str(logical, "DeviceID");
                    if (letter == null || d.Letters.Contains(letter)) continue;
                    d.Letters.Add(letter);
                    if (letter.Equals(system, StringComparison.OrdinalIgnoreCase)) d.HasSystem = true;
                }
            d.Letters.Sort(StringComparer.OrdinalIgnoreCase);
        }
        catch (Exception ex) { log.Error($"partições do disco {d.Index}", ex); }
    }

    internal static string CleanModel(string model)
    {
        var m = Fmt.Clean(model);
        if (m == null) return null;
        m = Regex.Replace(m, @"\s+(ATA|SCSI|USB) Device$", "", RegexOptions.IgnoreCase);
        // "NVMe BC901 NVMe SK hynix 512GB" → "BC901 NVMe SK hynix": o prefixo repete o barramento
        // e a capacidade já aparece ao lado do modelo.
        var semPrefixo = Regex.Replace(m, @"^NVMe\s+", "", RegexOptions.IgnoreCase);
        if (semPrefixo.Length >= 4) m = semPrefixo;
        var semTamanho = Regex.Replace(m, @"\s+\d+(\.\d+)?\s?[GT]B?$", "", RegexOptions.IgnoreCase);
        if (semTamanho.Length >= 4) m = semTamanho;
        return m.Trim();
    }

    // Windows 7 não diz se é HD ou SSD: deduz pelo modelo.
    static DiskMedia GuessMedia(string model)
    {
        if (model == null) return DiskMedia.Desconhecido;
        if (Regex.IsMatch(model, @"SSD|NVMe|Solid State|\bM\.2\b", RegexOptions.IgnoreCase)) return DiskMedia.SSD;
        if (Regex.IsMatch(model, @"^(ST\d|WDC WD(?!S)|WD\d|HGST|HTS|HTE|Hitachi|TOSHIBA (MQ|DT|MK|HDW)|SAMSUNG H[DMN]\d|MAXTOR)", RegexOptions.IgnoreCase))
            return DiskMedia.HD;
        return DiskMedia.Desconhecido;
    }
}
