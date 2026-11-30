using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;

namespace LaudoPC.Core;

// Laudo em HTML, um arquivo só, que abre sem internet e imprime bem em A4.
// Segue a mesma organização da página do celular (painel/src/components/laudo-view.tsx).
public static class Html
{
    static string E(string s) => WebUtility.HtmlEncode(s ?? "");
    static string Lines(string s) => E(s).Replace("\r\n", "\n").Replace("\n", "<br>");

    public static string Render(Laudo laudo, Loja loja)
    {
        var sb = new StringBuilder(32_000);
        var s = laudo.Service;
        var checks = laudo.ChecksBySeverity().ToList();
        int crit = checks.Count(c => c.Status == CheckStatus.CRITICO);
        int att = checks.Count(c => c.Status == CheckStatus.ATENCAO);

        sb.Append("<!doctype html><html lang=\"pt-BR\"><head><meta charset=\"utf-8\">")
          .Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">")
          .Append("<title>Laudo técnico · ").Append(E(s.CustomerName)).Append("</title><style>").Append(Css).Append("</style></head><body><main>");

        // Cabeçalho
        sb.Append("<header class=\"top\"><div class=\"brand\">");
        if (loja.LogoDataUri != null) sb.Append("<img class=\"logo\" alt=\"\" src=\"").Append(loja.LogoDataUri).Append("\">");
        sb.Append("<p class=\"eyebrow\">Laudo técnico · ").Append(E(loja.Name)).Append("</p></div>");
        sb.Append("<h1>").Append(E(s.CustomerName)).Append("</h1><p class=\"meta\">").Append(E(Fmt.DateTime(laudo.GeneratedAt)));
        if (!string.IsNullOrEmpty(s.OsNumber)) sb.Append(" · OS ").Append(E(s.OsNumber));
        if (!string.IsNullOrEmpty(s.Technician)) sb.Append(" · Técnico: ").Append(E(s.Technician));
        sb.Append("</p><div class=\"verdict ").Append(crit > 0 ? "v-crit" : att > 0 ? "v-att" : "v-ok").Append("\">")
          .Append(E(Regras.Resumo(checks))).Append("</div></header>");

        // Link do laudo no celular (só quando o envio ao painel deu certo).
        if (!string.IsNullOrEmpty(laudo.PublicUrl))
        {
            string qr;
            try { qr = QrCode.Encode(laudo.PublicUrl).ToSvg(); }
            catch (System.ArgumentException) { qr = ""; }
            sb.Append("<section class=\"card qr-card\"><div class=\"qr\">").Append(qr).Append("</div><div><h2>Laudo no celular</h2>")
              .Append("<p class=\"cs\">Aponte a câmera do celular para o código ou abra o link:</p><p class=\"link\"><a href=\"")
              .Append(E(laudo.PublicUrl)).Append("\">").Append(E(laudo.PublicUrl)).Append("</a></p>");
            if (laudo.PublicUrlExpires.HasValue)
                sb.Append("<p class=\"small\">Disponível até ").Append(E(Fmt.Date(laudo.PublicUrlExpires.Value))).Append(".</p>");
            sb.Append("</div></section>");
        }

        if (!string.IsNullOrEmpty(s.Complaint))
            sb.Append(Section("Relato do cliente", "<p class=\"pre\">" + Lines(s.Complaint) + "</p>"));

        // Verificações
        var list = new StringBuilder("<ul class=\"checks\">");
        foreach (var c in checks)
        {
            list.Append("<li><div class=\"row\"><div><p class=\"ct\">").Append(E(c.Title)).Append("</p><p class=\"cs\">")
                .Append(E(c.Summary)).Append("</p></div>").Append(Badge(c.Status)).Append("</div>");
            if (c.Details.Count > 0)
            {
                list.Append("<dl class=\"dl\">");
                foreach (var d in c.Details)
                    list.Append("<dt>").Append(E(d.Label)).Append("</dt><dd>").Append(DetailValue(d)).Append("</dd>");
                list.Append("</dl>");
            }
            if (!string.IsNullOrEmpty(c.Recommendation))
                list.Append("<p class=\"rec\"><strong>Recomendação:</strong> ").Append(E(c.Recommendation)).Append("</p>");
            list.Append("</li>");
        }
        list.Append("</ul>");
        sb.Append(Section("O que foi verificado", list.ToString()));

