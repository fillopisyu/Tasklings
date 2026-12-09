using System;
using System.Collections.Generic;
using System.Linq;

namespace Tasklings;

public enum St { Spawn, Idle, Walk, Chase, Windup, Strike, Recover, Hurt, Held, Air, Dizzy, Celebrate, Dead }

public sealed class Species
{
    public Kind Kind;
    public string Name = "";
    public int Hp, DmgMin, DmgMax;
    public float Speed, Range, Cooldown, Windup, Hover;
    public bool Ranged;
    public uint Blood; // vuruş kıvılcımı rengi

    public static readonly Species[] All =
    {
        new() { Kind = Kind.Jole,    Name = "Slime",    Hp = 22, DmgMin = 3, DmgMax = 5, Speed = 20, Range = 9,  Cooldown = 1.1f, Windup = 0.35f, Blood = Col.Hex("#7FDBFF") },
        new() { Kind = Kind.Mantar,  Name = "Shroom",  Hp = 30, DmgMin = 4, DmgMax = 6, Speed = 13, Range = 14, Cooldown = 1.3f, Windup = 0.30f, Blood = Col.Hex("#FF8A80") },
        new() { Kind = Kind.Kor,     Name = "Ember",     Hp = 18, DmgMin = 3, DmgMax = 6, Speed = 15, Range = 80, Cooldown = 2.0f, Windup = 0.45f, Hover = 3, Ranged = true, Blood = Col.Hex("#FFC24B") },
        new() { Kind = Kind.Taskafa, Name = "Rockhead", Hp = 48, DmgMin = 6, DmgMax = 9, Speed = 7,  Range = 14, Cooldown = 2.3f, Windup = 0.50f, Blood = Col.Hex("#CBD2D9") },
        new() { Kind = Kind.Vizviz,  Name = "Buzz",  Hp = 14, DmgMin = 2, DmgMax = 4, Speed = 28, Range = 10, Cooldown = 0.7f, Windup = 0.20f, Hover = 13, Blood = Col.Hex("#FFE45C") },
    };
}

public sealed class Creature
{
    private static int _ids;
    public readonly int Id = ++_ids;
    public Species Sp = null!;
    public SpeciesArt Art = null!;
    public string Name = "";
    public float X, Y, VX, VY;
    public int Face = 1;
    public float Hp; public int MaxHp;
    public int Lv = 1, Xp, Kills;
    public St State = St.Spawn;
    public float T, Dur, Anim;
    public Creature? Target;
    public float Cd, Flash, Calm, Buff, HurtShow, HopY, HopPhase;
    public bool Visible, Thrown, Burst, Remove, Moved;
    public bool FightHero; // şövalyeyle düelloda
    public float Power = 1; // şövalyenin seviyesine göre can/hasar çarpanı
    public readonly HashSet<int> ThrowHits = new();

    public bool Alive => State != St.Dead && State != St.Spawn;
    public float Hover => Sp.Hover > 0 ? Sp.Hover + MathF.Sin(Anim * 4f + Id) * 1.5f : 0f;
}

public struct Particle
{
    public float X, Y, VX, VY, Life, Max, G;
    public uint C;
    public bool Bounce;
}

public sealed class Projectile
{
    public float X, Y, VX, Life;
    public Creature Owner = null!;
    public int Dmg;
    public bool Crit;
}

public sealed class FloatText
{
    public string S = "";
    public float X, Y, Life, Max;
    public uint C;
    public int Scale = 1;
}

public sealed class FloatIcon
{
    public Sprite S = null!;
    public float X, Y, VY, Life, Max;
}

public sealed class World
{
    public readonly int W, H, Ground;
    public readonly List<Creature> Mobs = new();
    private readonly List<Projectile> _shots = new();
    private readonly List<FloatText> _texts = new();
    private readonly List<FloatIcon> _icons = new();
    private Particle[] _parts = new Particle[1500];
    private int _partCount;
    private readonly Random R = new();

    public bool Peace;
    public bool ShowNumbers;
    private float _duelGap = 1.5f, _time;
    public int Population = 5;
    public Creature? Hovered;
    public bool HeroHovered;
    public readonly Hero Hero;
    private float _hitStop;
    public Creature? Champion { get; private set; }
    public int Fights;
    public event Action? ChampionChanged;

    private float _spawnTimer = 0.4f, _engageTimer, _shake;
    private int _initialSpawns;

    // fare
    private Creature? _press, _held;
    private bool _pressHero;
    private float _pressX, _pressY, _mx, _my, _mvx, _mvy;

    private static readonly string[] Names =
    {
        "Bıdık", "Pofuduk", "Gıdık", "Zıpır", "Fıstık", "Cücük", "Tosun", "Paşa", "Boncuk", "Kıtır",
        "Zuzu", "Lokum", "Tombi", "Cingöz", "Haylaz", "Çakıl", "Sucuk", "Pamuk", "Badem", "Leblebi",
        "Kaju", "Tarçın", "Mısır", "Hamsi", "Köfte", "Pişi", "Simit", "Gofret", "Bulut", "Şimşek",
        "Fındık", "Çıtır", "Kuzu", "Velet", "Karpuz", "Pırtık", "Dodo", "Tonton", "Mıncır", "Cıvık",
    };

    public World(int w, int h, int ground)
    {
        W = w; H = h; Ground = ground;
        Hero = new Hero(this);
    }

    public bool Busy => _partCount > 0 || _shots.Count > 0 || _shake > 0 || _held != null || Hero.Busy ||
                        Mobs.Any(m => m.State is St.Chase or St.Windup or St.Strike or St.Recover or St.Hurt
                                          or St.Air or St.Spawn or St.Dead or St.Celebrate);

    // ═══════════════════════════ Güncelleme ═══════════════════════════

