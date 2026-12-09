using System;
using System.Collections.Generic;
using System.Linq;

namespace LaudoPC.Core;

// Regras do diagnóstico: leituras brutas → verificações do laudo, em linguagem que o cliente entende.
public static class Regras
{
    // ---------- Discos ----------

    sealed class Problema
    {
        public CheckStatus Status;
        public string Text;
        public string Rec;
        public Sugestao Sugere; // serviço para o orçamento (opcional)
        public Problema(CheckStatus s, string t, string r, string code = null, BudgetPriority p = BudgetPriority.RECOMENDADO)
        {
            Status = s; Text = t; Rec = r;
            if (code != null) Sugere = new Sugestao(code, p, t);
        }
    }

    const string Troca = Orcamento.DiscoTroca;
    const BudgetPriority Urgente = BudgetPriority.URGENTE, Recomendado = BudgetPriority.RECOMENDADO,
        Planejar = BudgetPriority.PLANO, Opcional = BudgetPriority.OPCIONAL;

    // Copia para a verificação as sugestões dos problemas (sem repetir o mesmo serviço).
    static void SugerirDe(Check check, IEnumerable<Problema> probs)
    {
        foreach (var p in probs.Where(p => p.Sugere != null).OrderBy(p => p.Sugere.Priority))
            if (!check.Sugestoes.Any(s => s.Code == p.Sugere.Code)) check.Sugestoes.Add(p.Sugere);
    }

    const string RecBackupTroca =
        "Fazer cópia de segurança dos arquivos o quanto antes e trocar o disco, de preferência por um SSD.";

    public static Check Disco(DiscoBruto d, int number, int total)
    {
        var kind = d.Media == DiskMedia.SSD ? "SSD" : d.Media == DiskMedia.HD ? "HD" : "Disco";
        var title = total > 1 ? $"Disco {number} · {kind}" : $"Disco ({kind})";
        if (d.SizeBytes > 0) title += " " + Fmt.Capacity(d.SizeBytes);
        var check = new Check($"disco-{number}", title);

        check.Add("Modelo", d.Model)
             .Add("Tipo e conexão", string.Join(" ", new[] { kind == "Disco" ? null : kind, d.Bus }.Where(x => x != null)))
             .Add("Capacidade", d.SizeBytes > 0 ? Fmt.Capacity(d.SizeBytes) : null)
             .Add("Partições", d.Letters.Count > 0 ? string.Join(", ", d.Letters) + (d.HasSystem ? " (Windows)" : "") : null);

        if (!d.SmartRead)
        {
            check.Status = CheckStatus.NAO_TESTADO;
            check.Summary = "O disco não informou os dados de saúde (SMART).";
            check.Add("Saúde (SMART)", "Indisponível");
            return check;
        }

        var probs = new List<Problema>();
        if (d.PredictFailure == true)
            probs.Add(new(CheckStatus.CRITICO, "O próprio disco avisa que está perto de falhar.", RecBackupTroca, Troca, Urgente));
        if (d.WindowsHealth == "Unhealthy")
            probs.Add(new(CheckStatus.CRITICO, "O Windows marca o disco como defeituoso.", RecBackupTroca, Troca, Urgente));
        if (d.Pending > 0 || d.Uncorrectable > 0)
            probs.Add(new(CheckStatus.CRITICO, "O disco tem setores danificados que não puderam ser recuperados; arquivos podem se perder.", RecBackupTroca, Troca, Urgente));
        if (d.Reallocated >= 100)
            probs.Add(new(CheckStatus.CRITICO, "O disco já trocou muitos setores danificados pela reserva e está se desgastando.", RecBackupTroca, Troca, Urgente));
        else if (d.Reallocated > 0)
            probs.Add(new(CheckStatus.ATENCAO, "O disco já tem alguns setores danificados, substituídos pela reserva.",
                "Manter cópia de segurança em dia e trocar o disco se o número de setores danificados aumentar.", Troca, Planejar));
        if (d.WearPercent >= 90)
            probs.Add(new(CheckStatus.CRITICO, $"O SSD já usou {d.WearPercent}% da vida útil.", RecBackupTroca, Troca, Urgente));
        else if (d.WearPercent >= 70)
            probs.Add(new(CheckStatus.ATENCAO, $"O SSD já usou {d.WearPercent}% da vida útil.",
                "Planejar a troca do SSD e manter cópia de segurança dos arquivos.", Troca, Planejar));
        if (d.WindowsHealth == "Warning")
            probs.Add(new(CheckStatus.ATENCAO, "O Windows mostra um alerta de saúde para este disco.",
                "Manter cópia de segurança em dia e acompanhar o disco.", Troca, Planejar));
        if (d.ReadErrorsUncorrected > 0)
            probs.Add(new(CheckStatus.ATENCAO, "O disco registrou erros de leitura que não conseguiu corrigir.",
                "Manter cópia de segurança em dia e acompanhar o disco."));
        int hotLimit = d.Media == DiskMedia.SSD ? 70 : 55;
        if (d.TemperatureC >= hotLimit)
            probs.Add(new(CheckStatus.ATENCAO, $"O disco está quente ({d.TemperatureC} °C).",
                "Verificar a ventilação do gabinete ou notebook; calor encurta a vida do disco.", Orcamento.Limpeza));

        check.Add("Saúde (SMART)", d.PredictFailure == true ? "Alerta de falha" : d.PredictFailure == false ? "Sem alerta de falha" : null)
             .Add("Saúde segundo o Windows", d.WindowsHealth switch
             {
                 "Healthy" => "Saudável",
                 "Warning" => "Alerta",
                 "Unhealthy" => "Defeituoso",
                 _ => null,
             })
             .Add("Setores realocados", d.Reallocated?.ToString("N0", Fmt.Br))
             .Add("Setores pendentes", d.Pending?.ToString("N0", Fmt.Br))
             .Add("Setores irrecuperáveis", d.Uncorrectable?.ToString("N0", Fmt.Br))
             .Add("Erros de leitura não corrigidos", d.ReadErrorsUncorrected?.ToString("N0", Fmt.Br))
             .Add("Vida útil usada", d.WearPercent.HasValue ? d.WearPercent + "%" : null)
             .Add("Temperatura", d.TemperatureC.HasValue ? d.TemperatureC + " °C" : null)
             .Add("Tempo ligado", d.PowerOnHours.HasValue ? PowerOn(d.PowerOnHours.Value) : null);

        if (probs.Count == 0)
        {
            check.Status = CheckStatus.OK;
            check.Summary = "O disco está saudável.";
            if (d.Media == DiskMedia.HD && d.HasSystem)
            {
                check.Recommendation = "O Windows está num HD, que é bem mais lento que um SSD. Trocar por SSD deixa o computador muito mais rápido para ligar e abrir programas.";
                check.Sugerir(Orcamento.Ssd, Recomendado);
            }
            return check;
        }

        var ordered = probs.OrderBy(p => Check.Severity(p.Status)).ToList();
        check.Status = ordered[0].Status;
        check.Summary = string.Join(" ", ordered.Select(p => p.Text).Distinct());
        check.Recommendation = ordered[0].Rec;
        SugerirDe(check, ordered);
        if (d.Media == DiskMedia.HD && d.HasSystem && !check.Sugestoes.Any(s => s.Code == Troca)) check.Sugerir(Orcamento.Ssd, Recomendado);
        return check;
    }

