using System.Collections.Generic;

namespace Tasklings;

public enum Kind { Jole, Mantar, Kor, Taskafa, Vizviz }

/// <summary>Bir türün tüm kareleri. Hepsi sağa bakacak şekilde çizildi.</summary>
public sealed class SpeciesArt
{
    public Sprite Idle0 = null!, Idle1 = null!, Walk0 = null!, Walk1 = null!;
    public Sprite Wind = null!, Strike = null!, Air = null!;
}

public static class Art
{
    public static readonly Dictionary<Kind, SpeciesArt> Species = new();
    public static Sprite SwordUp = null!, SwordFwd = null!, Fireball = null!;
    public static Sprite WingsUp = null!, WingsDown = null!;
    public static Sprite Crown = null!, Heart = null!, Ghost = null!, Star = null!;

    private static Dictionary<char, uint> P(params (char k, string hex)[] e)
    {
        var d = new Dictionary<char, uint>();
        foreach (var (k, hex) in e) d[k] = Col.Hex(hex);
        return d;
    }

    static Art()
    {
        BuildJole();
        BuildMantar();
        BuildKor();
        BuildTaskafa();
        BuildVizviz();
        BuildExtras();
    }

    // ───────────── Jöle: zıplayarak gezen, gövdesiyle çarpan balçık ─────────────
    private static void BuildJole()
    {
        var pal = P(('a', "#C4F7FF"), ('b', "#52C6EC"), ('c', "#2B86C4"), ('w', "#FFFFFF"),
                    ('e', "#122640"), ('m', "#122640"), ('p', "#FF8FBE"));
        uint ol = Col.Hex("#10294A");

        string[] idle =
        {
            "....bbbbbb....",
            "..bbaaabbbbb..",
            ".bawwabbbbbbb.",
            ".baaabbbbbbbb.",
            "bbabbbbbbbbbbc",
            "bbbbbbebbbebbc",
            "bbbbbbebbbebbc",
            "bbbbbpbbmbbpcc",
            "cbbbbbbbbbbbcc",
            ".cccccccccccc.",
        };
        string[] squash =
        {
            "....bbbbbbbb....",
            "..bbaaabbbbbbb..",
            ".bawwabbbbbbbbb.",
            "bbaaabbbebbbebbc",
            "bbbbbbbbebbbebbc",
            "bbbbbbbpbbmbbpcc",
            "cbbbbbbbbbbbbbcc",
            ".cccccccccccccc.",
        };
        string[] stretch =
        {
            "....bbbb....",
            "...baabbb...",
            "..bawwabbb..",
            ".baaabbbbbb.",
            ".babbbbbbbc.",
            "bbbbbebbbebc",
            "bbbbbebbbebc",
            "bbbbpbbmbbpc",
            "bbbbbbbbbbbc",
            "cbbbbbbbbbcc",
            ".cbbbbbbbcc.",
            "..cccccccc..",
        };

        var i0 = Sprite.Build(idle, pal, ol);
        var sq = Sprite.Build(squash, pal, ol);
        var st = Sprite.Build(stretch, pal, ol);
        Species[Kind.Jole] = new SpeciesArt
        {
            Idle0 = i0, Idle1 = sq, Walk0 = st, Walk1 = sq, Wind = sq, Strike = st, Air = st,
        };
    }

