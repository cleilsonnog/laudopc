using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using LaudoPC.Core;

namespace LaudoPC.Coleta;

// Placas de rede físicas (Win32_NetworkAdapter), sinal do Wi-Fi (API nativa wlanapi, que não depende do idioma
// como o "netsh") e acesso à internet pelo mesmo endereço que o Windows usa para testar a conexão.
public static class Rede
{
    const string TestUrl = "http://www.msftconnecttest.com/connecttest.txt";
    const string TestBody = "Microsoft Connect Test";

    public static RedeBruta Collect(Registro log)
    {
        var r = new RedeBruta();
        var wifi = WifiStatus(log);

        foreach (var o in Wmi.Query(Wmi.Cimv2,
                     "SELECT Name, PNPDeviceID, AdapterTypeId, NetConnectionStatus, NetEnabled, ConfigManagerErrorCode, Speed, GUID FROM Win32_NetworkAdapter WHERE PhysicalAdapter = TRUE", log))
        {
            var pnp = Wmi.Str(o, "PNPDeviceID") ?? "";
            var name = Fmt.Clean(Wmi.Str(o, "Name")) ?? "Placa de rede";
            // Fora: adaptadores de software, Bluetooth e USB (celular roteando, modem).
            if (pnp.StartsWith("ROOT\\", StringComparison.OrdinalIgnoreCase) || pnp.StartsWith("SWD\\", StringComparison.OrdinalIgnoreCase)
                || pnp.StartsWith("BTH", StringComparison.OrdinalIgnoreCase) || pnp.StartsWith("USB\\", StringComparison.OrdinalIgnoreCase)
                || name.IndexOf("Bluetooth", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("Virtual", StringComparison.OrdinalIgnoreCase) >= 0)
                continue;

            var guid = Wmi.Str(o, "GUID");
            int? type = Wmi.Int(o, "AdapterTypeId");
            bool wireless = type == 9 || (guid != null && wifi.ContainsKey(guid.ToUpperInvariant()))
                            || name.IndexOf("Wi-Fi", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("Wireless", StringComparison.OrdinalIgnoreCase) >= 0
                            || name.IndexOf("WLAN", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("802.11", StringComparison.OrdinalIgnoreCase) >= 0;
            var status = Wmi.Int(o, "NetConnectionStatus"); // 2 conectada, 7 sem cabo/sem rede, 0 ou 5 desativada
            var a = new AdaptadorRede
            {
                Name = name,
                Wireless = wireless,
                Connected = status == 2,
                DriverError = Wmi.Int(o, "ConfigManagerErrorCode"),
            };
            // NetEnabled vem "false" também para placa só desconectada: não serve para saber se está desativada.
            a.Disabled = a.DriverError == 22 || status is 0 or 5;
            var speed = Wmi.Long(o, "Speed");
            if (a.Connected && speed > 0 && speed < 1_000_000_000_000) a.LinkMbps = speed / 1_000_000;
            if (guid != null && wifi.TryGetValue(guid.ToUpperInvariant(), out var w))
            {
                a.SignalPct = w.Signal;
                a.Ssid = w.Ssid;
                if (w.RxKbps > 0) a.LinkMbps = w.RxKbps / 1000;
            }
            r.Adapters.Add(a);
            log.Log($"Rede: {name} wifi={wireless} conectado={a.Connected} desativado={a.Disabled} erro={a.DriverError} {a.LinkMbps} Mb/s sinal={a.SignalPct}");
        }

        if (r.Adapters.Any(a => a.Connected)) TestInternet(r, log);
        return r;
    }

    static void TestInternet(RedeBruta r, Registro log)
    {
        int? best = null;
        string error = null;
        for (int i = 0; i < 3; i++)
        {
            try
            {
                var req = (HttpWebRequest)WebRequest.Create(TestUrl);
                req.Timeout = req.ReadWriteTimeout = 5000;
                req.AllowAutoRedirect = false; // rede com página de login devolve redirecionamento
                req.CachePolicy = new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
                var sw = Stopwatch.StartNew();
                using var res = (HttpWebResponse)req.GetResponse();
                using var reader = new StreamReader(res.GetResponseStream(), Encoding.ASCII);
                var body = reader.ReadToEnd();
                var ms = (int)sw.ElapsedMilliseconds;
                if (res.StatusCode == HttpStatusCode.OK && body.StartsWith(TestBody))
                {
                    if (best == null || ms < best) best = ms;
                }
                else error = $"resposta inesperada ({(int)res.StatusCode})";
            }
            catch (Exception ex) { error = ex.Message; }
        }
        r.Internet = best.HasValue;
        r.LatencyMs = best;
        log.Log(best.HasValue ? $"Internet: ok, {best} ms" : $"Internet: falhou ({error})");
    }

    // ---------- Wi-Fi (wlanapi.dll) ----------

    sealed class WifiInfo
    {
        public int Signal;
        public string Ssid;
        public long RxKbps;
    }

    // Interfaces Wi-Fi conectadas, por GUID ("{...}" em maiúsculas). Vazio se não há Wi-Fi ou o serviço está parado.
    static Dictionary<string, WifiInfo> WifiStatus(Registro log)
    {
        var result = new Dictionary<string, WifiInfo>();
        IntPtr handle = IntPtr.Zero, list = IntPtr.Zero;
        try
        {
            if (WlanOpenHandle(2, IntPtr.Zero, out _, out handle) != 0) return result;
            if (WlanEnumInterfaces(handle, IntPtr.Zero, out list) != 0) return result;
            int count = Marshal.ReadInt32(list, 0);
            for (int i = 0; i < count; i++)
            {
                var item = list + 8 + i * 532; // WLAN_INTERFACE_INFO: GUID(16) + descrição(512) + estado(4)
                var guidBytes = new byte[16];
                Marshal.Copy(item, guidBytes, 0, 16);
                var guid = new Guid(guidBytes);
                int state = Marshal.ReadInt32(item, 528);
                if (state != 1) continue; // 1 = conectado
                if (WlanQueryInterface(handle, ref guid, 7, IntPtr.Zero, out _, out var data, IntPtr.Zero) != 0) continue;
                try
                {
                    // WLAN_CONNECTION_ATTRIBUTES: SSID em 520 (tamanho) e 524 (bytes); sinal em 576; recepção (kbps) em 580.
                    int ssidLen = Math.Min(32, Marshal.ReadInt32(data, 520));
                    var ssid = new byte[ssidLen];
                    Marshal.Copy(data + 524, ssid, 0, ssidLen);
                    result["{" + guid.ToString().ToUpperInvariant() + "}"] = new WifiInfo
                    {
                        Ssid = Encoding.UTF8.GetString(ssid),
                        Signal = Marshal.ReadInt32(data, 576),
                        RxKbps = (uint)Marshal.ReadInt32(data, 580),
                    };
                }
                finally { WlanFreeMemory(data); }
            }
        }
        catch (Exception ex) { log.Error("Wi-Fi", ex); } // sem wlanapi.dll (Windows Server, serviço desativado)
        finally
        {
            if (list != IntPtr.Zero) WlanFreeMemory(list);
            if (handle != IntPtr.Zero) WlanCloseHandle(handle, IntPtr.Zero);
        }
        return result;
    }

    [DllImport("wlanapi.dll")] static extern uint WlanOpenHandle(uint clientVersion, IntPtr reserved, out uint negotiatedVersion, out IntPtr handle);
    [DllImport("wlanapi.dll")] static extern uint WlanCloseHandle(IntPtr handle, IntPtr reserved);
    [DllImport("wlanapi.dll")] static extern uint WlanEnumInterfaces(IntPtr handle, IntPtr reserved, out IntPtr list);
    [DllImport("wlanapi.dll")] static extern uint WlanQueryInterface(IntPtr handle, ref Guid iface, int opCode, IntPtr reserved, out int dataSize, out IntPtr data, IntPtr valueType);
    [DllImport("wlanapi.dll")] static extern void WlanFreeMemory(IntPtr memory);
}