    static string PowerOn(long hours)
    {
        var text = Fmt.Int(hours) + " h";
        if (hours >= 24 * 30) text += $" (≈ {Fmt.Int((long)Math.Round(hours / 24.0))} dias)";
        return text;
    }

    // ---------- Espaço livre ----------

    public static Check Espaco(List<VolumeBruto> volumes)
    {
        var check = new Check("espaco", "Espaço livre no disco");
        var sys = volumes.FirstOrDefault(v => v.IsSystem);
        foreach (var v in volumes.Where(v => v.TotalBytes > 0))
        {
            var label = v.Letter + (string.IsNullOrEmpty(v.Label) ? "" : $" ({v.Label})");
            check.Add(label, $"{Fmt.Space(v.FreeBytes)} livres de {Fmt.Space(v.TotalBytes)} ({Fmt.Percent(100.0 * v.FreeBytes / v.TotalBytes)})");
        }
        if (sys == null || sys.TotalBytes <= 0)
        {
            check.Status = CheckStatus.NAO_TESTADO;
            check.Summary = "Não foi possível ler o espaço da unidade do Windows.";
            return check;
        }

        double pct = 100.0 * sys.FreeBytes / sys.TotalBytes;
        double freeGb = sys.FreeBytes / 1073741824.0;
        var free = $"{Fmt.Space(sys.FreeBytes)} livres ({Fmt.Percent(pct)})";
        if (freeGb < 5 || (pct < 3 && freeGb < 15))
        {
            check.Status = CheckStatus.CRITICO;
            check.Summary = $"A unidade do Windows ({sys.Letter}) está quase cheia: só {free}.";
            check.Recommendation = "Liberar espaço (arquivos temporários, downloads antigos) ou trocar por um disco maior. Com o disco cheio o Windows trava e não consegue se atualizar.";
            check.Sugerir(Orcamento.Espaco, Urgente);
        }
        else if (freeGb < 20 || pct < 10)
        {
            check.Status = CheckStatus.ATENCAO;
            check.Summary = $"A unidade do Windows ({sys.Letter}) está ficando cheia: {free}.";
            check.Recommendation = "Liberar espaço ou planejar um disco maior; pouco espaço deixa o Windows lento e atrapalha as atualizações.";
            check.Sugerir(Orcamento.Espaco, Recomendado);
        }
        else
        {
            check.Status = CheckStatus.OK;
            check.Summary = $"A unidade do Windows ({sys.Letter}) tem {free}.";
        }
        return check;
    }

    // ---------- Memória RAM ----------

    // Abaixo desta eficiência (cópia × 2 / teórico) a velocidade medida vira "Atenção". Conservador de propósito:
    // calibrar com os números do registro.txt ("eficiência=") dos testes em computadores reais.
    public const double LowMemoryEfficiency = 0.25;

    public static Check Memoria(MemoriaBruta m, string os, string kind = null)
    {
        var check = new Check("memoria", "Memória RAM");
        long installedMb = m.Modules.Sum(x => x.CapacityBytes) / (1024 * 1024);
        long totalMb = installedMb > 0 ? installedMb : m.VisibleMb ?? 0;
        if (totalMb <= 0)
        {
            check.Status = CheckStatus.NAO_TESTADO;
            check.Summary = "Não foi possível ler a memória instalada.";
            return check;
        }

        check.Add("Total instalado", Fmt.Ram(totalMb));
        if (installedMb > 0 && m.VisibleMb.HasValue && m.VisibleMb < installedMb * 0.85)
            check.Add("Disponível para o Windows", Fmt.Ram(m.VisibleMb.Value));
        if (m.VisibleMb > 0 && m.FreeMb.HasValue)
            check.Add("Em uso agora", Fmt.Percent(100.0 * (m.VisibleMb.Value - m.FreeMb.Value) / m.VisibleMb.Value));
        int used = m.Modules.Count;
        if (used > 0)
            check.Add("Pentes", m.Slots is int slots && slots >= used ? $"{used} de {slots} encaixes usados" : used.ToString());
        int n = 0;
        foreach (var mod in m.Modules)
        {
            n++;
            var parts = new[]
            {
                Fmt.Ram(mod.CapacityBytes / (1024 * 1024)), mod.Type,
                mod.SpeedMhz > 0 ? mod.SpeedMhz + " MHz" + (mod.ConfiguredMhz > 0 && mod.RatedMhz > mod.ConfiguredMhz * 1.1 ? $" (suporta {mod.RatedMhz})" : "") : null,
                Fmt.Clean(mod.Manufacturer), Fmt.Clean(mod.PartNumber),
            };
            check.Add(string.IsNullOrEmpty(mod.Slot) ? $"Pente {n}" : $"Pente {n} ({mod.Slot})",
                string.Join(" · ", parts.Where(p => !string.IsNullOrEmpty(p))));
        }

        // Velocidade: em uso x máxima dos pentes, pentes misturados e a medição real.
        int? running = MemoriaVelocidade.RunningMhz(m);
        int? rated = m.Modules.Where(x => x.RatedMhz > 0).Select(x => x.RatedMhz).DefaultIfEmpty(null).Min();
        if (running.HasValue)
            check.Add("Velocidade em uso", running + " MHz" + (rated > running * 1.1 ? $" (os pentes suportam {rated} MHz)" : ""));
        else if (rated.HasValue)
            check.Add("Velocidade dos pentes", rated + " MHz (esta versão do Windows não informa a velocidade em uso)");
        bool slow = running.HasValue && rated.HasValue && running < rated * 0.9;
        bool mixed = used > 1 && (m.Modules.Select(x => x.RatedMhz).Distinct().Count() > 1
                                  || m.Modules.Select(x => x.CapacityBytes).Distinct().Count() > 1);
        if (mixed) check.Add("Pentes iguais", "Não: capacidades ou velocidades diferentes");
        var bw = m.Bandwidth;
        if (bw != null)
            check.Add("Velocidade medida", bw.Error == null
                ? (bw.CopyMBps / 1000).ToString("0.0", Fmt.Br) + " GB/s (cópia de dados na memória)"
                : "Não medida: " + bw.Error);
        bool lowBandwidth = MemoriaVelocidade.Efficiency(m) < LowMemoryEfficiency;

        bool modern = os == null || os.Contains("Windows 1") || os.Contains("Windows 8");
        long wantMb = modern ? 8192 : 4096;
        double gb = totalMb / 1024.0;
        string osName = os == null ? "o Windows" : os.Contains("Windows 11") ? "o Windows 11" : os.Contains("Windows 10") ? "o Windows 10" : "este Windows";
        bool freeSlot = m.Slots.HasValue && m.Slots > used && used > 0;

        // Quantidade. Margem de 5% porque parte da memória pode estar reservada para o vídeo.
        string summary, rec = null;
        if (totalMb < wantMb * 0.95)
        {
            check.Status = CheckStatus.ATENCAO;
            summary = $"{Fmt.Ram(totalMb)} de memória é pouco para {osName}; o computador fica lento com navegador e vários programas abertos.";
            rec = freeSlot
                ? $"Adicionar um pente de memória (há encaixe livre) para chegar a {Fmt.Ram(wantMb)} ou mais."
                : $"Aumentar a memória para {Fmt.Ram(wantMb)} ou mais.";
            check.Sugerir(Orcamento.Memoria, Recomendado);
        }
        else
        {
            check.Status = CheckStatus.OK;
            summary = $"{Fmt.Ram(totalMb)} de memória, adequado para {osName}.";
        }

        // Velocidade. Em notebook, rodar abaixo da máxima do pente quase sempre é limite do processador
        // (e não há BIOS para ajustar): fica só no detalhe "Velocidade em uso".
        if (slow && kind != "NOTEBOOK")
        {
            check.Status = CheckStatus.ATENCAO;
            summary += $" A memória está rodando a {running} MHz, abaixo dos {rated} MHz que os pentes suportam.";
            rec ??= "Ativar o perfil XMP/DOCP na BIOS para a memória rodar na velocidade dos pentes, se o processador e a placa-mãe suportarem. Se não suportarem, é limite do processador, não defeito.";
        }
        if (lowBandwidth)
        {
            check.Status = CheckStatus.ATENCAO;
            summary += " No teste de velocidade, a memória ficou bem abaixo do esperado para este tipo de pente.";
            rec ??= "Conferir se os pentes estão nos encaixes certos para trabalhar em dupla (dual channel) e a configuração da memória na BIOS.";
        }
        if (rec == null && used == 1 && freeSlot && gb < 32)
        {
            rec = "Há um encaixe livre: um segundo pente igual faz a memória trabalhar em dupla (dual channel) e melhora o desempenho.";
            check.Sugerir(Orcamento.Memoria, Opcional,
                "Só um pente de memória instalado: com dois pentes iguais a memória trabalha em dupla (dual channel) e fica mais rápida.");
        }
        if (rec == null && mixed)
            rec = "Os pentes são diferentes entre si: o conjunto trabalha no ritmo do mais lento. Num aumento de memória, prefira pentes iguais.";

        check.Summary = summary;
        check.Recommendation = rec;
        return check;
    }