        // Orçamento (itens tirados na lixeira não entram no total)
        var offered = laudo.BudgetItems.Where(i => !i.RemovedAtStore).ToList();
        var refusedUrgent = laudo.BudgetItems.Where(i => i.RemovedAtStore && i.Priority == BudgetPriority.URGENTE).ToList();
        if (offered.Count > 0 || refusedUrgent.Count > 0)
        {
            var b = new StringBuilder();
            if (offered.Count > 0)
            {
                b.Append("<ul class=\"budget\">");
                foreach (var i in offered)
                {
                    b.Append("<li><div class=\"row\"><div><p class=\"ct\">").Append(E(i.Title)).Append(" ")
                     .Append(PriorityBadge(i.Priority)).Append("</p>");
                    if (!string.IsNullOrEmpty(i.Reason)) b.Append("<p class=\"cs\">").Append(E(i.Reason)).Append("</p>");
                    if (!string.IsNullOrEmpty(i.Benefit)) b.Append("<p class=\"cs\">Benefício: ").Append(E(i.Benefit)).Append("</p>");
                    b.Append("</div><p class=\"price\">").Append(E(Fmt.Money(i.PriceCents))).Append("</p></div></li>");
                }
                b.Append("</ul><p class=\"total\"><span>Total</span><strong>")
                 .Append(E(Fmt.Money(offered.Sum(i => i.PriceCents)))).Append("</strong></p>");
            }
            if (!string.IsNullOrEmpty(laudo.BudgetNote)) b.Append("<p class=\"pre note\">").Append(Lines(laudo.BudgetNote)).Append("</p>");
            if (refusedUrgent.Count > 0)
            {
                b.Append("<div class=\"refused\"><p><strong>Serviços urgentes não realizados a pedido do cliente:</strong></p><ul>");
                foreach (var i in refusedUrgent) b.Append("<li>").Append(E(i.Title)).Append("</li>");
                b.Append("</ul></div>");
            }
            sb.Append(Section("Orçamento", b.ToString()));
        }

        // Ficha
        var c0 = laudo.Computer;
        var specs = new List<KeyValuePair<string, string>>
        {
            new KeyValuePair<string, string>("Equipamento", string.Join(" ", new[] { c0.Manufacturer, c0.Model }.Where(x => !string.IsNullOrEmpty(x)))),
            new KeyValuePair<string, string>("Tipo", c0.Kind == "NOTEBOOK" ? "Notebook" : c0.Kind == "DESKTOP" ? "Computador de mesa" : null),
            new KeyValuePair<string, string>("Nome do computador", c0.Name),
            new KeyValuePair<string, string>("Sistema", c0.Os),
            new KeyValuePair<string, string>("Windows instalado em", c0.OsInstalledAt.HasValue ? Fmt.Date(c0.OsInstalledAt.Value) : null),
            new KeyValuePair<string, string>("Processador", c0.Cpu),
            new KeyValuePair<string, string>("Memória RAM", c0.RamMb > 0 ? Fmt.Ram(c0.RamMb.Value) : null),
            new KeyValuePair<string, string>("Placa de vídeo", string.Join(", ", c0.Gpu)),
            new KeyValuePair<string, string>("Armazenamento", string.Join(" · ", c0.Disks)),
            new KeyValuePair<string, string>("Número de série", c0.Serial),
        };
        var dl = new StringBuilder("<dl class=\"dl spec\">");
        foreach (var spec in specs.Where(x => !string.IsNullOrEmpty(x.Value)))
            dl.Append("<dt>").Append(E(spec.Key)).Append("</dt><dd>").Append(E(spec.Value)).Append("</dd>");
        dl.Append("</dl>");
        sb.Append(Section("Ficha do computador", dl.ToString()));