    // ───────────── Mantar Muhafız: kılıçlı, dengeli dövüşçü ─────────────
    private static void BuildMantar()
    {
        var pal = P(('R', "#E5484D"), ('r', "#FF8A80"), ('S', "#A32635"), ('w', "#FFF4E6"),
                    ('u', "#D8C3AE"), ('s', "#F6DDBE"), ('t', "#D9B48F"), ('e', "#2B1B17"),
                    ('p', "#FF9E9E"), ('l', "#6B4226"), ('m', "#9C6B43"));
        uint ol = Col.Hex("#3A1418");

        string[] body =
        {
            "....RRRRRR....",
            "..RrrRRRwwRR..",
            ".RrwwRRRwwRRR.",
            "RRrwwRRRRRRwwS",
            "RRRRRRwwRRRwwS",
            "SRRRRRwwRRRRSS",
            ".SSSSSSSSSSSS.",
            "..uuuuuuuuuu..",
            "...ssssssst...",
            "...sssessest..",
            "...sssessest..",
            "...sspsssspt..",
            "....tttttt....",
        };
        string[] feetIdle = { "....mm..mm....", "...lll..lll..." };
        string[] feetA = { "...mm.....mm..", "..lll.....lll." };
        string[] feetB = { ".....mmmm.....", ".....llll....." };

        var idle = Sprite.Join(body, feetIdle);
        Species[Kind.Mantar] = new SpeciesArt
        {
            Idle0 = Sprite.Build(idle, pal, ol),
            Idle1 = Sprite.Build(Sprite.Breathe(idle, 2), pal, ol),
            Walk0 = Sprite.Build(Sprite.Join(body, feetA), pal, ol),
            Walk1 = Sprite.Build(Sprite.Join(body, feetB), pal, ol),
            Wind = Sprite.Build(Sprite.Breathe(idle, 2), pal, ol),
            Strike = Sprite.Build(Sprite.Join(body, feetA), pal, ol),
            Air = Sprite.Build(Sprite.Join(body, feetB), pal, ol),
        };

        var sw = P(('b', "#E3EAF2"), ('B', "#8A9BB0"), ('h', "#6B4423"), ('g', "#E8C547"));
        uint sol = Col.Hex("#1E2530");
        SwordUp = Sprite.Build(new[] { ".b.", ".bB", ".bB", ".bB", "ggg", ".h." }, sw, sol);
        SwordFwd = Sprite.Build(new[] { ".g.......", "hgbbbbbbb", ".gBBBBBB." }, sw, sol);
    }

    // ───────────── Kor: süzülen alev ruhu, uzaktan ateş topu atar ─────────────
    private static void BuildKor()
    {
        var pal = P(('y', "#FFF6C2"), ('o', "#FFC24B"), ('O', "#FF8A2B"), ('r', "#E8452C"),
                    ('e', "#3A1208"));
        var hot = P(('y', "#FFFFFF"), ('o', "#FFF6C2"), ('O', "#FFC24B"), ('r', "#FF8A2B"),
                    ('e', "#3A1208"));
        uint ol = Col.Hex("#4A1408");

        string[] bottom =
        {
            "..rOOOoOOr..",
            "..rOoooooOr.",
            ".rOooyyyooOr",
            ".rOoyyyyyoOr",
            ".rOoyeyyeyOr",
            ".rOoyeyyeyOr",
            ".rOooyyyyoOr",
            "..rOoooooOr.",
            "...rrOOOrr..",
            ".....rrr....",
        };
        string[] topA = { ".....r......", "....rO..r...", "....rOr.r...", "...rOOrrO..." };
        string[] topB = { "........r...", "...r...Or...", "...rO.rOr...", "...rOrrOOr.." };

        var a = Sprite.Join(topA, bottom);
        var b = Sprite.Join(topB, bottom);
        Species[Kind.Kor] = new SpeciesArt
        {
            Idle0 = Sprite.Build(a, pal, ol),
            Idle1 = Sprite.Build(b, pal, ol),
            Walk0 = Sprite.Build(a, pal, ol),
            Walk1 = Sprite.Build(b, pal, ol),
            Wind = Sprite.Build(a, hot, ol),
            Strike = Sprite.Build(b, hot, ol),
            Air = Sprite.Build(b, pal, ol),
        };

        var fp = P(('y', "#FFF6C2"), ('o', "#FFC24B"), ('O', "#FF8A2B"), ('r', "#E8452C"));
        Fireball = Sprite.Build(new[] { "..rOy.", ".rOyyy", "rOoyyy", ".rOyy." }, fp, Col.Hex("#5A1A08"));
    }

