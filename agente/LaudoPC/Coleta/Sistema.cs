using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LaudoPC.Core;

namespace LaudoPC.Coleta;

public static class Espaco
{
    public static List<VolumeBruto> Collect(Registro log)
    {
        var system = Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.Windows)) ?? @"C:\";
        var list = new List<VolumeBruto>();
        foreach (var drive in DriveInfo.GetDrives())
        {
            try
            {
                if (drive.DriveType != DriveType.Fixed || !drive.IsReady) continue;
                list.Add(new VolumeBruto
                {
                    Letter = drive.Name.TrimEnd('\\'),
                    Label = drive.VolumeLabel,
                    TotalBytes = drive.TotalSize,
                    FreeBytes = drive.AvailableFreeSpace,
                    IsSystem = drive.Name.Equals(system, StringComparison.OrdinalIgnoreCase),
                });
            }
            catch (Exception ex) { log.Error($"unidade {drive.Name}", ex); }
        }
        log.Log("Unidades: " + string.Join(", ", list.Select(v => $"{v.Letter} {v.FreeBytes}/{v.TotalBytes}{(v.IsSystem ? " (sistema)" : "")}")));
        return list;
    }
}

public static class Memoria
{
    public static MemoriaBruta Collect(Registro log)
    {
        var m = new MemoriaBruta();
        foreach (var o in Wmi.Query(Wmi.Cimv2, "SELECT * FROM Win32_PhysicalMemory", log))
        {
            var cap = Wmi.Long(o, "Capacity") ?? 0;
            if (cap <= 0) continue;
            // Speed = máxima do pente; ConfiguredClockSpeed = em uso (só Windows 10+; no 7/8 a propriedade não existe).
            int? rated = Wmi.Int(o, "Speed"), configured = Wmi.Int(o, "ConfiguredClockSpeed");
            if (!(rated > 0)) rated = null;
            if (!(configured > 0)) configured = null;
            log.Log($"Pente {Wmi.Str(o, "DeviceLocator")}: {cap / (1024 * 1024)} MB, máxima={rated} em uso={configured}");
            m.Modules.Add(new PenteBruto
            {
                CapacityBytes = cap,
                SpeedMhz = configured ?? rated,
                RatedMhz = rated,
                ConfiguredMhz = configured,
                Type = TypeName(Wmi.Int(o, "SMBIOSMemoryType"), Wmi.Int(o, "MemoryType")),
                Manufacturer = Wmi.Str(o, "Manufacturer"),
                PartNumber = Wmi.Str(o, "PartNumber"),
                Slot = Fmt.Clean(Wmi.Str(o, "DeviceLocator")),
            });
        }
        int slots = 0;
        foreach (var a in Wmi.Query(Wmi.Cimv2, "SELECT MemoryDevices FROM Win32_PhysicalMemoryArray", log))
            slots += Wmi.Int(a, "MemoryDevices") ?? 0;
        if (slots > 0) m.Slots = slots;

        var os = Wmi.Query(Wmi.Cimv2, "SELECT TotalVisibleMemorySize, FreePhysicalMemory FROM Win32_OperatingSystem", log).FirstOrDefault();
        if (os != null)
        {
            var total = Wmi.Long(os, "TotalVisibleMemorySize");
            var free = Wmi.Long(os, "FreePhysicalMemory");
            if (total > 0) m.VisibleMb = total / 1024;
            if (free > 0) m.FreeMb = free / 1024;
        }
        return m;
    }

    static string TypeName(int? smbios, int? legacy)
    {
        var s = smbios switch
        {
            18 => "DDR", 19 => "DDR2", 24 => "DDR3", 26 => "DDR4", 27 => "LPDDR", 28 => "LPDDR2", 29 => "LPDDR3",
            30 => "LPDDR4", 34 => "DDR5", 35 => "LPDDR5",
            _ => null,
        };
        return s ?? legacy switch { 20 => "DDR", 21 => "DDR2", 24 => "DDR3", 26 => "DDR4", _ => null };
    }
}

public static class Bateria
{
    public static BateriaBruta Collect(Registro log)
    {
        var b = new BateriaBruta();
        var win = Wmi.Query(Wmi.Cimv2, "SELECT Name, Chemistry, EstimatedChargeRemaining, BatteryStatus FROM Win32_Battery", log).FirstOrDefault();
        if (win != null)
        {
            b.Present = true;
            b.Name = Wmi.Str(win, "Name");
            b.ChargePercent = Wmi.Int(win, "EstimatedChargeRemaining") is int p and >= 0 and <= 100 ? p : null;
            b.Chemistry = Wmi.Int(win, "Chemistry") switch
            {
                3 => "Chumbo-ácido", 4 => "Níquel-cádmio", 5 => "Níquel-metal-hidreto", 6 => "Íon de lítio", 8 => "Polímero de lítio",
                _ => null,
            };
            var status = Wmi.Int(win, "BatteryStatus");
            if (status.HasValue) b.OnAc = status is 2 or 3 or 6 or 7 or 8 or 9 or 11;
        }

        // Capacidades (root\wmi, precisa de administrador). Notebooks com duas baterias: soma.
        long design = 0, full = 0;
        foreach (var o in Wmi.Query(Wmi.RootWmi, "SELECT DesignedCapacity FROM BatteryStaticData", log))
            design += Wmi.Long(o, "DesignedCapacity") ?? 0;
        foreach (var o in Wmi.Query(Wmi.RootWmi, "SELECT FullChargedCapacity FROM BatteryFullChargedCapacity", log))
            full += Wmi.Long(o, "FullChargedCapacity") ?? 0;
        foreach (var o in Wmi.Query(Wmi.RootWmi, "SELECT CycleCount FROM BatteryCycleCount", log))
        {
            var cycles = Wmi.Int(o, "CycleCount");
            if (cycles > 0) b.Cycles = (b.Cycles ?? 0) + cycles;
        }
        if (design > 0) { b.DesignMwh = design; b.Present = true; }
        if (full > 0) b.FullMwh = full;
        log.Log($"Bateria: presente={b.Present} projeto={design} atual={full} ciclos={b.Cycles} carga={b.ChargePercent}");
        return b;
    }
}