        // Rodapé com os dados da loja
        sb.Append("<footer class=\"card\"><p class=\"ct\">").Append(E(loja.Name));
        if (!string.IsNullOrEmpty(loja.City)) sb.Append(" · ").Append(E(loja.City));
        sb.Append("</p>");
        if (!string.IsNullOrEmpty(loja.Address)) sb.Append("<p>").Append(E(loja.Address)).Append("</p>");
        if (!string.IsNullOrEmpty(loja.Footer)) sb.Append("<p class=\"pre\">").Append(Lines(loja.Footer)).Append("</p>");
        var wa = Loja.WhatsappLink(loja.Whatsapp, $"Olá! Sobre o laudo de {s.CustomerName}");
        if (wa != null)
            sb.Append("<p><a class=\"wa no-print\" href=\"").Append(E(wa)).Append("\">Falar no WhatsApp · ")
              .Append(E(Loja.FormatPhone(loja.Whatsapp))).Append("</a><span class=\"print-only\">WhatsApp: ")
              .Append(E(Loja.FormatPhone(loja.Whatsapp))).Append("</span></p>");
        sb.Append("<p class=\"small\">Laudo gerado pelo LaudoPC ").Append(E(laudo.AgentVersion))
          .Append(". Os testes só leem informações do computador e não alteram nada.</p></footer>");
        sb.Append("<p class=\"no-print actions\"><button onclick=\"window.print()\">Imprimir ou salvar em PDF</button></p>");
        sb.Append("</main></body></html>");
        return sb.ToString();
    }

    // O mapa do disco vira uma grade colorida; os outros detalhes, texto.
    static string DetailValue(Detail d)
    {
        if (d.Label != Regras.MapaLabel || !System.Text.RegularExpressions.Regex.IsMatch(d.Value ?? "", "^[osx.]+$")) return E(d.Value);
        var sb = new StringBuilder("<div class=\"map\" role=\"img\" aria-label=\"Mapa do disco\">");
        foreach (var ch in d.Value) sb.Append(ch switch { 's' => "<i class=\"s\"></i>", 'x' => "<i class=\"x\"></i>", '.' => "<i class=\"n\"></i>", _ => "<i></i>" });
        sb.Append("</div><p class=\"map-legend\"><span><i></i>normal</span><span><i class=\"s\"></i>lento</span><span><i class=\"x\"></i>erro de leitura</span></p>");
        return sb.ToString();
    }

    static string Section(string title, string body) =>
        "<section class=\"card\"><h2>" + E(title) + "</h2>" + body + "</section>";

    static string Badge(CheckStatus s)
    {
        var cls = s switch
        {
            CheckStatus.OK => "b-ok",
            CheckStatus.ATENCAO => "b-att",
            CheckStatus.CRITICO => "b-crit",
            _ => "b-nt",
        };
        return "<span class=\"badge " + cls + "\">" + E(Check.StatusLabel(s)) + "</span>";
    }

    static string PriorityBadge(BudgetPriority p)
    {
        var cls = p switch
        {
            BudgetPriority.URGENTE => "b-crit",
            BudgetPriority.RECOMENDADO => "b-att",
            BudgetPriority.PLANO => "b-plan",
            _ => "b-nt",
        };
        return "<span class=\"badge " + cls + "\">" + E(BudgetItem.PriorityLabel(p)) + "</span>";
    }

    const string Css = @"
