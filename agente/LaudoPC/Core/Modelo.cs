using System;
using System.Collections.Generic;
using System.Linq;

namespace LaudoPC.Core;

// Espelho do contrato em painel/src/lib/laudo-schema.ts (versão 1).
// Os limites de tamanho dos textos são aplicados em Laudo.ToJson(), para o painel nunca recusar o laudo.

public enum CheckStatus { OK, ATENCAO, CRITICO, NAO_TESTADO }

public enum BudgetPriority { URGENTE, RECOMENDADO, PLANO, OPCIONAL }

public sealed class Detail
{
    public string Label;
    public string Value;
    public Detail(string label, string value) { Label = label; Value = value; }
}

public sealed class Check
{
    public string Id;
    public string Title;
    public CheckStatus Status;
    public string Summary;
    public readonly List<Detail> Details = new();
    public string Recommendation;
    // Serviços que este resultado sugere para o orçamento (não vai no JSON; ver Orcamento.cs).
    public readonly List<Sugestao> Sugestoes = new();

    public Check(string id, string title) { Id = id; Title = title; }

    public Check Sugerir(string code, BudgetPriority priority, string reason = null)
    {
        Sugestoes.Add(new Sugestao(code, priority, reason));
        return this;
    }

    // Ignora valores vazios, para as regras poderem passar dados que faltam sem testar um por um.
    public Check Add(string label, string value)
    {
        if (!string.IsNullOrWhiteSpace(value)) Details.Add(new Detail(label, value.Trim()));
        return this;
    }

    public static Check NotTested(string id, string title, string summary) =>
        new(id, title) { Status = CheckStatus.NAO_TESTADO, Summary = summary };

    public static string StatusLabel(CheckStatus s) => s switch
    {
        CheckStatus.OK => "Em ordem",
        CheckStatus.ATENCAO => "Atenção",
        CheckStatus.CRITICO => "Crítico",
        _ => "Não testado",
    };

    // Ordem de gravidade usada no laudo: crítico primeiro.
    public static int Severity(CheckStatus s) => s switch
    {
        CheckStatus.CRITICO => 0,
        CheckStatus.ATENCAO => 1,
        CheckStatus.OK => 2,
        _ => 3,
    };
}

public sealed class ServiceInfo
{
    public string CustomerName;
    public string CustomerPhone;
    public string OsNumber;
    public string Technician;
    public string Complaint;
}

public sealed class ComputerInfo
{
    public string Name;
    public string Kind = "OUTRO"; // DESKTOP, NOTEBOOK ou OUTRO
    public string Manufacturer;
    public string Model;
    public string Serial;
    public string Os;
    public DateTimeOffset? OsInstalledAt;
    public string Cpu;
    public long? RamMb;
    public List<string> Gpu = new();
    public List<string> Disks = new();
}

public sealed class BudgetItem
{
    public BudgetPriority Priority;
    public string Title;
    public string Reason;
    public string Benefit;
    public long PriceCents;
    public bool RemovedAtStore;

    public static string PriorityLabel(BudgetPriority p) => p switch
    {
        BudgetPriority.URGENTE => "Urgente",
        BudgetPriority.RECOMENDADO => "Recomendado",
        BudgetPriority.PLANO => "Planejar",
        _ => "Opcional",
    };
}

public sealed class Laudo
{
    public const int Version = 1;
    public string AgentVersion;
    public DateTimeOffset GeneratedAt;
    public ServiceInfo Service = new();
    public ComputerInfo Computer = new();
    public List<Check> Checks = new();
    public List<BudgetItem> BudgetItems = new();
    public string BudgetNote;
    // Link do laudo no celular, quando o envio ao painel deu certo (não vai no JSON).
    public string PublicUrl;
    public DateTimeOffset? PublicUrlExpires;

    public IEnumerable<Check> ChecksBySeverity() =>
        Checks.Select((c, i) => new { c, i }).OrderBy(x => Check.Severity(x.c.Status)).ThenBy(x => x.i).Select(x => x.c);

    public string ToJson()
    {
        static string T(string s, int max) => Fmt.Trunc(s, max);
        static string Iso(DateTimeOffset d) => d.ToString("yyyy-MM-dd'T'HH:mm:sszzz", System.Globalization.CultureInfo.InvariantCulture);

        var c = Computer;
        var root = new JObj()
            .Add("version", Version)
            .Add("agentVersion", T(AgentVersion, 20))
            .Add("generatedAt", Iso(GeneratedAt))
            .Add("service", new JObj()
                .Add("customerName", T(Service.CustomerName, 120))
                .Add("customerPhone", T(Service.CustomerPhone, 30))
                .Add("osNumber", T(Service.OsNumber, 40))
                .Add("technician", T(Service.Technician, 80))
                .Add("complaint", T(Service.Complaint, 600)))
            .Add("computer", new JObj()
                .Add("name", T(c.Name, 80))
                .Add("kind", c.Kind is "DESKTOP" or "NOTEBOOK" ? c.Kind : "OUTRO")
                .Add("manufacturer", T(c.Manufacturer, 80))
                .Add("model", T(c.Model, 120))
                .Add("serial", T(c.Serial, 80))
                .Add("os", T(c.Os, 120))
                .Add("osInstalledAt", c.OsInstalledAt.HasValue ? Iso(c.OsInstalledAt.Value) : null)
                .Add("cpu", T(c.Cpu, 160))
                .Add("ramMb", c.RamMb is > 0 and <= 16_777_216 ? c.RamMb : null)
                .Add("gpu", c.Gpu.Select(g => T(g, 160)).Where(g => g != null).Take(8).ToList())
                .Add("disks", c.Disks.Select(d => T(d, 200)).Where(d => d != null).Take(16).ToList()))
            .Add("checks", Checks.Take(40).Select(ch => new JObj()
                .Add("id", T(ch.Id, 40))
                .Add("title", T(ch.Title, 80))
                .Add("status", ch.Status.ToString())
                .Add("summary", T(ch.Summary, 400) ?? "")
                .Add("details", ch.Details.Take(60).Select(d => new JObj()
                    .Add("label", T(d.Label, 80))
                    .Add("value", T(d.Value, 300) ?? "")).ToList())
                .Add("recommendation", T(ch.Recommendation, 400))).ToList())
            .Add("budget", new JObj()
                .Add("items", BudgetItems.Take(60).Select(b => new JObj()
                    .Add("priority", b.Priority.ToString())
                    .Add("title", T(b.Title, 120))
                    .Add("reason", T(b.Reason, 400))
                    .Add("benefit", T(b.Benefit, 400))
                    .Add("priceCents", Math.Max(0, Math.Min(100_000_000, b.PriceCents)))
                    .Add("removedAtStore", b.RemovedAtStore)).ToList())
                .Add("note", T(BudgetNote, 600)));
        return Json.Serialize(root);
    }
}
