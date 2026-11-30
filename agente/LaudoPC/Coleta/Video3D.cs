using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using LaudoPC.Core;

namespace LaudoPC.Coleta;

// Teste 3D da placa de vídeo: desenha uma cena 3D pesada (feita inteira num pixel shader: toro, esferas,
// luz, sombras e reflexo) com Direct3D 11 por alguns segundos, o mais rápido que a placa conseguir.
// Sem bibliotecas: chama o Direct3D direto pela tabela de funções COM (os índices abaixo seguem a ordem
// dos métodos em d3d11.h / dxgi.h). Em notebook com duas placas, usa a que tem mais memória dedicada.
public static class Video3D
{
    // ---------- Cena (HLSL, shader model 4) ----------

    const string Shader = @"
cbuffer C : register(b0) { float4 P; } // x = tempo, y = largura, z = altura

float4 VS(uint id : SV_VertexID) : SV_Position {
    float2 uv = float2((id << 1) & 2, id & 2);
    return float4(uv * float2(2, -2) + float2(-1, 1), 0, 1);
}

float2x2 rot(float a) { float c = cos(a), s = sin(a); return float2x2(c, -s, s, c); }

float sdTorus(float3 p, float2 t) { float2 q = float2(length(p.xz) - t.x, p.y); return length(q) - t.y; }

float2 scene(float3 p) {
    float t = P.x;
    float3 q = p - float3(0, 1.2, 0);
    q.xy = mul(rot(t * 0.7), q.xy);
    q.yz = mul(rot(t * 0.5), q.yz);
    float d = sdTorus(q, float2(1.1, 0.35)) + 0.04 * sin(10 * q.x + t * 3) * sin(10 * q.z);
    float2 res = float2(d, 1);
    [loop] for (int i = 0; i < 8; i++) {
        float a = t * 0.9 + i * 0.785;
        float3 c = float3(cos(a) * 2.4, 1.2 + sin(a * 2 + i) * 0.6, sin(a) * 2.4);
        float s = length(p - c) - 0.32;
        if (s < res.x) res = float2(s, 2 + i);
    }
    float g = p.y + 0.2;
    if (g < res.x) res = float2(g, 0);
    return res;
}

float3 normal(float3 p) {
    float2 e = float2(0.001, 0);
    return normalize(float3(scene(p + e.xyy).x - scene(p - e.xyy).x,
                            scene(p + e.yxy).x - scene(p - e.yxy).x,
                            scene(p + e.yyx).x - scene(p - e.yyx).x));
}

float shadow(float3 ro, float3 rd) {
    float r = 1, t = 0.05;
    [loop] for (int i = 0; i < 48; i++) {
        float h = scene(ro + rd * t).x;
        r = min(r, 10 * h / t);
        t += clamp(h, 0.02, 0.4);
        if (h < 0.001 || t > 12) break;
    }
    return saturate(r);
}

float3 color(float id, float3 p) {
    if (id < 0.5) { float c = fmod(floor(p.x) + floor(p.z) + 100, 2); return lerp(float3(0.85, 0.87, 0.9), float3(0.35, 0.4, 0.5), c); }
    if (id < 1.5) return float3(0.11, 0.22, 0.56);
    float k = id - 2;
    return 0.5 + 0.5 * cos(6.28 * (k / 8 + float3(0, 0.33, 0.67)));
}

float3 shade(float3 ro, float3 rd, out float3 hitP, out float3 n, out float hit) {
    float t = 0; float2 h = float2(0, -1); hit = 0;
    [loop] for (int i = 0; i < 160; i++) {
        h = scene(ro + rd * t);
        if (h.x < 0.0008) { hit = 1; break; }
        t += h.x;
        if (t > 30) break;
    }
    float3 sky = lerp(float3(0.75, 0.82, 0.95), float3(0.25, 0.4, 0.75), saturate(rd.y * 2));
    hitP = ro + rd * t; n = float3(0, 1, 0);
    if (hit < 0.5) return sky;
    n = normal(hitP);
    float3 l = normalize(float3(0.6, 0.9, -0.4));
    float dif = saturate(dot(n, l)) * shadow(hitP + n * 0.002, l);
    float spe = pow(saturate(dot(reflect(-l, n), -rd)), 32);
    float ao = 0;
    [loop] for (int j = 1; j <= 5; j++) { float s = 0.06 * j; ao += (s - scene(hitP + n * s).x) / exp2(j); }
    ao = saturate(1 - 3 * ao);
    float3 col = color(h.y, hitP) * (0.18 * ao + 0.9 * dif) + spe * 0.6;
    return lerp(col, sky, saturate(t / 30));
}

float4 PS(float4 pos : SV_Position) : SV_Target {
    float2 uv = (pos.xy - 0.5 * P.yz) / P.z; uv.y = -uv.y;
    float t = P.x * 0.25;
    float3 ro = float3(sin(t) * 6, 2.6, -cos(t) * 6);
    float3 fw = normalize(float3(0, 1, 0) - ro), rt = normalize(cross(float3(0, 1, 0), fw)), up = cross(fw, rt);
    float3 rd = normalize(uv.x * rt + uv.y * up + 1.6 * fw);
    float3 p, n; float hit;
    float3 col = shade(ro, rd, p, n, hit);
    if (hit > 0.5) { // um reflexo
        float3 p2, n2; float hit2;
        float3 r = shade(p + n * 0.01, reflect(rd, n), p2, n2, hit2);
        col = lerp(col, r, 0.25);
    }
    return float4(pow(saturate(col), 0.4545), 1);
}";

