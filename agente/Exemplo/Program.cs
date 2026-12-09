using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using LaudoPC.Core;

// Teste do QR code: dotnet run -- --qr "texto" [máscara] (comparado com a biblioteca qrcode do painel).
if (args.Length >= 2 && args[0] == "--qr")
{
    var q = QrCode.Encode(args[1], QrCode.Ecc.M, args.Length > 2 ? int.Parse(args[2]) : -1);
    Console.WriteLine($"v{q.Version} {q.ErrorCorrection} mask{q.Mask}");
    Console.Write(q.ToText());
    return;
}

// Teste da chave e do laudopc.ini: dotnet run -- --ini
if (args.Length >= 1 && args[0] == "--ini")
{
    void Check(bool ok, string what) { Console.WriteLine((ok ? "ok    " : "FALHOU ") + what); if (!ok) Environment.ExitCode = 1; }
    Check(Loja.NormalizeKey(" lpc-abcde fghjk-mnpqr-stuvw ") == "LPC-ABCDE-FGHJK-MNPQR-STUVW", "chave colada com minúsculas e espaços");
    Check(Loja.NormalizeKey("LPCABCDEFGHJKMNPQRSTUVW") == "LPC-ABCDE-FGHJK-MNPQR-STUVW", "chave sem traços");
    Check(Loja.NormalizeKey("LPC-ABCDE-FGHJK-MNPQR") == null, "chave incompleta recusada");
    Check(Loja.NormalizeKey("ABC-ABCDE-FGHJK-MNPQR-STUVW") == null, "chave sem LPC recusada");

    var dir = Path.Combine(Path.GetTempPath(), "laudopc-ini-teste");
    Directory.CreateDirectory(dir);
    var ini = Path.Combine(dir, Loja.FileName);
    File.WriteAllText(ini, "; comentário\r\n[loja]\r\nnome=Minha Loja\r\n\r\n[painel]\r\nurl=http://velho\r\nchave=LPC-AAAAA-AAAAA-AAAAA-AAAAA\r\n[outra]\r\nx=1\r\n", new UTF8Encoding(true));
    Loja.SavePanel(dir, "http://localhost:3000", "LPC-ABCDE-FGHJK-MNPQR-STUVW");
    var l = Loja.Load(dir);
    Check(l.Name == "Minha Loja" && l.IniHasStore, "mantém a seção [loja]");
    Check(l.PanelUrl == "http://localhost:3000" && l.LicenseKey == "LPC-ABCDE-FGHJK-MNPQR-STUVW", "grava url e chave novas");
    var text = File.ReadAllText(ini);
    Check(!text.Contains("http://velho") && !text.Contains("AAAAA") && text.Contains("x=1"), "tira a chave velha e mantém outras seções");
    File.Delete(ini);
    Loja.SavePanel(dir, "https://laudopc.com.br", "LPC-ABCDE-FGHJK-MNPQR-STUVW");
    Check(Loja.Load(dir).LicenseKey == "LPC-ABCDE-FGHJK-MNPQR-STUVW" && !Loja.Load(dir).IniHasStore, "cria o laudopc.ini quando não existe");
    Check(Fmt.NextOs("009") == "010" && Fmt.NextOs("A-1") == null && Fmt.MaxOs("12", "002") == "12", "número de OS");
    Directory.Delete(dir, true);
    return;
}

