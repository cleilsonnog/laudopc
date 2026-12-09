using System;
using System.Collections.Generic;

namespace LaudoPC.Core;

// Leituras brutas do computador. A coleta (pasta Coleta, só Windows) preenche estas classes;
// as regras (Regras.cs) transformam em verificações do laudo. Assim as regras podem ser testadas fora do Windows.

public enum DiskMedia { Desconhecido, HD, SSD }

public sealed class DiscoBruto
{
    public int Index;
    public string Model;
    public string Serial;
    public long SizeBytes;
    public DiskMedia Media;
    public string Bus;                  // SATA, NVMe, IDE, SCSI, SAS, RAID...
    public List<string> Letters = new(); // C:, D:...
    public bool HasSystem;              // tem a partição do Windows

    // Saúde. null = o disco não informou.
    public bool SmartRead;              // conseguiu ler algum dado de saúde
    public bool? PredictFailure;        // o próprio disco avisa falha iminente (SMART)
    public string WindowsHealth;        // Healthy, Warning, Unhealthy (Windows 8+)
    public long? Reallocated;           // atributo 5
    public long? Pending;               // atributo 197
    public long? Uncorrectable;         // atributo 198
    public long? PowerOnHours;          // atributo 9 ou contador do Windows
    public int? TemperatureC;
    public int? WearPercent;            // % da vida útil do SSD já usada
    public long? ReadErrorsUncorrected; // contador do Windows 8+

    public string Describe()
    {
        var kind = Media switch
        {
            DiskMedia.SSD => "SSD",
            DiskMedia.HD => "HD",
            _ => "Disco",
        };
        var size = SizeBytes > 0 ? " " + Fmt.Capacity(SizeBytes) : "";
        var model = string.IsNullOrEmpty(Model) ? "" : " " + Model;
        // Sem "(NVMe)" quando o modelo já diz NVMe.
        var bus = string.IsNullOrEmpty(Bus) || model.IndexOf(Bus, StringComparison.OrdinalIgnoreCase) >= 0 ? "" : $" ({Bus})";
        return kind + size + model + bus;
    }
}

public sealed class VolumeBruto
{
    public string Letter;      // "C:"
    public string Label;
    public long TotalBytes;
    public long FreeBytes;
    public bool IsSystem;
}

public sealed class PenteBruto
{
    public long CapacityBytes;
    public int? SpeedMhz;      // para mostrar: a em uso, ou a máxima quando o Windows não informa a em uso
    public int? RatedMhz;      // máxima que o pente suporta (Win32_PhysicalMemory.Speed)
    public int? ConfiguredMhz; // em uso agora (ConfiguredClockSpeed, só Windows 10+)
    public string Type;        // DDR3, DDR4...
    public string Manufacturer;
    public string PartNumber;
    public string Slot;
}

// Medição da velocidade da memória (cópia de blocos grandes em várias threads).
public sealed class VelocidadeMemoria
{
    public double CopyMBps;    // megabytes copiados por segundo (cada byte copiado = 1 leitura + 1 escrita)
    public int Threads;
    public int BlockMb;        // memória usada no teste (origem + destino, todas as threads)
    public double Seconds;
    public string Error;       // não mediu (pouca memória livre, falta de memória, cancelado)
}

public sealed class MemoriaBruta
{
    public VelocidadeMemoria Bandwidth; // null = não medida
    public List<PenteBruto> Modules = new();
    public int? Slots;
    public long? VisibleMb;    // o que o Windows enxerga (pode ser menos que o instalado)
    public long? FreeMb;
}

public sealed class BateriaBruta
{
    public bool Present;
    public string Name;
    public string Chemistry;
    public long? DesignMwh;
    public long? FullMwh;
    public int? Cycles;
    public int? ChargePercent;
    public bool? OnAc;
}

// Teste de carga: uma amostra por segundo, antes (repouso) e durante o esforço do processador.
public sealed class AmostraCarga
{
    public int Second;
    public bool Loaded;       // false = repouso antes do teste
    public double? TempC;     // maior temperatura entre as zonas térmicas
    public double? PerfPct;   // desempenho do processador (% da frequência nominal; passa de 100 com turbo)
    public double? LimitPct;  // limite de desempenho imposto (100 = sem limite)
    public double? CpuPct;    // uso do processador
}

