using System.Text;

namespace CheckerenList.Core;

/// <summary>
/// Self-contained offline ISO/IEC 18004 QR Code encoder (Versions 1–5, Error Correction Level L, Byte mode).
/// Requires no external NuGet packages or network calls.
/// </summary>
public static class QrCodeEncoder
{
    // Total codewords and Data codewords for Versions 1..5 at ECC Level L (all single-block).
    private static readonly (int Version, int Size, int TotalCodewords, int DataCodewords)[] Versions =
    [
        (1, 21, 26, 19),
        (2, 25, 44, 34),
        (3, 29, 70, 55),
        (4, 33, 100, 80),
        (5, 37, 134, 108)
    ];

    public static bool[,] Encode(string text)
    {
        byte[] payload = Encoding.UTF8.GetBytes(text ?? "");
        // Byte mode header = 4 bits (0100) + 8-bit length (for V1..9) = 12 bits -> max payload = DataCodewords - 2.
        var spec = Versions.FirstOrDefault(v => payload.Length <= v.DataCodewords - 2);
        if (spec.Version == 0)
            throw new ArgumentOutOfRangeException(nameof(text), "QR payload exceeds Version 5-L capacity (106 bytes).");

        byte[] data = BuildDataCodewords(payload, spec.DataCodewords);
        int ecCount = spec.TotalCodewords - spec.DataCodewords;
        byte[] ec = ComputeReedSolomon(data, ecCount);
        byte[] all = new byte[spec.TotalCodewords];
        Buffer.BlockCopy(data, 0, all, 0, data.Length);
        Buffer.BlockCopy(ec, 0, all, data.Length, ec.Length);

        int size = spec.Size;
        var modules = new bool[size, size];
        var isFunction = new bool[size, size];

        DrawFunctionPatterns(modules, isFunction, spec.Version, size);
        DrawCodewords(modules, isFunction, all, size);

        int bestMask = 0;
        int bestPenalty = int.MaxValue;
        bool[,]? bestGrid = null;
        for (int mask = 0; mask < 8; mask++)
        {
            var candidate = (bool[,])modules.Clone();
            ApplyMask(candidate, isFunction, mask, size);
            DrawFormatBits(candidate, isFunction, mask, size, markFunction: false);
            int penalty = ScorePenalty(candidate, size);
            if (penalty < bestPenalty)
            {
                bestPenalty = penalty;
                bestMask = mask;
                bestGrid = candidate;
            }
        }
        return bestGrid!;
    }

    private static byte[] BuildDataCodewords(byte[] payload, int dataCodewords)
    {
        var bits = new List<bool>(dataCodewords * 8);
        void AppendBits(int value, int count)
        {
            for (int i = count - 1; i >= 0; i--)
                bits.Add(((value >> i) & 1) != 0);
        }

        AppendBits(0b0100, 4); // Byte mode indicator
        AppendBits(payload.Length, 8);
        foreach (byte b in payload) AppendBits(b, 8);

        int capacityBits = dataCodewords * 8;
        int terminator = Math.Min(4, capacityBits - bits.Count);
        AppendBits(0, terminator);
        while (bits.Count % 8 != 0) bits.Add(false);

        byte[] padBytes = [0xEC, 0x11];
        int padIdx = 0;
        while (bits.Count < capacityBits)
            AppendBits(padBytes[padIdx++ & 1], 8);

        byte[] result = new byte[dataCodewords];
        for (int i = 0; i < bits.Count; i++)
            if (bits[i]) result[i >> 3] |= (byte)(1 << (7 - (i & 7)));
        return result;
    }

    internal static byte[] ComputeReedSolomon(byte[] data, int degree)
    {
        byte[] gen = new byte[degree];
        gen[degree - 1] = 1;
        int root = 1;
        for (int i = 0; i < degree; i++)
        {
            for (int j = 0; j < degree; j++)
            {
                gen[j] = GfMul(gen[j], (byte)root);
                if (j + 1 < degree) gen[j] ^= gen[j + 1];
            }
            root = GfMul((byte)root, 0x02);
        }

        byte[] rem = new byte[degree];
        foreach (byte b in data)
        {
            byte factor = (byte)(b ^ rem[0]);
            Array.Copy(rem, 1, rem, 0, degree - 1);
            rem[degree - 1] = 0;
            for (int j = 0; j < degree; j++)
                rem[j] ^= GfMul(gen[j], factor);
        }
        return rem;
    }

    private static byte GfMul(byte x, byte y)
    {
        int z = 0;
        for (int i = 7; i >= 0; i--)
        {
            z = (z << 1) ^ ((z >> 7) * 0x11D);
            z ^= ((y >> i) & 1) * x;
        }
        return (byte)z;
    }

    private static void DrawFunctionPatterns(bool[,] modules, bool[,] isFunction, int version, int size)
    {
        // Timing patterns
        for (int i = 0; i < size; i++)
        {
            SetFunction(modules, isFunction, 6, i, i % 2 == 0);
            SetFunction(modules, isFunction, i, 6, i % 2 == 0);
        }

        // Three 7x7 finder patterns + 1-module white separators
        DrawFinder(modules, isFunction, 3, 3, size);
        DrawFinder(modules, isFunction, 3, size - 4, size);
        DrawFinder(modules, isFunction, size - 4, 3, size);

        // Single 5x5 alignment pattern for Versions 2..5 at (size - 7, size - 7)
        if (version >= 2)
        {
            int cx = size - 7, cy = size - 7;
            for (int dy = -2; dy <= 2; dy++)
                for (int dx = -2; dx <= 2; dx++)
                    SetFunction(modules, isFunction, cy + dy, cx + dx, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1);
        }

        // Reserve format info cells and set dark module
        DrawFormatBits(modules, isFunction, 0, size, markFunction: true);
    }

