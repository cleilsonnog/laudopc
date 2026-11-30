using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace LaudoPC.Core;

// Gerador de QR code (ISO/IEC 18004), modo byte, para o link do laudo. Sem dependências, para o
// programa continuar sendo um .exe só. Baseado no algoritmo de referência de Project Nayuki (licença MIT).
public sealed class QrCode
{
    public enum Ecc { L = 0, M = 1, Q = 2, H = 3 }

    public readonly int Version;
    public readonly int Size;
    public readonly Ecc ErrorCorrection;
    public int Mask { get; private set; }
    readonly bool[,] modules;    // [y, x], true = escuro
    readonly bool[,] isFunction;

    public bool this[int x, int y] => x >= 0 && y >= 0 && x < Size && y < Size && modules[y, x];

    // Texto em UTF-8, menor versão que cabe no nível de correção pedido (sobe o nível se couber na mesma versão).
    // mask: -1 escolhe a melhor máscara automaticamente.
    public static QrCode Encode(string text, Ecc ecc = Ecc.M, int mask = -1)
    {
        var data = Encoding.UTF8.GetBytes(text ?? "");
        int version = 1, usedBits = 0;
        for (; ; version++)
        {
            if (version > 40) throw new ArgumentException("Texto grande demais para um QR code.");
            usedBits = 4 + CountBits(version) + data.Length * 8;
            if (usedBits <= NumDataCodewords(version, ecc) * 8) break;
        }
        foreach (var better in new[] { Ecc.M, Ecc.Q, Ecc.H })
            if (better > ecc && usedBits <= NumDataCodewords(version, better) * 8) ecc = better;

        var bits = new List<bool>();
        void Append(int value, int len) { for (int i = len - 1; i >= 0; i--) bits.Add(((value >> i) & 1) != 0); }
        Append(0x4, 4); // modo byte
        Append(data.Length, CountBits(version));
        foreach (var b in data) Append(b, 8);
        int capacity = NumDataCodewords(version, ecc) * 8;
        Append(0, Math.Min(4, capacity - bits.Count));
        Append(0, (8 - bits.Count % 8) % 8);
        for (int pad = 0xEC; bits.Count < capacity; pad ^= 0xEC ^ 0x11) Append(pad, 8);

        var codewords = new byte[bits.Count / 8];
        for (int i = 0; i < bits.Count; i++) if (bits[i]) codewords[i >> 3] |= (byte)(1 << (7 - (i & 7)));
        return new QrCode(version, ecc, codewords, mask);
    }

    static int CountBits(int version) => version <= 9 ? 8 : 16;

    QrCode(int version, Ecc ecc, byte[] dataCodewords, int mask)
    {
        Version = version;
        Size = version * 4 + 17;
        ErrorCorrection = ecc;
        modules = new bool[Size, Size];
        isFunction = new bool[Size, Size];

        DrawFunctionPatterns();
        DrawCodewords(AddEccAndInterleave(dataCodewords));

        if (mask < 0)
        {
            int best = int.MaxValue;
            for (int i = 0; i < 8; i++)
            {
                ApplyMask(i);
                DrawFormatBits(i);
                int penalty = Penalty();
                if (penalty < best) { mask = i; best = penalty; }
                ApplyMask(i); // desfaz (XOR)
            }
        }
        Mask = mask;
        ApplyMask(mask);
        DrawFormatBits(mask);
    }

    // ---------- Padrões fixos ----------

    void SetFunction(int x, int y, bool dark)
    {
        modules[y, x] = dark;
        isFunction[y, x] = true;
    }

    void DrawFunctionPatterns()
    {
        for (int i = 0; i < Size; i++)
        {
            SetFunction(6, i, i % 2 == 0);
            SetFunction(i, 6, i % 2 == 0);
        }
        DrawFinder(3, 3);
        DrawFinder(Size - 4, 3);
        DrawFinder(3, Size - 4);

        var pos = AlignmentPositions();
        int n = pos.Length;
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
                if (!(i == 0 && j == 0 || i == 0 && j == n - 1 || i == n - 1 && j == 0))
                    DrawAlignment(pos[i], pos[j]);

        DrawFormatBits(0); // reserva a área; o valor certo entra depois da máscara
        DrawVersion();
    }

