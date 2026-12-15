using System.Text;

namespace Art14Helper.Ui;

/// <summary>
/// A QR code (ISO/IEC 18004), enough for a link: byte mode, error correction level M,
/// versions 1 to 10 (up to 213 bytes). Written for the app so it needs no library; it
/// follows the standard construction step by step (data, Reed-Solomon, interleaving,
/// function patterns, the best of the eight masks, format and version bits).
/// </summary>
internal static class QrCode
{
    private const int MaxVersion = 10;

    // Level M, per version (index 0 unused): error correction codewords per block, and blocks.
    private static readonly int[] EccPerBlock = [-1, 10, 16, 26, 18, 24, 16, 18, 22, 22, 26];
    private static readonly int[] Blocks = [-1, 1, 1, 1, 2, 2, 4, 4, 4, 5, 5];
    private const int FormatLevelM = 0;   // the two level bits of the format information

    /// <summary>The modules, [row, column], true = dark. Without the quiet zone (four light modules around it).</summary>
    internal static bool[,] Encode(string text)
    {
        var data = Encoding.UTF8.GetBytes(text);
        for (var version = 1; version <= MaxVersion; version++)
        {
            var capacityBits = DataCodewords(version) * 8;
            var countBits = version <= 9 ? 8 : 16;
            if (4 + countBits + data.Length * 8 <= capacityBits)
                return Build(version, data);
        }
        throw new ArgumentException("Too long for a QR code of version 10.", nameof(text));
    }

    internal static int RawDataModules(int version)
    {
        var result = (16 * version + 128) * version + 64;
        if (version >= 2)
        {
            var alignments = version / 7 + 2;
            result -= (25 * alignments - 10) * alignments - 55;
            if (version >= 7)
                result -= 36;
        }
        return result;
    }

    internal static int DataCodewords(int version) => RawDataModules(version) / 8 - EccPerBlock[version] * Blocks[version];

    private static bool[,] Build(int version, byte[] data)
    {
        var codewords = AddErrorCorrection(version, DataBits(version, data));
        var size = version * 4 + 17;
        var modules = new bool[size, size];
        var reserved = new bool[size, size];
        DrawFunctionPatterns(version, modules, reserved);
        DrawCodewords(codewords, modules, reserved);

        var bestMask = 0;
        var bestPenalty = int.MaxValue;
        for (var mask = 0; mask < 8; mask++)
        {
            ApplyMask(mask, modules, reserved);
            DrawFormatBits(mask, modules, reserved);
            var penalty = Penalty(modules);
            if (penalty < bestPenalty)
                (bestMask, bestPenalty) = (mask, penalty);
            ApplyMask(mask, modules, reserved);   // XOR again: undone
        }
        ApplyMask(bestMask, modules, reserved);
        DrawFormatBits(bestMask, modules, reserved);
        return modules;
    }

    // ---- Data ----

    private static byte[] DataBits(int version, byte[] data)
    {
        var bits = new List<bool>();
        void Append(int value, int count)
        {
            for (var i = count - 1; i >= 0; i--)
                bits.Add(((value >> i) & 1) != 0);
        }

        Append(0b0100, 4);                                 // byte mode
        Append(data.Length, version <= 9 ? 8 : 16);        // character count
        foreach (var b in data)
            Append(b, 8);
        var capacity = DataCodewords(version) * 8;
        Append(0, Math.Min(4, capacity - bits.Count));     // terminator
        Append(0, (8 - bits.Count % 8) % 8);               // to a whole byte
        for (var pad = 0xEC; bits.Count < capacity; pad ^= 0xEC ^ 0x11)
            Append(pad, 8);

        var bytes = new byte[bits.Count / 8];
        for (var i = 0; i < bits.Count; i++)
            if (bits[i])
                bytes[i >> 3] |= (byte)(0x80 >> (i & 7));
        return bytes;
    }

