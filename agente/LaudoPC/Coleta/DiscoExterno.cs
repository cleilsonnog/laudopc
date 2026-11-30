using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Management;
using LaudoPC.Core;

namespace LaudoPC.Coleta;

// Discos ligados por USB: HD externo do cliente ou, o mais comum, o HD tirado de outro computador e ligado num
// case/adaptador USB. O pendrive onde o próprio LaudoPC está rodando fica de fora.
public static class DiscoExterno
{
    public static List<DiscoBruto> List(Registro log, string programDir)
    {
        int? own = DiskOf(programDir, log);
        var result = new List<DiscoBruto>();
        foreach (var o in Wmi.Query(Wmi.Cimv2, "SELECT DeviceID, Index, Model, Size, InterfaceType, MediaType, PNPDeviceID FROM Win32_DiskDrive", log))
        {
            var iface = Wmi.Str(o, "InterfaceType") ?? "";
            var media = Wmi.Str(o, "MediaType") ?? "";
            var pnp = Wmi.Str(o, "PNPDeviceID") ?? "";
            bool external = iface.Equals("USB", StringComparison.OrdinalIgnoreCase) || pnp.StartsWith("USBSTOR", StringComparison.OrdinalIgnoreCase)
                            || media.IndexOf("Removable", StringComparison.OrdinalIgnoreCase) >= 0 || media.IndexOf("External", StringComparison.OrdinalIgnoreCase) >= 0;
            var index = Wmi.Int(o, "Index");
            if (!external || index == null || index == own) continue;
            var d = new DiscoBruto
            {
                Index = index.Value,
                Model = Discos.CleanModel(Wmi.Str(o, "Model")),
                SizeBytes = Wmi.Long(o, "Size") ?? 0,
                Bus = "USB",
            };
            if (d.SizeBytes <= 0) continue; // leitor de cartão vazio
            Discos.ReadLetters(o, d, log);
            result.Add(d);
        }

        // Tipo (HD/SSD) e saúde segundo o Windows, quando o adaptador USB deixa passar (Windows 8+).
        foreach (var p in Wmi.Query(Wmi.Storage, "SELECT DeviceId, MediaType, HealthStatus FROM MSFT_PhysicalDisk", log))
        {
            if (!int.TryParse(Wmi.Str(p, "DeviceId"), out var id)) continue;
            var d = result.FirstOrDefault(x => x.Index == id);
            if (d == null) continue;
            d.Media = Wmi.Int(p, "MediaType") switch { 3 => DiskMedia.HD, 4 => DiskMedia.SSD, _ => DiskMedia.Desconhecido };
            d.WindowsHealth = Wmi.Int(p, "HealthStatus") switch { 0 => "Healthy", 1 => "Warning", 2 => "Unhealthy", _ => null };
        }
        log.Log($"Discos externos: {result.Count} (pendrive do programa: disco {own?.ToString() ?? "?"})");
        return result;
    }

    // Disco físico da letra onde o programa está (o pendrive do LaudoPC).
    static int? DiskOf(string dir, Registro log)
    {
        try
        {
            var letter = Path.GetPathRoot(Path.GetFullPath(dir))?.TrimEnd('\\');
            if (string.IsNullOrEmpty(letter) || letter.Length != 2) return null;
            foreach (var part in Wmi.Query(Wmi.Cimv2, $"ASSOCIATORS OF {{Win32_LogicalDisk.DeviceID='{letter}'}} WHERE AssocClass=Win32_LogicalDiskToPartition", log))
                if (Wmi.Int(part, "DiskIndex") is int i) return i;
        }
        catch (Exception ex) { log.Error("disco do programa", ex); }
        return null;
    }
}
