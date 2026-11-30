using System;
using System.Collections.Generic;
using System.Management;
using System.Text;

namespace LaudoPC.Coleta;

// Registro técnico da análise (registro.txt ao lado do laudo). Ajuda a entender por que uma etapa falhou.
public sealed class Registro
{
    readonly StringBuilder sb = new();
    readonly object gate = new();

    public void Log(string msg)
    {
        lock (gate) sb.Append(DateTime.Now.ToString("HH:mm:ss.fff")).Append("  ").AppendLine(msg);
    }

    public void Error(string where, Exception ex) =>
        Log($"ERRO em {where}: {ex.GetType().Name}: {ex.Message}");

    public override string ToString()
    {
        lock (gate) return sb.ToString();
    }
}

// Consultas WMI com tempo limite. Cada leitura de propriedade é protegida: no Windows 7 várias classes
// e propriedades não existem, e isso não pode derrubar a etapa.
public static class Wmi
{
    public const string Cimv2 = @"root\cimv2";
    public const string RootWmi = @"root\wmi";
    public const string Storage = @"root\Microsoft\Windows\Storage";

    public static List<ManagementObject> Query(string ns, string wql, Registro log, int timeoutSec = 20)
    {
        var list = new List<ManagementObject>();
        try
        {
            var scope = new ManagementScope(ns);
            var opts = new EnumerationOptions { Timeout = TimeSpan.FromSeconds(timeoutSec), ReturnImmediately = true, Rewindable = false };
            using var searcher = new ManagementObjectSearcher(scope, new ObjectQuery(wql), opts);
            foreach (ManagementObject o in searcher.Get()) list.Add(o);
            log.Log($"WMI {ns} \"{wql}\": {list.Count}");
        }
        catch (Exception ex)
        {
            // Classe inexistente (Windows antigo), sem permissão ou serviço WMI parado.
            log.Log($"WMI {ns} \"{wql}\" falhou: {ex.GetType().Name}: {ex.Message.Trim()}");
        }
        return list;
    }

    public static object Get(ManagementBaseObject o, string prop)
    {
        try { return o[prop]; }
        catch { return null; }
    }

    public static string Str(ManagementBaseObject o, string prop)
    {
        var v = Get(o, prop);
        var s = v?.ToString()?.Trim();
        return string.IsNullOrEmpty(s) ? null : s;
    }

    public static long? Long(ManagementBaseObject o, string prop)
    {
        var v = Get(o, prop);
        if (v == null) return null;
        try { return Convert.ToInt64(v); }
        catch { return null; }
    }

    public static int? Int(ManagementBaseObject o, string prop)
    {
        var v = Long(o, prop);
        return v is >= int.MinValue and <= int.MaxValue ? (int)v.Value : null;
    }

    public static bool? Bool(ManagementBaseObject o, string prop) => Get(o, prop) is bool b ? b : null;

    public static DateTime? Date(ManagementBaseObject o, string prop)
    {
        var s = Str(o, prop);
        if (s == null) return null;
        try { return ManagementDateTimeConverter.ToDateTime(s); }
        catch { return null; }
    }
}