    void DrawFinder(int x, int y)
    {
        for (int dy = -4; dy <= 4; dy++)
            for (int dx = -4; dx <= 4; dx++)
            {
                int dist = Math.Max(Math.Abs(dx), Math.Abs(dy));
                int xx = x + dx, yy = y + dy;
                if (xx >= 0 && xx < Size && yy >= 0 && yy < Size) SetFunction(xx, yy, dist != 2 && dist != 4);
            }
    }

    void DrawAlignment(int x, int y)
    {
        for (int dy = -2; dy <= 2; dy++)
            for (int dx = -2; dx <= 2; dx++)
                SetFunction(x + dx, y + dy, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1);
    }

    int[] AlignmentPositions()
    {
        if (Version == 1) return new int[0];
        int numAlign = Version / 7 + 2;
        int step = (Version * 8 + numAlign * 3 + 5) / (numAlign * 4 - 4) * 2;
        var result = new List<int> { 6 };
        for (int pos = Size - 7; result.Count < numAlign; pos -= step) result.Insert(1, pos);
        return result.ToArray();
    }

    static readonly int[] FormatEccBits = { 1, 0, 3, 2 }; // L, M, Q, H

    void DrawFormatBits(int mask)
    {
        int data = FormatEccBits[(int)ErrorCorrection] << 3 | mask;
        int rem = data;
        for (int i = 0; i < 10; i++) rem = (rem << 1) ^ ((rem >> 9) * 0x537);
        int bits = (data << 10 | rem) ^ 0x5412;
        bool Bit(int i) => ((bits >> i) & 1) != 0;

        for (int i = 0; i <= 5; i++) SetFunction(8, i, Bit(i));
        SetFunction(8, 7, Bit(6));
        SetFunction(8, 8, Bit(7));
        SetFunction(7, 8, Bit(8));
        for (int i = 9; i < 15; i++) SetFunction(14 - i, 8, Bit(i));

        for (int i = 0; i < 8; i++) SetFunction(Size - 1 - i, 8, Bit(i));
        for (int i = 8; i < 15; i++) SetFunction(8, Size - 15 + i, Bit(i));
        SetFunction(8, Size - 8, true); // módulo escuro fixo
    }

    void DrawVersion()
    {
        if (Version < 7) return;
        int rem = Version;
        for (int i = 0; i < 12; i++) rem = (rem << 1) ^ ((rem >> 11) * 0x1F25);
        int bits = Version << 12 | rem;
        for (int i = 0; i < 18; i++)
        {
            bool bit = ((bits >> i) & 1) != 0;
            int a = Size - 11 + i % 3, b = i / 3;
            SetFunction(a, b, bit);
            SetFunction(b, a, bit);
        }
    }

    // ---------- Dados e correção de erros (Reed-Solomon) ----------

    byte[] AddEccAndInterleave(byte[] data)
    {
        int numBlocks = NumEccBlocks[(int)ErrorCorrection, Version];
        int blockEccLen = EccPerBlock[(int)ErrorCorrection, Version];
        int rawCodewords = NumRawDataModules(Version) / 8;
        int numShortBlocks = numBlocks - rawCodewords % numBlocks;
        int shortBlockLen = rawCodewords / numBlocks;

        var divisor = RsDivisor(blockEccLen);
        var blocks = new List<byte[]>();
        for (int i = 0, k = 0; i < numBlocks; i++)
        {
            int len = shortBlockLen - blockEccLen + (i < numShortBlocks ? 0 : 1);
            var dat = new byte[len];
            Array.Copy(data, k, dat, 0, len);
            k += len;
            var ecc = RsRemainder(dat, divisor);
            var block = new byte[shortBlockLen + 1];
            Array.Copy(dat, 0, block, 0, len);
            // Bloco curto: posição vazia antes da correção, pulada no entrelaçamento.
            Array.Copy(ecc, 0, block, len + (i < numShortBlocks ? 1 : 0), ecc.Length);
            blocks.Add(block);
        }

        var result = new List<byte>(rawCodewords);
        for (int i = 0; i < blocks[0].Length; i++)
            for (int j = 0; j < blocks.Count; j++)
                if (i != shortBlockLen - blockEccLen || j >= numShortBlocks) result.Add(blocks[j][i]);
        return result.ToArray();
    }