    public void Update(float dt)
    {
        if (_shake > 0) _shake -= dt;
        _time += dt;

        // Vuruş anı donması: her şey bir an durur, darbe "hissedilir"
        if (_hitStop > 0)
        {
            _hitStop -= dt;
            return;
        }

        SpawnManager(dt);

        _engageTimer -= dt;
        if (_engageTimer <= 0)
        {
            _engageTimer = 0.4f;
            Engage();
        }

        foreach (var m in Mobs.ToArray())
        {
            UpdateMob(m, dt);
            // Havada değilse kimse zeminin altında (görev çubuğunun içinde) kalmasın
            if (m.Y > Ground && m.State is not (St.Air or St.Held or St.Spawn)) m.Y = Ground;
        }
        Hero.Update(dt);
        Separate(dt);
        Mobs.RemoveAll(m => m.Remove);

        UpdateShots(dt);
        UpdateParticles(dt);
        UpdateTexts(dt);

        var champ = Mobs.Where(m => m.Alive && m.Lv >= 2).OrderByDescending(m => m.Lv).ThenByDescending(m => m.Kills).FirstOrDefault();
        if (champ != Champion)
        {
            Champion = champ;
            ChampionChanged?.Invoke();
        }
    }

    private void SpawnManager(float dt)
    {
        int count = Mobs.Count(m => m.State != St.Dead);
        if (count >= Population) return;
        _spawnTimer -= dt;
        if (_spawnTimer > 0) return;

        Spawn();
        _initialSpawns++;
        _spawnTimer = _initialSpawns < Population ? 0.5f + R.NextSingle() * 0.6f : 5f + R.NextSingle() * 9f;
    }

    /// <summary>Elle çağırma dahil, sahnede aynı anda olabilecek en fazla yaratık.</summary>
    public const int HardCap = 12;

    public bool Spawn(Kind? kind = null)
    {
        if (Mobs.Count(m => m.State != St.Dead) >= HardCap) return false;
        Species sp;
        if (kind is Kind k) sp = Species.All.First(s => s.Kind == k);
        else
        {
            // En az olan türden seç ki çeşitlilik olsun
            var counts = Species.All.ToDictionary(s => s, s => Mobs.Count(m => m.Sp == s && m.State != St.Dead));
            int min = counts.Values.Min();
            var pool = counts.Where(p => p.Value == min).Select(p => p.Key).ToArray();
            sp = pool[R.Next(pool.Length)];
        }

        float x = 40;
        for (int tries = 0; tries < 12; tries++)
        {
            x = 30 + R.NextSingle() * (W - 60);
            if (Mobs.All(m => MathF.Abs(m.X - x) > 30)) break;
        }

        var used = Mobs.Select(m => m.Name).ToHashSet();
        var free = Names.Where(n => !used.Contains(n)).ToArray();
        var c = new Creature
        {
            Sp = sp,
            Art = Art.Species[sp.Kind],
            Name = free.Length > 0 ? free[R.Next(free.Length)] : Names[R.Next(Names.Length)],
            X = x,
            Y = Ground,
            Face = R.Next(2) == 0 ? -1 : 1,
            MaxHp = sp.Hp,
            Hp = sp.Hp,
            Calm = 3 + R.NextSingle() * 4,
        };
        Set(c, St.Spawn);
        Mobs.Add(c);
        return true;
    }

    private void Set(Creature m, St s)
    {
        m.State = s;
        m.T = 0;
    }

