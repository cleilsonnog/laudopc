using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using LaudoPC.Coleta;
using LaudoPC.Core;

namespace LaudoPC.Painel;

// Tabela de preços e dados da loja que vêm do painel (GET /api/v1/servicos).
public sealed class TabelaPainel
{
    public List<Servico> Servicos = new();
    public string StoreName, City, Whatsapp, Footer;
    public string NextOs; // próximo nº de OS da loja, segundo o painel
    public DateTime UpdatedAt;
    public string Raw; // JSON como veio, para a cópia local
}

public sealed class EnvioResultado
{
    public bool Ok;
    public string Url;
    public DateTimeOffset? ExpiresAt;
    public string OsNumber; // o painel numera o laudo que chega sem OS
    public string Error;
    public bool Rejected;   // o painel recusou o conteúdo (400/413/422): tentar de novo não resolve
}

// Conversa com o painel (contrato em docs/api-laudo.md). Só existe quando o laudopc.ini tem url e chave.
public sealed class PainelClient
{
    public const string CacheFile = "tabela-precos.json";

    readonly string baseUrl;
    readonly string key;
    readonly Registro log;
    static readonly HttpClient http = CreateHttp();

    static HttpClient CreateHttp()
    {
        // O .NET 4.6.2 no Windows 7/8 pode não oferecer TLS 1.2 sozinho, e o painel exige.
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        return new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
    }

    PainelClient(string baseUrl, string key, Registro log)
    {
        this.baseUrl = baseUrl.TrimEnd('/');
        this.key = key;
        this.log = log;
    }

    public static PainelClient For(Loja loja, Registro log) => ForKey(loja.PanelUrl, loja.LicenseKey, log);