    // ---------- Teste ----------

    // Desenha na janela `hwnd` (w×h) até `seconds` ou até cancelar. `tick` recebe, a cada segundo,
    // segundos decorridos, quadros por segundo e temperatura (se houver).
    public static Video3DBruto Run(IntPtr hwnd, int w, int h, int seconds, CancellationToken cancel, Action<int, int, int?> tick, Registro log)
    {
        var r = new Video3DBruto { Width = w, Height = h };
        IntPtr factory = IntPtr.Zero, adapter = IntPtr.Zero, swap = IntPtr.Zero, device = IntPtr.Zero, ctx = IntPtr.Zero;
        IntPtr backBuffer = IntPtr.Zero, rtv = IntPtr.Zero, vs = IntPtr.Zero, ps = IntPtr.Zero, cb = IntPtr.Zero;
        Process smi = null;
        try
        {
            // Placa com mais memória dedicada (a offboard, em notebook com duas placas).
            var iidFactory = new Guid("770aae78-f26f-4dba-a829-253c83d1b387");
            Check(CreateDXGIFactory1(ref iidFactory, out factory), "DXGI");
            long best = -1;
            uint vendor = 0;
            for (uint i = 0; ; i++)
            {
                if (Vt<EnumAdapters1Fn>(factory, 12)(factory, i, out var a) < 0) break;
                Vt<GetDesc1Fn>(a, 10)(a, out var desc);
                bool software = (desc.Flags & 2) != 0 || desc.VendorId == 0x1414;
                long mem = desc.DedicatedVideoMemory.ToInt64();
                log.Log($"3D: adaptador {i}: {desc.Description} (vendor {desc.VendorId:X4}, {mem / 1048576} MB){(software ? " software" : "")}");
                if (!software && mem > best)
                {
                    if (adapter != IntPtr.Zero) Marshal.Release(adapter);
                    adapter = a; best = mem; r.Adapter = Fmt.CleanCpu(desc.Description); vendor = desc.VendorId;
                }
                else Marshal.Release(a);
            }
            if (adapter == IntPtr.Zero) throw new InvalidOperationException("nenhuma placa de vídeo com Direct3D");

            var sd = new DXGI_SWAP_CHAIN_DESC
            {
                Width = (uint)w, Height = (uint)h, Format = 28 /* R8G8B8A8_UNORM */, SampleCount = 1,
                BufferUsage = 0x20 /* RENDER_TARGET_OUTPUT */, BufferCount = 1, OutputWindow = hwnd, Windowed = 1,
            };
            var levels = new uint[] { 0xb000, 0xa100, 0xa000 }; // 11_0, 10_1, 10_0
            Check(D3D11CreateDeviceAndSwapChain(adapter, 0 /* UNKNOWN: placa escolhida */, IntPtr.Zero, 0, levels, (uint)levels.Length, 7,
                ref sd, out swap, out device, out var level, out ctx), "Direct3D 11");
            log.Log($"3D: {r.Adapter}, nível {level:X}, {w}x{h}");

            var iidTex = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
            Check(Vt<GetBufferFn>(swap, 9)(swap, 0, ref iidTex, out backBuffer), "GetBuffer");
            Check(Vt<CreateRtvFn>(device, 9)(device, backBuffer, IntPtr.Zero, out rtv), "CreateRenderTargetView");

            vs = CreateShader(device, 12, "VS", "vs_4_0");
            ps = CreateShader(device, 15, "PS", "ps_4_0");
            var bd = new D3D11_BUFFER_DESC { ByteWidth = 16, BindFlags = 4 /* CONSTANT_BUFFER */ };
            Check(Vt<CreateBufferFn>(device, 3)(device, ref bd, IntPtr.Zero, out cb), "CreateBuffer");

            if (vendor == 0x10DE) smi = NvidiaMonitor(log);

            var omSet = Vt<OMSetRenderTargetsFn>(ctx, 33);
            var viewport = Vt<RSSetViewportsFn>(ctx, 44);
            var topology = Vt<IASetPrimitiveTopologyFn>(ctx, 24);
            var vsSet = Vt<SetShaderFn>(ctx, 11);
            var psSet = Vt<SetShaderFn>(ctx, 9);
            var psCb = Vt<SetConstantBuffersFn>(ctx, 16);
            var update = Vt<UpdateSubresourceFn>(ctx, 48);
            var draw = Vt<DrawFn>(ctx, 13);
            var present = Vt<PresentFn>(swap, 8);
            var vp = new D3D11_VIEWPORT { Width = w, Height = h, MaxDepth = 1 };
            var rtvs = new[] { rtv };
            var cbs = new[] { cb };
            var data = new float[] { 0, w, h, 0 };

            var clock = Stopwatch.StartNew();
            int frames = 0, second = 0;
            while (!cancel.IsCancellationRequested && second < seconds)
            {
                data[0] = (float)clock.Elapsed.TotalSeconds;
                omSet(ctx, 1, rtvs, IntPtr.Zero);
                viewport(ctx, 1, ref vp);
                topology(ctx, 4 /* TRIANGLELIST */);
                vsSet(ctx, vs, IntPtr.Zero, 0);
                psSet(ctx, ps, IntPtr.Zero, 0);
                update(ctx, cb, 0, IntPtr.Zero, data, 0, 0);
                psCb(ctx, 0, 1, cbs);
                draw(ctx, 3, 0);
                int hr = present(swap, 0, 0);
                if (hr < 0)
                {
                    // DXGI_ERROR_DEVICE_REMOVED / RESET / HUNG: a placa parou de responder.
                    r.DeviceLost = true;
                    r.Error = $"a placa parou de responder (0x{hr:X8})";
                    log.Log("3D: " + r.Error);
                    break;
                }
                frames++;
                if (clock.ElapsedMilliseconds >= (second + 1) * 1000L)
                {
                    second++;
                    int? temp = smiTemp;
                    r.Fps.Add(frames);
                    r.TempC.Add(temp);
                    tick?.Invoke(second, frames, temp);
                    frames = 0;
                }
            }
            r.Seconds = second;
            log.Log($"3D: {second}s, quadros/s: {string.Join(" ", r.Fps)}; temperatura: {string.Join(" ", r.TempC)}");
            // O driver pode travar e se recuperar sozinho (a tela pisca) sem o Direct3D acusar: o Windows registra.
            long sinceStart = (long)clock.Elapsed.TotalMilliseconds + 5000;
            r.DriverResets = Eventos.Read($"*[System[Provider[@Name='Display'] and EventID=4101 and TimeCreated[timediff(@SystemTime) <= {sinceStart}]]]", log).Count;
        }
        catch (Exception ex)
        {
            r.Error ??= ex.Message;
            log.Error("teste 3D", ex);
        }
        finally
        {
            try { smi?.Kill(); } catch { }
            foreach (var p in new[] { cb, ps, vs, rtv, backBuffer, ctx, swap, device, adapter, factory })
                if (p != IntPtr.Zero) Marshal.Release(p);
        }
        return r;
    }