    // ---------- Bateria ----------

    // Devolve null para computador de mesa sem bateria (não entra no laudo).
    public static Check Bateria(BateriaBruta b, string kind)
    {
        var check = new Check("bateria", "Bateria");
        if (!b.Present)
        {
            if (kind != "NOTEBOOK") return null;
            check.Status = CheckStatus.ATENCAO;
            check.Summary = "Nenhuma bateria foi encontrada: ela pode estar desconectada ou sem funcionar.";
            check.Recommendation = "Verificar a conexão da bateria ou trocá-la; sem bateria o notebook desliga se faltar energia.";
            check.Sugerir(Orcamento.Bateria, Recomendado);
            return check;
        }

        check.Add("Modelo", Fmt.Clean(b.Name))
             .Add("Tipo", b.Chemistry)
             .Add("Capacidade original", b.DesignMwh > 0 ? Fmt.Int(b.DesignMwh.Value) + " mWh" : null)
             .Add("Capacidade atual (carga total)", b.FullMwh > 0 ? Fmt.Int(b.FullMwh.Value) + " mWh" : null)
             .Add("Ciclos de carga", b.Cycles > 0 ? Fmt.Int(b.Cycles.Value) : null)
             .Add("Carga agora", b.ChargePercent.HasValue ? b.ChargePercent + "%" + (b.OnAc == true ? " (na tomada)" : "") : null);

        if (!(b.DesignMwh > 0) || !(b.FullMwh > 0))
        {
            check.Status = CheckStatus.NAO_TESTADO;
            check.Summary = "A bateria não informou a capacidade, então o desgaste não pôde ser medido.";
            return check;
        }

        double health = Math.Min(100, 100.0 * b.FullMwh.Value / b.DesignMwh.Value);
        check.Details.Insert(0, new Detail("Saúde", Fmt.Percent(health) + " da capacidade original"));
        if (health < 50)
        {
            check.Status = CheckStatus.CRITICO;
            check.Summary = $"A bateria guarda só {Fmt.Percent(health)} da carga original: dura menos da metade do tempo de quando era nova.";
            check.Recommendation = "Trocar a bateria.";
            check.Sugerir(Orcamento.Bateria, Recomendado);
        }
        else if (health < 75)
        {
            check.Status = CheckStatus.ATENCAO;
            check.Summary = $"A bateria guarda {Fmt.Percent(health)} da carga original.";
            check.Recommendation = "A bateria já perdeu parte da capacidade; a troca pode ser planejada.";
            check.Sugerir(Orcamento.Bateria, Planejar);
        }
        else
        {
            check.Status = CheckStatus.OK;
            check.Summary = $"A bateria guarda {Fmt.Percent(health)} da carga original.";
        }
        return check;
    }

    // ---------- Eventos do Windows ----------

