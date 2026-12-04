using System.Text;
using System.Windows;
using System.Windows.Media;

namespace MonnyNotch;

/// <summary>A QR code of one fixed size (version 4, 33 x 33, low error correction), enough for a short web address.</summary>
internal static class QrCode
{
    public const int Size = 33, MaxBytes = 78;
    const int Data = 80, Ecc = 20;

    public static bool[,] Make(string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        if (bytes.Length > MaxBytes) throw new ArgumentException("Too long for this code");
        var bits = new List<bool>();
        void Put(int value, int count) { for (int i = count - 1; i >= 0; i--) bits.Add(((value >> i) & 1) != 0); }
        Put(4, 4);                 // byte mode
        Put(bytes.Length, 8);
        foreach (var b in bytes) Put(b, 8);
        Put(0, Math.Min(4, Data * 8 - bits.Count));
        while (bits.Count % 8 != 0) bits.Add(false);
        for (int pad = 0xEC; bits.Count < Data * 8; pad ^= 0xEC ^ 0x11) Put(pad, 8);

        var words = new byte[Data + Ecc];
        for (int i = 0; i < Data; i++)
            for (int k = 0; k < 8; k++) if (bits[i * 8 + k]) words[i] |= (byte)(0x80 >> k);
        ReedSolomon(words.AsSpan(0, Data), words.AsSpan(Data, Ecc));

        var m = new bool[Size, Size];
        var taken = new bool[Size, Size];
        void Set(int x, int y, bool v) { if (x < 0 || y < 0 || x >= Size || y >= Size) return; m[x, y] = v; taken[x, y] = true; }
        void Finder(int cx, int cy)
        {
            for (int dy = -4; dy <= 4; dy++)
                for (int dx = -4; dx <= 4; dx++) { int d = Math.Max(Math.Abs(dx), Math.Abs(dy)); Set(cx + dx, cy + dy, d != 2 && d != 4); }
        }
        Finder(3, 3); Finder(Size - 4, 3); Finder(3, Size - 4);
        for (int i = 8; i < Size - 8; i++) { Set(i, 6, i % 2 == 0); Set(6, i, i % 2 == 0); }
        for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++) Set(26 + dx, 26 + dy, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1);

        const int format = 0b111011111000100; // low correction, mask 0
        bool F(int i) => ((format >> i) & 1) != 0;
        for (int i = 0; i <= 5; i++) Set(8, i, F(i));
        Set(8, 7, F(6)); Set(8, 8, F(7)); Set(7, 8, F(8));
        for (int i = 9; i < 15; i++) Set(14 - i, 8, F(i));
        for (int i = 0; i < 8; i++) Set(Size - 1 - i, 8, F(i));
        for (int i = 8; i < 15; i++) Set(8, Size - 15 + i, F(i));
        Set(8, Size - 8, true);

        int bit = 0;
        for (int right = Size - 1; right >= 1; right -= 2)
        {
            if (right == 6) right = 5;
            for (int v = 0; v < Size; v++)
                for (int j = 0; j < 2; j++)
                {
                    int x = right - j;
                    bool up = ((right + 1) & 2) == 0;
                    int y = up ? Size - 1 - v : v;
                    if (taken[x, y]) continue;
                    bool value = bit < words.Length * 8 && ((words[bit >> 3] >> (7 - (bit & 7))) & 1) != 0;
                    bit++;
                    m[x, y] = value ^ ((x + y) % 2 == 0);
                }
        }
        return m;
    }

    static void ReedSolomon(ReadOnlySpan<byte> data, Span<byte> ecc)
    {
        static byte Mul(int a, int b)
        {
            int r = 0;
            for (int i = 7; i >= 0; i--) { r = (r << 1) ^ ((r >> 7) * 0x11D); r ^= ((b >> i) & 1) * a; }
            return (byte)r;
        }
        var generator = new byte[ecc.Length];
        generator[^1] = 1;
        int root = 1;
        for (int i = 0; i < ecc.Length; i++)
        {
            for (int j = 0; j < ecc.Length; j++)
            {
                generator[j] = Mul(generator[j], root);
                if (j + 1 < ecc.Length) generator[j] ^= generator[j + 1];
            }
            root = Mul(root, 2);
        }
        ecc.Clear();
        foreach (var b in data)
        {
            byte factor = (byte)(b ^ ecc[0]);
            for (int i = 0; i + 1 < ecc.Length; i++) ecc[i] = ecc[i + 1];
            ecc[^1] = 0;
            for (int i = 0; i < ecc.Length; i++) ecc[i] ^= Mul(generator[i], factor);
        }
    }

    public static DrawingImage Draw(string text)
    {
        var m = Make(text);
        var dark = new GeometryGroup();
        for (int y = 0; y < Size; y++) for (int x = 0; x < Size; x++) if (m[x, y]) dark.Children.Add(new RectangleGeometry(new Rect(x + 4, y + 4, 1.02, 1.02)));
        var drawing = new DrawingGroup();
        drawing.Children.Add(new GeometryDrawing(Brushes.White, null, new RectangleGeometry(new Rect(0, 0, Size + 8, Size + 8))));
        drawing.Children.Add(new GeometryDrawing(Brushes.Black, null, dark));
        var image = new DrawingImage(drawing);
        image.Freeze();
        return image;
    }
}