    static void Check(int hr, string what)
    {
        if (hr < 0) throw new InvalidOperationException($"{what} falhou (0x{hr:X8})");
    }

    static IntPtr CreateShader(IntPtr device, int slot, string entry, string target)
    {
        var src = Encoding.ASCII.GetBytes(Shader);
        int hr;
        IntPtr code, errors;
        try { hr = D3DCompile(src, (IntPtr)src.Length, "cena", IntPtr.Zero, IntPtr.Zero, entry, target, 1 << 15 /* otimização máxima */, 0, out code, out errors); }
        catch (DllNotFoundException) { throw new InvalidOperationException("este Windows não tem o compilador de shaders (d3dcompiler_47)"); }
        if (hr < 0)
        {
            var msg = errors != IntPtr.Zero ? Marshal.PtrToStringAnsi(Vt<BlobPtrFn>(errors, 3)(errors)) : "";
            if (errors != IntPtr.Zero) Marshal.Release(errors);
            throw new InvalidOperationException($"shader {entry} não compilou: {msg}");
        }
        if (errors != IntPtr.Zero) Marshal.Release(errors);
        try
        {
            var ptr = Vt<BlobPtrFn>(code, 3)(code);
            var size = Vt<BlobSizeFn>(code, 4)(code);
            Check(Vt<CreateShaderFn>(device, slot)(device, ptr, size, IntPtr.Zero, out var shader), "shader " + entry);
            return shader;
        }
        finally { Marshal.Release(code); }
    }