    public static Check Eventos(EventosBrutos e)
    {
        var check = new Check("eventos", $"Travamentos e erros ({e.Days} dias)");
        int bsod = e.BlueScreens.Count;
        int diskSerious = e.DiskBadBlocks + e.DiskPagingErrors;

        var codes = e.BlueScreens.GroupBy(b => BugCheckName(b.Code))
            .OrderByDescending(g => g.Count())
            .Select(g => g.Count() > 1 ? $"{g.Key} ({g.Count()}×)" : g.Key);
        check.Add("Período analisado", e.Days >= 30 ? "Últimos 30 dias" : $"Últimos {e.Days} dias (o Windows não guardou mais que isso)")
             .Add("Telas azuis", bsod > 0 ? $"{bsod}: {string.Join(", ", codes)}" : "Nenhuma")
             .Add("Última tela azul", bsod > 0 ? Fmt.DateTime(new DateTimeOffset(e.BlueScreens.Max(b => b.When))) : null)
             .Add("Desligamentos inesperados", e.UnexpectedShutdowns > 0 ? Fmt.Int(e.UnexpectedShutdowns) : "Nenhum")
             .Add("Último desligamento inesperado", e.LastUnexpected.HasValue ? Fmt.DateTime(new DateTimeOffset(e.LastUnexpected.Value)) : null)
             .Add("Erros de leitura do disco", diskSerious + e.DiskControllerErrors > 0 ? Fmt.Int(diskSerious + e.DiskControllerErrors) : "Nenhum")
             .Add("Disco demorou a responder", e.DiskRetries > 0 ? Fmt.Int(e.DiskRetries) + " vezes" : null)
             .Add("Erros no sistema de arquivos", e.NtfsErrors > 0 ? Fmt.Int(e.NtfsErrors) : null)
             .Add("Erros de hardware graves", e.WheaFatal > 0 ? Fmt.Int(e.WheaFatal) : null)
             .Add("Erros de hardware corrigidos", e.WheaCorrected > 0 ? Fmt.Int(e.WheaCorrected) : null);

        var probs = new List<Problema>();
        if (bsod >= 3)
            probs.Add(new(CheckStatus.CRITICO, $"O computador teve {bsod} telas azuis (travamentos graves).", BsodRec(e), Orcamento.Sistema, Urgente));
        else if (bsod > 0)
            probs.Add(new(CheckStatus.ATENCAO, bsod == 1 ? "O computador teve 1 tela azul (travamento grave)." : $"O computador teve {bsod} telas azuis (travamentos graves).", BsodRec(e), Orcamento.Sistema));
        if (diskSerious > 0)
            probs.Add(new(CheckStatus.CRITICO, "O Windows registrou falhas de leitura no disco.", RecBackupTroca, Troca, Urgente));
        else if (e.DiskControllerErrors > 0 || e.DiskRetries >= 5 || e.NtfsErrors > 0)
            probs.Add(new(CheckStatus.ATENCAO, "O Windows registrou problemas de comunicação com o disco ou no sistema de arquivos.",
                "Verificar o cabo e a conexão do disco e manter cópia de segurança dos arquivos."));
        if (e.WheaFatal > 0)
            probs.Add(new(CheckStatus.CRITICO, "O Windows registrou erros graves de hardware (processador, memória ou placa-mãe).",
                "Testar memória, processador e placa-mãe; verificar temperatura e fonte."));
        else if (e.WheaCorrected >= 10)
            probs.Add(new(CheckStatus.ATENCAO, "O Windows registrou erros de hardware que foram corrigidos automaticamente.",
                "Acompanhar; se aumentarem, testar memória, processador e placa-mãe."));
        if (e.UnexpectedShutdowns >= 5)
            probs.Add(new(CheckStatus.ATENCAO, $"O computador desligou sem aviso {e.UnexpectedShutdowns} vezes.",
                "Verificar fonte, tomada, bateria e superaquecimento (limpeza interna e pasta térmica).", Orcamento.Limpeza));
        else if (e.UnexpectedShutdowns > 0)
            probs.Add(new(CheckStatus.OK, e.UnexpectedShutdowns == 1 ? "Houve 1 desligamento sem aviso (pode ter sido falta de energia)." : $"Houve {e.UnexpectedShutdowns} desligamentos sem aviso (pode ter sido falta de energia).", null));

        if (probs.Count == 0)
        {
            check.Status = CheckStatus.OK;
            check.Summary = "Nenhuma tela azul, desligamento inesperado ou erro de disco no período.";
            return check;
        }
        var ordered = probs.OrderBy(p => Check.Severity(p.Status)).ToList();
        check.Status = ordered[0].Status;
        check.Summary = string.Join(" ", ordered.Select(p => p.Text));
        check.Recommendation = ordered.FirstOrDefault(p => p.Rec != null)?.Rec;
        SugerirDe(check, ordered);
        return check;
    }

    static string BsodRec(EventosBrutos e)
    {
        var names = e.BlueScreens.Select(b => BugCheckName(b.Code)).ToList();
        if (names.Any(n => n.Contains("MEMORY") || n.Contains("PAGE_FAULT") || n.Contains("BAD_POOL")))
            return "Testar a memória RAM e atualizar os drivers; o tipo de erro costuma indicar memória com defeito ou driver problemático.";
        if (names.Any(n => n.Contains("INPAGE") || n.Contains("NTFS") || n.Contains("BOOT_DEVICE") || n.Contains("STORE")))
            return "Verificar o disco e os cabos; o tipo de erro indica falha ao ler o disco.";
        if (names.Any(n => n.Contains("WHEA") || n.Contains("CLOCK_WATCHDOG")))
            return "Verificar temperatura, fonte e processador; o tipo de erro indica falha de hardware.";
        if (names.Any(n => n.Contains("VIDEO")))
            return "Atualizar ou reinstalar o driver da placa de vídeo e verificar a temperatura dela.";
        return "Atualizar drivers e Windows e testar memória e disco para achar a causa.";
    }

    static readonly Dictionary<uint, string> BugChecks = new()
    {
        [0x0A] = "IRQL_NOT_LESS_OR_EQUAL", [0x19] = "BAD_POOL_HEADER", [0x1A] = "MEMORY_MANAGEMENT",
        [0x1E] = "KMODE_EXCEPTION_NOT_HANDLED", [0x24] = "NTFS_FILE_SYSTEM", [0x3B] = "SYSTEM_SERVICE_EXCEPTION",
        [0x50] = "PAGE_FAULT_IN_NONPAGED_AREA", [0x77] = "KERNEL_STACK_INPAGE_ERROR", [0x7A] = "KERNEL_DATA_INPAGE_ERROR",
        [0x7B] = "INACCESSIBLE_BOOT_DEVICE", [0x7E] = "SYSTEM_THREAD_EXCEPTION_NOT_HANDLED", [0x7F] = "UNEXPECTED_KERNEL_MODE_TRAP",
        [0x9F] = "DRIVER_POWER_STATE_FAILURE", [0xA0] = "INTERNAL_POWER_ERROR", [0xC2] = "BAD_POOL_CALLER",
        [0xC5] = "DRIVER_CORRUPTED_EXPOOL", [0xD1] = "DRIVER_IRQL_NOT_LESS_OR_EQUAL", [0xEA] = "THREAD_STUCK_IN_DEVICE_DRIVER",
        [0xED] = "UNMOUNTABLE_BOOT_VOLUME", [0xEF] = "CRITICAL_PROCESS_DIED", [0xF4] = "CRITICAL_OBJECT_TERMINATION",
        [0xFC] = "ATTEMPTED_EXECUTE_OF_NOEXECUTE_MEMORY", [0x101] = "CLOCK_WATCHDOG_TIMEOUT", [0x109] = "CRITICAL_STRUCTURE_CORRUPTION",
        [0x113] = "VIDEO_DXGKRNL_FATAL_ERROR", [0x116] = "VIDEO_TDR_FAILURE", [0x117] = "VIDEO_TDR_TIMEOUT_DETECTED",
        [0x119] = "VIDEO_SCHEDULER_INTERNAL_ERROR", [0x124] = "WHEA_UNCORRECTABLE_ERROR", [0x133] = "DPC_WATCHDOG_VIOLATION",
        [0x139] = "KERNEL_SECURITY_CHECK_FAILURE", [0x13A] = "KERNEL_MODE_HEAP_CORRUPTION", [0x154] = "UNEXPECTED_STORE_EXCEPTION",
        [0x15F] = "CONNECTED_STANDBY_WATCHDOG_TIMEOUT_LIVEDUMP", [0x1D3] = "DRIVER_PNP_WATCHDOG", [0x9C] = "MACHINE_CHECK_EXCEPTION",
        [0xC000021A] = "STATUS_SYSTEM_PROCESS_TERMINATED", [0x4E] = "PFN_LIST_CORRUPT", [0x3D] = "INTERRUPT_EXCEPTION_NOT_HANDLED",
    };