// Teste da memória: dotnet run -- --memoria (mede a velocidade desta máquina e confere as regras)
if (args.Length >= 1 && args[0] == "--memoria")
{
    void Check(bool ok, string what) { Console.WriteLine((ok ? "ok    " : "FALHOU ") + what); if (!ok) Environment.ExitCode = 1; }
    PenteBruto P(int gb, int? rated, int? configured, string slot = null) => new()
    {
        CapacityBytes = (long)gb << 30, RatedMhz = rated, ConfiguredMhz = configured, SpeedMhz = configured ?? rated, Type = "DDR4", Slot = slot,
    };
    MemoriaBruta M(VelocidadeMemoria bw, params PenteBruto[] ps)
    {
        var m = new MemoriaBruta { Slots = 2, VisibleMb = ps.Sum(p => p.CapacityBytes) / (1024 * 1024), FreeMb = 4000, Bandwidth = bw };
        m.Modules.AddRange(ps);
        return m;
    }
    var good = new VelocidadeMemoria { CopyMBps = 18000, Threads = 4, BlockMb = 256, Seconds = 2.5 };
    var win11 = "Windows 11 Pro 24H2 (64 bits)";

    // Medição real nesta máquina.
    var real = MemoriaVelocidade.Measure(8000, default, 2.5);
    Console.WriteLine($"       medido aqui: {real.CopyMBps:0} MB/s de cópia, {real.Threads} threads, {real.BlockMb} MB, {real.Seconds:0.00} s, erro={real.Error ?? "-"}");
    Check(real.Error == null && real.CopyMBps > 500, "mede a velocidade (mais de 0,5 GB/s)");
    Check(MemoriaVelocidade.Measure(200, default).Error != null, "não mede com pouca memória livre");
    var cts = new System.Threading.CancellationTokenSource();
    cts.Cancel();
    Check(MemoriaVelocidade.Measure(8000, cts.Token).Error != null, "para quando a etapa é pulada");

    var ok2 = Regras.Memoria(M(good, P(8, 3200, 3200, "A"), P(8, 3200, 3200, "B")), win11, "DESKTOP");
    Check(ok2.Status == CheckStatus.OK && ok2.Details.Any(d => d.Label == "Velocidade medida" && d.Value.StartsWith("18,0 GB/s")), "2×8 GB a 3200: em ordem, mostra GB/s");
    var xmp = Regras.Memoria(M(good, P(8, 3200, 2133), P(8, 3200, 2133)), win11, "DESKTOP");
    Check(xmp.Status == CheckStatus.ATENCAO && xmp.Recommendation.Contains("XMP") && xmp.Summary.Contains("2133"), "desktop abaixo da velocidade: atenção + XMP");
    var note = Regras.Memoria(M(good, P(8, 3200, 2666), P(8, 3200, 2666)), win11, "NOTEBOOK");
    Check(note.Status == CheckStatus.OK && note.Details.Any(d => d.Value.Contains("suportam 3200")), "notebook abaixo da velocidade: só detalhe");
    var half = Regras.Memoria(M(good, P(8, 3200, 1600), P(8, 3200, 1600)), win11, "DESKTOP");
    Check(half.Status == CheckStatus.OK, "placa que informa metade (1600 de 3200) não vira alarme");
    var mixed = Regras.Memoria(M(good, P(8, 3200, 2666), P(4, 2666, 2666)), win11, "DESKTOP");
    Check(mixed.Details.Any(d => d.Label == "Pentes iguais") && mixed.Recommendation != null, "pentes diferentes: aponta e recomenda");
    var slowBw = Regras.Memoria(M(new VelocidadeMemoria { CopyMBps = 4000, Threads = 4 }, P(8, 3200, 3200), P(8, 3200, 3200)), win11, "DESKTOP");
    Check(slowBw.Status == CheckStatus.ATENCAO && slowBw.Summary.Contains("teste de velocidade"), "medição muito abaixo do teórico: atenção");
    var win7 = Regras.Memoria(M(good, P(8, 1600, null), P(8, 1600, null)), "Windows 7 Ultimate SP1 (64 bits)", "DESKTOP");
    Check(win7.Status == CheckStatus.OK && win7.Details.Any(d => d.Label == "Velocidade dos pentes"), "Windows 7 sem velocidade em uso: só mostra a dos pentes");
    var noBw = Regras.Memoria(M(new VelocidadeMemoria { Error = "medição interrompida" }, P(8, 3200, 3200)), win11, "DESKTOP");
    Check(noBw.Details.Any(d => d.Value.StartsWith("Não medida")) && noBw.Status == CheckStatus.OK, "sem medição: avisa no detalhe, sem alarme");
    var little = Regras.Memoria(M(good, P(4, 3200, 2133)), win11, "DESKTOP");
    Check(little.Status == CheckStatus.ATENCAO && little.Recommendation.Contains("pente"), "pouca memória continua sendo a recomendação principal");
    // Caso real (OS 2, 08/12): 1 pente de 16 GB com encaixe livre → orçamento explica o dual channel.
    var single = Regras.Memoria(M(good, P(16, 3200, 3200)), win11, "DESKTOP");
    var singleItem = Orcamento.Sugerir(new[] { single }, null).FirstOrDefault();
    Check(singleItem != null && singleItem.Reason.Contains("dual channel"), "orçamento do segundo pente explica o dual channel");
    return;
}

