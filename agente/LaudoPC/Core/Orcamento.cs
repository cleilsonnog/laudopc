using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace LaudoPC.Core;

// Serviço da tabela de preços da loja (baixada do painel, ver painel/src/lib/servicos.ts).
public sealed class Servico
{
    public string Code;   // gatilho: DISCO_TROCA, SSD, ESPACO, MEMORIA, BATERIA, SISTEMA, LIMPEZA ou null
    public string Title;
    public string Benefit;
    public long PriceCents;
}

// Serviço que uma verificação sugere para o orçamento.
public sealed class Sugestao
{
    public string Code;
    public BudgetPriority Priority;
    public string Reason; // o problema que levou à sugestão (sem ele, usa o resumo da verificação)
    public Sugestao(string code, BudgetPriority priority, string reason = null) { Code = code; Priority = priority; Reason = reason; }
}

// Monta o orçamento sugerido a partir do diagnóstico. O técnico confere tudo antes de gerar o laudo:
// o programa nunca inventa preço (sem a tabela da loja, o item vem com R$ 0,00 para o técnico preencher).
public static class Orcamento
{
    public const string DiscoTroca = "DISCO_TROCA", Ssd = "SSD", Espaco = "ESPACO", Memoria = "MEMORIA",
        Bateria = "BATERIA", Sistema = "SISTEMA", Limpeza = "LIMPEZA", Teclado = "TECLADO", Video = "VIDEO";

    // Mesmos textos da "lista sugerida" do painel.
    static readonly Dictionary<string, Servico> Padrao = new()
    {
        [DiscoTroca] = new Servico { Code = DiscoTroca, Title = "Troca do disco por SSD + cópia dos arquivos", Benefit = "Arquivos protegidos e computador mais rápido." },
        [Ssd] = new Servico { Code = Ssd, Title = "Troca do HD por SSD, com cópia do sistema e arquivos", Benefit = "Liga e abre programas muito mais rápido." },
        [Espaco] = new Servico { Code = Espaco, Title = "Limpeza e organização do disco", Benefit = "Windows mais leve e atualizações funcionando." },
        [Memoria] = new Servico { Code = Memoria, Title = "Aumento de memória RAM", Benefit = "Mais programas abertos sem travar." },
        [Bateria] = new Servico { Code = Bateria, Title = "Troca da bateria", Benefit = "Volta a durar longe da tomada." },
        [Sistema] = new Servico { Code = Sistema, Title = "Revisão do sistema e drivers", Benefit = "Menos travamentos e telas azuis." },
        [Limpeza] = new Servico { Code = Limpeza, Title = "Limpeza interna e troca da pasta térmica", Benefit = "Menos calor, menos barulho e menos desligamentos." },
        [Teclado] = new Servico { Code = Teclado, Title = "Troca do teclado", Benefit = "Todas as teclas funcionando de novo." },
        [Video] = new Servico { Code = Video, Title = "Revisão da placa de vídeo (limpeza, driver e teste)", Benefit = "Imagem estável, sem a tela piscar ou travar." },
    };

    public static List<BudgetItem> Sugerir(IEnumerable<Check> checks, IList<Servico> tabela)
    {
        var items = new List<BudgetItem>();
        var codes = new Dictionary<string, BudgetItem>();
        foreach (var check in checks.OrderBy(c => Check.Severity(c.Status)))
            foreach (var s in check.Sugestoes)
            {
                if (codes.TryGetValue(s.Code, out var existing))
                {
                    // O mesmo serviço sugerido por duas verificações: fica a prioridade mais alta.
                    if (s.Priority < existing.Priority) existing.Priority = s.Priority;
                    continue;
                }
                var servico = tabela?.FirstOrDefault(t => t.Code == s.Code) ?? (Padrao.TryGetValue(s.Code, out var p) ? p : null);
                if (servico == null) continue;
                var item = new BudgetItem
                {
                    Priority = s.Priority,
                    Title = servico.Title,
                    Reason = s.Reason ?? check.Summary,
                    Benefit = servico.Benefit,
                    PriceCents = servico.PriceCents,
                };
                codes[s.Code] = item;
                items.Add(item);
            }
        // Disco com defeito já inclui o SSD: não sugere os dois.
        if (codes.ContainsKey(DiscoTroca) && codes.TryGetValue(Ssd, out var ssd)) items.Remove(ssd);
        return items.OrderBy(i => i.Priority).ToList();
    }

    // "420", "420,5", "1.250,00", "R$ 1.250,00" → centavos; null se não for um valor.
    public static long? ParsePrice(string text)
    {
        var v = Regex.Replace(text ?? "", @"R\$|\s", "");
        if (v.Length == 0) return 0;
        if (!Regex.IsMatch(v, @"^(\d{1,3}(\.\d{3})+|\d+)(,\d{1,2})?$")) return null;
        var parts = v.Replace(".", "").Split(',');
        if (!long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var reais) || reais > 1_000_000) return null;
        long cents = parts.Length > 1 ? long.Parse(parts[1].PadRight(2, '0'), CultureInfo.InvariantCulture) : 0;
        return reais * 100 + cents;
    }

    // Valor para editar na tabela: "1.250,00".
    public static string PriceText(long cents) => (cents / 100m).ToString("N2", Fmt.Br);
}
