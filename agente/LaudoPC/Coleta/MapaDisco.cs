using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using LaudoPC.Core;
using Microsoft.Win32.SafeHandles;

namespace LaudoPC.Coleta;

// Mapa do disco por amostragem: lê 300 trechos de 2 MB espalhados do começo ao fim do disco físico,
// sem cache do Windows (FILE_FLAG_NO_BUFFERING), e mede o tempo de cada um. Só leitura: nada é gravado.
// Ler o disco inteiro levaria horas num HD grande; a amostra acha regiões lentas ou com erro em segundos.
public static class MapaDisco
{
    public static MapaBruto Read(DiscoBruto disk, CancellationToken cancel, Action<int> progress, Registro log)
    {
        var m = new MapaBruto { Disk = disk };
        if (disk.SizeBytes < MapaBruto.RegionBytes * 4L) return m;

        using var handle = CreateFile(@"\\.\PhysicalDrive" + disk.Index, GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE,
            IntPtr.Zero, OPEN_EXISTING, FILE_FLAG_NO_BUFFERING, IntPtr.Zero);
        if (handle.IsInvalid)
        {
            log.Log($"Mapa disco {disk.Index}: não abriu ({new Win32Exception(Marshal.GetLastWin32Error()).Message})");
            return m;
        }

        // Memória alinhada à página: exigência da leitura sem cache.
        var buffer = VirtualAlloc(IntPtr.Zero, (UIntPtr)MapaBruto.RegionBytes, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE);
        if (buffer == IntPtr.Zero) return m;
        try
        {
            long span = disk.SizeBytes - MapaBruto.RegionBytes;
            long Offset(int i) => span * i / (MapaBruto.Regions - 1) / 4096 * 4096;
            bool ReadAt(int i, out int ms)
            {
                var sw = Stopwatch.StartNew();
                bool ok = SetFilePointerEx(handle, Offset(i), out _, 0)
                          && ReadFile(handle, buffer, MapaBruto.RegionBytes, out int read, IntPtr.Zero) && read == MapaBruto.RegionBytes;
                ms = (int)sw.ElapsedMilliseconds;
                if (!ok)
                {
                    int err = Marshal.GetLastWin32Error();
                    log.Log($"Mapa disco {disk.Index}: erro no trecho {i} (posição {Offset(i) / (1024 * 1024)} MB): {err} {new Win32Exception(err).Message}");
                }
                return ok;
            }

            for (int i = 0; i < MapaBruto.Regions && !cancel.IsCancellationRequested; i++)
            {
                bool ok = ReadAt(i, out int ms);
                m.Ms.Add(ms);
                m.Failed.Add(!ok);
                if (i % 10 == 0) progress?.Invoke(i);
            }

            // Trecho lento é relido duas vezes e fica o melhor tempo: setor fraco continua lento sempre;
            // um pico passageiro (SSD saindo da economia de energia, outro programa usando o disco) some.
            int median = Median(m);
            int retried = 0;
            for (int i = 0; i < m.Ms.Count && !cancel.IsCancellationRequested; i++)
            {
                if (m.Failed[i] || m.Ms[i] <= Math.Max(median * 3, 50)) continue;
                retried++;
                for (int t = 0; t < 2 && m.Ms[i] > Math.Max(median * 3, 50); t++)
                    if (ReadAt(i, out int again) && again < m.Ms[i]) m.Ms[i] = again;
            }
            if (retried > 0) log.Log($"Mapa disco {disk.Index}: {retried} trechos lentos relidos");
        }
        finally { VirtualFree(buffer, UIntPtr.Zero, MEM_RELEASE); }

        log.Log($"Mapa disco {disk.Index}: {m.Ms.Count} trechos, " +
                $"mediana {Median(m)} ms, máx {(m.Ms.Count > 0 ? m.Ms.Max() : 0)} ms, erros {m.Failed.FindAll(f => f).Count}");
        return m;
    }

    static int Median(MapaBruto m)
    {
        var l = m.Ms.FindAll(x => x.HasValue).ConvertAll(x => x.Value);
        l.Sort();
        return l.Count == 0 ? 0 : l[l.Count / 2];
    }

    const uint GENERIC_READ = 0x80000000, FILE_SHARE_READ = 1, FILE_SHARE_WRITE = 2, OPEN_EXISTING = 3, FILE_FLAG_NO_BUFFERING = 0x20000000;
    const uint MEM_COMMIT = 0x1000, MEM_RESERVE = 0x2000, MEM_RELEASE = 0x8000, PAGE_READWRITE = 0x04;

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool SetFilePointerEx(SafeFileHandle file, long distance, out long newPointer, uint moveMethod);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool ReadFile(SafeFileHandle file, IntPtr buffer, int toRead, out int read, IntPtr overlapped);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern IntPtr VirtualAlloc(IntPtr address, UIntPtr size, uint type, uint protect);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool VirtualFree(IntPtr address, UIntPtr size, uint type);
}