    private void UpdateMob(Creature m, float dt)
    {
        m.T += dt;
        m.Anim += dt;
        m.Moved = false;
        if (m.Flash > 0) m.Flash -= dt;
        if (m.Cd > -5) m.Cd -= dt;
        if (m.Calm > 0) m.Calm -= dt;
        if (m.Buff > 0)
        {
            m.Buff -= dt;
            if (R.NextSingle() < dt * 6) Spark(m.X + R.Next(-6, 7), m.Y - m.Hover - R.Next(2, 14), Col.Hex("#FFE45C"), 1, 20);
        }
        if (m.HurtShow > 0) m.HurtShow -= dt;

        var sp = m.Sp;
        switch (m.State)
        {
            case St.Spawn:
                Portal(m, dt);
                if (m.T > 1.0f)
                {
                    m.Visible = true;
                    Set(m, St.Air);
                    m.Y = Ground - 30;
                    m.VX = 0; m.VY = 0;
                    m.Thrown = false;
                    Burst(m.X, Ground - 30, 14, Col.Hex("#C9A2FF"), 70);
                }
                break;

            case St.Idle:
                Settle(m, dt);
                if (m.FightHero && Hero.Alive) { Set(m, St.Chase); break; }
                if (m.T > m.Dur)
                {
                    if (R.NextSingle() < 0.65f)
                    {
                        m.Face = R.Next(2) == 0 ? -1 : 1;
                        Set(m, St.Walk);
                        m.Dur = 1.5f + R.NextSingle() * 3.5f;
                    }
                    else
                    {
                        Set(m, St.Idle);
                        m.Dur = 1f + R.NextSingle() * 3f;
                    }
                }
                break;

            case St.Walk:
                Settle(m, dt);
                if (m.FightHero && Hero.Alive) { Set(m, St.Chase); break; }
                Move(m, m.Face * sp.Speed * dt, turn: true);
                if (Blocked(m)) m.Face = -m.Face; // önündekiyle itişmek yerine geri dön
                if (m.T > m.Dur) { Set(m, St.Idle); m.Dur = 1f + R.NextSingle() * 2.5f; }
                break;

            case St.Chase:
            {
                Settle(m, dt);
                float tx;
                if (m.FightHero)
                {
                    if (!Hero.Alive) { m.FightHero = false; Set(m, St.Celebrate); break; }
                    tx = Hero.X;
                }
                else
                {
                    var t = m.Target;
                    if (t == null || !t.Alive) { m.Target = null; Set(m, St.Idle); m.Dur = 0.8f; break; }
                    tx = t.X;
                }
                float dx = tx - m.X;
                m.Face = dx >= 0 ? 1 : -1;
                float dist = MathF.Abs(dx);
                if (m.FightHero)
                {
                    // Birbirine yapışmadan, karşı karşıya dur ve sırayla vur
                    float stop = sp.Ranged ? 42 : Gap(m) + 1;
                    if (dist > stop) Move(m, m.Face * sp.Speed * 1.35f * dt, turn: false);
                    else if (dist < stop - 4) Move(m, -m.Face * sp.Speed * 0.8f * dt, turn: false);
                    bool heroSwinging = Hero.State == HSt.Attack;
                    if (dist <= stop + 3 && m.Cd <= 0 && (!heroSwinging || m.Cd < -0.9f)) Set(m, St.Windup);
                    break;
                }
                float reach = Reach(m, m.Target!);
                if (sp.Ranged && dist < 28) Move(m, -m.Face * sp.Speed * dt, turn: false);
                else if (dist > (sp.Ranged ? sp.Range * 0.75f : reach - 2)) Move(m, m.Face * sp.Speed * 1.35f * dt, turn: false);
                else if (!sp.Ranged && dist < reach - 6) Move(m, -m.Face * sp.Speed * 0.8f * dt, turn: false);
                if (dist <= reach + 2 && m.Cd <= 0) Set(m, St.Windup);
                break;
            }

            case St.Windup:
                Settle(m, dt);
                if (m.FightHero)
                {
                    m.Face = Hero.X >= m.X ? 1 : -1;
                    if (!sp.Ranged) Move(m, -m.Face * 7 * dt, turn: false); // geri çekilip güç toplar
                }
                else if (m.Target is { Alive: true } tt) m.Face = tt.X >= m.X ? 1 : -1;
                if (sp.Kind == Kind.Kor && R.NextSingle() < dt * 30)
                {
                    float a = R.NextSingle() * MathF.Tau;
                    Add(new Particle
                    {
                        X = m.X + m.Face * 6 + MathF.Cos(a) * 8, Y = m.Y - m.Hover - 8 + MathF.Sin(a) * 8,
                        VX = -MathF.Cos(a) * 30, VY = -MathF.Sin(a) * 30, Life = 0.25f, Max = 0.25f, C = Col.Hex("#FFC24B"),
                    });
                }
                if (m.T >= sp.Windup) { DoStrike(m); Set(m, St.Strike); }
                break;

            case St.Strike:
                Settle(m, dt);
                if (!sp.Ranged) Move(m, m.Face * (sp.Kind == Kind.Jole ? 110 : 70) * dt * MathF.Max(0, 1 - m.T / 0.18f), turn: false);
                if (m.T > 0.2f) Set(m, St.Recover);
                break;

            case St.Recover:
                Settle(m, dt);
                if (m.T > 0.3f)
                {
                    m.Cd = sp.Cooldown * (0.85f + R.NextSingle() * 0.3f);
                    Set(m, m.Target is { Alive: true } ? St.Chase : St.Idle);
                    m.Dur = 1;
                }
                break;

            case St.Hurt:
                Settle(m, dt);
                Move(m, m.VX * dt, turn: false);
                m.VX *= MathF.Pow(0.01f, dt);
                if (m.T > 0.28f) { Set(m, m.Target is { Alive: true } ? St.Chase : St.Idle); m.Dur = 1; }
                break;

            case St.Held:
                break;

            case St.Air:
                m.VY += 520 * dt;
                m.X += m.VX * dt;
                m.Y += m.VY * dt;
                if (m.X < 6) { m.X = 6; m.VX = MathF.Abs(m.VX) * 0.5f; }
                if (m.X > W - 6) { m.X = W - 6; m.VX = -MathF.Abs(m.VX) * 0.5f; }
                if (m.Y < 4) { m.Y = 4; m.VY = MathF.Abs(m.VY) * 0.3f; }
                if (m.Thrown) ThrowCollide(m);

                if (sp.Hover > 0 && m.T > 0.35f && m.VY > -40)
                {
                    // Uçanlar havada toparlanır
                    m.Thrown = false;
                    if (m.Y < Ground - 30) { m.VX *= MathF.Pow(0.05f, dt); break; }
                    m.Y = MathF.Min(m.Y, Ground); // hızlı düşerken zeminin altına geçmiş olabilir
                    Set(m, St.Idle); m.Dur = 1; m.VX = 0; m.VY = 0;
                    break;
                }
                if (m.Y >= Ground)
                {
                    m.Y = Ground;
                    if (m.VY > 170)
                    {
                        m.VY *= -0.35f;
                        m.VX *= 0.6f;
                        Dust(m.X, Ground, 6);
                        if (m.Thrown) Shake(0.08f);
                    }
                    else
                    {
                        Dust(m.X, Ground, 4);
                        m.VX = 0; m.VY = 0;
                        Set(m, m.Thrown ? St.Dizzy : St.Idle);
                        m.Dur = 0.8f;
                        m.Thrown = false;
                    }
                }
                break;

            case St.Dizzy:
                Settle(m, dt);
                if (m.T > 1.6f) { Set(m, St.Idle); m.Dur = 0.6f; }
                break;

            case St.Celebrate:
                Settle(m, dt);
                m.HopY = -MathF.Abs(MathF.Sin(m.T * 9f)) * 5f;
                if (m.T > 1.4f)
                {
                    m.HopY = 0;
                    Set(m, St.Idle);
                    m.Dur = 1;
                    m.Calm = 8 + R.NextSingle() * 10;
                }
                break;

            case St.Dead:
                if (!m.Burst) { Disintegrate(m); m.Burst = true; }
                if (m.T > 0.1f) m.Remove = true;
                break;
        }

        // Jöle zıplaya zıplaya yürür
        if (sp.Kind == Kind.Jole && m.State is not (St.Celebrate or St.Air or St.Held))
        {
            if (m.Moved)
            {
                float prev = MathF.Sin(m.HopPhase);
                m.HopPhase += dt * 8f;
                m.HopY = -MathF.Abs(MathF.Sin(m.HopPhase)) * 5f;
                if (MathF.Sign(prev) != MathF.Sign(MathF.Sin(m.HopPhase)) && R.NextSingle() < 0.5f) Dust(m.X, Ground, 2);
            }
            else m.HopY *= MathF.Pow(0.001f, dt);
        }
        else if (sp.Kind == Kind.Taskafa && m.Moved && R.NextSingle() < dt * 3) Dust(m.X - m.Face * 5, Ground, 2);
    }