*{box-sizing:border-box}
body{margin:0;background:#f1f5f9;color:#0f172b;font:15px/1.5 'Segoe UI',system-ui,-apple-system,Roboto,Arial,sans-serif}
main{max-width:760px;margin:0 auto;padding:24px 12px 40px}
p{margin:0}
.top{background:#1c398e;color:#fff;border-radius:12px;padding:20px;margin-bottom:20px}
.brand{display:flex;align-items:center;gap:10px}
.logo{max-height:40px;max-width:140px;background:#fff;border-radius:6px;padding:3px}
.eyebrow{font-size:14px;color:#bedbff}
h1{margin:4px 0 0;font-size:26px;font-weight:600}
.meta{margin-top:4px;font-size:14px;color:#dbeafe}
.verdict{margin-top:16px;border-radius:8px;padding:12px;font-size:14px;font-weight:600;background:rgba(255,255,255,.12)}
.card{background:#fff;border:1px solid #e2e8f0;border-radius:12px;padding:20px;margin-bottom:20px}
h2{margin:0 0 16px;font-size:18px;font-weight:600}
.pre{white-space:pre-line;color:#314158}
.checks,.budget{list-style:none;margin:0;padding:0}
.checks li,.budget li{padding:16px 0;border-top:1px solid #f1f5f9;break-inside:avoid}
.checks li:first-child,.budget li:first-child{border-top:0;padding-top:0}
.row{display:flex;justify-content:space-between;align-items:flex-start;gap:12px}
.ct{font-weight:600;color:#0f172b}
.cs{font-size:14px;color:#45556c}
.badge{display:inline-block;white-space:nowrap;border-radius:999px;padding:2px 10px;font-size:12px;font-weight:600;vertical-align:middle}
.b-ok{background:#d0fae5;color:#006045}.b-att{background:#fef3c6;color:#7b3306}
.b-crit{background:#ffe2e2;color:#9f0712}.b-nt{background:#f1f5f9;color:#45556c}.b-plan{background:#dbeafe;color:#193cb8}
.dl{display:grid;grid-template-columns:auto 1fr;gap:4px 16px;margin:12px 0 0;padding:12px;background:#f8fafc;border-radius:8px;font-size:14px}
.dl dt{color:#62748e}.dl dd{margin:0;color:#1d293d}
.spec{background:none;padding:0;margin:0;gap:8px 16px}
.rec{margin-top:12px;font-size:14px;color:#314158}
.price{font-weight:600;white-space:nowrap}
.total{display:flex;justify-content:space-between;border-top:1px solid #e2e8f0;margin-top:12px;padding-top:12px;font-size:17px}
.note{margin-top:12px;font-size:14px}
.refused{margin-top:16px;border:1px solid #ffc9c9;background:#fef2f2;color:#82181a;border-radius:8px;padding:12px;font-size:14px}
.refused ul{margin:4px 0 0;padding-left:20px}
footer{font-size:14px;color:#45556c}footer p+p{margin-top:8px}
.wa{display:inline-block;background:#009966;color:#fff;text-decoration:none;font-weight:600;border-radius:8px;padding:10px 16px}
.small{font-size:12px;color:#90a1b9;padding-top:8px}
.actions{text-align:center}
button{font:inherit;font-weight:600;border:0;border-radius:8px;background:#1c398e;color:#fff;padding:10px 18px;cursor:pointer}
.print-only{display:none}
.map{display:grid;grid-template-columns:repeat(30,1fr);gap:2px;max-width:420px;margin-top:2px}
.map i,.map-legend i{display:block;aspect-ratio:1;border-radius:2px;background:#5ee9b5}
.map .s,.map-legend .s{background:#ffb900}.map .x,.map-legend .x{background:#e7000b}.map .n{background:#e2e8f0}
.map-legend{display:flex;gap:14px;margin-top:6px;font-size:12px;color:#62748e}
.map-legend span{display:flex;align-items:center;gap:5px}.map-legend i{width:10px}
.qr-card{display:flex;gap:20px;align-items:center}
.qr-card h2{margin-bottom:6px}
.qr{flex:0 0 130px;width:130px}.qr svg{display:block;width:100%;height:auto}
.link{margin-top:6px;font-size:14px;word-break:break-all}.link a{color:#1c398e}
@media (max-width:520px){.qr-card{flex-direction:column;align-items:flex-start}}
@media (max-width:520px){.dl{grid-template-columns:1fr}.dl dd{margin-bottom:6px}.row{flex-wrap:wrap}}
@media print{
 @page{size:A4;margin:12mm}
 body{background:#fff;font-size:12px}
 main{max-width:none;padding:0}
 .top{-webkit-print-color-adjust:exact;print-color-adjust:exact}
 .badge,.dl,.refused,.map,.map-legend{-webkit-print-color-adjust:exact;print-color-adjust:exact}
 .card{border-color:#cad5e2;padding:14px;margin-bottom:12px}
 .no-print{display:none!important}.print-only{display:inline}
}";
}