    private static byte[] AddErrorCorrection(int version, byte[] data)
    {
        var blocks = Blocks[version];
        var eccLength = EccPerBlock[version];
        var rawCodewords = RawDataModules(version) / 8;
        var shortBlocks = blocks - rawCodewords % blocks;
        var shortLength = rawCodewords / blocks;
        var divisor = ReedSolomonDivisor(eccLength);

        var split = new List<byte[]>();
        for (int i = 0, k = 0; i < blocks; i++)
        {
            var dataLength = shortLength - eccLength + (i < shortBlocks ? 0 : 1);
            var part = data.AsSpan(k, dataLength).ToArray();
            k += dataLength;
            var ecc = ReedSolomonRemainder(part, divisor);
            var block = new List<byte>(part);
            if (i < shortBlocks)
                block.Add(0);   // a gap, so all blocks line up; skipped when interleaving
            block.AddRange(ecc);
            split.Add([.. block]);
        }

        var result = new List<byte>(rawCodewords);
        for (var i = 0; i < split[0].Length; i++)
            for (var j = 0; j < split.Count; j++)
                if (i != shortLength - eccLength || j >= shortBlocks)
                    result.Add(split[j][i]);
        return [.. result];
    }

    internal static byte[] ReedSolomonDivisor(int degree)
    {
        var result = new byte[degree];
        result[degree - 1] = 1;
        var root = 1;
        for (var i = 0; i < degree; i++)
        {
            for (var j = 0; j < degree; j++)
            {
                result[j] = Multiply(result[j], root);
                if (j + 1 < degree)
                    result[j] ^= result[j + 1];
            }
            root = Multiply(root, 0x02);
        }
        return result;
    }

    internal static byte[] ReedSolomonRemainder(byte[] data, byte[] divisor)
    {
        var result = new byte[divisor.Length];
        foreach (var b in data)
        {
            var factor = b ^ result[0];
            Array.Copy(result, 1, result, 0, result.Length - 1);
            result[^1] = 0;
            for (var i = 0; i < result.Length; i++)
                result[i] ^= Multiply(divisor[i], factor);
        }
        return result;
    }

    /// <summary>Multiplication in GF(2^8) with the QR polynomial x^8 + x^4 + x^3 + x^2 + 1.</summary>
    internal static byte Multiply(int x, int y)
    {
        var z = 0;
        for (var i = 7; i >= 0; i--)
        {
            z = (z << 1) ^ ((z >> 7) * 0x11D);
            z ^= ((y >> i) & 1) * x;
        }
        return (byte)z;
    }

    // ---- Patterns ----

    private static void Set(bool[,] modules, bool[,] reserved, int x, int y, bool dark)
    {
        modules[y, x] = dark;
        reserved[y, x] = true;
    }

    private static void DrawFunctionPatterns(int version, bool[,] modules, bool[,] reserved)
    {
        var size = modules.GetLength(0);
        for (var i = 0; i < size; i++)
        {
            Set(modules, reserved, 6, i, i % 2 == 0);
            Set(modules, reserved, i, 6, i % 2 == 0);
        }

        foreach (var (cx, cy) in new[] { (3, 3), (size - 4, 3), (3, size - 4) })
            for (var dy = -4; dy <= 4; dy++)
                for (var dx = -4; dx <= 4; dx++)
                {
                    int x = cx + dx, y = cy + dy;
                    if (x >= 0 && x < size && y >= 0 && y < size)
                    {
                        var distance = Math.Max(Math.Abs(dx), Math.Abs(dy));
                        Set(modules, reserved, x, y, distance != 2 && distance != 4);
                    }
                }

        var positions = AlignmentPositions(version);
        var last = positions.Length - 1;
        for (var i = 0; i < positions.Length; i++)
            for (var j = 0; j < positions.Length; j++)
            {
                if ((i == 0 && j == 0) || (i == 0 && j == last) || (i == last && j == 0))
                    continue;   // the finder patterns are there
                for (var dy = -2; dy <= 2; dy++)
                    for (var dx = -2; dx <= 2; dx++)
                        Set(modules, reserved, positions[i] + dx, positions[j] + dy, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1);
            }

        DrawFormatBits(0, modules, reserved);   // reserves the area; drawn for real after masking

        if (version >= 7)
        {
            var remainder = version;
            for (var i = 0; i < 12; i++)
                remainder = (remainder << 1) ^ ((remainder >> 11) * 0x1F25);
            var bits = (version << 12) | remainder;
            for (var i = 0; i < 18; i++)
            {
                var dark = ((bits >> i) & 1) != 0;
                int a = size - 11 + i % 3, b = i / 3;
                Set(modules, reserved, a, b, dark);
                Set(modules, reserved, b, a, dark);
            }
        }
    }

    internal static int[] AlignmentPositions(int version)
    {
        if (version == 1)
            return [];
        var count = version / 7 + 2;
        var size = version * 4 + 17;
        var step = (version * 4 + count * 2 + 1) / (count * 2 - 2) * 2;
        var result = new int[count];
        result[0] = 6;
        for (int i = count - 1, position = size - 7; i >= 1; i--, position -= step)
            result[i] = position;
        return result;
    }