    private void Settle(Creature m, float dt)
    {
        if (m.Y < Ground) m.Y = MathF.Min(Ground, m.Y + 70 * dt);
        else m.Y = Ground; // görev çubuğunun içine asla girmesin
    }

    private void Move(Creature m, float dx, bool turn)
    {
        if (dx == 0) return;
        m.X += dx;
        m.Moved = true;
        if (m.X < 6) { m.X = 6; if (turn) m.Face = 1; }
        if (m.X > W - 6) { m.X = W - 6; if (turn) m.Face = -1; }
    }


    /// <summary>Yakın dövüşte iki gövde iç içe girmeden vurabileceği merkez mesafesi.</summary>
    private static float Reach(Creature m, Creature t) =>
        m.Sp.Ranged ? m.Sp.Range : MathF.Max(m.Sp.Range, (m.Art.Idle0.W + t.Art.Idle0.W) / 2f + 1);

    /// <summary>Yürüdüğü yönde gövdesine değen başka bir yaratık var mı?</summary>
    private bool Blocked(Creature m)
    {
        foreach (var o in Mobs)
        {
            if (o == m || !o.Alive || !o.Visible || o.State is St.Held or St.Air) continue;
            if (o.Sp.Hover > 5 != m.Sp.Hover > 5) continue;
            float d = o.X - m.X;
            if (MathF.Sign(d) != m.Face) continue;
            if (MathF.Abs(d) < (o.Art.Idle0.W + m.Art.Idle0.W) / 2f + 1) return true;
        }
        return false;
    }

    private void Separate(float dt)
    {
        for (int i = 0; i < Mobs.Count; i++)
        {
            var a = Mobs[i];
            if (!a.Alive || a.State is St.Held or St.Air) continue;
            for (int j = i + 1; j < Mobs.Count; j++)
            {
                var b = Mobs[j];
                if (!b.Alive || b.State is St.Held or St.Air) continue;
                if (a.Target == b || b.Target == a || (a.FightHero && b.FightHero)) continue;
                if (a.Sp.Hover > 5 != b.Sp.Hover > 5) continue;
                float d = b.X - a.X;
                float need = (a.Art.Idle0.W + b.Art.Idle0.W) / 2f - 1;
                if (MathF.Abs(d) < need)
                {
                    float push = (need - MathF.Abs(d)) * 3f * dt * (d >= 0 ? 1 : -1);
                    // Düellodaki yaratık yerinde kalsın, kenardaki kenara çekilsin
                    if (a.FightHero) Move(b, push * 2, false);
                    else if (b.FightHero) Move(a, -push * 2, false);
                    else { Move(a, -push, false); Move(b, push, false); }
                }
            }
        }

        // Düellocu şövalyenin içine girmesin
        if (!Hero.Alive) return;
        foreach (var m in Mobs)
        {
            if (!m.FightHero || !m.Alive || m.State is St.Held or St.Air) continue;
            float d = m.X - Hero.X;
            float g = Gap(m) - 2;
            if (MathF.Abs(d) < g) Move(m, (d >= 0 ? 1 : -1) * (g - MathF.Abs(d)) * 8 * dt, false);
        }
    }

    // ═══════════════════════════ Kavga ═══════════════════════════

    /// <summary>Şövalyeyle yaratık arasında gövdeler üst üste binmeden kalınacak merkez mesafesi.</summary>
    /// <summary>Seviyeler sonsuza kadar artmasın: yazılar kısa, denge yerinde kalsın.</summary>
    public const int MaxLevel = 50;

    public static float Gap(Creature m) => 7 + m.Art.Idle0.W / 2f;

    private static bool Free(Creature m) => m.Alive && m.Visible && !m.FightHero && m.State is St.Idle or St.Walk;

    private void Engage()
    {
        if (Peace)
        {
            foreach (var m in Mobs) m.FightHero = false;
            foreach (var m in Mobs)
            {
                if (!Free(m) || m.Calm > 0) continue;
                var best = Mobs.FirstOrDefault(e => e != m && Free(e) && e.Calm <= 0 && MathF.Abs(e.X - m.X) < 30);
                if (best == null || R.NextSingle() > 0.25f) continue;
                m.Face = best.X >= m.X ? 1 : -1;
                best.Face = -m.Face;
                Set(m, St.Idle); m.Dur = 1.5f; m.Calm = 10;
                Set(best, St.Idle); best.Dur = 1.5f; best.Calm = 10;
                PopIcon(Art.Heart, m.X, m.Y - m.Hover - m.Art.Idle0.H - 2);
                PopIcon(Art.Heart, best.X, best.Y - best.Hover - best.Art.Idle0.H - 2);
            }
            return;
        }
        Challenge();
    }

    /// <summary>Her seferinde tek bir yaratık şövalyeye meydan okur.</summary>
    private void Challenge()
    {
        if (!Hero.Alive || Mobs.Any(m => m.FightHero && m.Alive))
        {
            _duelGap = 1.2f;
            return;
        }
        _duelGap -= 0.4f;
        if (_duelGap > 0) return;

        // Şövalyeye en yakın boştaki yaratık meydan okur
        var c = Mobs.Where(Free).OrderBy(m => MathF.Abs(m.X - Hero.X)).FirstOrDefault();
        if (c == null) return;
        c.FightHero = true;
        c.Target = null;
        MatchHero(c);
        Fights++;
        Set(c, St.Chase);
        Text("!", c.X, c.Y - c.Hover - c.Art.Idle0.H - 3, Col.Hex("#FF5C5C"), 0.6f);
    }

    /// <summary>
    /// Şövalye seviye atladıkça vuruşu güçlenir; düelloya giren yaratığı da ona göre büyüt ki
    /// her seviyede kavga birkaç vuruş sürsün, tek atışta bitmesin. Görünen seviye ve XP değişmez.
    /// </summary>
    public void MatchHero(Creature m)
    {
        float want = 1 + 0.22f * (Hero.Lv - 1);
        if (m.Power >= want) return;
        float k = want / m.Power;
        m.MaxHp = (int)MathF.Ceiling(m.MaxHp * k);
        m.Hp *= k;
        m.Power = want;
    }

