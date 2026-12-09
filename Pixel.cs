using System;
using System.Collections.Generic;
using System.Globalization;

namespace Tasklings;

/// <summary>Renkler: önceden çarpılmış (premultiplied) 0xAARRGGBB.</summary>
public static class Col
{
    public static uint Hex(string h) => 0xFF000000u | Convert.ToUInt32(h.TrimStart('#'), 16);

    /// <summary>Rengi verilen saydamlıkla çarpar.</summary>
    public static uint A(uint c, float a)
    {
        if (a <= 0f) return 0;
        if (a >= 1f) return c;
        uint f = (uint)(a * 256f);
        uint rb = ((c & 0x00FF00FFu) * f >> 8) & 0x00FF00FFu;
        uint ag = (((c >> 8) & 0x00FF00FFu) * f) & 0xFF00FF00u;
        return rb | ag;
    }

    public static uint Lerp(uint a, uint b, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        uint L(int s) => (uint)(((a >> s) & 255) + (((int)((b >> s) & 255) - (int)((a >> s) & 255)) * t)) & 255;
        return (L(24) << 24) | (L(16) << 16) | (L(8) << 8) | L(0);
    }
}

/// <summary>Düşük çözünürlüklü piksel tuvali.</summary>
public sealed class Canvas
{
    public readonly int W, H;
    public readonly uint[] Px;
    public int Top;     // bu satırın üstü çizilmez (pencere bandı)
    public int OffX;    // ekran sarsıntısı

    public Canvas(int w, int h)
    {
        W = w; H = h;
        Px = new uint[w * h];
    }

    public void Clear(int top)
    {
        Top = Math.Clamp(top, 0, H);
        Array.Clear(Px, Top * W, (H - Top) * W);
    }

    public void Put(int x, int y, uint c)
    {
        x += OffX;
        if ((uint)x >= (uint)W || y < Top || y >= H || c == 0) return;
        int i = y * W + x;
        uint a = c >> 24;
        if (a == 255) { Px[i] = c; return; }
        uint d = Px[i];
        uint ia = 255 - a;
        uint rb = ((d & 0x00FF00FFu) * ia >> 8) & 0x00FF00FFu;
        uint ag = (((d >> 8) & 0x00FF00FFu) * ia) & 0xFF00FF00u;
        Px[i] = c + rb + ag;
    }

    public void Rect(int x, int y, int w, int h, uint c)
    {
        for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
                Put(x + i, y + j, c);
    }

    /// <summary>Sprite'ı alt-orta çapa noktasından çizer.</summary>
    public void Sprite(Sprite s, int ax, int ay, bool flip, uint flash = 0, float alpha = 1f, uint outline = 0)
    {
        int x0 = ax - (flip ? s.W - 1 - s.AX : s.AX);
        int y0 = ay - s.AY;
        for (int j = 0; j < s.H; j++)
        {
            int y = y0 + j;
            if (y < Top || y >= H) continue;
            int row = j * s.W;
            for (int i = 0; i < s.W; i++)
            {
                int si = row + (flip ? s.W - 1 - i : i);
                uint c = s.P[si];
                if (c == 0) continue;
                bool o = s.O[si];
                if (flash != 0 && !o) c = flash;
                else if (outline != 0 && o) c = outline;
                if (alpha < 1f) c = Col.A(c, alpha);
                Put(x0 + i, y, c);
            }
        }
    }
}

public sealed class Sprite
{
    public int W, H, AX, AY;
    public uint[] P = Array.Empty<uint>();
    public bool[] O = Array.Empty<bool>();

    /// <summary>Metin satırlarından sprite üretir; etrafına otomatik 1 piksel kontur çizer.</summary>
    public static Sprite Build(string[] rows, IReadOnlyDictionary<char, uint> pal, uint outline, int ax = -1)
    {
        int iw = 0;
        foreach (var r in rows) iw = Math.Max(iw, r.Length);
        int ih = rows.Length;
        bool ol = outline != 0;
        int pad = ol ? 1 : 0;
        var s = new Sprite { W = iw + pad * 2, H = ih + pad * 2 };
        s.P = new uint[s.W * s.H];
        s.O = new bool[s.W * s.H];

        for (int y = 0; y < ih; y++)
            for (int x = 0; x < rows[y].Length; x++)
            {
                char ch = rows[y][x];
                if (ch == '.' || ch == ' ') continue;
                if (pal.TryGetValue(ch, out var c)) s.P[(y + pad) * s.W + x + pad] = c;
            }

        if (ol)
        {
            var solid = (uint[])s.P.Clone();
            for (int y = 0; y < s.H; y++)
                for (int x = 0; x < s.W; x++)
                {
                    int i = y * s.W + x;
                    if (solid[i] != 0) continue;
                    bool near = (x > 0 && solid[i - 1] != 0) || (x < s.W - 1 && solid[i + 1] != 0) ||
                                (y > 0 && solid[i - s.W] != 0) || (y < s.H - 1 && solid[i + s.W] != 0);
                    if (near) { s.P[i] = outline; s.O[i] = true; }
                }
        }

        s.AX = ax >= 0 ? ax : s.W / 2;
        s.AY = s.H - 1;
        return s;
    }

    /// <summary>Nefes alma karesi: ayaklar sabit, gövde 1 piksel aşağı iner.</summary>
    public static string[] Breathe(string[] rows, int keepBottom)
    {
        var res = new string[rows.Length];
        int split = rows.Length - keepBottom;
        res[0] = new string('.', rows[0].Length);
        for (int i = 1; i < split; i++) res[i] = rows[i - 1];
        for (int i = split; i < rows.Length; i++) res[i] = rows[i];
        return res;
    }