// Teste da regra do teste 3D com leituras simuladas: dotnet run -- --video3d
if (args.Length >= 1 && args[0] == "--video3d")
{
    Video3DBruto R(int secs, Func<int, int> fps, Func<int, int?> temp, bool? artifacts, bool lost = false, int resets = 0)
    {
        var r = new Video3DBruto { Adapter = "NVIDIA GeForce GTX 1650", Width = 800, Height = 450, Seconds = secs, Artifacts = artifacts, DeviceLost = lost, DriverResets = resets };
        for (int s = 0; s < secs; s++) { r.Fps.Add(fps(s)); r.TempC.Add(temp(s)); }
        return r;
    }
    var casos = new (string, Video3DBruto)[]
    {
        ("GTX saudável", R(60, _ => 140, s => 40 + s / 3, false)),
        ("falhas na imagem", R(60, _ => 140, s => 60, true)),
        ("travou aos 25 s", R(25, _ => 140, s => 70, null, lost: true)),
        ("travou e recuperou (evento 4101)", R(60, _ => 140, s => 70, false, resets: 1)),
        ("quente 90 °C", R(60, _ => 140, s => Math.Min(90, 50 + s), false)),
        ("perde desempenho 50%", R(60, s => s < 20 ? 140 : 70, s => 80, false)),
        ("Intel sem sensor, não respondeu falhas", R(60, _ => 70, _ => null, null)),
        ("não iniciou", new Video3DBruto { Adapter = "Placa antiga", Error = "Direct3D 11 falhou (0x887A0004)" }),
    };
    foreach (var (nome, r) in casos)
    {
        var ch = Regras.Video3D(r);
        Console.WriteLine($"{nome}: {ch.Status} | {ch.Summary}");
        foreach (var s in ch.Sugestoes) Console.WriteLine($"   sugere {s.Code} ({s.Priority})");
    }
    return;
}

// Teste da regra da placa de vídeo com leituras simuladas: dotnet run -- --video
if (args.Length >= 1 && args[0] == "--video")
{
    PlacaVideo Intel() => new() { Name = "Intel UHD Graphics 630", MemoryBytes = 1L << 30, DriverVersion = "31.0.101.2111", DriverDate = new DateTime(2023, 5, 10), DriverError = 0 };
    PlacaVideo Gtx(int? temp = 48, int err = 0) => new() { Name = "NVIDIA GeForce GTX 1650", Dedicated = true, MemoryBytes = 4L << 30, DriverVersion = "32.0.15.6094", DriverDate = new DateTime(2024, 8, 1), DriverError = err, TempC = temp, FanPct = 35 };
    VideoBruto V(int resets, params PlacaVideo[] cards) { var v = new VideoBruto { DriverResets = resets }; v.Cards.AddRange(cards); return v; }
    var casos = new (string, VideoBruto)[]
    {
        ("desktop com GTX 1650 saudável", V(0, Intel(), Gtx())),
        ("sem driver (adaptador básico)", V(0, new PlacaVideo { Name = "Microsoft Basic Display Adapter", NoDriver = true, DriverError = 0 })),
        ("GTX com erro 43", V(0, Intel(), Gtx(null, 43))),
        ("driver travando 12x", V(12, Gtx())),
        ("driver travando 4x e placa a 84 °C", V(4, Gtx(84))),
        ("dedicada desativada", V(0, Intel(), Gtx(null, 22))),
        ("1 travamento só (normal)", V(1, Intel())),
    };
    foreach (var (nome, v) in casos)
    {
        var ch = Regras.Video(v);
        Console.WriteLine($"{nome}: {ch.Status} | {ch.Summary}");
        Console.WriteLine("   " + string.Join(" · ", ch.Details.Select(d => $"{d.Label}: {d.Value}")));
        foreach (var s in ch.Sugestoes) Console.WriteLine($"   sugere {s.Code} ({s.Priority})");
    }
    return;
}