    // ---------- Temperatura NVIDIA durante o teste (nvidia-smi a cada segundo) ----------

    static volatile object smiTempBox;
    static int? smiTemp => smiTempBox as int?;

    static Process NvidiaMonitor(Registro log)
    {
        smiTempBox = null;
        var exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "nvidia-smi.exe");
        if (!File.Exists(exe)) exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"NVIDIA Corporation\NVSMI\nvidia-smi.exe");
        if (!File.Exists(exe)) return null;
        try
        {
            var p = new Process
            {
                StartInfo = new ProcessStartInfo(exe, "--query-gpu=temperature.gpu --format=csv,noheader,nounits -lms 1000")
                {
                    UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true,
                },
            };
            p.OutputDataReceived += (_, e) =>
            {
                if (int.TryParse(e.Data?.Split(',')[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var t) && t is > 0 and < 125)
                    smiTempBox = t;
            };
            p.Start();
            p.BeginOutputReadLine();
            return p;
        }
        catch (Exception ex) { log.Error("nvidia-smi", ex); return null; }
    }

    // ---------- Interop ----------

    static T Vt<T>(IntPtr obj, int index) where T : class =>
        Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(obj), index * IntPtr.Size));

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DXGI_ADAPTER_DESC1
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
        public uint VendorId, DeviceId, SubSysId, Revision;
        public IntPtr DedicatedVideoMemory, DedicatedSystemMemory, SharedSystemMemory;
        public uint LuidLow;
        public int LuidHigh;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct DXGI_SWAP_CHAIN_DESC
    {
        public uint Width, Height, RefreshNum, RefreshDen, Format, ScanlineOrdering, Scaling; // DXGI_MODE_DESC
        public uint SampleCount, SampleQuality;
        public uint BufferUsage, BufferCount;
        public IntPtr OutputWindow;
        public int Windowed;
        public uint SwapEffect, Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct D3D11_BUFFER_DESC { public uint ByteWidth, Usage, BindFlags, CPUAccessFlags, MiscFlags, StructureByteStride; }

    [StructLayout(LayoutKind.Sequential)]
    struct D3D11_VIEWPORT { public float TopLeftX, TopLeftY, Width, Height, MinDepth, MaxDepth; }

    [DllImport("dxgi.dll")] static extern int CreateDXGIFactory1(ref Guid riid, out IntPtr factory);

    [DllImport("d3d11.dll")]
    static extern int D3D11CreateDeviceAndSwapChain(IntPtr adapter, int driverType, IntPtr software, uint flags, uint[] levels, uint numLevels,
        uint sdkVersion, ref DXGI_SWAP_CHAIN_DESC desc, out IntPtr swapChain, out IntPtr device, out uint level, out IntPtr context);

    [DllImport("d3dcompiler_47.dll", CharSet = CharSet.Ansi)]
    static extern int D3DCompile(byte[] src, IntPtr size, string name, IntPtr defines, IntPtr include, string entry, string target,
        uint flags1, uint flags2, out IntPtr code, out IntPtr errors);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int EnumAdapters1Fn(IntPtr self, uint index, out IntPtr adapter);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int GetDesc1Fn(IntPtr self, out DXGI_ADAPTER_DESC1 desc);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int GetBufferFn(IntPtr self, uint buffer, ref Guid riid, out IntPtr surface);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int PresentFn(IntPtr self, uint syncInterval, uint flags);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int CreateRtvFn(IntPtr self, IntPtr resource, IntPtr desc, out IntPtr view);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int CreateShaderFn(IntPtr self, IntPtr code, IntPtr length, IntPtr linkage, out IntPtr shader);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int CreateBufferFn(IntPtr self, ref D3D11_BUFFER_DESC desc, IntPtr init, out IntPtr buffer);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void OMSetRenderTargetsFn(IntPtr self, uint num, IntPtr[] views, IntPtr depth);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void RSSetViewportsFn(IntPtr self, uint num, ref D3D11_VIEWPORT vp);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void IASetPrimitiveTopologyFn(IntPtr self, uint topology);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void SetShaderFn(IntPtr self, IntPtr shader, IntPtr classInstances, uint num);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void SetConstantBuffersFn(IntPtr self, uint start, uint num, IntPtr[] buffers);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void UpdateSubresourceFn(IntPtr self, IntPtr resource, uint sub, IntPtr box, float[] data, uint rowPitch, uint depthPitch);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void DrawFn(IntPtr self, uint count, uint start);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate IntPtr BlobPtrFn(IntPtr self);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate IntPtr BlobSizeFn(IntPtr self);
}
