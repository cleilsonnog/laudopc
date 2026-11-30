using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace LaudoPC.Core;

// Dados da loja, lidos do laudopc.ini ao lado do programa (o download personalizado da Etapa 4 já vem com ele).
//
// [loja]
// nome=Info Center
// cidade=Campinas - SP
// whatsapp=19999999999
// endereco=Rua ..., 123
// rodape=Garantia de 90 dias nos serviços.
// [painel]
// url=https://laudopc.com.br
// chave=LPC-XXXXX-XXXXX-XXXXX-XXXXX
public sealed class Loja
{
    public const string FileName = "laudopc.ini";

    public string Name = "Sua loja";
    public string City;
    public string Whatsapp;
    public string Address;
    public string Footer;
    public string PanelUrl;
    public string LicenseKey;
    public string LogoDataUri; // logo.png ou logo.jpg ao lado do programa
    public bool Configured;
    public bool IniHasStore;   // o laudopc.ini tem [loja]; sem ela, os dados da loja vêm do painel

    // Endereço do painel quando o laudopc.ini não diz outro.
    public const string DefaultPanelUrl = "https://laudopc-app.vercel.app"; // trocar quando o domínio laudopc.com.br existir

    public static Loja Load(string dir)
    {
        var loja = new Loja();
        var path = Path.Combine(dir, FileName);
        if (File.Exists(path))
        {
            var ini = ParseIni(File.ReadAllText(path, Encoding.UTF8));
            string Get(string key) => ini.TryGetValue(key, out var v) && v.Length > 0 ? v : null;
            loja.Name = Get("loja.nome") ?? loja.Name;
            loja.City = Get("loja.cidade");
            loja.Whatsapp = Get("loja.whatsapp");
            loja.Address = Get("loja.endereco");
            loja.Footer = Get("loja.rodape")?.Replace("\\n", "\n");
            loja.PanelUrl = Get("painel.url");
            loja.LicenseKey = Get("painel.chave");
            loja.Configured = loja.IniHasStore = Get("loja.nome") != null;
        }

        foreach (var pair in new[] { new[] { "logo.png", "image/png" }, new[] { "logo.jpg", "image/jpeg" }, new[] { "logo.jpeg", "image/jpeg" } })
        {
            string file = pair[0], mime = pair[1];
            var logo = Path.Combine(dir, file);
            try
            {
                if (File.Exists(logo) && new FileInfo(logo).Length < 1_500_000)
                {
                    loja.LogoDataUri = $"data:{mime};base64," + Convert.ToBase64String(File.ReadAllBytes(logo));
                    break;
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        return loja;
    }

    // Grava url e chave na seção [painel] do laudopc.ini, mantendo o resto do arquivo (a seção [loja] etc.).
    public static void SavePanel(string dir, string url, string key)
    {
        var path = Path.Combine(dir, FileName);
        var lines = new List<string>();
        if (File.Exists(path))
        {
            bool inPanel = false;
            foreach (var raw in File.ReadAllText(path, Encoding.UTF8).Replace("\r\n", "\n").Split('\n'))
            {
                var line = raw.Trim().TrimStart('﻿');
                if (line.StartsWith("[") && line.EndsWith("]"))
                    inPanel = line.Equals("[painel]", StringComparison.OrdinalIgnoreCase);
                if (!inPanel) lines.Add(raw.TrimEnd());
            }
            while (lines.Count > 0 && lines[lines.Count - 1].Length == 0) lines.RemoveAt(lines.Count - 1);
            if (lines.Count > 0) lines.Add("");
        }
        lines.Add("[painel]");
        lines.Add("url=" + url);
        lines.Add("chave=" + key);
        File.WriteAllText(path, string.Join("\r\n", lines) + "\r\n", new UTF8Encoding(false));
    }

    // "lpc-abcde fghjk..." → "LPC-ABCDE-FGHJK-..."; null se não tiver o formato de chave.
    public static string NormalizeKey(string text)
    {
        var sb = new StringBuilder();
        foreach (var c in (text ?? "").ToUpperInvariant()) if (char.IsLetterOrDigit(c)) sb.Append(c);
        var s = sb.ToString();
        if (s.Length != 23 || !s.StartsWith("LPC")) return null;
        return $"LPC-{s.Substring(3, 5)}-{s.Substring(8, 5)}-{s.Substring(13, 5)}-{s.Substring(18, 5)}";
    }

    // Chaves no formato "secao.chave", em minúsculas.
    public static Dictionary<string, string> ParseIni(string text)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var section = "";
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim().TrimStart('﻿');
            if (line.Length == 0 || line[0] == ';' || line[0] == '#') continue;
            if (line[0] == '[' && line.EndsWith("]"))
            {
                section = line.Substring(1, line.Length - 2).Trim().ToLowerInvariant();
                continue;
            }
            int eq = line.IndexOf('=');
            if (eq <= 0) continue;
            var key = line.Substring(0, eq).Trim().ToLowerInvariant();
            result[section.Length > 0 ? section + "." + key : key] = line.Substring(eq + 1).Trim();
        }
        return result;
    }

    public static string WhatsappLink(string phone, string message)
    {
        var digits = new StringBuilder();
        foreach (var c in phone ?? "") if (char.IsDigit(c)) digits.Append(c);
        var d = digits.ToString();
        if (d.Length == 0) return null;
        if (d.Length is 10 or 11) d = "55" + d;
        return "https://wa.me/" + d + "?text=" + Uri.EscapeDataString(message);
    }

    public static string FormatPhone(string phone)
    {
        var digits = new StringBuilder();
        foreach (var c in phone ?? "") if (char.IsDigit(c)) digits.Append(c);
        var d = digits.ToString();
        if (d.StartsWith("55") && d.Length is 12 or 13) d = d.Substring(2);
        if (d.Length == 11) return $"({d.Substring(0, 2)}) {d.Substring(2, 5)}-{d.Substring(7)}";
        if (d.Length == 10) return $"({d.Substring(0, 2)}) {d.Substring(2, 4)}-{d.Substring(6)}";
        return phone;
    }
}
