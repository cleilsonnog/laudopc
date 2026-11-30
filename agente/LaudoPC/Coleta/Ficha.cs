using System;
using System.Linq;
using System.Text.RegularExpressions;
using LaudoPC.Core;
using Microsoft.Win32;

namespace LaudoPC.Coleta;

// Ficha do computador: fabricante, modelo, série, Windows, processador, memória, vídeo e discos.
public static class Ficha
{
    static readonly int[] NotebookChassis = { 8, 9, 10, 11, 12, 14, 18, 21, 30, 31, 32 };
    static readonly int[] DesktopChassis = { 3, 4, 5, 6, 7, 13, 15, 16, 23, 24, 35, 36 };

    public static ComputerInfo Collect(Registro log)
    {
        var c = new ComputerInfo { Name = Environment.MachineName };

        var cs = Wmi.Query(Wmi.Cimv2, "SELECT Name, Manufacturer, Model, TotalPhysicalMemory, PCSystemType FROM Win32_ComputerSystem", log).FirstOrDefault();
        var product = Wmi.Query(Wmi.Cimv2, "SELECT Vendor, Name, Version, IdentifyingNumber FROM Win32_ComputerSystemProduct", log).FirstOrDefault();
        var bios = Wmi.Query(Wmi.Cimv2, "SELECT SerialNumber FROM Win32_BIOS", log).FirstOrDefault();
        var board = Wmi.Query(Wmi.Cimv2, "SELECT Manufacturer, Product, SerialNumber FROM Win32_BaseBoard", log).FirstOrDefault();

        if (cs != null)
        {
            c.Name = Wmi.Str(cs, "Name") ?? c.Name;
            c.Manufacturer = Fmt.Manufacturer(Wmi.Str(cs, "Manufacturer"));
            c.Model = Fmt.Clean(Wmi.Str(cs, "Model"));
            var bytes = Wmi.Long(cs, "TotalPhysicalMemory");
            if (bytes > 0) c.RamMb = bytes / (1024 * 1024);
        }
        if (product != null)
        {
            c.Manufacturer ??= Fmt.Manufacturer(Wmi.Str(product, "Vendor"));
            // Lenovo guarda o nome comercial (ThinkPad T480, IdeaPad 3...) em Version; Model tem só o código.
            var version = Fmt.Clean(Wmi.Str(product, "Version"));
            if (c.Manufacturer == "Lenovo" && version != null && !Regex.IsMatch(version, @"^\d+$")) c.Model = version;
            c.Model ??= Fmt.Clean(Wmi.Str(product, "Name"));
        }
        // Computador montado: sem fabricante/modelo de verdade, usa a placa-mãe.
        if (board != null && (c.Model == null || c.Manufacturer == null))
        {
            var bm = Fmt.Manufacturer(Wmi.Str(board, "Manufacturer"));
            var bp = Fmt.Clean(Wmi.Str(board, "Product"));
            if (bp != null)
            {
                c.Manufacturer = bm ?? c.Manufacturer;
                c.Model = "placa-mãe " + bp;
            }
        }
        c.Serial = Fmt.Clean(bios != null ? Wmi.Str(bios, "SerialNumber") : null)
                   ?? Fmt.Clean(product != null ? Wmi.Str(product, "IdentifyingNumber") : null)
                   ?? Fmt.Clean(board != null ? Wmi.Str(board, "SerialNumber") : null);

        // Memória instalada (pentes), não só a visível: 4 GB com vídeo integrado aparece como 3,9 GB.
        long installedRam = 0;
        foreach (var m in Wmi.Query(Wmi.Cimv2, "SELECT Capacity FROM Win32_PhysicalMemory", log))
            installedRam += Wmi.Long(m, "Capacity") ?? 0;
        if (installedRam > 0) c.RamMb = installedRam / (1024 * 1024);

        c.Kind = DetectKind(cs, log);

        // Windows
        var os = Wmi.Query(Wmi.Cimv2, "SELECT Caption, Version, CSDVersion, OSArchitecture, InstallDate FROM Win32_OperatingSystem", log).FirstOrDefault();
        if (os != null)
        {
            c.Os = OsName(Wmi.Str(os, "Caption"), Wmi.Str(os, "CSDVersion"), Wmi.Str(os, "OSArchitecture"), log);
            var installed = Wmi.Date(os, "InstallDate");
            if (installed.HasValue && installed.Value.Year > 2000) c.OsInstalledAt = new DateTimeOffset(installed.Value);
        }
        c.Os ??= Environment.OSVersion.VersionString;

        // Processador
        var cpus = Wmi.Query(Wmi.Cimv2, "SELECT Name, NumberOfCores, NumberOfLogicalProcessors FROM Win32_Processor", log);
        if (cpus.Count > 0)
        {
            var p = cpus[0];
            var name = Fmt.CleanCpu(Wmi.Str(p, "Name"));
            int? cores = Wmi.Int(p, "NumberOfCores"), threads = Wmi.Int(p, "NumberOfLogicalProcessors");
            if (name != null)
            {
                var extra = cores > 0 ? $" ({cores} {(cores == 1 ? "núcleo" : "núcleos")}" + (threads > cores ? $", {threads} threads)" : ")") : "";
                c.Cpu = (cpus.Count > 1 ? cpus.Count + "× " : "") + name + extra;
            }
        }

        // Vídeo (sem adaptadores virtuais de acesso remoto)
        foreach (var v in Wmi.Query(Wmi.Cimv2, "SELECT Name FROM Win32_VideoController", log))
        {
            var name = Fmt.Clean(Wmi.Str(v, "Name"));
            if (name == null || Regex.IsMatch(name, "Remote|Basic Display|Basic Render|Mirror|Virtual|Parsec|Indirect|DameWare|Citrix|Radmin", RegexOptions.IgnoreCase)) continue;
            name = Fmt.CleanCpu(name);
            if (!c.Gpu.Contains(name)) c.Gpu.Add(name);
        }

        // Discos (lista rápida; a etapa de discos refaz com mais detalhe)
        foreach (var d in Discos.List(log, smart: false))
            c.Disks.Add(d.Describe());

        return c;
    }