    private int Roll(Creature m, out bool crit)
    {
        float dmg = (R.Next(m.Sp.DmgMin, m.Sp.DmgMax + 1) + (m.Lv - 1)) * (1 + (m.Power - 1) * 0.5f);
        if (m.Buff > 0) dmg *= 1.3f;
        crit = R.NextSingle() < 0.12f;
        if (crit) dmg *= 1.8f;
        return (int)MathF.Ceiling(dmg);
    }

    private void DoStrike(Creature m)
    {
        var sp = m.Sp;
        int dmg = Roll(m, out bool crit);
        float my = m.Y - m.Hover;

        if (sp.Ranged)
        {
            _shots.Add(new Projectile
            {
                X = m.X + m.Face * 7, Y = my - 8, VX = m.Face * 115, Life = 1.4f, Owner = m, Dmg = dmg, Crit = crit,
            });
            return;
        }

        switch (sp.Kind)
        {
            case Kind.Mantar:
                for (int i = 0; i < 10; i++)
                {
                    float a = -1.2f + i * 0.24f;
                    Add(new Particle
                    {
                        X = m.X + m.Face * (6 + MathF.Cos(a) * 8), Y = my - 6 + MathF.Sin(a) * 8,
                        VX = m.Face * 20, VY = 0, Life = 0.15f, Max = 0.15f, C = 0xFFFFFFFF,
                    });
                }
                break;
            case Kind.Taskafa:
                Shake(0.18f);
                Dust(m.X + m.Face * 12, Ground, 8);
                break;
            case Kind.Vizviz:
                Move(m, m.Face * 6, false);
                break;
        }

        if (m.FightHero)
        {
            if (Hero.Alive && MathF.Abs(Hero.X - m.X) <= Gap(m) + 8) Hero.TakeHit(dmg, m.Face);
            return;
        }

        var t = m.Target;
        if (t != null && t.Alive && t.State != St.Held && MathF.Abs(t.X - m.X) <= Reach(m, t) + 6)
            Hit(t, dmg, m, crit);
    }

    private void Hit(Creature v, int dmg, Creature? by, bool crit)
    {
        if (!v.Alive || v.State == St.Held) return;
        v.Hp -= dmg;
        v.Flash = 0.12f;
        v.HurtShow = 3f;

        float hy = v.Y - v.Hover - v.Art.Idle0.H / 2f;
        if (crit || ShowNumbers)
            Text(crit ? dmg + "!" : dmg.ToString(), v.X + R.Next(-3, 4), hy - 10,
                crit ? Col.Hex("#FFE45C") : 0xFFFFFFFF, crit ? 0.9f : 0.7f);
        Burst(v.X, hy, crit ? 14 : 8, v.Sp.Blood, crit ? 90 : 60);
        Spark(v.X, hy, 0xFFFFFFFF, crit ? 6 : 3, 50);
        if (crit) Shake(0.12f);

        int dir = by == null ? (R.Next(2) == 0 ? -1 : 1) : (v.X >= by.X ? 1 : -1);
        if (v.Hp <= 0)
        {
            Die(v, by);
            return;
        }
        if (v.State != St.Air)
        {
            v.VX = dir * (crit ? 90 : 55);
            Set(v, St.Hurt);
        }
        if (by != null && (v.Target == null || !v.Target.Alive)) v.Target = by;
    }

    private void Die(Creature v, Creature? by)
    {
        Set(v, St.Dead);
        v.Burst = false;
        foreach (var m in Mobs) if (m.Target == v) m.Target = null;

        _icons.Add(new FloatIcon { S = Art.Ghost, X = v.X, Y = v.Y - v.Hover - 6, VY = -14, Life = 1.8f, Max = 1.8f });

        if (by != null && by.Alive)
        {
            by.Kills++;
            by.Target = null;
            GainXp(by, 12 + v.Lv * 6);
            if (by.State is not (St.Air or St.Held)) Set(by, St.Celebrate);
        }
        _spawnTimer = MathF.Max(_spawnTimer, 6f + R.NextSingle() * 8f);
    }

    /// <summary>Şövalye bir yaratığı yendi.</summary>
    public void KillMob(Creature v)
    {
        Shake(0.1f);
        v.FightHero = false;
        _duelGap = 1.4f;
        Die(v, null);
    }

    /// <summary>Şövalye düştü: düellodaki yaratıklar sevinir.</summary>
    public void HeroDefeated()
    {
        foreach (var m in Mobs)
        {
            if (!m.FightHero) continue;
            m.FightHero = false;
            if (m.Alive && m.State is not (St.Air or St.Held))
            {
                GainXp(m, 25);
                Set(m, St.Celebrate);
            }
        }
    }

    /// <summary>Vuruş anı donması.</summary>
    public void Stop(float t) => _hitStop = MathF.Max(_hitStop, t);

    private void GainXp(Creature m, int xp)
    {
        if (m.Lv >= MaxLevel) return;
        m.Xp += xp;
        while (m.Lv < MaxLevel && m.Xp >= m.Lv * 20)
        {
            m.Xp -= m.Lv * 20;
            m.Lv++;
            m.MaxHp = (int)(m.MaxHp * 1.15f) + 2;
            m.Hp = m.MaxHp;
            Text("LV " + m.Lv + "!", m.X, m.Y - m.Hover - m.Art.Idle0.H - 9, Col.Hex("#7CFFB0"), 1.4f);
            for (int i = 0; i < 18; i++)
            {
                float a = i / 18f * MathF.Tau;
                Add(new Particle
                {
                    X = m.X, Y = m.Y - m.Hover - 8, VX = MathF.Cos(a) * 45, VY = MathF.Sin(a) * 45 - 20,
                    Life = 0.7f, Max = 0.7f, G = 40, C = i % 2 == 0 ? Col.Hex("#FFE45C") : Col.Hex("#7CFFB0"),
                });
            }
        }
    }