    public static string BugCheckName(uint code)
    {
        uint basic = code & 0x0FFFFFFF; // o Windows às vezes soma 0x10000000 ao código
        if (code == 0xC000021A) basic = code;
        return BugChecks.TryGetValue(basic, out var name) ? name : "0x" + basic.ToString("X");
    }

    // ---------- Mapa do disco ----------

    // Detalhe "Mapa do disco": um caractere por trecho, na ordem do disco. o = normal, s = lento, x = erro,
    // . = não lido. O painel (laudo-view.tsx) e o HTML desenham como grade colorida.
    public const string MapaLabel = "Mapa do disco";

    public static Check MapaDisco(MapaBruto m, int number, int total)
    {
        var d = m.Disk;
        var kind = d.Media == DiskMedia.SSD ? "SSD" : d.Media == DiskMedia.HD ? "HD" : "Disco";
        var title = "Mapa do disco · " + (total > 1 ? $"Disco {number} ({kind})" : kind) + (d.SizeBytes > 0 ? " " + Fmt.Capacity(d.SizeBytes) : "");
        var check = new Check($"mapa-{number}", title);
        int read = m.Ms.Count;
        if (read < 30)
        {
            check.Status = CheckStatus.NAO_TESTADO;
            check.Summary = "Não foi possível ler o disco diretamente para fazer o mapa.";
            return check;
        }

        var times = m.Ms.Where((t, i) => t.HasValue && !m.Failed[i]).Select(t => t.Value).OrderBy(t => t).ToList();
        int median = times.Count > 0 ? times[times.Count / 2] : 0;
        // Lento: bem acima do normal deste disco e acima de um mínimo (o primeiro acesso a uma região do HD inclui o giro).
        int slowLimit = Math.Max(median * 5, d.Media == DiskMedia.SSD ? 100 : 300);
        var map = new char[MapaBruto.Regions];
        int slow = 0, errors = 0;
        for (int i = 0; i < map.Length; i++)
        {
            if (i >= read) { map[i] = '.'; continue; }
            if (m.Failed[i]) { map[i] = 'x'; errors++; }
            else if (m.Ms[i] > slowLimit) { map[i] = 's'; slow++; }
            else map[i] = 'o';
        }
        // Pela soma dos tempos: no SSD cada trecho leva ~1 ms e a mediana sozinha fica imprecisa.
        long totalMs = times.Sum(t => (long)t);
        double mbps = totalMs > 0 ? times.Count * (MapaBruto.RegionBytes / 1048576.0) / (totalMs / 1000.0) : 0;

        check.Add("Trechos lidos", $"{read} de {MapaBruto.Regions}, espalhados do começo ao fim do disco ({Fmt.Int(MapaBruto.RegionBytes / 1048576)} MB cada)")
             .Add("Velocidade típica de leitura", mbps > 0 ? Fmt.Int((long)Math.Round(mbps)) + " MB/s" : null)
             .Add("Trecho mais lento", times.Count > 0 ? Fmt.Int(times[times.Count - 1]) + " ms" : null)
             .Add("Trechos lentos", Fmt.Int(slow))
             .Add("Trechos com erro de leitura", Fmt.Int(errors))
             .Add(MapaLabel, new string(map));

        if (errors > 0)
        {
            check.Status = CheckStatus.CRITICO;
            check.Summary = errors == 1
                ? "Um trecho do disco deu erro de leitura: há setores danificados e arquivos podem se perder."
                : $"{errors} trechos do disco deram erro de leitura: há setores danificados e arquivos podem se perder.";
            check.Recommendation = RecBackupTroca;
            check.Sugerir(Troca, Urgente);
        }
        else if (slow >= 3)
        {
            check.Status = CheckStatus.ATENCAO;
            check.Summary = $"{slow} trechos do disco demoraram muito para ler: sinal de setores fracos, que costumam virar defeito.";
            check.Recommendation = "Manter cópia de segurança em dia e acompanhar o disco; se piorar, trocar.";
            check.Sugerir(Troca, Planejar);
        }
        else
        {
            check.Status = CheckStatus.OK;
            check.Summary = read < MapaBruto.Regions
                ? $"{read} trechos lidos sem erro (a leitura foi interrompida antes do fim)."
                : "Todos os trechos lidos sem erro, com velocidade uniforme.";
        }
        return check;
    }

    // ---------- Disco externo (USB, teste manual) ----------

    // Mesmo mapa do disco interno, com recomendação voltada para os arquivos: o disco é do cliente
    // (HD externo ou HD de outro computador num case USB), não peça deste computador.
    public static Check DiscoExterno(MapaBruto m, int number)
    {
        var d = m.Disk;
        var check = MapaDisco(m, 1, 1);
        var kind = d.Media == DiskMedia.SSD ? "SSD" : d.Media == DiskMedia.HD ? "HD" : "Disco";
        check.Id = $"externo-{number}";
        check.Title = $"Disco externo (USB) · {kind}" + (d.SizeBytes > 0 ? " " + Fmt.Capacity(d.SizeBytes) : "");
        check.Details.InsertRange(0, new[]
        {
            new Detail("Modelo", d.Model ?? "Não informado"),
            new Detail("Partições", d.Letters.Count > 0 ? string.Join(", ", d.Letters) : "Nenhuma letra no Windows"),
            new Detail("Saúde segundo o Windows", d.WindowsHealth switch
            {
                "Healthy" => "Saudável",
                "Warning" => "Alerta",
                "Unhealthy" => "Defeituoso",
                _ => "Não informada (o adaptador USB não deixa ler o SMART)",
            }),
        });
        check.Sugestoes.Clear(); // o técnico decide o serviço (cópia, recuperação, troca)

        if (d.WindowsHealth == "Unhealthy" && check.Status != CheckStatus.NAO_TESTADO)
        {
            check.Status = CheckStatus.CRITICO;
            check.Summary = "O Windows marca este disco como defeituoso. " + check.Summary;
        }
        if (check.Status == CheckStatus.CRITICO)
            check.Recommendation = "Copiar os arquivos deste disco para outro o quanto antes: ele tem trechos que não leem e pode parar de vez.";
        else if (check.Status == CheckStatus.ATENCAO)
            check.Recommendation = "Manter os arquivos deste disco também em outro lugar: há trechos lentos, que costumam virar defeito.";
        return check;
    }

    // ---------- Teclado (teste manual) ----------