    /// <summary>The 15 format bits: level M and the mask, with their BCH check, XOR 0x5412.</summary>
    internal static int FormatBits(int level, int mask)
    {
        var data = (level << 3) | mask;
        var remainder = data;
        for (var i = 0; i < 10; i++)
            remainder = (remainder << 1) ^ ((remainder >> 9) * 0x537);
        return ((data << 10) | remainder) ^ 0x5412;
    }

    private static void DrawFormatBits(int mask, bool[,] modules, bool[,] reserved)
    {
        var bits = FormatBits(FormatLevelM, mask);
        bool Bit(int i) => ((bits >> i) & 1) != 0;
        var size = modules.GetLength(0);

        for (var i = 0; i <= 5; i++)
            Set(modules, reserved, 8, i, Bit(i));
        Set(modules, reserved, 8, 7, Bit(6));
        Set(modules, reserved, 8, 8, Bit(7));
        Set(modules, reserved, 7, 8, Bit(8));
        for (var i = 9; i < 15; i++)
            Set(modules, reserved, 14 - i, 8, Bit(i));

        for (var i = 0; i < 8; i++)
            Set(modules, reserved, size - 1 - i, 8, Bit(i));
        for (var i = 8; i < 15; i++)
            Set(modules, reserved, 8, size - 15 + i, Bit(i));
        Set(modules, reserved, 8, size - 8, true);   // the dark module
    }

    private static void DrawCodewords(byte[] codewords, bool[,] modules, bool[,] reserved)
    {
        var size = modules.GetLength(0);
        var i = 0;
        for (var right = size - 1; right >= 1; right -= 2)
        {
            if (right == 6)
                right = 5;   // skip the vertical timing pattern
            for (var vertical = 0; vertical < size; vertical++)
                for (var j = 0; j < 2; j++)
                {
                    var x = right - j;
                    var upward = ((right + 1) & 2) == 0;
                    var y = upward ? size - 1 - vertical : vertical;
                    if (!reserved[y, x] && i < codewords.Length * 8)
                    {
                        modules[y, x] = ((codewords[i >> 3] >> (7 - (i & 7))) & 1) != 0;
                        i++;
                    }
                }
        }
    }

    private static void ApplyMask(int mask, bool[,] modules, bool[,] reserved)
    {
        var size = modules.GetLength(0);
        for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                if (reserved[y, x])
                    continue;
                var invert = mask switch
                {
                    0 => (x + y) % 2 == 0,
                    1 => y % 2 == 0,
                    2 => x % 3 == 0,
                    3 => (x + y) % 3 == 0,
                    4 => (x / 3 + y / 2) % 2 == 0,
                    5 => x * y % 2 + x * y % 3 == 0,
                    6 => (x * y % 2 + x * y % 3) % 2 == 0,
                    _ => ((x + y) % 2 + x * y % 3) % 2 == 0
                };
                modules[y, x] ^= invert;
            }
    }

    /// <summary>
    /// The standard's penalty, without the finder-lookalike rule: long runs, 2×2 blocks and
    /// an unbalanced dark share. Any mask decodes; this only picks a cleaner-looking one.
    /// </summary>
    private static int Penalty(bool[,] modules)
    {
        var size = modules.GetLength(0);
        var penalty = 0;
        for (var line = 0; line < size; line++)
            foreach (var horizontal in new[] { true, false })
            {
                var run = 1;
                for (var k = 1; k < size; k++)
                {
                    var same = horizontal ? modules[line, k] == modules[line, k - 1] : modules[k, line] == modules[k - 1, line];
                    if (same)
                    {
                        run++;
                        if (run == 5)
                            penalty += 3;
                        else if (run > 5)
                            penalty++;
                    }
                    else
                        run = 1;
                }
            }

        for (var y = 0; y < size - 1; y++)
            for (var x = 0; x < size - 1; x++)
            {
                var c = modules[y, x];
                if (c == modules[y, x + 1] && c == modules[y + 1, x] && c == modules[y + 1, x + 1])
                    penalty += 3;
            }

        var dark = 0;
        foreach (var module in modules)
            if (module)
                dark++;
        // 10 points for every 5% the dark share is away from half.
        var total = size * size;
        var steps = (Math.Abs(dark * 20 - total * 10) + total - 1) / total - 1;
        return penalty + Math.Max(0, steps) * 10;
    }
}
