using System;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace LaudoPC.Core;

// Formatação em português e limpeza dos textos que vêm do hardware.
public static class Fmt
{
    public static readonly CultureInfo Br = CreateBr();

    static CultureInfo CreateBr()
    {
        try { return CultureInfo.GetCultureInfo("pt-BR"); }
        catch { return CultureInfo.InvariantCulture; }
    }

    public static string Int(long n) => n.ToString("N0", Br);

    // Capacidade em unidades decimais, como vem escrito na etiqueta do disco (240 GB, 1 TB).
    public static string Capacity(long bytes)
    {
        double gb = bytes / 1e9;
        if (gb >= 990)
        {
            double tb = gb / 1000;
            return (tb >= 10 ? tb.ToString("0", Br) : tb.ToString("0.#", Br)) + " TB";
        }
        return gb.ToString(gb >= 100 ? "0" : "0.#", Br) + " GB";
    }

    // Espaço em unidades binárias, como o Explorador de Arquivos mostra.
    public static string Space(long bytes)
    {
        double gb = bytes / 1073741824.0;
        if (gb >= 1000) return (gb / 1024).ToString("0.#", Br) + " TB";
        return gb.ToString(gb >= 100 ? "0" : "0.#", Br) + " GB";
    }

    public static string Ram(long mb) =>
        mb >= 1024 ? (mb / 1024.0).ToString("0.#", Br) + " GB" : mb.ToString(Br) + " MB";

    public static string DateTime(DateTimeOffset d) => d.ToString("dd/MM/yyyy 'às' HH:mm", Br);
    public static string Date(DateTimeOffset d) => d.ToString("dd/MM/yyyy", Br);
    public static string Money(long cents) => (cents / 100m).ToString("C", Br);

    // Número de OS seguinte, mantendo os zeros à esquerda ("001" → "002"). Null se não for só número.
    public static string NextOs(string last)
    {
        last = last?.Trim();
        if (string.IsNullOrEmpty(last) || last.Length > 12 || !last.All(char.IsDigit)) return null;
        return (long.Parse(last, CultureInfo.InvariantCulture) + 1).ToString(CultureInfo.InvariantCulture).PadLeft(last.Length, '0');
    }

    // O maior de dois números de OS (os que não são número perdem).
    public static string MaxOs(string a, string b)
    {
        bool okA = a != null && a.Length is > 0 and <= 12 && a.All(char.IsDigit);
        bool okB = b != null && b.Length is > 0 and <= 12 && b.All(char.IsDigit);
        if (!okA) return okB ? b : null;
        if (!okB) return a;
        return long.Parse(a, CultureInfo.InvariantCulture) >= long.Parse(b, CultureInfo.InvariantCulture) ? a : b;
    }

    public static string Plural(long n, string one, string many) => n == 1 ? "1 " + one : Int(n) + " " + many;

    public static string Percent(double p) => p.ToString("0", Br) + "%";

    public static string Trunc(string s, int max)
    {
        if (s == null) return null;
        var t = StripControl(s).Trim();
        if (t.Length == 0) return null;
        if (t.Length <= max) return t;
        return t.Substring(0, max - 1).TrimEnd() + "…";
    }

    static string StripControl(string s)
    {
        if (!s.Any(c => c < 0x20 && c != '\n')) return s;
        var sb = new StringBuilder(s.Length);
        foreach (var c in s) sb.Append(c < 0x20 && c != '\n' ? ' ' : c);
        return sb.ToString();
    }

    static readonly string[] Junk =
    {
        "to be filled by o.e.m.", "to be filled by oem", "default string", "system product name", "system manufacturer",
        "system version", "o.e.m.", "oem", "none", "not applicable", "n/a", "na", "invalid", "not specified", "unknown",
        "chassis serial number", "system serial number", "base board serial number", "serial number", "type1productconfigid",
        "x.x", "123456789", "1234567890", "0123456789", "ffffffff", "standard", "please change product name",
        "product name", "all series", "sku", "default", "no asset tag", "empty",
    };

    // Limpa um texto do BIOS/WMI. Devolve null para valores vazios ou de fábrica ("To be filled by O.E.M.").
    public static string Clean(string s)
    {
        if (s == null) return null;
        var t = Regex.Replace(StripControl(s), @"\s+", " ").Trim().Trim('.', ' ');
        if (t.Length == 0) return null;
        var lower = t.ToLowerInvariant();
        if (Junk.Contains(lower)) return null;
        if (t.All(ch => ch == t[0])) return null; // "0000000", "        "
        return t;
    }

    public static string CleanCpu(string s)
    {
        s = Clean(s);
        if (s == null) return null;
        s = Regex.Replace(s, @"\((R|TM|tm|r)\)|®|™", "");
        s = Regex.Replace(s, @"\bCPU\b", "");
        s = Regex.Replace(s, @"\b\d+-Core Processor\b", "");
        return Regex.Replace(s, @"\s+", " ").Trim();
    }

    public static string Manufacturer(string s)
    {
        s = Clean(s);
        if (s == null) return null;
        var l = s.ToLowerInvariant();
        string[][] map =
        {
            new[] { "lenovo", "Lenovo" }, new[] { "dell", "Dell" }, new[] { "hewlett", "HP" }, new[] { "hp", "HP" }, new[] { "asus", "ASUS" },
            new[] { "acer", "Acer" }, new[] { "samsung", "Samsung" }, new[] { "positivo", "Positivo" }, new[] { "micro-star", "MSI" }, new[] { "msi", "MSI" },
            new[] { "gigabyte", "Gigabyte" }, new[] { "lg electronics", "LG" }, new[] { "toshiba", "Toshiba" }, new[] { "dynabook", "Dynabook" },
            new[] { "sony", "Sony" }, new[] { "apple", "Apple" }, new[] { "multilaser", "Multilaser" }, new[] { "vaio", "VAIO" }, new[] { "avell", "Avell" },
            new[] { "compaq", "Compaq" }, new[] { "itautec", "Itautec" }, new[] { "microsoft", "Microsoft" }, new[] { "asrock", "ASRock" },
            new[] { "biostar", "Biostar" }, new[] { "intel", "Intel" }, new[] { "huawei", "Huawei" }, new[] { "xiaomi", "Xiaomi" }, new[] { "medion", "Medion" },
        };
        foreach (var pair in map)
            if (Regex.IsMatch(l, @"\b" + Regex.Escape(pair[0]))) return pair[1];
        return s;
    }

    public static string SafeFileName(string s, int max = 50)
    {
        var invalid = new[] { '\\', '/', ':', '*', '?', '"', '<', '>', '|' };
        var sb = new StringBuilder();
        foreach (var c in s ?? "")
            sb.Append(c < 0x20 || invalid.Contains(c) ? ' ' : c);
        var t = Regex.Replace(sb.ToString(), @"\s+", " ").Trim().TrimEnd('.');
        if (t.Length > max) t = t.Substring(0, max).Trim();
        return t.Length == 0 ? "cliente" : t;
    }
}