    // tested: teclas que responderam; missing: as que não; defect: o técnico confirmou defeito
    // (senão, as que faltaram são teclas que este teclado não tem ou que não foram testadas).
    public static Check Teclado(int tested, IList<string> missing, bool defect)
    {
        var check = new Check("teclado", "Teclado (teste tecla por tecla)");
        int total = tested + missing.Count;
        check.Add("Teclas que responderam", $"{tested} de {total}");
        if (defect && missing.Count > 0)
        {
            check.Add("Não responderam", string.Join(", ", missing));
            check.Status = CheckStatus.ATENCAO;
            check.Summary = missing.Count == 1
                ? $"A tecla {missing[0]} não respondeu no teste."
                : $"{missing.Count} teclas não responderam no teste: {string.Join(", ", missing.Take(12))}" +
                  (missing.Count > 12 ? $" e mais {missing.Count - 12}." : ".");
            check.Recommendation = "Trocar o teclado (ou limpar, se houve líquido derramado).";
            check.Sugerir(Orcamento.Teclado, Recomendado);
            return check;
        }
        if (missing.Count > 0) check.Add("Não testadas (o teclado não tem)", string.Join(", ", missing));
        check.Status = CheckStatus.OK;
        check.Summary = $"Todas as teclas testadas funcionaram ({tested} teclas).";
        return check;
    }

    // ---------- Placa de vídeo ----------

    public static Check Video(VideoBruto v)
    {
        var check = new Check("video", "Placa de vídeo");
        foreach (var c in v.Cards.OrderByDescending(c => c.Dedicated))
        {
            var parts = new List<string>();
            if (c.NoDriver) parts.Add("sem driver instalado");
            else if (c.DriverError == 22) parts.Add("desativada no Windows");
            else if (c.DriverError > 0) parts.Add($"com erro no driver (código {c.DriverError})");
            if (c.MemoryBytes >= 256L * 1024 * 1024) parts.Add(Fmt.Ram(c.MemoryBytes.Value / (1024 * 1024)) + " de memória");
            if (!c.NoDriver && c.DriverDate.HasValue) parts.Add($"driver de {c.DriverDate:MM/yyyy}");
            if (c.TempC.HasValue) parts.Add($"{c.TempC} °C agora");
            if (c.FanPct.HasValue) parts.Add($"ventoinha {c.FanPct}%");
            var label = (c.NoDriver ? "Vídeo" : c.Dedicated ? "Dedicada" : "Integrada") + " · " + c.Name;
            check.Add(label, parts.Count > 0 ? string.Join(" · ", parts) : "Funcionando");
        }
        check.Add("Travamentos do driver de vídeo", v.DriverResets > 0
            ? $"{Fmt.Int(v.DriverResets)} em {v.Days} dias" + (v.LastReset.HasValue ? $" (último em {Fmt.DateTime(new DateTimeOffset(v.LastReset.Value))})" : "")
            : $"Nenhum em {v.Days} dias");
        if (v.VendorErrors > 0) check.Add("Erros registrados pelo driver", Fmt.Int(v.VendorErrors));

        if (v.Cards.Count == 0)
        {
            check.Status = CheckStatus.NAO_TESTADO;
            check.Summary = "O Windows não informou nenhuma placa de vídeo.";
            return check;
        }

        var probs = new List<Problema>();
        const string RecDriver = "Instalar o driver correto da placa de vídeo (site do fabricante do computador ou da placa).";
        if (v.Cards.All(c => c.NoDriver))
            probs.Add(new(CheckStatus.ATENCAO, "A placa de vídeo está sem driver: o Windows usa um driver genérico, com imagem mais lenta e sem aceleração.",
                RecDriver, Orcamento.Sistema));
        foreach (var c in v.Cards.Where(c => c.DriverError is > 0 and not 22))
            probs.Add(new(CheckStatus.ATENCAO,
                c.DriverError == 43
                    ? $"O Windows parou a placa {c.Name} por erro (código 43): costuma ser driver corrompido ou defeito na placa."
                    : $"A placa {c.Name} está com problema no driver (código {c.DriverError}).",
                c.DriverError == 43 ? "Reinstalar o driver; se o erro continuar, testar a placa em outro computador." : RecDriver,
                c.DriverError == 43 ? Orcamento.Video : Orcamento.Sistema));
        foreach (var c in v.Cards.Where(c => c.Dedicated && c.DriverError == 22))
            probs.Add(new(CheckStatus.ATENCAO, $"A placa de vídeo dedicada {c.Name} está desativada no Windows.",
                "Reativar a placa no Gerenciador de Dispositivos e conferir o driver.", null));
        if (v.DriverResets >= 10)
            probs.Add(new(CheckStatus.CRITICO, $"O driver de vídeo travou e se recuperou {v.DriverResets} vezes em {v.Days} dias (a tela pisca, apaga ou congela e volta).",
                "Revisar a placa de vídeo: limpeza, temperatura, driver e teste em uso pesado.", Orcamento.Video, Urgente));
        else if (v.DriverResets >= 3)
            probs.Add(new(CheckStatus.ATENCAO, $"O driver de vídeo travou e se recuperou {v.DriverResets} vezes em {v.Days} dias (a tela pisca, apaga ou congela e volta).",
                "Atualizar o driver de vídeo e verificar a temperatura da placa.", Orcamento.Video));
        foreach (var c in v.Cards.Where(c => c.TempC >= 80))
            probs.Add(new(CheckStatus.ATENCAO, $"A placa {c.Name} está a {c.TempC} °C mesmo sem uso pesado.",
                "Limpar a placa e o gabinete e conferir as ventoinhas.", Orcamento.Video));

        if (probs.Count > 0)
        {
            var ordered = probs.OrderBy(p => Check.Severity(p.Status)).ToList();
            check.Status = ordered[0].Status;
            check.Summary = string.Join(" ", ordered.Select(p => p.Text).Distinct());
            check.Recommendation = ordered[0].Rec;
            SugerirDe(check, ordered);
            return check;
        }

        var main = v.Cards.FirstOrDefault(c => c.Dedicated) ?? v.Cards[0];
        check.Status = CheckStatus.OK;
        check.Summary = (v.Cards.Count > 1 ? "Placas de vídeo funcionando" : "Placa de vídeo funcionando") +
                        (main.Dedicated ? $" (dedicada: {main.Name})" : "") +
                        (v.DriverResets > 0 ? $"; o driver travou {Fmt.Plural(v.DriverResets, "vez", "vezes")} no período, o que pode acontecer de vez em quando." : ", sem travamentos do driver no período.");
        return check;
    }

    // ---------- Teste 3D da placa de vídeo (manual) ----------