// Teste da regra do teste de carga com leituras simuladas: dotnet run -- --carga
if (args.Length >= 1 && args[0] == "--carga")
{
    CargaBruta Sim(bool? onAc, Func<int, double?> temp, Func<int, double?> perf)
    {
        var c = new CargaBruta { Threads = 8, LoadSeconds = 60, OnAc = onAc };
        for (int s = 0; s < 63; s++)
            c.Samples.Add(new AmostraCarga { Second = s, Loaded = s >= 3, TempC = temp(s), PerfPct = perf(s), LimitPct = 100, CpuPct = s >= 3 ? 99 : 5 });
        return c;
    }
    var casos = new (string, CargaBruta)[]
    {
        ("notebook sujo (97 °C e perde velocidade)", Sim(true, s => s < 3 ? 55 : Math.Min(97, 60 + s), s => s < 15 ? 140 : 70)),
        ("desktop bom (sem sensor, velocidade estável)", Sim(null, _ => null, _ => 120)),
        ("notebook quente sem perda (90 °C)", Sim(true, s => s < 3 ? 50 : Math.Min(90, 55 + s), _ => 110)),
        ("na bateria, perde velocidade (não acusa)", Sim(false, _ => 27.8, s => s < 15 ? 100 : 60)),
        ("sem nenhum dado", Sim(true, _ => null, _ => null)),
        ("turbo que cai ao normal (155% → 123%, como o Vostro real)", Sim(true, _ => null, s => s < 15 ? 155 : 123)),
        ("sem sensor, fica abaixo do normal (75%)", Sim(true, _ => null, s => s < 15 ? 130 : 75)),
    };
    foreach (var (nome, c) in casos)
    {
        var ch = Regras.Carga(c);
        Console.WriteLine($"{nome}: {ch.Status} | {ch.Summary}");
        Console.WriteLine("   " + string.Join(" · ", ch.Details.Select(d => $"{d.Label}: {d.Value}")));
        foreach (var s in ch.Sugestoes) Console.WriteLine($"   sugere {s.Code} ({s.Priority})");
    }
    return;
}

// Três cenários: notebook com problemas, desktop saudável e etapas puladas com textos longos e orçamento.
var outDir = args.Length > 0 ? args[0] : "exemplos";
Directory.CreateDirectory(outDir);
var loja = new Loja
{
    Name = "Info Center Assistência",
    City = "Campinas - SP",
    Whatsapp = "19998887766",
    Address = "Rua Barão de Jaguara, 1000 - Centro",
    Footer = "Garantia de 90 dias nos serviços.\nOrçamento válido por 7 dias.",
    Configured = true,
};
var now = new DateTimeOffset(2026, 11, 29, 14, 30, 0, TimeSpan.FromHours(-3));
// Tabela de preços fictícia, como viria do painel (sem LIMPEZA: o item sai com R$ 0,00 para o técnico preencher).
var tabela = new List<Servico>
{
    new() { Code = "DISCO_TROCA", Title = "SSD 480 GB no lugar do disco + cópia dos arquivos", Benefit = "Arquivos protegidos e Windows ligando em segundos.", PriceCents = 42000 },
    new() { Code = "MEMORIA", Title = "Memória: mais 8 GB", Benefit = "Navegador e programas abertos sem travar.", PriceCents = 21000 },
    new() { Code = "BATERIA", Title = "Bateria nova", PriceCents = 38000 },
    new() { Code = "SISTEMA", Title = "Revisão do Windows e drivers", PriceCents = 15000 },
    new() { Code = "SSD", Title = "Troca do HD por SSD", PriceCents = 39000 },
};