    private static void DrawFinder(bool[,] modules, bool[,] isFunction, int cy, int cx, int size)
    {
        for (int dy = -4; dy <= 4; dy++)
        {
            for (int dx = -4; dx <= 4; dx++)
            {
                int r = cy + dy, c = cx + dx;
                if (r < 0 || r >= size || c < 0 || c >= size) continue;
                int dist = Math.Max(Math.Abs(dx), Math.Abs(dy));
                SetFunction(modules, isFunction, r, c, dist != 2 && dist != 4);
            }
        }
    }

    private static void DrawFormatBits(bool[,] modules, bool[,] isFunction, int mask, int size, bool markFunction)
    {
        // Level L = 0b01
        int data = (0b01 << 3) | mask;
        int rem = data;
        for (int i = 0; i < 10; i++)
            rem = (rem << 1) ^ ((rem >> 9) * 0x537);
        int bits = ((data << 10) | rem) ^ 0x5412;

        bool Bit(int idx) => ((bits >> idx) & 1) != 0; // idx 14 = MSB, idx 0 = LSB

        void Place(int r, int c, bool dark)
        {
            modules[r, c] = dark;
            if (markFunction) isFunction[r, c] = true;
        }

        // Top-left copy: MSB (bit 14) at (8,0) .. bit 7 at (8,8), bit 6 at (7,8) .. LSB (bit 0) at (0,8)
        int[] cols = [0, 1, 2, 3, 4, 5, 7, 8];
        for (int i = 0; i < 8; i++) Place(8, cols[i], Bit(14 - i));
        int[] rows = [7, 5, 4, 3, 2, 1, 0];
        for (int i = 0; i < 7; i++) Place(rows[i], 8, Bit(6 - i));

        // Bottom-left + Top-right copy
        for (int i = 0; i < 7; i++) Place(size - 1 - i, 8, Bit(14 - i));
        for (int i = 0; i < 8; i++) Place(8, size - 8 + i, Bit(7 - i));

        // Always-dark module
        Place(size - 8, 8, true);
    }

    private static void DrawCodewords(bool[,] modules, bool[,] isFunction, byte[] codewords, int size)
    {
        int bitIdx = 0;
        int totalBits = codewords.Length * 8;
        bool upward = true;

        for (int right = size - 1; right >= 1; right -= 2)
        {
            if (right == 6) right = 5; // Skip vertical timing pattern column
            for (int step = 0; step < size; step++)
            {
                int r = upward ? size - 1 - step : step;
                for (int j = 0; j < 2; j++)
                {
                    int c = right - j;
                    if (isFunction[r, c]) continue;
                    bool dark = bitIdx < totalBits && ((codewords[bitIdx >> 3] >> (7 - (bitIdx & 7))) & 1) != 0;
                    modules[r, c] = dark;
                    bitIdx++;
                }
            }
            upward = !upward;
        }
    }

    private static void ApplyMask(bool[,] modules, bool[,] isFunction, int mask, int size)
    {
        for (int r = 0; r < size; r++)
        {
            for (int c = 0; c < size; c++)
            {
                if (isFunction[r, c]) continue;
                bool invert = mask switch
                {
                    0 => (r + c) % 2 == 0,
                    1 => r % 2 == 0,
                    2 => c % 3 == 0,
                    3 => (r + c) % 3 == 0,
                    4 => (r / 2 + c / 3) % 2 == 0,
                    5 => r * c % 2 + r * c % 3 == 0,
                    6 => (r * c % 2 + r * c % 3) % 2 == 0,
                    _ => ((r + c) % 2 + r * c % 3) % 2 == 0
                };
                if (invert) modules[r, c] = !modules[r, c];
            }
        }
    }

    private static int ScorePenalty(bool[,] m, int size)
    {
        int penalty = 0;
        // Adjacent runs in rows and columns
        for (int i = 0; i < size; i++)
        {
            int runR = 1, runC = 1;
            for (int j = 1; j < size; j++)
            {
                if (m[i, j] == m[i, j - 1]) { runR++; if (runR == 5) penalty += 3; else if (runR > 5) penalty++; }
                else runR = 1;
                if (m[j, i] == m[j - 1, i]) { runC++; if (runC == 5) penalty += 3; else if (runC > 5) penalty++; }
                else runC = 1;
            }
        }
        // 2x2 blocks
        for (int r = 0; r < size - 1; r++)
            for (int c = 0; c < size - 1; c++)
                if (m[r, c] == m[r, c + 1] && m[r, c] == m[r + 1, c] && m[r, c] == m[r + 1, c + 1])
                    penalty += 3;
        return penalty;
    }

    private static void SetFunction(bool[,] modules, bool[,] isFunction, int r, int c, bool dark)
    {
        modules[r, c] = dark;
        isFunction[r, c] = true;
    }
}