    static string DetectKind(System.Management.ManagementObject cs, Registro log)
    {
        if (cs != null && Wmi.Int(cs, "PCSystemType") == 2) return "NOTEBOOK";
        foreach (var enc in Wmi.Query(Wmi.Cimv2, "SELECT ChassisTypes FROM Win32_SystemEnclosure", log))
        {
            if (Wmi.Get(enc, "ChassisTypes") is ushort[] types)
            {
                if (types.Any(t => NotebookChassis.Contains(t))) return "NOTEBOOK";
                if (types.Any(t => DesktopChassis.Contains(t))) return "DESKTOP";
            }
        }
        if (Wmi.Query(Wmi.Cimv2, "SELECT DeviceID FROM Win32_Battery", log).Count > 0) return "NOTEBOOK";
        return cs != null && Wmi.Int(cs, "PCSystemType") is 1 or 3 ? "DESKTOP" : "OUTRO";
    }

    static string OsName(string caption, string sp, string arch, Registro log)
    {
        var name = Fmt.Clean(caption);
        if (name == null) return null;
        name = Regex.Replace(name, @"^Microsoft\s+", "");
        name = Regex.Replace(name, @"\s*\(R\)|®", "");

        string release = null;
        try
        {
            using var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var key = hklm.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
            release = key?.GetValue("DisplayVersion") as string ?? key?.GetValue("ReleaseId") as string;
        }
        catch (Exception ex) { log.Error("registro do Windows (versão)", ex); }

        if (name.Contains("Windows 10") || name.Contains("Windows 11"))
        {
            if (!string.IsNullOrEmpty(release)) name += " " + release;
        }
        else if (!string.IsNullOrEmpty(sp))
        {
            name += " " + Regex.Replace(sp, "Service Pack ", "SP");
        }
        var bits = arch != null ? Regex.Match(arch, @"\d+").Value : "";
        if (bits.Length > 0) name += $" ({bits} bits)";
        return name;
    }
}