    static byte[] RsDivisor(int degree)
    {
        var result = new byte[degree];
        result[degree - 1] = 1;
        int root = 1;
        for (int i = 0; i < degree; i++)
        {
            for (int j = 0; j < degree; j++)
            {
                result[j] = RsMultiply(result[j], root);
                if (j + 1 < degree) result[j] ^= result[j + 1];
            }
            root = RsMultiply(root, 0x02);
        }
        return result;
    }

    static byte[] RsRemainder(byte[] data, byte[] divisor)
    {
        var result = new byte[divisor.Length];
        foreach (var b in data)
        {
            int factor = b ^ result[0];
            Array.Copy(result, 1, result, 0, result.Length - 1);
            result[result.Length - 1] = 0;
            for (int i = 0; i < result.Length; i++) result[i] ^= RsMultiply(divisor[i], factor);
        }
        return result;
    }

    static byte RsMultiply(int x, int y)
    {
        int z = 0;
        for (int i = 7; i >= 0; i--)
        {
            z = (z << 1) ^ ((z >> 7) * 0x11D);
            z ^= ((y >> i) & 1) * x;
        }
        return (byte)z;
    }

    void DrawCodewords(byte[] data)
    {
        int i = 0;
        for (int right = Size - 1; right >= 1; right -= 2)
        {
            if (right == 6) right = 5;
            for (int vert = 0; vert < Size; vert++)
                for (int j = 0; j < 2; j++)
                {
                    int x = right - j;
                    bool upward = ((right + 1) & 2) == 0;
                    int y = upward ? Size - 1 - vert : vert;
                    if (!isFunction[y, x] && i < data.Length * 8)
                    {
                        modules[y, x] = ((data[i >> 3] >> (7 - (i & 7))) & 1) != 0;
                        i++;
                    }
                }
        }
    }