    public static string[] Join(params string[][] parts)
    {
        var list = new List<string>();
        foreach (var p in parts) list.AddRange(p);
        return list.ToArray();
    }
}

/// <summary>3x5 piksel yazı tipi (Türkçe harflerle).</summary>
public static class PixelFont
{
    /// <summary>Ortalanmış yazının sol kenarı; ekranın dışına taşmasın diye kenarlara yaslanır.</summary>
    public static int CenterX(Canvas c, int cx, int width) => Math.Clamp(cx - width / 2, 1, Math.Max(1, c.W - width - 1));

    private static readonly Dictionary<char, string> G = new()
    {
        ['A'] = ".x.x.xxxxx.xx.x", ['B'] = "xx.x.xxx.x.xxx.", ['C'] = ".xxx..x..x...xx",
        ['D'] = "xx.x.xx.xx.xxx.", ['E'] = "xxxx..xx.x..xxx", ['F'] = "xxxx..xx.x..x..",
        ['G'] = ".xxx..x.xx.x.xx", ['H'] = "x.xx.xxxxx.xx.x", ['I'] = "xxx.x..x..x.xxx",
        ['J'] = "..x..x..xx.x.x.", ['K'] = "x.xx.xxx.x.xx.x", ['L'] = "x..x..x..x..xxx",
        ['M'] = "x.xxxxxxxx.xx.x", ['N'] = "xx.x.xx.xx.xx.x", ['O'] = ".x.x.xx.xx.x.x.",
        ['P'] = "xx.x.xxx.x..x..", ['Q'] = ".x.x.xx.xxx..xx", ['R'] = "xx.x.xxx.x.xx.x",
        ['S'] = ".xxx...x...xxx.", ['T'] = "xxx.x..x..x..x.", ['U'] = "x.xx.xx.xx.xxxx",
        ['V'] = "x.xx.xx.xx.x.x.", ['W'] = "x.xx.xxxxxxxx.x", ['X'] = "x.xx.x.x.x.xx.x",
        ['Y'] = "x.xx.x.x..x..x.", ['Z'] = "xxx..x.x.x..xxx",
        ['0'] = "xxxx.xx.xx.xxxx", ['1'] = ".x.xx..x..x.xxx", ['2'] = "xx...x.x.x..xxx",
        ['3'] = "xx...x.x...xxx.", ['4'] = "x.xx.xxxx..x..x", ['5'] = "xxxx..xx...xxx.",
        ['6'] = ".xxx..xxxx.xxxx", ['7'] = "xxx..x.x..x..x.", ['8'] = "xxxx.xxxxx.xxxx",
        ['9'] = "xxxx.xxxx..xxx.",
        ['!'] = ".x..x..x.....x.", ['?'] = "xx...x.x.....x.", ['+'] = "....x.xxx.x....",
        ['-'] = "......xxx......", ['.'] = ".............x.", [':'] = "....x.....x....",
        ['*'] = "x.xxxxxxx.x....", ['/'] = "..x..x.x.x..x..",
    };

    private static readonly CultureInfo Tr = new("tr-TR");

    public static int Width(string s)
    {
        int w = 0;
        foreach (char ch in s) w += ch == ' ' ? 3 : 4;
        return Math.Max(0, w - 1);
    }

    /// <summary>Konturlu metin. y: harf gövdesinin üst satırı. scale: piksel büyütme.</summary>
    public static void Draw(Canvas c, string text, int x, int y, uint color, uint outline, int scale = 1)
    {
        var s = text.ToUpper(Tr);
        if (outline != 0) Pass(c, s, x, y, outline, true, scale);
        Pass(c, s, x, y, color, false, scale);
    }

    private static void Pass(Canvas c, string s, int x, int y, uint col, bool ol, int k)
    {
        int gx = 0;
        foreach (char raw in s)
        {
            if (raw == ' ') { gx += 3; continue; }
            char ch = raw;
            string mark = "", under = "";
            switch (raw)
            {
                case 'Ç': ch = 'C'; under = ".x."; break;
                case 'Ş': ch = 'S'; under = ".x."; break;
                case 'Ğ': ch = 'G'; mark = "xxx"; break;
                case 'İ': ch = 'I'; mark = ".x."; break;
                case 'Ö': ch = 'O'; mark = "x.x"; break;
                case 'Ü': ch = 'U'; mark = "x.x"; break;
            }
            if (G.TryGetValue(ch, out var g))
            {
                for (int i = 0; i < 15; i++)
                    if (g[i] == 'x') Dot(c, x, y, gx + i % 3, i / 3, col, ol, k);
                for (int i = 0; i < mark.Length; i++)
                    if (mark[i] == 'x') Dot(c, x, y, gx + i, -2, col, ol, k);
                for (int i = 0; i < under.Length; i++)
                    if (under[i] == 'x') Dot(c, x, y, gx + i, 5, col, ol, k);
            }
            gx += 4;
        }
    }

    private static void Dot(Canvas c, int x, int y, int gx, int gy, uint col, bool ol, int k)
    {
        int px = x + gx * k, py = y + gy * k;
        if (!ol)
        {
            for (int j = 0; j < k; j++)
                for (int i = 0; i < k; i++)
                    c.Put(px + i, py + j, col);
            return;
        }
        for (int j = -1; j <= k; j++)
            for (int i = -1; i <= k; i++)
            {
                bool corner = (i == -1 || i == k) && (j == -1 || j == k);
                if (!corner) c.Put(px + i, py + j, col);
            }
    }
}
