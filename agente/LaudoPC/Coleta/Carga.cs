using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Management;
using System.Threading;
using LaudoPC.Core;

namespace LaudoPC.Coleta;

// Teste de carga: ocupa todos os núcleos do processador por alguns segundos e mede, a cada segundo,
// temperatura (zonas térmicas do Windows, quando existem) e velocidade do processador.
// Não instala driver: só usa o que o Windows já informa. Cancela na hora se o técnico pular a etapa.
public static class Carga
{
    public const int IdleSeconds = 3;

    public static CargaBruta Run(Registro log, CancellationToken cancel, int loadSeconds, Action<string> progress)
    {
        var result = new CargaBruta { Threads = Environment.ProcessorCount, LoadSeconds = loadSeconds, OnAc = OnAc(log) };
        var sensors = new Sensores(log);
        result.TempSource = sensors.TempSource;

        // Repouso: referência de temperatura antes do esforço.
        for (int s = 0; s < IdleSeconds && !cancel.IsCancellationRequested; s++)
        {
            result.Samples.Add(sensors.Sample(s, loaded: false));
            cancel.WaitHandle.WaitOne(1000);
        }

        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        var workers = Enumerable.Range(0, result.Threads).Select(_ =>
        {
            var t = new Thread(() => Burn(stop.Token)) { IsBackground = true, Priority = ThreadPriority.BelowNormal };
            t.Start();
            return t;
        }).ToList();
        log.Log($"Carga: {result.Threads} linhas por {loadSeconds}s; temperatura: {result.TempSource ?? "indisponível"}; tomada: {result.OnAc?.ToString() ?? "?"}");

        try
        {
            var clock = Stopwatch.StartNew();
            for (int s = 0; s < loadSeconds && !cancel.IsCancellationRequested; s++)
            {
                // Espera até o próximo segundo cheio (a leitura dos sensores leva alguns milissegundos).
                var wait = (s + 1) * 1000 - (int)clock.ElapsedMilliseconds;
                if (wait > 0) cancel.WaitHandle.WaitOne(wait);
                if (cancel.IsCancellationRequested) break;
                var sample = sensors.Sample(IdleSeconds + s, loaded: true);
                result.Samples.Add(sample);
                var temp = sample.TempC.HasValue ? $" · {Math.Round(sample.TempC.Value)} °C" : "";
                progress?.Invoke($"Processador no máximo: {loadSeconds - s - 1}s restantes{temp}");
            }
        }
        finally
        {
            stop.Cancel();
            foreach (var t in workers) t.Join(2000);
        }

        foreach (var s in result.Samples)
            log.Log($"Carga t={s.Second}{(s.Loaded ? "" : " (repouso)")}: temp={s.TempC?.ToString("0.0") ?? "-"} perf={s.PerfPct?.ToString("0") ?? "-"} limite={s.LimitPct?.ToString("0") ?? "-"} cpu={s.CpuPct?.ToString("0") ?? "-"}");
        return result;
    }

    // Conta de ponto flutuante sem fim, até mandar parar.
    static void Burn(CancellationToken stop)
    {
        double x = 1.0001;
        while (!stop.IsCancellationRequested)
            for (int i = 0; i < 100_000; i++)
                x = Math.Sqrt(x * x + 1.0) * 0.9999999 + Math.Sin(x) * 1e-9;
        GC.KeepAlive(x);
    }

    static bool? OnAc(Registro log)
    {
        var b = Wmi.Query(Wmi.Cimv2, "SELECT BatteryStatus FROM Win32_Battery", log).FirstOrDefault();
        if (b == null) return null; // computador de mesa
        var status = Wmi.Int(b, "BatteryStatus");
        return status.HasValue ? status is 2 or 3 or 6 or 7 or 8 or 9 or 11 : null;
    }

    // Velocidade e uso do processador pelos contadores de desempenho do Windows (dentro do programa: com o
    // processador no máximo, o serviço WMI fica lento demais). Temperatura pelo WMI, quando o computador informa;
    // se o WMI travar duas vezes, desiste da temperatura para não atrasar o teste.
    sealed class Sensores
    {
        readonly PerformanceCounter perf, limit, cpu;
        readonly List<Zona> zones = new();

        sealed class Zona
        {
            public PerformanceCounter Counter;
            public bool Tenths; // décimos de Kelvin
        }
        ManagementObjectSearcher temp;
        bool acpi; // MSAcpi_ThermalZoneTemperature (décimos de Kelvin)
        int tempFailures;
        readonly Registro log;
        public readonly string TempSource;

