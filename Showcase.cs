using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace Tasklings;

/// <summary>
/// README görselleri: gerçek simülasyonu gerçek bir görev çubuğu görüntüsünün üstünde
/// çalıştırıp kareleri PNG olarak kaydeder. Bir de uygulama simgesini (.ico) üretir.
/// </summary>
internal static class Showcase
{
    private const int Scale = 2, BarPx = 48;

    /// <summary>
    /// background: gerçek ekrandan alınmış görüntü (alt 48 px görev çubuğu, üstü duvar kâğıdı).
    /// Karakterler uygulamadaki gibi 2x çizilir, ayaklar görev çubuğunun üst kenarına basar.
    /// </summary>
    public static void Record(string background, string dir)
    {
        Directory.CreateDirectory(dir);
        using var scene = new Bitmap(background);
        int artW = scene.Width / Scale, artH = scene.Height / Scale;
        int ground = artH - BarPx / Scale - 1;

        var world = new World(artW, artH, ground) { Population = 4 };
        var canvas = new Canvas(artW, artH);

        const float dt = 1 / 30f;
        for (int i = 0; i < 30 * 6; i++) world.Update(dt); // yaratıklar doğsun, düello başlasın

        using var frame = new Bitmap(artW * Scale, artH * Scale, PixelFormat.Format32bppArgb);
        int n = 0;
        for (int i = 0; i < 30 * 12; i++)
        {
            world.Update(dt);
            if (i % 2 != 0) continue; // 15 kare/sn
            canvas.Clear(0);
            world.Render(canvas);
            Compose(scene, canvas, frame);
            frame.Save(Path.Combine(dir, $"f{n++:000}.png"), ImageFormat.Png);
        }
    }

    /// <summary>Önceden çarpılmış piksel tuvalini sahnenin üstüne büyüterek bindirir.</summary>
    private static unsafe void Compose(Bitmap scene, Canvas c, Bitmap dst)
    {
        var rect = new Rectangle(0, 0, dst.Width, dst.Height);
        var sd = scene.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var dd = dst.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        try
        {
            for (int y = 0; y < dst.Height; y++)
            {
                uint* s = (uint*)((byte*)sd.Scan0 + y * sd.Stride);
                uint* d = (uint*)((byte*)dd.Scan0 + y * dd.Stride);
                int ay = y / Scale;
                for (int x = 0; x < dst.Width; x++)
                {
                    uint p = c.Px[ay * c.W + x / Scale];
                    uint bg = s[x];
                    uint a = p >> 24;
                    if (a == 0) { d[x] = bg; continue; }
                    uint inv = 255 - a;
                    uint r = ((p >> 16) & 255) + (((bg >> 16) & 255) * inv + 127) / 255;
                    uint gg = ((p >> 8) & 255) + (((bg >> 8) & 255) * inv + 127) / 255;
                    uint b = (p & 255) + ((bg & 255) * inv + 127) / 255;
                    d[x] = 0xFF000000 | (Math.Min(r, 255) << 16) | (Math.Min(gg, 255) << 8) | Math.Min(b, 255);
                }
            }
        }
        finally
        {
            scene.UnlockBits(sd);
            dst.UnlockBits(dd);
        }
    }

    private static Bitmap SpriteBitmap(Sprite s, int k)
    {
        var bmp = new Bitmap(s.W * k, s.H * k, PixelFormat.Format32bppArgb);
        for (int y = 0; y < s.H; y++)
            for (int x = 0; x < s.W; x++)
            {
                uint c = s.P[y * s.W + x];
                if (c == 0) continue;
                for (int j = 0; j < k; j++)
                    for (int i = 0; i < k; i++)
                        bmp.SetPixel(x * k + i, y * k + j, Straight(c));
            }
        return bmp;
    }

    private static Color Straight(uint c)
    {
        int a = (int)(c >> 24);
        if (a == 0) return Color.Transparent;
        int Un(uint v) => (int)Math.Min(255, v * 255 / (uint)a);
        return Color.FromArgb(a, Un((c >> 16) & 255), Un((c >> 8) & 255), Un(c & 255));
    }

    /// <summary>Jöle sprite'ından çok boyutlu uygulama simgesi (.ico, PNG gömülü).</summary>
    public static void Icon(string path)
    {
        var s = Art.Species[Kind.Jole].Idle0;
        int[] sizes = { 16, 20, 24, 32, 40, 48, 64, 128, 256 };
        var images = new byte[sizes.Length][];
        for (int n = 0; n < sizes.Length; n++)
        {
            int size = sizes[n];
            int k = Math.Max(1, (int)(size * 0.94f / Math.Max(s.W, s.H)));
            using var spr = SpriteBitmap(s, k);
            using var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(spr, (size - spr.Width) / 2, (size - spr.Height) / 2 + (size >= 32 ? k : 0));
            }
            using var ms = new MemoryStream();
            bmp.Save(ms, ImageFormat.Png);
            images[n] = ms.ToArray();
        }

        using var f = File.Create(path);
        using var w = new BinaryWriter(f);
        w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
        int offset = 6 + 16 * sizes.Length;
        for (int n = 0; n < sizes.Length; n++)
        {
            w.Write((byte)(sizes[n] >= 256 ? 0 : sizes[n]));
            w.Write((byte)(sizes[n] >= 256 ? 0 : sizes[n]));
            w.Write((byte)0); w.Write((byte)0);
            w.Write((short)1); w.Write((short)32);
            w.Write(images[n].Length); w.Write(offset);
            offset += images[n].Length;
        }
        foreach (var img in images) w.Write(img);
    }
}