    private void ThrowCollide(Creature m)
    {
        float speed = MathF.Sqrt(m.VX * m.VX + m.VY * m.VY);
        if (speed < 140) return;
        foreach (var e in Mobs)
        {
            if (e == m || !e.Alive || e.State is St.Held || m.ThrowHits.Contains(e.Id)) continue;
            float ey = e.Y - e.Hover;
            if (MathF.Abs(e.X - m.X) < 9 && MathF.Abs(ey - 6 - (m.Y - 6)) < 11)
            {
                m.ThrowHits.Add(e.Id);
                int dmg = 3 + (int)(speed / 70);
                Hit(e, dmg, null, false);
                if (e.Alive)
                {
                    e.VX = m.VX * 0.5f;
                    e.VY = -120;
                    e.Thrown = true;
                    e.ThrowHits.Clear();
                    e.ThrowHits.Add(m.Id);
                    Set(e, St.Air);
                }
                m.VX *= -0.4f;
                Shake(0.12f);
            }
        }
    }

    private void UpdateShots(float dt)
    {
        for (int i = _shots.Count - 1; i >= 0; i--)
        {
            var s = _shots[i];
            s.X += s.VX * dt;
            s.Life -= dt;
            if (R.NextSingle() < 0.8f)
                Add(new Particle
                {
                    X = s.X - MathF.Sign(s.VX) * 3, Y = s.Y + R.Next(-1, 2), VX = -s.VX * 0.1f, VY = -10 - R.Next(0, 15),
                    Life = 0.3f, Max = 0.3f, C = R.Next(2) == 0 ? Col.Hex("#FF8A2B") : Col.Hex("#FFC24B"),
                });

            bool gone = s.Life <= 0 || s.X < 0 || s.X > W;
            if (!gone && Hero.Alive && MathF.Abs(Hero.X - s.X) < 5 && s.Y > Hero.Y - 22 && s.Y < Hero.Y + 1)
            {
                Hero.TakeHit(s.Dmg, MathF.Sign(s.VX) >= 0 ? 1 : -1);
                Burst(s.X, s.Y, 10, Col.Hex("#FFC24B"), 70);
                gone = true;
            }
            if (gone) _shots.RemoveAt(i);
        }
    }

    // ═══════════════════════════ Efektler ═══════════════════════════

    public void Add(in Particle p)
    {
        if (_partCount >= _parts.Length) return;
        _parts[_partCount++] = p;
    }

    public void Burst(float x, float y, int n, uint c, float speed)
    {
        for (int i = 0; i < n; i++)
        {
            float a = R.NextSingle() * MathF.Tau, v = speed * (0.4f + R.NextSingle() * 0.6f);
            Add(new Particle
            {
                X = x, Y = y, VX = MathF.Cos(a) * v, VY = MathF.Sin(a) * v - 30,
                Life = 0.35f + R.NextSingle() * 0.3f, Max = 0.65f, G = 260, C = c, Bounce = true,
            });
        }
    }

    private void Spark(float x, float y, uint c, int n, float speed)
    {
        for (int i = 0; i < n; i++)
        {
            float a = R.NextSingle() * MathF.Tau;
            Add(new Particle
            {
                X = x, Y = y, VX = MathF.Cos(a) * speed, VY = MathF.Sin(a) * speed,
                Life = 0.18f, Max = 0.18f, C = c,
            });
        }
    }

    public void Dust(float x, float y, int n)
    {
        for (int i = 0; i < n; i++)
            Add(new Particle
            {
                X = x + R.Next(-4, 5), Y = y - 1, VX = R.Next(-25, 26), VY = -R.Next(5, 25),
                Life = 0.4f + R.NextSingle() * 0.3f, Max = 0.7f, G = 30, C = Col.A(Col.Hex("#D9D2C5"), 0.75f),
            });
    }

    private void Portal(Creature m, float dt)
    {
        float k = m.T / 1.0f;
        for (int i = 0; i < 3; i++)
        {
            float a = m.T * 9f + i * MathF.Tau / 3f + R.NextSingle() * 0.4f;
            float r = 12 * (1 - k) + 2;
            Add(new Particle
            {
                X = m.X + MathF.Cos(a) * r, Y = Ground - 10 + MathF.Sin(a) * r * 0.6f,
                VX = 0, VY = -8, Life = 0.35f, Max = 0.35f,
                C = i == 0 ? Col.Hex("#C9A2FF") : i == 1 ? Col.Hex("#7FE7FF") : Col.Hex("#FFFFFF"),
            });
        }
    }

    private void Disintegrate(Creature m)
    {
        var s = Frame(m, out _);
        bool flip = m.Face < 0;
        int x0 = (int)m.X - (flip ? s.W - 1 - s.AX : s.AX);
        int y0 = (int)(m.Y - m.Hover) - s.AY;
        for (int j = 0; j < s.H; j++)
            for (int i = 0; i < s.W; i++)
            {
                int si = j * s.W + (flip ? s.W - 1 - i : i);
                uint c = s.P[si];
                if (c == 0 || (s.O[si] && R.NextSingle() < 0.7f)) continue;
                float px = x0 + i, py = y0 + j;
                float dx = px - m.X, dy = py - (m.Y - m.Hover - s.H / 2f);
                Add(new Particle
                {
                    X = px, Y = py, VX = dx * 6 + R.Next(-25, 26), VY = dy * 5 - R.Next(40, 110),
                    Life = 0.7f + R.NextSingle() * 0.7f, Max = 1.4f, G = 300, C = c, Bounce = true,
                });
            }
        Shake(0.15f);
    }

    public void Shake(float t) => _shake = MathF.Max(_shake, t);

    public void Text(string s, float x, float y, uint c, float life, int scale = 1) =>
        _texts.Add(new FloatText { S = s, X = x, Y = y, C = c, Life = life, Max = life, Scale = scale });