// 1) Notebook com problemas
{
    var hd = new DiscoBruto
    {
        Index = 0, Model = "ST1000LM035-1RK172", SizeBytes = 1_000_204_886_016, Media = DiskMedia.HD, Bus = "SATA",
        Letters = { "C:" }, HasSystem = true, SmartRead = true, PredictFailure = false, WindowsHealth = "Warning",
        Reallocated = 184, Pending = 12, Uncorrectable = 0, PowerOnHours = 11240, TemperatureC = 46,
    };
    var computer = new ComputerInfo
    {
        Name = "NOTE-MARIA", Kind = "NOTEBOOK", Manufacturer = "Dell", Model = "Inspiron 15 3520", Serial = "7XK2QH3",
        Os = "Windows 11 Home 23H2 (64 bits)", OsInstalledAt = new DateTimeOffset(2022, 3, 14, 10, 0, 0, TimeSpan.FromHours(-3)),
        Cpu = Fmt.CleanCpu("Intel(R) Core(TM) i5-1135G7 @ 2.40GHz") + " (4 núcleos, 8 threads)", RamMb = 3956,
        Gpu = { "Intel Iris Xe Graphics" }, Disks = { hd.Describe() },
    };
    var ev = new EventosBrutos
    {
        Days = 30, UnexpectedShutdowns = 5, LastUnexpected = new DateTime(2026, 11, 27, 19, 12, 0), DiskBadBlocks = 3, DiskRetries = 7,
        BlueScreens =
        {
            new TelaAzul { When = new DateTime(2026, 11, 25, 9, 40, 0), Code = 0xEF },
            new TelaAzul { When = new DateTime(2026, 11, 20, 21, 5, 0), Code = 0x1000007E },
            new TelaAzul { When = new DateTime(2026, 11, 12, 15, 0, 0), Code = 0x7A },
        },
    };
    var mem = new MemoriaBruta
    {
        Slots = 2, VisibleMb = 3956, FreeMb = 420,
        Bandwidth = new VelocidadeMemoria { CopyMBps = 9100, Threads = 8, BlockMb = 64, Seconds = 2.5 },
        Modules = { new PenteBruto { CapacityBytes = 4L << 30, SpeedMhz = 3200, RatedMhz = 3200, ConfiguredMhz = 3200, Type = "DDR4", Manufacturer = "Samsung", PartNumber = "M471A5244CB0-CWE", Slot = "DIMM A" } },
    };
    var laudo = new Laudo
    {
        AgentVersion = "0.2.0", GeneratedAt = now, Computer = computer,
        Service = new ServiceInfo { CustomerName = "Maria Aparecida Souza", CustomerPhone = "19987654321", OsNumber = "1042", Technician = "Carlos", Complaint = "Notebook muito lento e desligando sozinho.\nÀs vezes aparece tela azul." },
        Checks =
        {
            Regras.Disco(hd, 1, 1),
            Regras.Espaco(new List<VolumeBruto> { new() { Letter = "C:", Label = "Windows", TotalBytes = 999_000_000_000, FreeBytes = 31_000_000_000, IsSystem = true } }),
            Regras.Memoria(mem, computer.Os, computer.Kind),
            Regras.Bateria(new BateriaBruta { Present = true, Name = "DELL 1VX1H", Chemistry = "Íon de lítio", DesignMwh = 42000, FullMwh = 25620, Cycles = 412, ChargePercent = 87, OnAc = true }, computer.Kind),
            Regras.Eventos(ev),
        },
    };
    laudo.BudgetItems = Orcamento.Sugerir(laudo.Checks, tabela);
    laudo.BudgetItems.Last().RemovedAtStore = true; // cliente recusou um item no balcão
    laudo.PublicUrl = "http://localhost:3000/l/AbCdEfGhIjKlMn";
    laudo.PublicUrlExpires = now.AddDays(30);
    Write("1-notebook-com-problemas", laudo);
}

