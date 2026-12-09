using System;
using System.Diagnostics;
using System.Threading;

namespace LaudoPC.Core;

// Mede a velocidade real da memória: copia blocos grandes de memória em várias threads por alguns segundos
// e conta quantos megabytes por segundo foram copiados. Não grava nada no computador; só usa memória do próprio
// programa, devolvida no fim. Sem nada de Windows, para rodar também no projeto Exemplo.
public static class MemoriaVelocidade
{
    const int MB = 1024 * 1024;

    // freeMb: memória livre agora (null = desconhecida). O teste usa no máximo 1/4 dela, entre 32 e 512 MB.
    public static VelocidadeMemoria Measure(long? freeMb, CancellationToken cancel, double seconds = 2.5)
    {
        var r = new VelocidadeMemoria { Threads = Math.Max(1, Math.Min(Environment.ProcessorCount, 8)) };
        if (freeMb is < 300)
        {
            r.Error = "pouca memória livre para medir sem atrapalhar o computador";
            return r;
        }

        long budgetMb = freeMb.HasValue ? freeMb.Value / 4 : 256;
        int totalMb = (int)Math.Max(32, Math.Min(512, budgetMb));
        // Cada thread tem origem e destino próprios (blocos grandes, para não caber no cache do processador).
        int perBuffer = Math.Max(4 * MB, totalMb * MB / (2 * r.Threads)) / (64 * 1024) * (64 * 1024);
        r.BlockMb = (int)((long)perBuffer * 2 * r.Threads / MB);

        var src = new byte[r.Threads][];
        var dst = new byte[r.Threads][];
        try
        {
            for (int t = 0; t < r.Threads; t++)
            {
                src[t] = new byte[perBuffer];
                dst[t] = new byte[perBuffer];
                // Toca todas as páginas antes de medir (senão o tempo de alocação do Windows entra na conta).
                for (int i = 0; i < perBuffer; i += 4096) { src[t][i] = (byte)i; dst[t][i] = 1; }
                Buffer.BlockCopy(src[t], 0, dst[t], 0, perBuffer); // aquecimento
            }

            long copied = 0;
            var start = new ManualResetEventSlim(false);
            var sw = new Stopwatch();
            var workers = new Thread[r.Threads];
            for (int t = 0; t < r.Threads; t++)
            {
                int me = t;
                workers[t] = new Thread(() =>
                {
                    long mine = 0;
                    start.Wait();
                    while (sw.Elapsed.TotalSeconds < seconds && !cancel.IsCancellationRequested)
                    {
                        Buffer.BlockCopy(src[me], 0, dst[me], 0, perBuffer);
                        mine += perBuffer;
                    }
                    Interlocked.Add(ref copied, mine);
                }) { IsBackground = true, Priority = ThreadPriority.AboveNormal };
                workers[t].Start();
            }
            sw.Start();
            start.Set();
            foreach (var w in workers) w.Join();
            sw.Stop();

            if (cancel.IsCancellationRequested)
            {
                r.Error = "medição interrompida";
                return r;
            }
            r.Seconds = sw.Elapsed.TotalSeconds;
            r.CopyMBps = copied / r.Seconds / 1e6;
        }
        catch (OutOfMemoryException)
        {
            r.Error = "faltou memória para o teste";
        }
        finally
        {
            // Devolve na hora os blocos (até 512 MB) em vez de esperar o coletor de lixo.
            src = dst = null;
            GC.Collect();
        }
        return r;
    }

    // Tráfego máximo teórico da memória em MB/s: velocidade (MT/s) × 8 bytes × canais.
    // Canais: 1 pente = 1 canal; 2 ou mais = 2 (o comum em notebooks e PCs de mesa). null se faltar a velocidade.
    public static double? TheoreticalMBps(MemoriaBruta m)
    {
        int? mts = EffectiveMhz(m);
        if (mts is not > 0 || m.Modules.Count == 0) return null;
        int channels = Math.Min(2, m.Modules.Count);
        return mts.Value * 8.0 * channels;
    }

    // Fração do teórico que a cópia atingiu, contando leitura + escrita (cada byte copiado passa 2 vezes).
    public static double? Efficiency(MemoriaBruta m)
    {
        var theory = TheoreticalMBps(m);
        var bw = m.Bandwidth;
        if (theory is not > 0 || bw == null || bw.Error != null || bw.CopyMBps <= 0) return null;
        return bw.CopyMBps * 2 / theory.Value;
    }

    // Velocidade em que o conjunto está rodando: a em uso (Windows 10+) ou, sem ela, a máxima do pente mais lento.
    public static int? EffectiveMhz(MemoriaBruta m)
    {
        int? running = RunningMhz(m);
        if (running.HasValue) return running;
        int? rated = null;
        foreach (var p in m.Modules)
            if (p.RatedMhz > 0 && (rated == null || p.RatedMhz < rated)) rated = p.RatedMhz;
        return rated;
    }

    // Em uso, corrigindo placas que informam a metade (o clock real da DDR em vez da taxa de transferência).
    public static int? RunningMhz(MemoriaBruta m)
    {
        int? running = null, rated = null;
        foreach (var p in m.Modules)
        {
            if (p.ConfiguredMhz > 0 && (running == null || p.ConfiguredMhz < running)) running = p.ConfiguredMhz;
            if (p.RatedMhz > 0 && (rated == null || p.RatedMhz < rated)) rated = p.RatedMhz;
        }
        if (running.HasValue && rated.HasValue && Math.Abs(running.Value * 2 - rated.Value) <= rated.Value * 0.05)
            return running * 2;
        return running;
    }
}