public sealed class CargaBruta
{
    public int Threads;
    public int LoadSeconds;
    public string TempSource; // de onde veio a temperatura (null = nenhuma)
    public bool? OnAc;        // notebook na tomada (null = sem bateria / desconhecido)
    public readonly List<AmostraCarga> Samples = new();
}

// Mapa do disco: tempo de leitura de trechos espalhados do começo ao fim (null = erro de leitura).
public sealed class MapaBruto
{
    public const int Regions = 300;           // cabe no limite de 300 caracteres de um detalhe do laudo
    public const int RegionBytes = 2 * 1024 * 1024;
    public DiscoBruto Disk;
    public readonly List<int?> Ms = new();    // um por trecho lido, na ordem do disco
    public readonly List<bool> Failed = new(); // erro de leitura no trecho
}

public sealed class PlacaVideo
{
    public string Name;
    public bool Dedicated;     // offboard (NVIDIA, AMD Radeon RX/Pro, Intel Arc)
    public bool NoDriver;      // "Adaptador de Vídeo Básico da Microsoft": driver não instalado
    public int? DriverError;   // código do Gerenciador de Dispositivos (0 = ok, 22 = desativada)
    public long? MemoryBytes;
    public string DriverVersion;
    public DateTime? DriverDate;
    public int? TempC;         // só NVIDIA (nvidia-smi)
    public int? UsagePct;
    public int? FanPct;
}

public sealed class VideoBruto
{
    public readonly List<PlacaVideo> Cards = new();
    public int Days = 30;
    public int DriverResets;   // "o driver de vídeo parou de responder e se recuperou" (Display 4101)
    public int VendorErrors;   // erros dos drivers NVIDIA (nvlddmkm) e AMD (amdkmdag/amdwddmg)
    public DateTime? LastReset;
}

// Teste 3D da placa de vídeo: uma amostra por segundo enquanto a cena é desenhada.
public sealed class Video3DBruto
{
    public string Adapter;          // placa usada no teste
    public int Width, Height;
    public int Seconds;             // quanto tempo desenhou
    public readonly List<int> Fps = new();
    public readonly List<int?> TempC = new(); // só NVIDIA
    public bool DeviceLost;         // a placa parou de responder no meio do teste
    public string Error;            // não conseguiu iniciar (sem Direct3D 11, sem compilador de shader...)
    public int DriverResets;        // "driver de vídeo parou de responder" durante o teste
    public bool? Artifacts;         // o técnico viu falhas na imagem (null = não respondeu)
}

public sealed class AdaptadorRede
{
    public string Name;        // "Intel(R) Wi-Fi 6 AX201 160MHz"
    public bool Wireless;      // Wi-Fi (senão, cabo)
    public bool Connected;
    public bool Disabled;      // desativada no Windows
    public int? DriverError;   // código do Gerenciador de Dispositivos (0 = ok)
    public long? LinkMbps;
    public int? SignalPct;     // Wi-Fi conectado
    public string Ssid;
}

public sealed class RedeBruta
{
    public readonly List<AdaptadorRede> Adapters = new();
    public bool? Internet;     // null = não testado
    public int? LatencyMs;
}

public sealed class TelaAzul
{
    public DateTime When;
    public uint Code;
}

public sealed class EventosBrutos
{
    public int Days = 30;            // período realmente coberto pelo registro do Windows
    public List<TelaAzul> BlueScreens = new();
    public int UnexpectedShutdowns;  // Kernel-Power 41 sem tela azul
    public DateTime? LastUnexpected;
    public int DiskBadBlocks;        // disk 7
    public int DiskPagingErrors;     // disk 51
    public int DiskControllerErrors; // disk 11
    public int DiskRetries;          // disk 153 e storahci/stornvme 129
    public int NtfsErrors;           // Ntfs 55
    public int WheaFatal;            // erro de hardware não corrigido
    public int WheaCorrected;        // erro de hardware corrigido
}