// 2) Desktop saudável com NVMe e HD de dados
{
    var nvme = new DiscoBruto
    {
        Index = 1, Model = "KINGSTON SNV2S500G", SizeBytes = 500_107_862_016, Media = DiskMedia.SSD, Bus = "NVMe",
        Letters = { "C:" }, HasSystem = true, SmartRead = true, WindowsHealth = "Healthy", TemperatureC = 41, WearPercent = 3,
        PowerOnHours = 2100, ReadErrorsUncorrected = 0,
    };
    var dados = new DiscoBruto
    {
        Index = 0, Model = "WDC WD10EZEX-08WN4A0", SizeBytes = 1_000_204_886_016, Media = DiskMedia.HD, Bus = "SATA",
        Letters = { "D:" }, SmartRead = true, PredictFailure = false, WindowsHealth = "Healthy", Reallocated = 0, Pending = 0,
        Uncorrectable = 0, PowerOnHours = 30500, TemperatureC = 38,
    };
    var computer = new ComputerInfo
    {
        Name = "ESCRITORIO-01", Kind = "DESKTOP", Manufacturer = "ASUS", Model = "placa-mãe PRIME B450M-GAMING/BR",
        Os = "Windows 10 Pro 22H2 (64 bits)", OsInstalledAt = new DateTimeOffset(2021, 7, 2, 9, 0, 0, TimeSpan.FromHours(-3)),
        Cpu = Fmt.CleanCpu("AMD Ryzen 5 5600G with Radeon Graphics         ") + " (6 núcleos, 12 threads)", RamMb = 16384,
        Gpu = { "AMD Radeon(TM) Graphics" }, Disks = { nvme.Describe(), dados.Describe() },
    };
    var mem = new MemoriaBruta
    {
        Slots = 2, VisibleMb = 15800, FreeMb = 9800,
        Bandwidth = new VelocidadeMemoria { CopyMBps = 14500, Threads = 8, BlockMb = 512, Seconds = 2.5 },
        Modules =
        {
            new PenteBruto { CapacityBytes = 8L << 30, SpeedMhz = 2133, RatedMhz = 3200, ConfiguredMhz = 2133, Type = "DDR4", Manufacturer = "Kingston", PartNumber = "KF432C16BB/8", Slot = "DIMM_A2" },
            new PenteBruto { CapacityBytes = 8L << 30, SpeedMhz = 2133, RatedMhz = 3200, ConfiguredMhz = 2133, Type = "DDR4", Manufacturer = "Kingston", PartNumber = "KF432C16BB/8", Slot = "DIMM_B2" },
        },
    };
    var laudo = new Laudo
    {
        AgentVersion = "0.2.0", GeneratedAt = now, Computer = computer,
        Service = new ServiceInfo { CustomerName = "Escritório Contábil Silva", OsNumber = "1043" },
        Checks =
        {
            Regras.Disco(nvme, 1, 2),
            Regras.Disco(dados, 2, 2),
            Regras.Espaco(new List<VolumeBruto>
            {
                new() { Letter = "C:", TotalBytes = 499_000_000_000, FreeBytes = 280_000_000_000, IsSystem = true },
                new() { Letter = "D:", Label = "Dados", TotalBytes = 1_000_000_000_000, FreeBytes = 610_000_000_000 },
            }),
            Regras.Memoria(mem, computer.Os, computer.Kind),
            Regras.Eventos(new EventosBrutos { Days = 30, UnexpectedShutdowns = 1, LastUnexpected = new DateTime(2026, 11, 3, 8, 0, 0) }),
        },
    };
    if (Regras.Bateria(new BateriaBruta(), computer.Kind) != null) throw new Exception("desktop sem bateria não deveria gerar verificação");
    laudo.BudgetItems = Orcamento.Sugerir(laudo.Checks, null);
    Write("2-desktop-saudavel", laudo);
}