    // ───────────── Taşkafa: yavaş ama ağır yumruklu taş dev ─────────────
    private static void BuildTaskafa()
    {
        var pal = P(('a', "#CBD2D9"), ('b', "#9AA3AD"), ('c', "#6E7781"), ('d', "#4A525C"),
                    ('m', "#7BC67E"), ('M', "#4E9A55"), ('e', "#FFD54A"), ('k', "#3A4048"));
        uint ol = Col.Hex("#20252B");

        string[] head =
        {
            ".....mmMm.......",
            "...aabbbbbc.....",
            "..abbbbbbbbc....",
            ".abbbkbbbbbbc...",
            ".abbbbkbbbbbbc..",
            ".abbbbbbebbbebc.",
            ".abbbbbbebbbebc.",
            ".cbbbbbbbbbbbbc.",
        };
        string[] arms =
        {
            "aacbbbbddddbbcaa",
            "abccbbbbbbbbccba",
            "abbcccbbbbcccbba",
            "cbbc.cccccc.cbbc",
            "cccc........cccc",
        };
        string[] punch =
        {
            "aacbbbbddddbbccaaa",
            "abccbbbbbbbbcbbbba",
            "abbcccbbbbcccbbbbc",
            "cbbc.cccccc..cccc.",
            "cccc..............",
        };
        string[] feetIdle = { "..cccc....cccc..", "..dddd....dddd.." };
        string[] feetA = { ".cccc......cccc.", ".dddd......dddd." };
        string[] feetB = { "....cccccccc....", "....dddddddd...." };

        var idle = Sprite.Join(head, arms, feetIdle);
        const int ax = 9; // yumruk karesi genişse de gövde kaymasın
        Species[Kind.Taskafa] = new SpeciesArt
        {
            Idle0 = Sprite.Build(idle, pal, ol, ax),
            Idle1 = Sprite.Build(Sprite.Breathe(idle, 2), pal, ol, ax),
            Walk0 = Sprite.Build(Sprite.Join(head, arms, feetA), pal, ol, ax),
            Walk1 = Sprite.Build(Sprite.Join(head, arms, feetB), pal, ol, ax),
            Wind = Sprite.Build(Sprite.Breathe(idle, 2), pal, ol, ax),
            Strike = Sprite.Build(Sprite.Join(head, punch, feetIdle), pal, ol, ax),
            Air = Sprite.Build(Sprite.Join(head, arms, feetB), pal, ol, ax),
        };
    }

    // ───────────── Vızvız: hızlı, uçan, iğneli arı ─────────────
    private static void BuildVizviz()
    {
        var pal = P(('y', "#FFD43B"), ('Y', "#E0A800"), ('k', "#2B2116"), ('s', "#FFF7C2"),
                    ('t', "#B86E00"), ('e', "#1A1A1A"), ('w', "#FFFFFF"), ('p', "#FF8FA0"));
        uint ol = Col.Hex("#2E1F08");

        string[] body =
        {
            "...........k.k.",
            "...syksyk...kk.",
            ".syykyykyY.sss.",
            "tyyykyykyYsyyyy",
            "tYyykyykyYyywey",
            "tYyykyykyYyykky",
            ".YYykyykyYyyyp.",
            "..YYkYYkY..YY..",
        };
        var s = Sprite.Build(body, pal, ol);
        Species[Kind.Vizviz] = new SpeciesArt
        {
            Idle0 = s, Idle1 = s, Walk0 = s, Walk1 = s, Wind = s, Strike = s, Air = s,
        };

        var wp = P(('w', "#EAF8FF"), ('W', "#A9D8F5"));
        uint wol = Col.Hex("#5C7C99");
        WingsUp = Sprite.Build(new[] { ".ww.", "wWWw", "wWw." }, wp, wol);
        WingsDown = Sprite.Build(new[] { "wWw.", "wWWw", ".ww." }, wp, wol);
    }

    private static void BuildExtras()
    {
        Crown = Sprite.Build(new[] { "g.g.g", "ggggg", "GgGgG" },
            P(('g', "#FFD54A"), ('G', "#E09A1B")), Col.Hex("#5A3A00"));
        Heart = Sprite.Build(new[] { "rr.rr", "rrrrr", ".rrr.", "..r.." },
            P(('r', "#FF5C8A")), Col.Hex("#5A1028"));
        Ghost = Sprite.Build(new[] { ".www.", "wwwww", "wewew", "wwwww", "wwwww", "w.w.w" },
            P(('w', "#EEF4FF"), ('e', "#2A3550")), Col.Hex("#7D8BA8"));
        Star = Sprite.Build(new[] { ".y.", "yyy", ".y." }, P(('y', "#FFE45C")), 0);
    }
}