    public static PainelClient ForKey(string url, string key, Registro log)
    {
        if (string.IsNullOrWhiteSpace(url) || string.IsNullOrWhiteSpace(key)) return null;
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri) || (uri.Scheme != "https" && uri.Scheme != "http")) return null;
        return new PainelClient(uri.ToString(), key.Trim(), log);
    }

    HttpRequestMessage Request(HttpMethod method, string path)
    {
        var req = new HttpRequestMessage(method, baseUrl + path);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        req.Headers.UserAgent.ParseAdd("LaudoPC");
        return req;
    }

    public async Task<TabelaPainel> BaixarTabelaAsync()
    {
        using var req = Request(HttpMethod.Get, "/api/v1/servicos");
        using var res = await http.SendAsync(req);
        var body = await res.Content.ReadAsStringAsync();
        log.Log($"Painel: GET /api/v1/servicos → {(int)res.StatusCode}");
        if (!res.IsSuccessStatusCode) throw new InvalidOperationException(ErrorMessage(res.StatusCode, body));
        var tabela = ParseTabela(body) ?? throw new InvalidOperationException("O painel respondeu num formato inesperado.");
        tabela.UpdatedAt = DateTime.Now;
        return tabela;
    }

    public async Task<EnvioResultado> EnviarAsync(string json)
    {
        try
        {
            using var req = Request(HttpMethod.Post, "/api/v1/laudos");
            req.Content = new StringContent(json, Encoding.UTF8, "application/json");
            using var res = await http.SendAsync(req);
            var body = await res.Content.ReadAsStringAsync();
            log.Log($"Painel: POST /api/v1/laudos → {(int)res.StatusCode}");
            if (!res.IsSuccessStatusCode)
            {
                log.Log("Painel recusou: " + Fmt.Trunc(body, 600));
                int code = (int)res.StatusCode;
                return new EnvioResultado { Error = ErrorMessage(res.StatusCode, body), Rejected = code is 400 or 413 or 422 };
            }
            var obj = Parse(body) as IDictionary<string, object>;
            var url = Str(obj, "url");
            if (url == null) return new EnvioResultado { Error = "O painel respondeu num formato inesperado." };
            DateTimeOffset? expires = DateTimeOffset.TryParse(Str(obj, "expiresAt"), CultureInfo.InvariantCulture, DateTimeStyles.None, out var e)
                ? e.ToLocalTime() : null;
            return new EnvioResultado { Ok = true, Url = url, ExpiresAt = expires, OsNumber = Str(obj, "osNumber") };
        }
        catch (Exception ex)
        {
            log.Error("envio ao painel", ex);
            return new EnvioResultado { Error = NetworkMessage(ex) };
        }
    }

    public static string NetworkMessage(Exception ex) => ex switch
    {
        TaskCanceledException => "o painel demorou demais para responder.",
        HttpRequestException => "sem conexão com o painel (confira a internet).",
        InvalidOperationException => ex.Message,
        _ => ex.GetBaseException().Message,
    };

    static string ErrorMessage(HttpStatusCode status, string body)
    {
        var obj = Parse(body) as IDictionary<string, object>;
        var message = Str(obj, "message");
        switch ((int)status)
        {
            case 401: return "a chave de licença foi recusada (inválida ou revogada). Confira a chave no laudopc.ini.";
            case 429: return "muitos envios em pouco tempo. Tente de novo mais tarde.";
            case 422:
                var issues = obj != null && obj.TryGetValue("issues", out var v) && v is IEnumerable list
                    ? string.Join("; ", list.OfType<IDictionary<string, object>>().Take(3).Select(i => $"{Str(i, "path")}: {Str(i, "message")}"))
                    : "";
                return "o painel recusou o laudo (" + (message ?? "formato") + (issues.Length > 0 ? " " + issues : "") + ").";
            default: return message ?? $"o painel respondeu com erro {(int)status}.";
        }
    }

    // ---------- JSON ----------

    static object Parse(string json)
    {
        try { return new JavaScriptSerializer().DeserializeObject(json ?? ""); }
        catch { return null; }
    }

    static string Str(IDictionary<string, object> obj, string key) =>
        obj != null && obj.TryGetValue(key, out var v) && v is string s && s.Trim().Length > 0 ? s.Trim() : null;

    public static TabelaPainel ParseTabela(string json)
    {
        if (Parse(json) is not IDictionary<string, object> root) return null;
        if (!root.TryGetValue("services", out var list) || list is not IEnumerable items) return null;
        var t = new TabelaPainel { Raw = json, NextOs = Str(root, "nextOsNumber") };
        foreach (var item in items.OfType<IDictionary<string, object>>())
        {
            var title = Str(item, "title");
            if (title == null) continue;
            long price = 0;
            if (item.TryGetValue("priceCents", out var p) && p != null)
                try { price = Math.Max(0, Convert.ToInt64(p, CultureInfo.InvariantCulture)); } catch { }
            t.Servicos.Add(new Servico { Code = Str(item, "code"), Title = title, Benefit = Str(item, "benefit"), PriceCents = price });
        }
        if (root.TryGetValue("store", out var s) && s is IDictionary<string, object> store)
        {
            t.StoreName = Str(store, "name");
            t.City = Str(store, "city");
            t.Whatsapp = Str(store, "whatsapp");
            t.Footer = Str(store, "footerNote");
        }
        return t;
    }

    // Cópia local ao lado do programa, para montar o orçamento sem internet.
    public static TabelaPainel LoadCache(string dir)
    {
        try
        {
            var path = Path.Combine(dir, CacheFile);
            if (!File.Exists(path)) return null;
            var t = ParseTabela(File.ReadAllText(path, Encoding.UTF8));
            if (t != null) t.UpdatedAt = File.GetLastWriteTime(path);
            return t;
        }
        catch { return null; }
    }

    public static void SaveCache(string dir, TabelaPainel t)
    {
        try { File.WriteAllText(Path.Combine(dir, CacheFile), t.Raw, new UTF8Encoding(false)); }
        catch { }
    }

    // Sem [loja] no laudopc.ini, os dados da loja vêm do painel (e mudam junto se a chave trocar).
    // Com [loja], o painel só completa o que faltou.
    public static void Apply(Loja loja, TabelaPainel t)
    {
        if (!loja.IniHasStore)
        {
            if (t.StoreName != null) { loja.Name = t.StoreName; loja.Configured = true; }
            loja.City = t.City;
            loja.Whatsapp = t.Whatsapp;
            loja.Footer = t.Footer;
            return;
        }
        loja.City ??= t.City;
        loja.Whatsapp ??= t.Whatsapp;
        loja.Footer ??= t.Footer;
    }
}
