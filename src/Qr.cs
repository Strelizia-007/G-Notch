using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

// QR codes for a link or a text of up to 858 bytes: versions 4 to 20, error correction L. The smallest that fits is taken.
static class Qr
{
    public const int Most = 858; static readonly int[] check = { 7, 10, 15, 20, 26, 18, 20, 24, 30, 18, 20, 24, 26, 30, 22, 24, 28, 30, 28, 28 }, blocks = { 1, 1, 1, 1, 1, 2, 2, 2, 2, 4, 4, 4, 4, 4, 6, 6, 6, 6, 7, 8 };   // for each version: check bytes in a block, and how many blocks
    static int Total(int v) { int n = (16 * v + 128) * v + 64, a = v / 7 + 2; n -= (25 * a - 10) * a - 55; if (v >= 7) n -= 36; return n / 8; }   // bytes in the whole code
    static int Data(int v) { return Total(v) - check[v - 1] * blocks[v - 1]; }
    static int[] Marks(int v) { int n = v / 7 + 2, step = (v * 8 + n * 3 + 5) / (n * 4 - 4) * 2; var r = new int[n]; r[0] = 6; for (int i = n - 1, at = v * 4 + 10; i > 0; i--, at -= step) r[i] = at; return r; }

    public static bool[,] Make(string text)
    {
        var b = Encoding.UTF8.GetBytes(text); int v = 4; while (v <= 20 && b.Length > Data(v) - (v < 10 ? 2 : 3)) v++; if (v > 20) throw new ArgumentException("too long for this code"); int N = v * 4 + 17, room = Data(v), ecc = check[v - 1], many = blocks[v - 1];
        // byte mode, length, the text, end mark, then padding
        var bits = new StringBuilder("0100").Append(Convert.ToString(b.Length, 2).PadLeft(v < 10 ? 8 : 16, '0')); foreach (var x in b) bits.Append(Convert.ToString(x, 2).PadLeft(8, '0')); bits.Append("0000");
        var data = new byte[room]; int len = bits.Length / 8; for (int i = 0; i < len; i++) data[i] = Convert.ToByte(bits.ToString(i * 8, 8), 2); for (int i = len; i < room; i++) data[i] = (byte)((i - len) % 2 == 0 ? 0xEC : 0x11);
        // in blocks, each with its check bytes, then one byte of each in turn; the later blocks may be one longer
        var parts = new List<byte[]>(); int small = room / many, longer = room % many; for (int i = 0, at = 0; i < many; i++) { int n = small + (i >= many - longer ? 1 : 0); parts.Add(data.Skip(at).Take(n).ToArray()); at += n; } var rest = parts.Select(x => Rest(x, ecc)).ToList(); var all = new List<byte>(); for (int i = 0; i <= small; i++) foreach (var x in parts) if (i < x.Length) all.Add(x[i]); for (int i = 0; i < ecc; i++) foreach (var x in rest) all.Add(x[i]);

        var on = new bool[N, N]; var used = new bool[N, N];   // [row, column]
        Action<int, int, bool> set = (y, x, z) => { if (y >= 0 && x >= 0 && y < N && x < N) { on[y, x] = z; used[y, x] = true; } };
        for (int i = 8; i < N - 8; i++) { set(6, i, i % 2 == 0); set(i, 6, i % 2 == 0); }
        var marks = Marks(v); foreach (int cy in marks) foreach (int cx in marks) { if (cy == 6 && (cx == 6 || cx == N - 7) || cx == 6 && cy == N - 7) continue; for (int y = -2; y <= 2; y++) for (int x = -2; x <= 2; x++) set(cy + y, cx + x, Math.Max(Math.Abs(y), Math.Abs(x)) != 1); }   // the small marks
        foreach (var c in new[] { new[] { 0, 0 }, new[] { 0, N - 7 }, new[] { N - 7, 0 } })   // the three big corner marks with their white border
            for (int y = -1; y <= 7; y++) for (int x = -1; x <= 7; x++) { int d = Math.Max(Math.Abs(y - 3), Math.Abs(x - 3)); set(c[0] + y, c[1] + x, d <= 1 || d == 3); }
        if (v >= 7) { int e = v; for (int i = 0; i < 12; i++) e = e << 1 ^ (e >> 11) * 0x1F25; int f = v << 12 | e; for (int i = 0; i < 18; i++) { bool z = (f >> i & 1) != 0; set(N - 11 + i % 3, i / 3, z); set(i / 3, N - 11 + i % 3, z); } }   // which version it is
        // level L with pattern 0, protected by its own check bits
        int fmt = 1 << 3, r = fmt << 10; for (int i = 14; i >= 10; i--) if ((r >> i & 1) != 0) r ^= 0x537 << (i - 10); fmt = (fmt << 10 | r) ^ 0x5412;
        for (int i = 0; i < 15; i++)
        {
            bool z = (fmt >> i & 1) != 0;
            set(i < 6 ? i : i < 8 ? i + 1 : N - 15 + i, 8, z);
            set(8, i < 8 ? N - 1 - i : i == 8 ? 7 : 14 - i, z);
        }
        set(N - 8, 8, true);
        // the data goes up and down in columns two wide, from the bottom right
        int k = 0; bool up = true;
        for (int right = N - 1; right > 0; right -= 2)
        {
            if (right == 6) right--;
            for (int j = 0; j < N; j++) for (int c = 0; c < 2; c++)
            {
                int y = up ? N - 1 - j : j, x = right - c; if (used[y, x]) continue;
                bool z = k < all.Count * 8 && (all[k / 8] >> (7 - k % 8) & 1) != 0; k++;
                on[y, x] = z ^ ((y + x) % 2 == 0);
            }
            up = !up;
        }
        return on;
    }

    // Reed-Solomon check bytes, so the code still reads with a smudge or a reflection on it
    static byte[] Rest(byte[] d, int ecc)
    {
        var gen = new byte[ecc]; gen[ecc - 1] = 1; byte root = 1;
        for (int i = 0; i < ecc; i++) { for (int j = 0; j < ecc; j++) { gen[j] = Mul(gen[j], root); if (j + 1 < ecc) gen[j] ^= gen[j + 1]; } root = Mul(root, 2); }
        var rem = new byte[ecc];
        foreach (byte x in d) { byte f = (byte)(x ^ rem[0]); Array.Copy(rem, 1, rem, 0, ecc - 1); rem[ecc - 1] = 0; for (int j = 0; j < ecc; j++) rem[j] ^= Mul(gen[j], f); }
        return rem;
    }
    static byte Mul(byte a, byte b) { int z = 0; for (int i = 7; i >= 0; i--) { z = z << 1 ^ (z >> 7) * 0x11D; z ^= (b >> i & 1) * a; } return (byte)z; }

    // Black on white with the empty border phones need, as a picture
    public static System.Windows.Media.ImageSource Picture(string text)
    {
        var m = Make(text); int N = m.GetLength(0), n = N + 8; var px = new byte[n * n]; for (int i = 0; i < px.Length; i++) px[i] = 255;
        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) if (m[y, x]) px[(y + 4) * n + x + 4] = 17;
        var b = System.Windows.Media.Imaging.BitmapSource.Create(n, n, 96, 96, System.Windows.Media.PixelFormats.Gray8, null, px, n); b.Freeze(); return b;
    }
}