    private void PopIcon(Sprite s, float x, float y) =>
        _icons.Add(new FloatIcon { S = s, X = x, Y = y, VY = -16, Life = 1.1f, Max = 1.1f });

    private void UpdateParticles(float dt)
    {
        int w = 0;
        for (int i = 0; i < _partCount; i++)
        {
            ref var p = ref _parts[i];
            p.Life -= dt;
            if (p.Life <= 0) continue;
            p.VY += p.G * dt;
            p.X += p.VX * dt;
            p.Y += p.VY * dt;
            if (p.Bounce && p.Y >= Ground && p.VY > 0)
            {
                p.Y = Ground;
                p.VY *= -0.3f;
                p.VX *= 0.5f;
            }
            _parts[w++] = p;
        }
        _partCount = w;
    }

    private void UpdateTexts(float dt)
    {
        for (int i = _texts.Count - 1; i >= 0; i--)
        {
            var t = _texts[i];
            t.Life -= dt;
            t.Y -= 16 * dt;
            if (t.Life <= 0) _texts.RemoveAt(i);
        }
        for (int i = _icons.Count - 1; i >= 0; i--)
        {
            var c = _icons[i];
            c.Life -= dt;
            c.Y += c.VY * dt;
            if (c.Life <= 0) _icons.RemoveAt(i);
        }
    }

    // ═══════════════════════════ Fare ═══════════════════════════

    public Creature? At(float x, float y)
    {
        Creature? hit = null;
        foreach (var m in Mobs)
        {
            if (!m.Visible || !m.Alive) continue;
            var s = Frame(m, out _);
            float top = m.Y - m.Hover + m.HopY - s.H;
            if (x >= m.X - s.W / 2f - 1 && x <= m.X + s.W / 2f + 1 && y >= top - 1 && y <= m.Y - m.Hover + m.HopY + 1)
                hit = m;
        }
        return hit;
    }

    public void MouseDown(float x, float y)
    {
        _press = At(x, y);
        _pressHero = _press == null && Hero.HitTest(x, y);
        _pressX = _mx = x;
        _pressY = _my = y;
        _mvx = _mvy = 0;
    }

    public void MouseMove(float x, float y, float dt)
    {
        if (dt > 0)
        {
            _mvx = _mvx * 0.5f + (x - _mx) / dt * 0.5f;
            _mvy = _mvy * 0.5f + (y - _my) / dt * 0.5f;
        }
        _mx = x; _my = y;

        if (_press != null && _held == null && (MathF.Abs(x - _pressX) > 3 || MathF.Abs(y - _pressY) > 3) && _press.Alive)
        {
            _held = _press;
            _held.Target = null;
            Set(_held, St.Held);
            _held.HopY = 0;
        }
        if (_held != null)
        {
            _held.X = Math.Clamp(x, 4, W - 4);
            _held.Y = Math.Clamp(y + 7 + _held.Hover, 12, Ground);
            if (MathF.Abs(_mvx) > 30) _held.Face = _mvx > 0 ? 1 : -1;
        }
    }

    public void MouseUp(float x, float y)
    {
        if (_held != null)
        {
            var m = _held;
            _held = null;
            m.VX = Math.Clamp(_mvx, -700, 700);
            m.VY = Math.Clamp(_mvy, -700, 700);
            m.Thrown = MathF.Sqrt(m.VX * m.VX + m.VY * m.VY) > 140;
            m.ThrowHits.Clear();
            Set(m, St.Air);
        }
        else if (_press != null && _press.Alive)
        {
            Poke(_press);
        }
        else if (_pressHero && MathF.Abs(x - _pressX) < 4 && MathF.Abs(y - _pressY) < 4)
        {
            Hero.Clicked();
        }
        _press = null;
        _pressHero = false;
    }

    private void Poke(Creature m)
    {
        m.Buff = 10;
        PopIcon(Art.Heart, m.X, m.Y - m.Hover - m.Art.Idle0.H - 3);
        if (m.State is St.Idle or St.Walk or St.Dizzy)
        {
            m.VY = -110;
            m.VX = 0;
            m.Thrown = false;
            Set(m, St.Air);
        }
    }

    // ═══════════════════════════ Çizim ═══════════════════════════

    public int TopNeeded()
    {
        float top = Ground - 44;
        foreach (var m in Mobs) top = MathF.Min(top, m.Y - m.Hover - 34);
        top = MathF.Min(top, Hero.Y - 52);
        for (int i = 0; i < _partCount; i++) top = MathF.Min(top, _parts[i].Y - 2);
        foreach (var t in _texts) top = MathF.Min(top, t.Y - 4);
        foreach (var c in _icons) top = MathF.Min(top, c.Y - 8);
        return Math.Clamp((int)top, 0, H);
    }

    private Sprite Frame(Creature m, out bool behindSword)
    {
        var a = m.Art;
        behindSword = false;
        switch (m.State)
        {
            case St.Windup: behindSword = true; return a.Wind;
            case St.Strike: return a.Strike;
            case St.Air:
            case St.Held: return a.Air;
            case St.Hurt: return a.Idle1;
            case St.Celebrate: return m.HopY < -2 ? a.Air : a.Idle0;
        }
        if (m.Sp.Kind == Kind.Kor) return ((int)(m.Anim / 0.15f) & 1) == 0 ? a.Idle0 : a.Idle1;
        if (m.Sp.Kind == Kind.Jole)
        {
            if (m.HopY < -2) return a.Walk0;
            if (m.HopY < -0.3f && m.Moved) return a.Idle1;
            return ((int)(m.Anim / 0.55f) & 1) == 0 ? a.Idle0 : a.Idle1;
        }
        if (m.Moved)
        {
            int f = (int)(m.Anim / (m.Sp.Kind == Kind.Taskafa ? 0.25f : 0.16f)) & 3;
            return f == 0 ? a.Walk0 : f == 2 ? a.Walk1 : a.Idle0;
        }
        return ((int)(m.Anim / 0.6f) & 1) == 0 ? a.Idle0 : a.Idle1;
    }