    public static Check Video3D(Video3DBruto r)
    {
        var check = new Check("video-3d", "Teste 3D da placa de vídeo");
        check.Add("Placa testada", r.Adapter);
        if (r.Seconds < 10)
        {
            check.Status = CheckStatus.NAO_TESTADO;
            check.Summary = r.Error != null
                ? $"Não foi possível iniciar o teste 3D nesta placa ({r.Error})."
                : "O teste 3D foi interrompido antes de dar para avaliar.";
            if (r.DeviceLost || r.DriverResets > 0)
            {
                check.Status = CheckStatus.CRITICO;
                check.Summary = "A placa de vídeo travou logo no começo do teste 3D (o driver parou de responder).";
                check.Recommendation = "Revisar a placa de vídeo: driver, temperatura, contatos e teste em outro computador.";
                check.Sugerir(Orcamento.Video, Urgente);
            }
            return check;
        }

        static double Avg(IEnumerable<int> v) { var l = v.ToList(); return l.Count > 0 ? l.Average() : 0; }
        double early = Avg(r.Fps.Skip(3).Take(7));
        double late = Avg(r.Fps.Skip(Math.Max(0, r.Fps.Count - 10)));
        double drop = early > 0 ? Math.Max(0, 100 * (early - late) / early) : 0;
        var temps = r.TempC.Where(t => t.HasValue).Select(t => t.Value).ToList();
        int? tempMax = temps.Count > 0 ? temps.Max() : null;

        check.Add("Duração", $"{r.Seconds} s desenhando uma cena 3D em {r.Width}×{r.Height}")
             .Add("Quadros por segundo", early > 0 ? $"{Math.Round(early)} no início · {Math.Round(late)} no fim" : null)
             .Add("Temperatura máxima da placa", tempMax.HasValue ? tempMax + " °C" : null)
             .Add("Falhas na imagem", r.Artifacts == true ? "Sim, o técnico viu falhas na imagem" : r.Artifacts == false ? "Nenhuma (conferido pelo técnico)" : "Não informado")
             .Add("Travamentos durante o teste", r.DeviceLost || r.DriverResets > 0 ? "Sim" : "Nenhum");

        const string RecVideo = "Revisar a placa de vídeo: limpeza, pasta térmica, ventoinhas, driver e teste em outro computador.";
        var probs = new List<Problema>();
        if (r.DeviceLost || r.DriverResets > 0)
            probs.Add(new(CheckStatus.CRITICO, "A placa de vídeo travou durante o teste 3D (o driver parou de responder).", RecVideo, Orcamento.Video, Urgente));
        if (r.Artifacts == true)
            probs.Add(new(CheckStatus.CRITICO, "Apareceram falhas na imagem durante o teste 3D (riscos, quadrados coloridos ou piscadas): sinal de defeito na memória ou no chip da placa.",
                RecVideo, Orcamento.Video, Urgente));
        if (tempMax >= 93)
            probs.Add(new(CheckStatus.CRITICO, $"A placa chegou a {tempMax} °C no teste 3D, perto do limite em que ela desliga ou trava para se proteger.", RecVideo, Orcamento.Video, Urgente));
        else if (tempMax >= 87)
            probs.Add(new(CheckStatus.ATENCAO, $"A placa esquentou bastante no teste 3D ({tempMax} °C).", RecVideo, Orcamento.Video));
        if (drop >= 35)
            probs.Add(new(CheckStatus.ATENCAO, $"A placa perdeu {Fmt.Percent(drop)} do desempenho durante o teste: ela se protege do calor ficando mais lenta.",
                RecVideo, Orcamento.Video));

        if (probs.Count > 0)
        {
            var ordered = probs.OrderBy(p => Check.Severity(p.Status)).ToList();
            check.Status = ordered[0].Status;
            check.Summary = string.Join(" ", ordered.Select(p => p.Text));
            check.Recommendation = ordered[0].Rec;
            SugerirDe(check, ordered);
            return check;
        }
        check.Status = CheckStatus.OK;
        check.Summary = $"A placa desenhou 3D por {r.Seconds} segundos sem travar" +
                        (r.Artifacts == false ? ", sem falhas na imagem" : "") +
                        $" e com desempenho estável ({Math.Round(late)} quadros por segundo)" +
                        (tempMax.HasValue ? $", chegando a {tempMax} °C." : ".");
        return check;
    }

    // ---------- Rede ----------

    // Sem internet não é defeito do computador (pode ser a rede da loja): entra só como informação.
    public static Check Rede(RedeBruta r, string kind)
    {
        var check = new Check("rede", "Rede e internet");
        foreach (var a in r.Adapters.OrderByDescending(a => a.Connected).ThenByDescending(a => a.Wireless))
        {
            string state;
            if (a.DriverError is > 0 and not 22) state = $"Com problema no driver (código {a.DriverError})";
            else if (a.Disabled) state = "Desativada no Windows";
            else if (!a.Connected) state = a.Wireless ? "Funcionando, sem conexão agora" : "Funcionando, sem cabo conectado";
            else
            {
                var parts = new List<string> { "Conectada" };
                if (!string.IsNullOrEmpty(a.Ssid)) parts[0] = $"Conectada à rede \"{a.Ssid}\"";
                if (a.SignalPct.HasValue) parts.Add($"sinal {a.SignalPct}%");
                if (a.LinkMbps > 0) parts.Add(Fmt.Int(a.LinkMbps.Value) + " Mb/s");
                state = string.Join(" · ", parts);
            }
            check.Add((a.Wireless ? "Wi-Fi" : "Cabo") + " · " + a.Name, state);
        }
        check.Add("Internet", r.Internet == true ? $"Funcionando (resposta em {r.LatencyMs} ms)"
            : r.Internet == false ? "Sem acesso no momento do teste" : "Não testada (nenhuma conexão ativa)");

        if (r.Adapters.Count == 0)
        {
            check.Status = CheckStatus.ATENCAO;
            check.Summary = "Nenhuma placa de rede foi encontrada: pode estar desativada, sem driver ou com defeito.";
            check.Recommendation = "Verificar a placa de rede no Gerenciador de Dispositivos e instalar o driver.";
            check.Sugerir(Orcamento.Sistema, Recomendado);
            return check;
        }

        var probs = new List<Problema>();
        foreach (var a in r.Adapters.Where(a => a.DriverError is > 0 and not 22))
            probs.Add(new(CheckStatus.ATENCAO, $"A placa {(a.Wireless ? "Wi-Fi" : "de rede")} está com problema no driver.",
                "Reinstalar ou atualizar o driver da placa de rede.", Orcamento.Sistema));
        if (kind == "NOTEBOOK" && !r.Adapters.Any(a => a.Wireless))
            probs.Add(new(CheckStatus.ATENCAO, "Nenhuma placa Wi-Fi foi encontrada: pode estar desligada, sem driver ou com defeito.",
                "Verificar a placa Wi-Fi no Gerenciador de Dispositivos e instalar o driver.", Orcamento.Sistema));
        if (r.Adapters.Any(a => a.Wireless) && r.Adapters.Where(a => a.Wireless).All(a => a.Disabled))
            probs.Add(new(CheckStatus.ATENCAO, "A placa Wi-Fi está desativada no Windows.", "Reativar a placa Wi-Fi nas configurações de rede.", null));

        if (probs.Count > 0)
        {
            check.Status = CheckStatus.ATENCAO;
            check.Summary = string.Join(" ", probs.Select(p => p.Text).Distinct());
            check.Recommendation = probs[0].Rec;
            SugerirDe(check, probs);
            return check;
        }

        var connected = r.Adapters.FirstOrDefault(a => a.Connected);
        check.Status = CheckStatus.OK;
        if (connected == null)
            check.Summary = "As placas de rede estão funcionando (sem conexão no momento do teste).";
        else
        {
            var how = connected.Wireless ? "Wi-Fi conectado" + (connected.SignalPct.HasValue ? $" (sinal {connected.SignalPct}%)" : "") : "Rede cabeada conectada";
            check.Summary = r.Internet == true ? $"{how} e internet funcionando." : $"{how}, mas sem acesso à internet no momento do teste (pode ser a rede do local).";
        }
        return check;
    }

