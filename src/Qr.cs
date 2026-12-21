using System;
using System.Text;

// A QR code for one short web address: version 4 (33 x 33 dots), error correction L, up to 78 characters.
static class Qr
{
    const int N = 33, Data = 80, Ecc = 20;

    public static bool[,] Make(string text)
    {
        var b = Encoding.UTF8.GetBytes(text); if (b.Length > Data - 2) throw new ArgumentException("too long for this code");
        // byte mode, length, the text, end mark, then padding
        var bits = new StringBuilder("0100").Append(Convert.ToString(b.Length, 2).PadLeft(8, '0'));
        foreach (var x in b) bits.Append(Convert.ToString(x, 2).PadLeft(8, '0'));
        bits.Append("0000");
        var all = new byte[Data + Ecc]; for (int i = 0; i < b.Length + 2; i++) all[i] = Convert.ToByte(bits.ToString(i * 8, 8), 2);
        for (int i = b.Length + 2; i < Data; i++) all[i] = (byte)((i - b.Length) % 2 == 0 ? 0xEC : 0x11);
        Array.Copy(Rest(all), 0, all, Data, Ecc);

        var on = new bool[N, N]; var used = new bool[N, N];   // [row, column]
        Action<int, int, bool> set = (y, x, v) => { if (y >= 0 && x >= 0 && y < N && x < N) { on[y, x] = v; used[y, x] = true; } };
        foreach (var c in new[] { new[] { 0, 0 }, new[] { 0, N - 7 }, new[] { N - 7, 0 } })   // the three big corner marks with their white border
            for (int y = -1; y <= 7; y++) for (int x = -1; x <= 7; x++) { int d = Math.Max(Math.Abs(y - 3), Math.Abs(x - 3)); set(c[0] + y, c[1] + x, d <= 1 || d == 3); }
        for (int y = -2; y <= 2; y++) for (int x = -2; x <= 2; x++) set(26 + y, 26 + x, Math.Max(Math.Abs(y), Math.Abs(x)) != 1);   // the small mark
        for (int i = 8; i < N - 8; i++) { set(6, i, i % 2 == 0); set(i, 6, i % 2 == 0); }
        // level L with pattern 0, protected by its own check bits
        int fmt = 1 << 3, r = fmt << 10; for (int i = 14; i >= 10; i--) if ((r >> i & 1) != 0) r ^= 0x537 << (i - 10); fmt = (fmt << 10 | r) ^ 0x5412;
        for (int i = 0; i < 15; i++)
        {
            bool v = (fmt >> i & 1) != 0;
            set(i < 6 ? i : i < 8 ? i + 1 : N - 15 + i, 8, v);
            set(8, i < 8 ? N - 1 - i : i == 8 ? 7 : 14 - i, v);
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
                bool v = k < all.Length * 8 && (all[k / 8] >> (7 - k % 8) & 1) != 0; k++;
                on[y, x] = v ^ ((y + x) % 2 == 0);
            }
            up = !up;
        }
        return on;
    }

    // Reed-Solomon check bytes, so the code still reads with a smudge or a reflection on it
    static byte[] Rest(byte[] d)
    {
        var gen = new byte[Ecc]; gen[Ecc - 1] = 1; byte root = 1;
        for (int i = 0; i < Ecc; i++) { for (int j = 0; j < Ecc; j++) { gen[j] = Mul(gen[j], root); if (j + 1 < Ecc) gen[j] ^= gen[j + 1]; } root = Mul(root, 2); }
        var rem = new byte[Ecc];
        for (int i = 0; i < Data; i++) { byte f = (byte)(d[i] ^ rem[0]); Array.Copy(rem, 1, rem, 0, Ecc - 1); rem[Ecc - 1] = 0; for (int j = 0; j < Ecc; j++) rem[j] ^= Mul(gen[j], f); }
        return rem;
    }
    static byte Mul(byte a, byte b) { int z = 0; for (int i = 7; i >= 0; i--) { z = z << 1 ^ (z >> 7) * 0x11D; z ^= (b >> i & 1) * a; } return (byte)z; }

    // Black on white with the empty border phones need, as a picture
    public static System.Windows.Media.ImageSource Picture(string text)
    {
        var m = Make(text); int n = N + 8; var px = new byte[n * n]; for (int i = 0; i < px.Length; i++) px[i] = 255;
        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) if (m[y, x]) px[(y + 4) * n + x + 4] = 17;
        var b = System.Windows.Media.Imaging.BitmapSource.Create(n, n, 96, 96, System.Windows.Media.PixelFormats.Gray8, null, px, n); b.Freeze(); return b;
    }
}