    public void Render(Canvas c)
    {
        int amp = _shake > 0.2f ? 2 : 1;
        c.OffX = _shake > 0 ? (((int)(_shake * 60)) % 2 == 0 ? amp : -amp) : 0;

        // Gölgeler
        foreach (var m in Mobs)
        {
            if (!m.Visible || m.State == St.Dead) continue;
            var s = Frame(m, out _);
            float lift = Ground - (m.Y - m.Hover + m.HopY);
            Shadow(c, (int)MathF.Round(m.X), s.W, lift);
        }

        foreach (var m in Mobs.Where(m => m.Visible && m.State != St.Dead)
                              .OrderBy(m => m.State == St.Held ? 1 : 0).ThenBy(m => m.Sp.Hover))
            DrawMob(c, m);

        if (Hero.Alive || Hero.State == HSt.Down)
            Shadow(c, (int)MathF.Round(Hero.X), 12, Ground - Hero.Y);
        Hero.Render(c, HeroHovered);

        foreach (var s in _shots)
            c.Sprite(Art.Fireball, (int)s.X, (int)s.Y + 2, s.VX < 0);

        for (int i = 0; i < _partCount; i++)
        {
            ref var p = ref _parts[i];
            float a = p.Max > 0 ? MathF.Min(1, p.Life / p.Max * 1.6f) : 1;
            c.Put((int)p.X, (int)p.Y, Col.A(p.C, a));
        }

        foreach (var ic in _icons)
        {
            float a = MathF.Min(1, ic.Life / ic.Max * 2f);
            c.Sprite(ic.S, (int)ic.X, (int)ic.Y, false, 0, a * (ic.S == Art.Ghost ? 0.8f : 1f));
        }

        uint ink = Col.A(Col.Hex("#0B0E14"), 0.85f);
        foreach (var t in _texts)
        {
            float a = MathF.Min(1, t.Life / t.Max * 2.5f);
            int w = PixelFont.Width(t.S) * t.Scale;
            PixelFont.Draw(c, t.S, PixelFont.CenterX(c, (int)t.X, w), (int)t.Y - (t.Scale - 1) * 5, Col.A(t.C, a), Col.A(ink, a), t.Scale);
        }

        c.OffX = 0;
    }

    private void Shadow(Canvas c, int x, int spriteW, float lift)
    {
        float k = Math.Clamp(1 - lift / 50f, 0.25f, 1f);
        int half = (int)(spriteW * 0.32f * k) + 1;
        uint dark = Col.Hex("#000000");
        for (int i = -half; i <= half; i++)
        {
            float edge = 1 - MathF.Abs(i) / (half + 1f);
            c.Put(x + i, Ground, Col.A(dark, 0.38f * k * (0.5f + edge * 0.5f)));
            if (MathF.Abs(i) < half - 1) c.Put(x + i, Ground + 1, Col.A(dark, 0.18f * k));
        }
    }

    private void DrawMob(Canvas c, Creature m)
    {
        var s = Frame(m, out bool behind);
        bool flip = m.Face < 0;
        int f = flip ? -1 : 1;
        int x = (int)MathF.Round(m.X);
        int y = (int)MathF.Round(m.Y - m.Hover + m.HopY);
        uint flash = m.Flash > 0 ? 0xFFFFFFFF : 0u;
        int top = y - s.H + 1;

        // Kılıç (arkadaysa önce)
        if (m.Sp.Kind == Kind.Mantar && behind) c.Sprite(Art.SwordUp, x - f * 8, y - 7, flip, flash);

        // Kanatlar arkada
        bool wingUp = ((int)(m.Anim / 0.05f) & 1) == 0;
        if (m.Sp.Kind == Kind.Vizviz && !wingUp) c.Sprite(Art.WingsDown, x - f * 1, top + 4, flip);

        uint outline = m.Lv >= 4 ? Col.Hex("#8A5A00") : 0u;
        c.Sprite(s, x, y, flip, flash, 1f, outline);

        if (m.Sp.Kind == Kind.Vizviz && wingUp) c.Sprite(Art.WingsUp, x - f * 1, top + 1, flip);

        if (m.Sp.Kind == Kind.Mantar && !behind)
        {
            if (m.State == St.Strike) c.Sprite(Art.SwordFwd, x + f * 12, y - 5, flip, flash);
            else c.Sprite(Art.SwordUp, x + f * 8, y - 3, flip, flash);
        }

        int headTop = top;
        if (m == Champion || m.Lv >= 3)
        {
            c.Sprite(Art.Crown, x, top + 1, flip);
            headTop -= 4;
        }

        if (m.State == St.Dizzy)
        {
            for (int i = 0; i < 2; i++)
            {
                float a = m.T * 8f + i * MathF.PI;
                c.Sprite(Art.Star, x + (int)(MathF.Cos(a) * 6), headTop - 1 + (int)(MathF.Sin(a) * 1.5f), false);
            }
        }

        bool fighting = m.State is St.Chase or St.Windup or St.Strike or St.Recover or St.Hurt;
        bool showBar = (m.FightHero && fighting) || m == Hovered;
        int barY = headTop - 4;
        if (showBar)
        {
            int bw = 12;
            int bx = x - bw / 2;
            c.Rect(bx - 1, barY - 1, bw + 2, 3, Col.A(Col.Hex("#0B0E14"), 0.8f));
            float k = Math.Clamp(m.Hp / m.MaxHp, 0, 1);
            uint col = k > 0.5f ? Col.Hex("#5BE37D") : k > 0.25f ? Col.Hex("#FFD23F") : Col.Hex("#FF4D4D");
            int fill = (int)MathF.Ceiling(bw * k);
            c.Rect(bx, barY, fill, 1, col);
        }

        if (m == Hovered && m.State != St.Held)
        {
            string tag = m.Name + " LV" + m.Lv;
            int w = PixelFont.Width(tag);
            PixelFont.Draw(c, tag, PixelFont.CenterX(c, x, w), barY - 8, 0xFFFFFFFF, Col.A(Col.Hex("#0B0E14"), 0.9f));
        }
    }
}