    void ApplyMask(int mask)
    {
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                bool invert = mask switch
                {
                    0 => (x + y) % 2 == 0,
                    1 => y % 2 == 0,
                    2 => x % 3 == 0,
                    3 => (x + y) % 3 == 0,
                    4 => (x / 3 + y / 2) % 2 == 0,
                    5 => x * y % 2 + x * y % 3 == 0,
                    6 => (x * y % 2 + x * y % 3) % 2 == 0,
                    _ => ((x + y) % 2 + x * y % 3) % 2 == 0,
                };
                if (invert && !isFunction[y, x]) modules[y, x] = !modules[y, x];
            }
    }

    // ---------- Escolha da máscara ----------

    int Penalty()
    {
        int result = 0;
        for (int pass = 0; pass < 2; pass++) // 0 = linhas, 1 = colunas
            for (int a = 0; a < Size; a++)
            {
                bool runColor = false;
                int run = 0;
                var history = new int[7];
                for (int b = 0; b < Size; b++)
                {
                    bool m = pass == 0 ? modules[a, b] : modules[b, a];
                    if (m == runColor)
                    {
                        run++;
                        if (run == 5) result += 3;
                        else if (run > 5) result++;
                    }
                    else
                    {
                        AddHistory(run, history);
                        if (!runColor) result += CountFinderLike(history) * 40;
                        runColor = m;
                        run = 1;
                    }
                }
                if (runColor) { AddHistory(run, history); run = 0; }
                run += Size;
                AddHistory(run, history);
                result += CountFinderLike(history) * 40;
            }

        for (int y = 0; y < Size - 1; y++)
            for (int x = 0; x < Size - 1; x++)
            {
                bool c = modules[y, x];
                if (c == modules[y, x + 1] && c == modules[y + 1, x] && c == modules[y + 1, x + 1]) result += 3;
            }

        int dark = 0;
        foreach (bool m in modules) if (m) dark++;
        int total = Size * Size;
        int k = (Math.Abs(dark * 20 - total * 10) + total - 1) / total - 1;
        result += k * 10;
        return result;
    }

    void AddHistory(int run, int[] history)
    {
        if (history[0] == 0) run += Size; // borda clara antes do símbolo
        Array.Copy(history, 0, history, 1, history.Length - 1);
        history[0] = run;
    }

    static int CountFinderLike(int[] h)
    {
        int n = h[1];
        bool core = n > 0 && h[2] == n && h[3] == n * 3 && h[4] == n && h[5] == n;
        return (core && h[0] >= n * 4 && h[6] >= n ? 1 : 0) + (core && h[6] >= n * 4 && h[0] >= n ? 1 : 0);
    }

    // ---------- Tabelas ----------

    static int NumRawDataModules(int ver)
    {
        int result = (16 * ver + 128) * ver + 64;
        if (ver >= 2)
        {
            int numAlign = ver / 7 + 2;
            result -= (25 * numAlign - 10) * numAlign - 55;
            if (ver >= 7) result -= 36;
        }
        return result;
    }

    static int NumDataCodewords(int ver, Ecc ecc) =>
        NumRawDataModules(ver) / 8 - EccPerBlock[(int)ecc, ver] * NumEccBlocks[(int)ecc, ver];

    static readonly int[,] EccPerBlock =
    {
        { -1, 7, 10, 15, 20, 26, 18, 20, 24, 30, 18, 20, 24, 26, 30, 22, 24, 28, 30, 28, 28, 28, 28, 30, 30, 26, 28, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30 },
        { -1, 10, 16, 26, 18, 24, 16, 18, 22, 22, 26, 30, 22, 22, 24, 24, 28, 28, 26, 26, 26, 26, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28 },
        { -1, 13, 22, 18, 26, 18, 24, 18, 22, 20, 24, 28, 26, 24, 20, 30, 24, 28, 28, 26, 30, 28, 30, 30, 30, 30, 28, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30 },
        { -1, 17, 28, 22, 16, 22, 28, 26, 26, 24, 28, 24, 28, 22, 24, 24, 30, 28, 28, 26, 28, 30, 24, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30 },
    };

    static readonly int[,] NumEccBlocks =
    {
        { -1, 1, 1, 1, 1, 1, 2, 2, 2, 2, 4, 4, 4, 4, 4, 6, 6, 6, 6, 7, 8, 8, 9, 9, 10, 12, 12, 12, 13, 14, 15, 16, 17, 18, 19, 19, 20, 21, 22, 24, 25 },
        { -1, 1, 1, 1, 2, 2, 4, 4, 4, 5, 5, 5, 8, 9, 9, 10, 10, 11, 13, 14, 16, 17, 17, 18, 20, 21, 23, 25, 26, 28, 29, 31, 33, 35, 37, 38, 40, 43, 45, 47, 49 },
        { -1, 1, 1, 2, 2, 4, 4, 6, 6, 8, 8, 8, 10, 12, 16, 12, 17, 16, 18, 21, 20, 23, 23, 25, 27, 29, 34, 34, 35, 38, 40, 43, 45, 48, 51, 53, 56, 59, 62, 65, 68 },
        { -1, 1, 1, 2, 4, 4, 4, 5, 6, 8, 8, 11, 11, 16, 16, 18, 16, 19, 21, 25, 25, 25, 34, 30, 32, 35, 37, 40, 42, 45, 48, 51, 54, 57, 60, 63, 66, 70, 74, 77, 81 },
    };

    // ---------- Saída ----------

    // SVG com borda clara de `border` módulos; escala pelo CSS (largura 100%).
    public string ToSvg(int border = 4)
    {
        int dim = Size + border * 2;
        var sb = new StringBuilder();
        sb.Append("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 ").Append(dim.ToString(CultureInfo.InvariantCulture)).Append(' ')
          .Append(dim.ToString(CultureInfo.InvariantCulture)).Append("\" shape-rendering=\"crispEdges\" role=\"img\" aria-label=\"QR code\">")
          .Append("<rect width=\"100%\" height=\"100%\" fill=\"#fff\"/><path fill=\"#000\" d=\"");
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
                if (modules[y, x]) sb.Append('M').Append(x + border).Append(',').Append(y + border).Append("h1v1h-1z");
        sb.Append("\"/></svg>");
        return sb.ToString();
    }

    // Uma linha por fileira ("#" escuro, "." claro), para testes.
    public string ToText()
    {
        var sb = new StringBuilder();
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++) sb.Append(modules[y, x] ? '#' : '.');
            sb.Append('\n');
        }
        return sb.ToString();
    }
}
