using System;
using System.Collections.Generic;
using System.Linq;
using LaudoPC.Coleta;
using LaudoPC.Core;

namespace LaudoPC.UI;

public sealed class Contexto
{
    public Registro Log;
    public ComputerInfo Computer; // ficha já coletada (pode ser parcial)
    public System.Threading.CancellationToken Cancel; // a etapa foi pulada ou estourou o tempo
    public Action<string> Progress;                    // texto na coluna "Resultado" enquanto roda
}

public sealed class Resultado
{
    public List<Check> Checks = new();
    public ComputerInfo Computer;
    public List<string> Disks;    // descrição mais completa dos discos, para a ficha
    public string Note;           // texto da coluna "Resultado" quando não há verificação
}

// Uma etapa da análise. Roda em segundo plano, tem tempo limite e pode ser pulada pelo técnico.
public sealed class Etapa
{
    public string Id;
    public string Title;
    public int TimeoutSec;
    public Func<Contexto, Resultado> Run;
    // Verificação "não testado" quando a etapa é pulada, estoura o tempo ou dá erro (null = nenhuma).
    public Func<Contexto, string, Check> Fallback;

    public static List<Etapa> All() => new()
    {
        new Etapa
        {
            Id = "ficha", Title = "Ficha do computador", TimeoutSec = 60,
            Run = ctx =>
            {
                var c = Ficha.Collect(ctx.Log);
                var name = string.Join(" ", new[] { c.Manufacturer, c.Model }.Where(x => x != null));
                return new Resultado { Computer = c, Note = name.Length > 0 ? name : c.Cpu };
            },
        },
        new Etapa
        {
            Id = "discos", Title = "Discos e saúde (SMART)", TimeoutSec = 90,
            Run = ctx =>
            {
                var disks = Discos.List(ctx.Log, smart: true);
                var r = new Resultado { Disks = disks.Select(d => d.Describe()).ToList() };
                if (disks.Count == 0)
                {
                    r.Checks.Add(Check.NotTested("disco", "Disco", "Nenhum disco interno foi encontrado."));
                    return r;
                }
                // Disco do Windows primeiro.
                var ordered = disks.OrderByDescending(d => d.HasSystem).ThenBy(d => d.Index).ToList();
                for (int i = 0; i < ordered.Count; i++) r.Checks.Add(Regras.Disco(ordered[i], i + 1, ordered.Count));
                return r;
            },
            Fallback = (_, why) => Check.NotTested("disco", "Disco", why),
        },
        new Etapa
        {
            Id = "espaco", Title = "Espaço livre", TimeoutSec = 20,
            Run = ctx => One(Regras.Espaco(Espaco.Collect(ctx.Log))),
            Fallback = (_, why) => Check.NotTested("espaco", "Espaço livre no disco", why),
        },
        new Etapa
        {
            Id = "memoria", Title = "Memória RAM", TimeoutSec = 40,
            Run = ctx =>
            {
                var m = Memoria.Collect(ctx.Log);
                ctx.Progress?.Invoke("Medindo a velocidade da memória...");
                m.Bandwidth = MemoriaVelocidade.Measure(m.FreeMb, ctx.Cancel);
                var bw = m.Bandwidth;
                // Eficiência = cópia × 2 / teórico. Fica no registro para calibrar o limite de "Atenção" em Regras.
                ctx.Log.Log(bw.Error != null
                    ? $"Velocidade da memória não medida: {bw.Error}"
                    : $"Velocidade da memória: {bw.CopyMBps:0} MB/s de cópia, {bw.Threads} threads, {bw.BlockMb} MB, {bw.Seconds:0.0} s; " +
                      $"teórico={MemoriaVelocidade.TheoreticalMBps(m):0} MB/s, eficiência={MemoriaVelocidade.Efficiency(m):0.00}");
                return One(Regras.Memoria(m, ctx.Computer?.Os, ctx.Computer?.Kind));
            },
            Fallback = (_, why) => Check.NotTested("memoria", "Memória RAM", why),
        },
        new Etapa
        {
            Id = "bateria", Title = "Bateria", TimeoutSec = 30,
            Run = ctx =>
            {
                var check = Regras.Bateria(Bateria.Collect(ctx.Log), ctx.Computer?.Kind);
                return check == null ? new Resultado { Note = "Sem bateria (computador de mesa)" } : One(check);
            },
            Fallback = (ctx, why) => ctx.Computer?.Kind == "NOTEBOOK" ? Check.NotTested("bateria", "Bateria", why) : null,
        },
        new Etapa
        {
            Id = "eventos", Title = "Travamentos e erros (30 dias)", TimeoutSec = 90,
            Run = ctx => One(Regras.Eventos(Eventos.Collect(ctx.Log))),
            Fallback = (_, why) => Check.NotTested("eventos", "Travamentos e erros (30 dias)", why),
        },
        new Etapa
        {
            Id = "mapa", Title = "Mapa do disco (leitura)", TimeoutSec = 180,
            Run = ctx =>
            {
                // Discos internos, o do Windows primeiro; no máximo 3 (cada um leva de segundos a ~1 minuto).
                var disks = Discos.List(ctx.Log, smart: false).OrderByDescending(d => d.HasSystem).ThenBy(d => d.Index).Take(3).ToList();
                var r = new Resultado();
                if (disks.Count == 0) { r.Note = "Nenhum disco interno"; return r; }
                for (int i = 0; i < disks.Count && !ctx.Cancel.IsCancellationRequested; i++)
                {
                    int n = i + 1;
                    var m = MapaDisco.Read(disks[i], ctx.Cancel,
                        done => ctx.Progress?.Invoke($"Lendo {(disks.Count > 1 ? $"disco {n}" : "o disco")}: {done * 100 / MapaBruto.Regions}%"), ctx.Log);
                    r.Checks.Add(Regras.MapaDisco(m, n, disks.Count));
                }
                return r;
            },
            Fallback = (_, why) => Check.NotTested("mapa-1", "Mapa do disco", why),
        },
        new Etapa
        {
            Id = "video", Title = "Placa de vídeo", TimeoutSec = 40,
            Run = ctx => One(Regras.Video(Video.Collect(ctx.Log))),
            Fallback = (_, why) => Check.NotTested("video", "Placa de vídeo", why),
        },
        new Etapa
        {
            Id = "rede", Title = "Rede e internet", TimeoutSec = 40,
            Run = ctx => One(Regras.Rede(Rede.Collect(ctx.Log), ctx.Computer?.Kind)),
            Fallback = (_, why) => Check.NotTested("rede", "Rede e internet", why),
        },
        // Por último: as outras etapas terminam rápido e o técnico vê o resultado enquanto este roda.
        new Etapa
        {
            Id = "carga", Title = "Teste de carga (temperatura)", TimeoutSec = CargaSeconds + 45,
            Run = ctx => One(Regras.Carga(Carga.Run(ctx.Log, ctx.Cancel, CargaSeconds, ctx.Progress))),
            Fallback = (_, why) => Check.NotTested("carga", "Teste de carga (temperatura)", why),
        },
    };

    public const int CargaSeconds = 60;

    static Resultado One(Check c) => new() { Checks = { c } };

    // Ficha mínima quando a etapa da ficha não terminar.
    public static ComputerInfo MinimalComputer() => new()
    {
        Name = Environment.MachineName,
        Os = Environment.OSVersion.VersionString,
    };
}