        public Sensores(Registro log)
        {
            this.log = log;
            // Nomes em inglês funcionam em Windows de qualquer idioma (.NET Framework). Windows 7 não tem os dois primeiros.
            perf = Counter("% Processor Performance");
            limit = Counter("% Performance Limit");
            cpu = Counter("% Processor Time");

            // Temperatura: 1) contadores "Thermal Zone Information" (rápidos, dentro do programa);
            // 2) ACPI pelo WMI, com no máximo 3 s (o WMI pode levar mais de um minuto na primeira consulta).
            ThermalCounters();
            if (zones.Count > 0 && ZoneTemp().HasValue) TempSource = "zona térmica do Windows";
            else
            {
                zones.Clear();
                var a = Searcher(Wmi.RootWmi, "SELECT InstanceName, CurrentTemperature FROM MSAcpi_ThermalZoneTemperature");
                var probe = System.Threading.Tasks.Task.Run(() => Kelvin(Read(a), true));
                if (probe.Wait(3000) && probe.Result.HasValue) { temp = a; acpi = true; TempSource = "ACPI"; }
                else if (!probe.IsCompleted) log.Log("Temperatura ACPI: WMI demorou demais, ignorada");
            }
        }

        void ThermalCounters()
        {
            try
            {
                var cat = new PerformanceCounterCategory("Thermal Zone Information");
                foreach (var inst in cat.GetInstanceNames())
                {
                    try { zones.Add(new Zona { Counter = new PerformanceCounter(cat.CategoryName, "High Precision Temperature", inst, true), Tenths = true }); }
                    catch
                    {
                        try { zones.Add(new Zona { Counter = new PerformanceCounter(cat.CategoryName, "Temperature", inst, true) }); } catch { }
                    }
                }
                log.Log($"Zonas térmicas: {zones.Count}");
            }
            catch (Exception ex) { log.Log($"Zonas térmicas indisponíveis: {ex.GetType().Name}: {ex.Message.Trim()}"); }
        }

        double? ZoneTemp()
        {
            double? max = null;
            foreach (var z in zones)
            {
                var k = Next(z.Counter);
                if (!(k > 0)) continue;
                var c = z.Tenths ? k.Value / 10.0 - 273.15 : k.Value - 273.15;
                if (c is > 5 and < 125 && (max == null || c > max)) max = c;
            }
            return max;
        }

        PerformanceCounter Counter(string name)
        {
            try
            {
                var c = new PerformanceCounter("Processor Information", name, "_Total", readOnly: true);
                c.NextValue(); // a primeira leitura sempre sai 0
                return c;
            }
            catch (Exception ex)
            {
                log.Log($"Contador \"{name}\" indisponível: {ex.GetType().Name}: {ex.Message.Trim()}");
                return null;
            }
        }

        static double? Next(PerformanceCounter c)
        {
            if (c == null) return null;
            try { return c.NextValue(); }
            catch { return null; }
        }

        static ManagementObjectSearcher Searcher(string ns, string wql) =>
            new(new ManagementScope(ns), new ObjectQuery(wql), new EnumerationOptions { Timeout = TimeSpan.FromSeconds(2), ReturnImmediately = true, Rewindable = false });

        ManagementObject[] Read(ManagementObjectSearcher s)
        {
            if (s == null) return new ManagementObject[0];
            try { return s.Get().Cast<ManagementObject>().ToArray(); }
            catch (Exception ex)
            {
                log.Log($"Sensor indisponível: {ex.GetType().Name}: {ex.Message.Trim()}");
                return null;
            }
        }

        // Maior temperatura entre as zonas, em °C; ignora valores sem sentido.
        static double? Kelvin(ManagementObject[] rows, bool acpi)
        {
            double? max = null;
            foreach (var r in rows ?? new ManagementObject[0])
            {
                double? c = null;
                if (acpi)
                {
                    var t = Wmi.Long(r, "CurrentTemperature");
                    if (t > 0) c = t.Value / 10.0 - 273.15;
                }
                else
                {
                    var hp = Wmi.Long(r, "HighPrecisionTemperature");
                    var t = Wmi.Long(r, "Temperature");
                    if (hp > 0) c = hp.Value / 10.0 - 273.15;
                    else if (t > 0) c = t.Value - 273.15;
                }
                if (c is > 5 and < 125 && (max == null || c > max)) max = c;
            }
            return max;
        }

        public AmostraCarga Sample(int second, bool loaded)
        {
            var s = new AmostraCarga
            {
                Second = second,
                Loaded = loaded,
                PerfPct = Next(perf),
                LimitPct = Next(limit),
                CpuPct = Next(cpu),
            };
            if (s.PerfPct <= 0) s.PerfPct = null;
            if (zones.Count > 0) s.TempC = ZoneTemp();
            else if (temp != null)
            {
                var rows = Read(temp);
                if (rows == null && ++tempFailures >= 2)
                {
                    log.Log("Temperatura: WMI lento demais durante a carga, leitura abandonada");
                    temp = null;
                }
                s.TempC = Kelvin(rows, acpi);
            }
            return s;
        }
    }
}