    // ---------- Teste de carga ----------

    // Dois sinais: a temperatura (quando o Windows informa) e a perda de velocidade sob esforço
    // (o processador quente se protege baixando a frequência), que funciona em qualquer computador.
    public static Check Carga(CargaBruta c)
    {
        var check = new Check("carga", "Teste de carga (temperatura)");
        var idle = c.Samples.Where(s => !s.Loaded).ToList();
        var load = c.Samples.Where(s => s.Loaded).ToList();
        if (load.Count < 10)
        {
            check.Status = CheckStatus.NAO_TESTADO;
            check.Summary = "O teste de carga não rodou tempo suficiente para medir.";
            return check;
        }

        static double? Avg(IEnumerable<double?> values)
        {
            var l = values.Where(v => v.HasValue).Select(v => v.Value).ToList();
            return l.Count > 0 ? l.Average() : null;
        }
        static string Temp(double t) => Fmt.Int((long)Math.Round(t)) + " °C";

        var early = load.Skip(2).Take(8).ToList();   // os primeiros segundos, depois de a carga subir
        var late = load.Skip(Math.Max(0, load.Count - 10)).ToList();

        // Sensor que não muda nada durante o teste não é do processador (alguns notebooks devolvem um valor fixo).
        var allTemps = c.Samples.Where(s => s.TempC.HasValue).Select(s => s.TempC.Value).ToList();
        bool tempOk = allTemps.Count >= load.Count / 2 && allTemps.Max() - allTemps.Min() >= 1;
        double tempMax = tempOk ? load.Where(s => s.TempC.HasValue).Max(s => s.TempC.Value) : 0;
        var tempIdle = tempOk ? Avg(idle.Select(s => s.TempC)) : null;
        var tempEnd = tempOk ? Avg(late.Select(s => s.TempC)) : null;

        var perfEarly = Avg(early.Select(s => s.PerfPct));
        var perfLate = Avg(late.Select(s => s.PerfPct));
        double? drop = perfEarly > 0 && perfLate.HasValue ? Math.Max(0, 100.0 * (perfEarly.Value - perfLate.Value) / perfEarly.Value) : null;
        var cpu = Avg(load.Select(s => s.CpuPct));
        bool battery = c.OnAc == false;

        check.Add("Duração", $"{c.LoadSeconds} s com o processador no máximo ({c.Threads} threads)")
             .Add("Uso do processador no teste", cpu.HasValue ? Fmt.Percent(cpu.Value) : null);
        if (tempOk)
            check.Add("Temperatura em repouso", tempIdle.HasValue ? Temp(tempIdle.Value) : null)
                 .Add("Temperatura máxima", Temp(tempMax))
                 .Add("Temperatura no fim do teste", tempEnd.HasValue ? Temp(tempEnd.Value) : null);
        else
            check.Add("Temperatura", allTemps.Count > 0 ? "O sensor do computador não variou (leitura não confiável)" : "O computador não informa a temperatura do processador");
        check.Add("Velocidade no início do esforço", perfEarly.HasValue ? Fmt.Percent(perfEarly.Value) + " da nominal" : null)
             .Add("Velocidade no fim do esforço", perfLate.HasValue ? Fmt.Percent(perfLate.Value) + " da nominal" : null)
             .Add("Energia", battery ? "Na bateria (o Windows economiza energia)" : c.OnAc == true ? "Na tomada" : null);

        if (!tempOk && !drop.HasValue)
        {
            check.Status = CheckStatus.NAO_TESTADO;
            check.Summary = "O computador não informou a temperatura nem a velocidade do processador durante o teste.";
            return check;
        }

        var probs = new List<Problema>();
        const string RecLimpeza = "Fazer limpeza interna e trocar a pasta térmica; verificar se o cooler gira e se as saídas de ar estão livres.";
        if (tempOk && tempMax >= 95)
            probs.Add(new(CheckStatus.CRITICO, $"O processador chegou a {Temp(tempMax)} no teste de carga, perto do limite em que o computador desliga sozinho para se proteger.",
                RecLimpeza, Orcamento.Limpeza, Urgente));
        else if (tempOk && tempMax >= 88)
            probs.Add(new(CheckStatus.ATENCAO, $"O processador esquentou bastante no teste de carga ({Temp(tempMax)}).", RecLimpeza, Orcamento.Limpeza));
        // Cair do turbo (ex.: 155% → 120%) é normal. Problema é ficar abaixo da velocidade nominal sob esforço.
        if (perfLate < 85 && !battery)
            probs.Add(new(perfLate < 65 ? CheckStatus.CRITICO : CheckStatus.ATENCAO,
                $"Sob esforço, o processador caiu para {Fmt.Percent(perfLate.Value)} da velocidade normal: ele se protege do calor ficando mais lento.",
                RecLimpeza, Orcamento.Limpeza, perfLate < 65 ? Urgente : Recomendado));

        if (probs.Count == 0)
        {
            check.Status = CheckStatus.OK;
            bool slowOnBattery = battery && perfLate < 85;
            if (slowOnBattery)
                check.Summary = (tempOk ? $"O processador não superaqueceu (máxima de {Temp(tempMax)}), mas " : "Na bateria, ") +
                                $"ficou em {Fmt.Percent(perfLate.Value)} da velocidade normal durante o teste, o que é comum na bateria para economizar energia.";
            else if (tempOk)
                check.Summary = $"O processador aguentou {c.LoadSeconds} segundos de esforço máximo sem superaquecer (máxima de {Temp(tempMax)}).";
            else
                check.Summary = $"O processador aguentou {c.LoadSeconds} segundos de esforço máximo mantendo a velocidade normal.";
            if (battery)
            {
                if (!slowOnBattery) check.Summary += " O teste foi feito na bateria.";
                check.Recommendation = "Para um resultado mais preciso, repetir o teste com o notebook na tomada.";
            }
            return check;
        }
        var ordered = probs.OrderBy(p => Check.Severity(p.Status)).ToList();
        check.Status = ordered[0].Status;
        check.Summary = string.Join(" ", ordered.Select(p => p.Text));
        check.Recommendation = ordered[0].Rec;
        SugerirDe(check, ordered);
        return check;
    }

    // ---------- Resumo ----------

    public static string Resumo(IEnumerable<Check> checks)
    {
        var list = checks.ToList();
        int crit = list.Count(c => c.Status == CheckStatus.CRITICO);
        int att = list.Count(c => c.Status == CheckStatus.ATENCAO);
        if (crit > 0)
            return $"{(crit == 1 ? "1 problema crítico" : crit + " problemas críticos")}" +
                   (att > 0 ? $" e {(att == 1 ? "1 ponto" : att + " pontos")} de atenção" : "") +
                   ". Veja abaixo o que foi encontrado e o que recomendamos.";
        if (att > 0)
            return $"{(att == 1 ? "1 ponto" : att + " pontos")} de atenção, nenhum problema crítico.";
        return "Nenhum problema encontrado nos testes realizados.";
    }
}