// 3) Etapas puladas, textos longos com caracteres especiais e orçamento com lixeira
{
    var longText = string.Concat(Enumerable.Repeat("Texto \"longo\" com <tags> & acentuação ção\t ", 40));
    var laudo = new Laudo
    {
        AgentVersion = "0.2.0", GeneratedAt = now,
        Computer = new ComputerInfo { Name = "PC", Os = "Windows 7 Ultimate SP1 (64 bits)", Model = longText, Gpu = Enumerable.Repeat("GPU", 12).ToList() },
        Service = new ServiceInfo { CustomerName = longText, CustomerPhone = longText, OsNumber = longText, Technician = longText, Complaint = longText + (char)0x2028 + "fim" },
        Checks =
        {
            Check.NotTested("disco", "Disco", "Etapa pulada pelo técnico."),
            Check.NotTested("eventos", "Travamentos e erros (30 dias)", "A verificação demorou demais e foi interrompida."),
            Regras.Bateria(new BateriaBruta(), "NOTEBOOK"),
            Regras.Bateria(new BateriaBruta { Present = true }, "NOTEBOOK"),
            Regras.Disco(new DiscoBruto { Model = "Desconhecido", SmartRead = false }, 1, 1),
            Regras.Memoria(new MemoriaBruta { VisibleMb = 2000 }, "Windows 7 Ultimate SP1 (64 bits)"),
            new Check("x", longText) { Status = CheckStatus.ATENCAO, Summary = longText, Recommendation = longText }.Add(longText, longText),
        },
        BudgetItems =
        {
            new BudgetItem { Priority = BudgetPriority.URGENTE, Title = "Troca do HD por SSD 480 GB + cópia dos arquivos", Reason = "HD com setores danificados", Benefit = "Computador até 5× mais rápido", PriceCents = 42000 },
            new BudgetItem { Priority = BudgetPriority.URGENTE, Title = "Troca da bateria", PriceCents = 35000, RemovedAtStore = true },
            new BudgetItem { Priority = BudgetPriority.RECOMENDADO, Title = "Limpeza interna e pasta térmica", PriceCents = 12000 },
            new BudgetItem { Priority = BudgetPriority.OPCIONAL, Title = "Memória +8 GB", PriceCents = 18990 },
        },
        BudgetNote = "Pagamento no Pix ou em até 3× no cartão.",
    };
    Write("3-limites-e-orcamento", laudo);
}

void Write(string name, Laudo laudo)
{
    var utf8 = new UTF8Encoding(false);
    File.WriteAllText(Path.Combine(outDir, name + ".json"), laudo.ToJson(), utf8);
    File.WriteAllText(Path.Combine(outDir, name + ".html"), Html.Render(laudo, loja), utf8);
    Console.WriteLine($"{name}: " + string.Join(", ", laudo.Checks.Select(c => $"{c.Id}={c.Status}")));
    foreach (var i in laudo.BudgetItems)
        Console.WriteLine($"   orçamento: [{i.Priority}] {i.Title} = {Fmt.Money(i.PriceCents)}{(i.RemovedAtStore ? " (recusado)" : "")}");
}
