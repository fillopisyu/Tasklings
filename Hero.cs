using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Tasklings;

public enum HSt { Patrol, Run, Attack, Hurt, Down, Respawn }
public enum Mv { None, Slash1, Slash2, Upper, Spin, Dash, Flame, Smash, Back }

/// <summary>Kol/kılıç pozu. Açı derece: 0 ileri, 90 aşağı, -90 yukarı, 180 geri.</summary>
public struct Pose
{
    public float Ang, Reach, Lean, Crouch;
    public Pose(float ang, float reach, float lean = 0, float crouch = 0)
    {
        Ang = ang; Reach = reach; Lean = lean; Crouch = crouch;
    }
    public static Pose Lerp(in Pose a, in Pose b, float t) => new(
        a.Ang + (b.Ang - a.Ang) * t, a.Reach + (b.Reach - a.Reach) * t,
        a.Lean + (b.Lean - a.Lean) * t, a.Crouch + (b.Crouch - a.Crouch) * t);
}

public sealed class MoveDef
{
    public Mv Id;
    public float Dur;
    public (float T, Pose P, int Ease)[] Keys = Array.Empty<(float, Pose, int)>();
    public float[] Events = Array.Empty<float>();
    public float TrailFrom = -1, TrailTo = -1;
    public bool Fire;
    public string Shout = "";

    public Pose Eval(float t)
    {
        if (t <= Keys[0].T) return Keys[0].P;
        for (int i = 0; i < Keys.Length - 1; i++)
        {
            var a = Keys[i];
            var b = Keys[i + 1];
            if (t < b.T)
            {
                float u = (t - a.T) / (b.T - a.T);
                u = b.Ease switch
                {
                    1 => 1 - (1 - u) * (1 - u) * (1 - u), // hızlı başla, yavaş bitir
                    2 => u * u,                           // yavaş başla
                    _ => u,
                };
                return Pose.Lerp(a.P, b.P, u);
            }
        }
        return Keys[^1].P;
    }
}

public sealed class Hero
{
    // ───────────── Hareket tanımları ─────────────
    private static readonly Pose Rest = new(45, 0.7f);

    private static readonly Dictionary<Mv, MoveDef> Moves = new()
    {
        [Mv.Slash1] = new MoveDef
        {
            Id = Mv.Slash1, Dur = 0.42f, Events = new[] { 0.15f }, TrailFrom = 0.10f, TrailTo = 0.24f,
            Keys = new[] { (0f, Rest, 0), (0.10f, new Pose(-135, 0.75f, -1, 1.2f), 1), (0.19f, new Pose(55, 1, 2.5f, 0), 1),
                           (0.30f, new Pose(80, 0.95f, 1.5f, 0), 1), (0.42f, Rest, 0) },
        },
        [Mv.Slash2] = new MoveDef
        {
            Id = Mv.Slash2, Dur = 0.40f, Events = new[] { 0.13f }, TrailFrom = 0.08f, TrailTo = 0.22f,
            Keys = new[] { (0f, Rest, 0), (0.08f, new Pose(125, 0.8f, -1, 1), 1), (0.17f, new Pose(-70, 1, 2, 0), 1),
                           (0.28f, new Pose(-95, 0.9f, 1, 0), 1), (0.40f, Rest, 0) },
        },
        [Mv.Upper] = new MoveDef
        {
            Id = Mv.Upper, Dur = 0.55f, Events = new[] { 0.17f, 0.18f }, TrailFrom = 0.12f, TrailTo = 0.28f,
            Keys = new[] { (0f, Rest, 0), (0.12f, new Pose(110, 0.75f, 0, 2.2f), 1), (0.22f, new Pose(-105, 1, 1.5f, 0), 1),
                           (0.40f, new Pose(-110, 0.9f, 1, 0), 0), (0.55f, Rest, 0) },
        },
        [Mv.Spin] = new MoveDef
        {
            Id = Mv.Spin, Dur = 0.72f, Events = new[] { 0.22f, 0.37f, 0.52f }, TrailFrom = 0.10f, TrailTo = 0.62f,
            Keys = new[] { (0f, Rest, 0), (0.10f, new Pose(0, 1, 0, 1), 1), (0.60f, new Pose(720, 1, 0, 1), 0), (0.72f, new Pose(790, 0.7f, 0, 0), 0) },
        },
        [Mv.Dash] = new MoveDef
        {
            Id = Mv.Dash, Dur = 0.50f, Events = new[] { 0.12f, 0.27f }, TrailFrom = 0.12f, TrailTo = 0.30f,
            Keys = new[] { (0f, Rest, 0), (0.10f, new Pose(170, 0.8f, -2, 2), 1), (0.14f, new Pose(0, 1, 4, 0), 1),
                           (0.32f, new Pose(0, 1, 3, 0), 0), (0.50f, Rest, 0) },
        },
        [Mv.Flame] = new MoveDef
        {
            Id = Mv.Flame, Dur = 1.0f, Events = new[] { 0.47f }, TrailFrom = 0.42f, TrailTo = 0.62f, Fire = true, Shout = "FLAME SLASH!",
            Keys = new[] { (0f, Rest, 0), (0.15f, new Pose(-95, 0.9f, -1, 1), 1), (0.42f, new Pose(-102, 0.95f, -1.5f, 1.6f), 0),
                           (0.52f, new Pose(60, 1, 3, 0), 1), (0.70f, new Pose(85, 1, 2, 0), 1), (1.0f, Rest, 0) },
        },
        [Mv.Smash] = new MoveDef
        {
            Id = Mv.Smash, Dur = 1.0f, Events = new[] { 0.15f, 0.55f }, TrailFrom = 0.45f, TrailTo = 0.78f, Shout = "SKY STRIKE!",
            Keys = new[] { (0f, Rest, 0), (0.10f, new Pose(100, 0.8f, 0, 2.5f), 1), (0.18f, new Pose(-90, 1, 0, 0), 1),
                           (0.45f, new Pose(-100, 1, 0, 0), 0), (0.55f, new Pose(95, 1, 1, 0), 1), (0.75f, new Pose(95, 1, 1, 2.5f), 0),
                           (1.0f, Rest, 0) },
        },
        [Mv.Back] = new MoveDef
        {
            // geri sıçrayıp mesafe aç: kılıç önde, savunmada
            Id = Mv.Back, Dur = 0.32f, Events = new[] { 0.02f },
            Keys = new[] { (0f, Rest, 0), (0.08f, new Pose(25, 0.8f, -1.5f, 0.6f), 1), (0.24f, new Pose(30, 0.85f, -1, 0.3f), 0), (0.32f, Rest, 0) },
        },
    };

    // ───────────── Renkler ve parçalar ─────────────
    private static readonly uint Outline = Col.Hex("#15111C");
    private static readonly uint Pants = Col.Hex("#3A4060"), PantsDark = Col.Hex("#2A2E46");
    private static readonly uint Arm = Col.Hex("#A9B6C6"), ArmDark = Col.Hex("#7A8798"), Glove = Col.Hex("#6B4226");
    private static readonly uint Blade = Col.Hex("#E9F1FA"), BladeEdge = Col.Hex("#9FB3C8"), Gold = Col.Hex("#F2C14E");
    private static readonly uint FireBlade = Col.Hex("#FFE08A"), FireEdge = Col.Hex("#FF7A1F");
    private static readonly uint Hair = Col.Hex("#3B2416"), HairLight = Col.Hex("#6E4630"), Band = Col.Hex("#D63A3A");

    private static readonly Sprite Head, Torso, Boot;

    static Hero()
    {
        var hp = new Dictionary<char, uint>
        {
            ['H'] = Hair, ['h'] = HairLight, ['r'] = Band, ['s'] = Col.Hex("#F2C9A0"),
            ['b'] = Col.Hex("#3B2416"), ['e'] = Col.Hex("#1B1B2A"), ['p'] = Col.Hex("#E8A58A"),
        };
        Head = Sprite.Build(new[]
        {
            "..HHHHH.",
            ".HHhhhHH",
            "Hrrrrrrr",
            "HHHsssbs",
            "HHHssses",
            "HHHsssps",
            ".HH.sss.",
        }, hp, 0);

        var tp = new Dictionary<char, uint>
        {
            ['a'] = Col.Hex("#E4ECF4"), ['A'] = Col.Hex("#A9B6C6"), ['d'] = Col.Hex("#7A8798"), ['w'] = 0xFFFFFFFF,
            ['B'] = Col.Hex("#5A3A22"), ['G'] = Gold, ['T'] = Col.Hex("#2F5DA8"), ['t'] = Col.Hex("#22447C"),
        };
        Torso = Sprite.Build(new[]
        {
            ".aaAAAa.",
            "aAwAAAAd",
            "aAAAAAAd",
            ".AAAAAd.",
            ".BBBGBB.",
            ".TTTTTT.",
            ".TTtTTT.",
            ".Tt..tT.",
        }, tp, 0);

        Boot = Sprite.Build(new[] { "KKK.", "kkkk" },
            new Dictionary<char, uint> { ['K'] = Col.Hex("#7A4A2A"), ['k'] = Col.Hex("#4A2C18") }, 0);
    }

    // ───────────── Durum ─────────────
    private readonly World _w;
    private readonly Random R = new();

    public string Name = "Alp";
    public float X, Y, VX, VY;
    public int Face = 1;
    public float Hp = 120; public int MaxHp = 120;
    public int Lv = 1, Xp, Kills;
    public HSt State = HSt.Patrol;
    public Creature? Target;

    private float _t, _anim, _runPhase, _flash, _gap, _dashCd = 1, _flameCd = 4, _regenWait, _patrolDur, _dest;
    private float _hurtShow;
    private MoveDef? _move;
    private float _moveT;
    private int _comboStep;
    public int Combo;
    private float _comboTimer;
    private bool _waitLand, _visible = true;
    private readonly HashSet<int> _hitSet = new();

    // saç ve bant fiziği (dünya koordinatı)
    private readonly Vector2[] _hair = new Vector2[7], _hairOld = new Vector2[7];
    private readonly Vector2[] _band = new Vector2[4], _bandOld = new Vector2[4];
    private bool _hairInit;

    // efekt kayıtları
    private readonly List<(Vector2 H, Vector2 Tip, float Age, bool Fire)> _trail = new();
    private readonly List<(uint[] Buf, float X, float Y, float Life)> _ghosts = new();
    private float _ghostTimer;
    private readonly List<Wave> _waves = new();

    private sealed class Wave
    {
        public float X, Life;
        public int Dir, Dmg;
        public readonly HashSet<int> Hit = new();
    }

    // yerel çizim tamponu
    private const int BW = 72, BH = 56, OX = 36, OY = 46;
    private readonly uint[] _buf = new uint[BW * BH];
    private readonly uint[] _solid = new uint[BW * BH];
    private Vector2 _handW, _tipW;

    public Hero(World w)
    {
        _w = w;
        X = w.W * 0.5f;
        Y = w.Ground;
    }

    public bool Alive => State is not (HSt.Down or HSt.Respawn);
    public bool Busy => State is HSt.Run or HSt.Attack or HSt.Hurt or HSt.Respawn || _waves.Count > 0 || _trail.Count > 0;
    public bool Grounded => Y >= _w.Ground - 0.01f && VY >= 0;

    // ═══════════════════════════ Güncelleme ═══════════════════════════

    public void Update(float dt)
    {
        _t += dt;
        _anim += dt;
        if (_flash > 0) _flash -= dt;
        if (_dashCd > 0) _dashCd -= dt;
        if (_flameCd > 0) _flameCd -= dt;
        if (_gap > 0) _gap -= dt;
        if (_hurtShow > 0) _hurtShow -= dt;
        if (_comboTimer > 0) { _comboTimer -= dt; if (_comboTimer <= 0) Combo = 0; }

        // can yenilenmesi
        if (Alive)
        {
            _regenWait -= dt;
            if (_regenWait <= 0 && Hp < MaxHp) Hp = MathF.Min(MaxHp, Hp + 4 * dt);
        }

        Physics(dt);

        switch (State)
        {
            case HSt.Patrol: Patrol(dt); break;
            case HSt.Run: Run(dt); break;
            case HSt.Attack: Attack(dt); break;
            case HSt.Hurt:
                VX *= MathF.Pow(0.01f, dt);
                if (_t > 0.24f)
                {
                    if (Target is { Alive: true } && Grounded && R.NextSingle() < 0.3f) StartMove(Mv.Back);
                    else Go(Target is { Alive: true } ? HSt.Run : HSt.Patrol);
                }
                break;
            case HSt.Down:
                if (_t > 7f) Respawn();
                break;
            case HSt.Respawn:
                Beam(dt);
                if (_t > 0.9f && !_visible)
                {
                    _visible = true;
                    Y = _w.Ground - 26;
                    VY = 0;
                    ResetHair();
                    _w.Burst(X, _w.Ground - 12, 20, Col.Hex("#FFE9A8"), 90);
                }
                if (_t > 1.6f && Grounded) Go(HSt.Patrol);
                break;
        }

        UpdateHair(dt);
        UpdateEffects(dt);
    }

    private void Go(HSt s)
    {
        State = s;
        _t = 0;
    }

    private void Physics(float dt)
    {
        if (State == HSt.Respawn && !_visible) return;
        bool dashing = _move?.Id == Mv.Dash && _moveT > 0.12f && _moveT < 0.27f;
        if (!Grounded || VY < 0)
        {
            VY += 650 * dt;
            Y += VY * dt;
            if (Y >= _w.Ground)
            {
                bool hard = VY > 250;
                Y = _w.Ground;
                VY = 0;
                _w.Dust(X, _w.Ground, hard ? 8 : 3);
                if (_waitLand) Impact();
            }
        }
        X += VX * dt;
        if (!dashing) VX *= MathF.Pow(0.02f, dt);
        X = Math.Clamp(X, 10, _w.W - 10);
    }

    private Creature? FindTarget()
    {
        Creature? best = null;
        float bd = float.MaxValue;
        foreach (var m in _w.Mobs)
        {
            if (!m.FightHero || !m.Alive || !m.Visible || m.State == St.Held) continue;
            float d = MathF.Abs(m.X - X);
            if (d < bd) { bd = d; best = m; }
        }
        return best;
    }

    private void Patrol(float dt)
    {
        var t = FindTarget();
        if (t != null)
        {
            Target = t;
            Go(HSt.Run);
            return;
        }

        if (_t > _patrolDur)
        {
            _t = 0;
            double r = R.NextDouble();
            if (r < 0.15 && Grounded)
            {
                // boşta kılıç antrenmanı
                StartMove(R.Next(3) switch { 0 => Mv.Spin, 1 => Mv.Slash1, _ => Mv.Upper });
                return;
            }
            _dest = r < 0.6 ? 30 + R.NextSingle() * (_w.W - 60) : X;
            _patrolDur = 2 + R.NextSingle() * 4;
        }
        float dx = _dest - X;
        if (MathF.Abs(dx) > 2)
        {
            Face = dx > 0 ? 1 : -1;
            X += Face * 18 * dt;
            _runPhase += dt * 8;
        }
    }

    private void Run(float dt)
    {
        var t = Target;
        if (t == null || !t.Alive || !t.FightHero || t.State == St.Held)
        {
            Target = FindTarget();
            if (Target == null) { Go(HSt.Patrol); _patrolDur = 1; }
            return;
        }

        float dx = t.X - X;
        float dist = MathF.Abs(dx);
        Face = dx >= 0 ? 1 : -1;

        if (_gap > 0) return;

        float gap = World.Gap(t);
        if (dist <= gap + 5)
        {
            StartMove(NextCombo(t));
        }
        else if (dist <= 70 && dist > gap + 16 && _dashCd <= 0 && Grounded)
        {
            _dashCd = 3.5f;
            StartMove(Mv.Dash);
        }
        else
        {
            X += Face * 60 * dt;
            _runPhase += dt * 15;
            if (R.NextSingle() < dt * 6) _w.Dust(X - Face * 3, _w.Ground, 1);
        }
    }

    private Mv NextCombo(Creature t)
    {
        if (_flameCd <= 0 && R.NextSingle() < 0.4f)
        {
            _flameCd = 7f;
            return Mv.Flame;
        }
        int step = _comboStep++ % 4;
        return step switch
        {
            0 => Mv.Slash1,
            1 => Mv.Slash2,
            2 => Mv.Upper,
            _ => t.State == St.Air ? Mv.Smash : (R.Next(2) == 0 ? Mv.Spin : Mv.Smash),
        };
    }

    public void StartMove(Mv id)
    {
        _move = Moves[id];
        _moveT = 0;
        _hitSet.Clear();
        _waitLand = false;
        Go(HSt.Attack);
    }

    private void Attack(float dt)
    {
        var mv = _move!;
        float prev = _moveT;
        if (!(_waitLand && _moveT >= 0.74f)) _moveT += dt;
        if (mv.Id == Mv.Smash && _moveT >= 0.74f && !Grounded) { _waitLand = true; _moveT = 0.74f; }

        for (int i = 0; i < mv.Events.Length; i++)
            if (prev < mv.Events[i] && _moveT >= mv.Events[i]) Event(mv.Id, i);

        // Atılma sırasında yol üstündekilere sürekli vuruş
        if (mv.Id == Mv.Dash && _moveT > 0.12f && _moveT < 0.32f) Strike(14, 1.0f, 70, 0, false);

        // Alev Kesiği şarjı
        if (mv.Fire && _moveT < 0.47f && _moveT > 0.1f)
        {
            for (int i = 0; i < 3; i++) Ember(Vector2.Lerp(_handW, _tipW, R.NextSingle()));
            if (_moveT > 0.3f && R.NextSingle() < 0.5f) _w.Shake(0.03f);
        }

        if (_moveT >= mv.Dur)
        {
            _move = null;
            bool finisher = mv.Id is Mv.Spin or Mv.Smash or Mv.Flame;
            _gap = finisher ? 0.45f : mv.Id == Mv.Back ? 0.6f : mv.Id == Mv.Dash ? 0.05f : 0.08f + R.NextSingle() * 0.08f;
            if (finisher) _comboStep = 0;
            if (finisher && Target is { Alive: true } && Grounded && R.NextSingle() < 0.4f)
            {
                StartMove(Mv.Back); // vurup çekil: rakibe sıra ver
                return;
            }
            Go(Target is { Alive: true } ? HSt.Run : HSt.Patrol);
            _patrolDur = 1.5f;
        }
    }

    private void Event(Mv id, int i)
    {
        switch (id)
        {
            case Mv.Slash1:
            case Mv.Slash2:
                Strike(19, 1.0f, 60, 0, false);
                break;
            case Mv.Upper:
                if (i == 0) Strike(18, 1.1f, 20, 240, false);
                else { VY = -150; }
                break;
            case Mv.Spin:
                Strike(21, 0.8f, 70, i == 2 ? 120 : 0, true);
                _w.Dust(X, _w.Ground, 3);
                break;
            case Mv.Dash:
                if (i == 0)
                {
                    VX = Face * 470;
                    _w.Dust(X, _w.Ground, 6);
                }
                else VX = Face * 40;
                break;
            case Mv.Flame:
                Strike(24, 2.0f, 110, 160, false);
                _waves.Add(new Wave { X = X + Face * 14, Dir = Face, Life = 0.85f, Dmg = 6 + Lv });
                _w.Shake(0.3f);
                _w.Stop(0.09f);
                for (int k = 0; k < 30; k++) Ember(new Vector2(X + Face * (8 + R.Next(0, 18)), Y - R.Next(2, 22)));
                break;
            case Mv.Back:
                VX = -Face * 160;
                VY = -110;
                _w.Dust(X, _w.Ground, 3);
                break;
            case Mv.Smash:
                if (i == 0) { VY = -270; _w.Dust(X, _w.Ground, 6); }
                else { VY = 460; _waitLand = true; }
                break;
        }
    }

    private void Impact()
    {
        _waitLand = false;
        if (_move?.Id != Mv.Smash) return;
        _moveT = MathF.Max(_moveT, 0.74f);
        Strike(30, 1.8f, 130, 200, true);
        _w.Shake(0.35f);
        _w.Stop(0.1f);
        // şok dalgası
        for (int k = 0; k < 40; k++)
        {
            int dir = k % 2 == 0 ? 1 : -1;
            _w.Add(new Particle
            {
                X = X + dir * R.Next(2, 6), Y = _w.Ground - R.Next(0, 3), VX = dir * (60 + R.Next(0, 140)), VY = -R.Next(10, 60),
                Life = 0.5f, Max = 0.5f, G = 200, C = k % 3 == 0 ? Col.Hex("#FFFFFF") : Col.A(Col.Hex("#E8DCC6"), 0.9f), Bounce = true,
            });
        }
    }

    /// <summary>Kılıç vuruşu. range: önündeki mesafe; around: her iki yan.</summary>
    private void Strike(float range, float mul, float knock, float launch, bool around)
    {
        foreach (var m in _w.Mobs.ToArray())
        {
            if (!m.FightHero || !m.Alive || !m.Visible || m.State == St.Held || _hitSet.Contains(m.Id)) continue;
            float dx = (m.X - X) * Face;
            float reach = range + m.Art.Idle0.W / 2f - 4; // menzil yaratığın yakın kenarına göre
            bool inX = around ? MathF.Abs(m.X - X) <= reach : dx >= -4 && dx <= reach;
            float top = m.Y - m.Hover - m.Art.Idle0.H, bottom = m.Y - m.Hover;
            bool inY = bottom >= Y - 30 && top <= Y + 2;
            if (!inX || !inY) continue;

            _hitSet.Add(m.Id);
            int dir = around ? (m.X >= X ? 1 : -1) : Face;
            HitMob(m, mul, knock * dir, launch);
        }
    }

    private void HitMob(Creature m, float mul, float knock, float launch)
    {
        _w.MatchHero(m);
        float raw = R.Next(4, 8) + (Lv - 1) * 1.2f;
        bool crit = R.NextSingle() < 0.15f;
        int dmg = (int)MathF.Ceiling(raw * mul * (crit ? 1.8f : 1f));

        m.Hp -= dmg;
        m.Flash = 0.14f;
        m.HurtShow = 3;
        m.FightHero = true;
        m.Target = null;

        float hy = m.Y - m.Hover - m.Art.Idle0.H / 2f;
        if (crit || _w.ShowNumbers)
            _w.Text(crit ? dmg + "!" : dmg.ToString(), m.X + R.Next(-3, 4), hy - 12,
                crit ? Col.Hex("#FFE45C") : 0xFFFFFFFF, crit ? 0.9f : 0.7f);
        _w.Burst(m.X, hy, crit ? 16 : 10, m.Sp.Blood, crit ? 110 : 75);
        SlashSpark(m.X, hy);
        _w.Stop(crit ? 0.085f : 0.05f);
        if (crit) _w.Shake(0.14f);

        Combo++;
        _comboTimer = 1.8f;

        if (m.Hp <= 0)
        {
            Kills++;
            _w.KillMob(m);
            GainXp(14 + m.Lv * 6);
            Target = null;
            return;
        }

        if (launch > 0 || m.State == St.Air)
        {
            m.VX = knock * 0.5f;
            m.VY = launch > 0 ? -launch : MathF.Min(m.VY, -90);
            m.Thrown = false;
            m.State = St.Air;
            m.T = 0;
        }
        else
        {
            m.VX = knock;
            m.State = St.Hurt;
            m.T = 0;
        }
    }

    private void SlashSpark(float x, float y)
    {
        // vuruş noktasında çapraz beyaz çizgi
        float a = R.NextSingle() * MathF.PI;
        for (int k = -6; k <= 6; k++)
        {
            _w.Add(new Particle
            {
                X = x + MathF.Cos(a) * k, Y = y + MathF.Sin(a) * k, VX = MathF.Cos(a) * k * 4, VY = MathF.Sin(a) * k * 4,
                Life = 0.12f, Max = 0.12f, C = MathF.Abs(k) < 3 ? 0xFFFFFFFF : Col.Hex("#CFF3FF"),
            });
        }
    }

    private void GainXp(int xp)
    {
        if (Lv >= World.MaxLevel) return;
        Xp += xp;
        while (Lv < World.MaxLevel && Xp >= Lv * 30)
        {
            Xp -= Lv * 30;
            Lv++;
            MaxHp += 15;
            Hp = MaxHp;
            _w.Text("LV " + Lv + "!", X, Y - 34, Col.Hex("#7CFFB0"), 1.2f);
            for (int i = 0; i < 24; i++)
            {
                float a = i / 24f * MathF.Tau;
                _w.Add(new Particle
                {
                    X = X, Y = Y - 12, VX = MathF.Cos(a) * 55, VY = MathF.Sin(a) * 55 - 20, Life = 0.8f, Max = 0.8f, G = 40,
                    C = i % 2 == 0 ? Col.Hex("#FFE45C") : Col.Hex("#7CFFB0"),
                });
            }
        }
    }

    /// <summary>Yaratık şövalyeye vurdu.</summary>
    public void TakeHit(int dmg, int dir)
    {
        if (!Alive || !_visible) return;
        Hp -= dmg;
        _flash = 0.12f;
        _hurtShow = 1.5f;
        _regenWait = 4;
        if (_w.ShowNumbers) _w.Text(dmg.ToString(), X + R.Next(-3, 4), Y - 32, Col.Hex("#FF6B6B"), 0.7f);
        _w.Burst(X, Y - 12, 8, Col.Hex("#FF8A80"), 60);

        if (Hp <= 0)
        {
            Hp = 0;
            _move = null;
            Go(HSt.Down);
            VX = dir * 60;
            Combo = 0;
            _w.Text("DOWN", X, Y - 32, Col.Hex("#FF5C5C"), 1.6f);
            _w.Shake(0.25f);
            _w.HeroDefeated();
            return;
        }
        if (State != HSt.Attack)
        {
            VX = dir * 70;
            Go(HSt.Hurt);
        }
    }

    private void Respawn()
    {
        X = 30 + R.NextSingle() * (_w.W - 60);
        Y = _w.Ground;
        VX = VY = 0;
        Hp = MaxHp;
        Target = null;
        _visible = false;
        Go(HSt.Respawn);
    }

    private void Beam(float dt)
    {
        if (_t > 1.3f) return;
        for (int i = 0; i < 4; i++)
            _w.Add(new Particle
            {
                X = X + R.Next(-3, 4), Y = _w.Ground - R.Next(0, 44), VX = 0, VY = -R.Next(10, 50),
                Life = 0.4f, Max = 0.4f, C = i % 2 == 0 ? Col.Hex("#FFF6C2") : Col.Hex("#FFFFFF"),
            });
    }

    private void Ember(Vector2 p) => _w.Add(new Particle
    {
        X = p.X, Y = p.Y, VX = R.Next(-15, 16), VY = -R.Next(20, 60),
        Life = 0.3f + R.NextSingle() * 0.3f, Max = 0.6f, G = -20,
        C = R.Next(3) switch { 0 => Col.Hex("#FFE08A"), 1 => Col.Hex("#FF9E3D"), _ => Col.Hex("#FF5A1F") },
    });

    /// <summary>Yalnızca önizleme için: durumu zorla ve saçı oturt.</summary>
    internal void DebugPose(HSt s, float phase)
    {
        State = s;
        _t = 0;
        _runPhase = phase;
        _dest = s == HSt.Patrol ? X : _dest;
        _patrolDur = 99;
        for (int i = 0; i < 40; i++) UpdateHair(1 / 60f);
    }

    public void Clicked()
    {
        if (!Alive) return;
        if (State == HSt.Attack) return;
        _flameCd = 7f;
        StartMove(Mv.Flame);
    }

    // ═══════════════════════════ Saç fiziği ═══════════════════════════

    private Vector2 HairRoot() => new(X - Face * (3 - CurPose().Lean), Y - 19 + CurPose().Crouch);

    private void ResetHair()
    {
        var root = HairRoot();
        for (int i = 0; i < _hair.Length; i++) _hair[i] = _hairOld[i] = root + new Vector2(-Face * i * 1.5f, i * 1.2f);
        for (int i = 0; i < _band.Length; i++) _band[i] = _bandOld[i] = root + new Vector2(-Face * i * 1.5f, 1);
        _hairInit = true;
    }

    private void UpdateHair(float dt)
    {
        if (!_hairInit) ResetHair();
        var root = HairRoot();
        Chain(_hair, _hairOld, root, 2.0f, new Vector2(-Face * 70, 140), 0.86f, dt);
        Chain(_band, _bandOld, root + new Vector2(0, -2), 1.8f, new Vector2(-Face * 110, 50), 0.84f, dt);
    }

    private static void Chain(Vector2[] n, Vector2[] old, Vector2 root, float seg, Vector2 force, float damp, float dt)
    {
        n[0] = root;
        old[0] = root;
        for (int i = 1; i < n.Length; i++)
        {
            var v = (n[i] - old[i]) * damp;
            old[i] = n[i];
            n[i] += v + force * dt * dt;
        }
        for (int it = 0; it < 3; it++)
            for (int i = 1; i < n.Length; i++)
            {
                var d = n[i] - n[i - 1];
                float len = d.Length();
                if (len < 0.001f) continue;
                n[i] = n[i - 1] + d / len * seg;
            }
    }

    // ═══════════════════════════ Efektler ═══════════════════════════

    private void UpdateEffects(float dt)
    {
        for (int i = _trail.Count - 1; i >= 0; i--)
        {
            var t = _trail[i];
            t.Age += dt;
            if (t.Age > 0.13f) _trail.RemoveAt(i);
            else _trail[i] = t;
        }
        for (int i = _ghosts.Count - 1; i >= 0; i--)
        {
            var g = _ghosts[i];
            g.Life -= dt;
            if (g.Life <= 0) _ghosts.RemoveAt(i);
            else _ghosts[i] = g;
        }
        for (int i = _waves.Count - 1; i >= 0; i--)
        {
            var w = _waves[i];
            w.X += w.Dir * 150 * dt;
            w.Life -= dt;
            for (int k = 0; k < 4; k++)
                _w.Add(new Particle
                {
                    X = w.X + R.Next(-3, 4), Y = _w.Ground - R.Next(0, 10), VX = w.Dir * R.Next(0, 30), VY = -R.Next(20, 70),
                    Life = 0.35f, Max = 0.35f, G = -30,
                    C = R.Next(3) switch { 0 => Col.Hex("#FFE08A"), 1 => Col.Hex("#FF9E3D"), _ => Col.Hex("#FF5A1F") },
                });
            foreach (var m in _w.Mobs.ToArray())
            {
                if (!m.FightHero || !m.Alive || !m.Visible || m.State == St.Held || w.Hit.Contains(m.Id)) continue;
                if (MathF.Abs(m.X - w.X) < 7 && m.Y - m.Hover > _w.Ground - 24)
                {
                    w.Hit.Add(m.Id);
                    HitMob(m, 1.3f, w.Dir * 80, 120);
                }
            }
            if (w.Life <= 0 || w.X < 0 || w.X > _w.W) _waves.RemoveAt(i);
        }
    }

    // ═══════════════════════════ Çizim ═══════════════════════════

    private Pose CurPose()
    {
        if (State == HSt.Attack && _move != null) return _move.Eval(_moveT);
        float breath = (MathF.Sin(_anim * 3f) + 1) * 0.3f;
        return State switch
        {
            HSt.Run => new Pose(155 + MathF.Sin(_runPhase) * 6, 0.9f, 2, MathF.Abs(MathF.Sin(_runPhase)) * -0.8f + 0.4f),
            HSt.Hurt => new Pose(110, 0.6f, -2, 1),
            HSt.Down => new Pose(88, 0.95f, 1, MathF.Min(3.5f, _t * 10)),
            _ when !Grounded => new Pose(-30, 0.8f, 0, 0),
            _ when _gap > 0 && Target != null => new Pose(20, 0.85f, 1, 1),
            _ => new Pose(45 + MathF.Sin(_anim * 1.5f) * 3, 0.7f, 0, breath),
        };
    }

    public bool HitTest(float x, float y) =>
        _visible && MathF.Abs(x - X) < 6 && y > Y - 24 && y < Y + 1;

    public void Render(Canvas c, bool hovered)
    {
        // ateş dalgaları
        foreach (var w in _waves)
        {
            float k = MathF.Min(1, w.Life / 0.3f);
            for (int dx = -3; dx <= 3; dx++)
            {
                int h = (int)((10 - MathF.Abs(dx) * 2.2f + R.Next(0, 3)) * k);
                for (int y = 0; y < h; y++)
                {
                    float u = y / (float)Math.Max(1, h);
                    uint col = u < 0.3f ? Col.Hex("#FFF6C2") : u < 0.65f ? Col.Hex("#FFB347") : Col.Hex("#FF5A1F");
                    c.Put((int)w.X + dx, _w.Ground - y, Col.A(col, 0.95f - u * 0.4f));
                }
            }
        }

        if (!_visible) return;

        Compose();

        // hayalet izler (atılma)
        foreach (var g in _ghosts)
            Blit(c, g.Buf, g.X, g.Y, Col.A(Col.Hex("#7FE7FF"), g.Life / 0.25f * 0.55f), true);

        // kılıç izi (arkada kalan yay)
        DrawTrail(c);

        float alpha = State == HSt.Down && _t > 5.5f ? MathF.Max(0, 1 - (_t - 5.5f) / 1.5f) : 1f;
        uint flash = _flash > 0 ? 0xFFFFFFFF : 0u;
        Blit(c, _buf, X, Y, flash, false, alpha);

        // atılmada iz bırak
        if (_move?.Id == Mv.Dash && _moveT > 0.12f && _moveT < 0.34f)
        {
            _ghostTimer -= 1 / 30f;
            if (_ghostTimer <= 0)
            {
                _ghostTimer = 0.035f;
                _ghosts.Add(((uint[])_buf.Clone(), X, Y, 0.25f));
            }
        }

        // kılıç izi örnekleme
        if (_move != null && _moveT >= _move.TrailFrom && _moveT <= _move.TrailTo)
            _trail.Add((_handW, _tipW, 0, _move.Fire));

        // tutuşmuş kılıç parıltısı
        if (_move?.Fire == true && _moveT > 0.1f && _moveT < 0.8f && R.NextSingle() < 0.8f)
            Ember(Vector2.Lerp(_handW, _tipW, 0.3f + R.NextSingle() * 0.7f));

        // can barı + isim + kombo
        bool fighting = State is HSt.Run or HSt.Attack or HSt.Hurt;
        if (State != HSt.Down && (fighting || _hurtShow > 0 || hovered))
        {
            int bw = 16, bx = (int)X - bw / 2, by = (int)Y - 28;
            c.Rect(bx - 1, by - 1, bw + 2, 3, Col.A(Col.Hex("#0B0E14"), 0.8f));
            float k = Math.Clamp(Hp / MaxHp, 0, 1);
            c.Rect(bx, by, (int)MathF.Ceiling(bw * k), 1, k > 0.5f ? Col.Hex("#5BC8FF") : k > 0.25f ? Col.Hex("#FFD23F") : Col.Hex("#FF4D4D"));
        }
        if (hovered)
        {
            string tag = Name + " LV" + Lv + " · " + Kills;
            tag = Name + " LV" + Lv;
            int w = PixelFont.Width(tag);
            PixelFont.Draw(c, tag, PixelFont.CenterX(c, (int)X, w), (int)Y - 36, Col.Hex("#7FE7FF"), Col.A(Col.Hex("#0B0E14"), 0.9f));
        }
        if (Combo >= 5 && _comboTimer > 0)
        {
            string s = Combo + " COMBO";
            float a = MathF.Min(1, _comboTimer / 0.5f);
            int w = PixelFont.Width(s);
            uint col = Combo >= 10 ? Col.Hex("#FF5A1F") : Combo >= 6 ? Col.Hex("#FF9E3D") : Col.Hex("#FFE45C");
            PixelFont.Draw(c, s, PixelFont.CenterX(c, (int)X, w), (int)Y - (hovered ? 44 : 37), Col.A(col, a), Col.A(Col.Hex("#0B0E14"), 0.9f * a));
        }
    }

    private void DrawTrail(Canvas c)
    {
        for (int i = 1; i < _trail.Count; i++)
        {
            var a = _trail[i - 1];
            var b = _trail[i];
            float life = 1 - b.Age / 0.13f;
            if (life <= 0) continue;
            uint col = b.Fire
                ? Col.Lerp(Col.Hex("#FF5A1F"), Col.Hex("#FFE08A"), life)
                : Col.Lerp(Col.Hex("#7FB8FF"), Col.Hex("#FFFFFF"), life);
            col = Col.A(col, 0.75f * life);
            // tamamen kılıcın uç bölgesinde (sapa yakın kısım daha soluk)
            var ha = Vector2.Lerp(a.H, a.Tip, 0.35f);
            var hb = Vector2.Lerp(b.H, b.Tip, 0.35f);
            FillTri(c, ha, a.Tip, b.Tip, col);
            FillTri(c, ha, b.Tip, hb, col);
        }
    }

    private static void FillTri(Canvas c, Vector2 p0, Vector2 p1, Vector2 p2, uint col)
    {
        int minX = (int)MathF.Floor(MathF.Min(p0.X, MathF.Min(p1.X, p2.X)));
        int maxX = (int)MathF.Ceiling(MathF.Max(p0.X, MathF.Max(p1.X, p2.X)));
        int minY = (int)MathF.Floor(MathF.Min(p0.Y, MathF.Min(p1.Y, p2.Y)));
        int maxY = (int)MathF.Ceiling(MathF.Max(p0.Y, MathF.Max(p1.Y, p2.Y)));
        float area = (p1.X - p0.X) * (p2.Y - p0.Y) - (p2.X - p0.X) * (p1.Y - p0.Y);
        if (MathF.Abs(area) < 0.01f) return;
        for (int y = minY; y <= maxY; y++)
            for (int x = minX; x <= maxX; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                float w0 = (p1.X - px) * (p2.Y - py) - (p2.X - px) * (p1.Y - py);
                float w1 = (p2.X - px) * (p0.Y - py) - (p0.X - px) * (p2.Y - py);
                float w2 = (p0.X - px) * (p1.Y - py) - (p1.X - px) * (p0.Y - py);
                if ((w0 >= 0 && w1 >= 0 && w2 >= 0) || (w0 <= 0 && w1 <= 0 && w2 <= 0)) c.Put(x, y, col);
            }
    }

    private void Blit(Canvas c, uint[] buf, float wx, float wy, uint tint, bool tintAll, float alpha = 1f)
    {
        int x0 = (int)MathF.Round(wx) - OX, y0 = (int)MathF.Round(wy) - OY;
        for (int y = 0; y < BH; y++)
        {
            int row = y * BW;
            for (int x = 0; x < BW; x++)
            {
                uint p = buf[row + x];
                if (p == 0) continue;
                if (tintAll) p = tint;
                else if (tint != 0 && p != Outline) p = tint;
                if (alpha < 1f) p = Col.A(p, alpha);
                c.Put(x0 + x, y0 + y, p);
            }
        }
    }

    // ───────────── Yerel tampona iskelet çizimi ─────────────

    private void Compose()
    {
        Array.Clear(_buf);
        var p = CurPose();
        int f = Face;
        float lean = p.Lean, crouch = p.Crouch;
        bool air = !Grounded;
        bool running = State == HSt.Run || (State == HSt.Patrol && MathF.Abs(_dest - X) > 2 && _t <= _patrolDur);

        var hip = new Vector2(OX + f * lean * 0.3f, OY - 7 + crouch);

        // ayak konumları
        Vector2 footF, footB;
        if (State == HSt.Down)
        {
            footF = new Vector2(OX + f * 3, OY);
            footB = new Vector2(OX - f * 3, OY - 1);
        }
        else if (air)
        {
            footF = new Vector2(OX + f * 2, OY - 3);
            footB = new Vector2(OX - f * 2, OY - 1);
        }
        else if (running && State != HSt.Attack)
        {
            float stride = State == HSt.Run ? 4f : 2.5f;
            float qf = _runPhase, qb = _runPhase + MathF.PI;
            footF = new Vector2(OX + f * MathF.Sin(qf) * stride, OY - MathF.Max(0, -MathF.Cos(qf)) * 2.5f);
            footB = new Vector2(OX + f * MathF.Sin(qb) * stride, OY - MathF.Max(0, -MathF.Cos(qb)) * 2.5f);
            hip.Y -= MathF.Abs(MathF.Cos(_runPhase)) * 0.8f;
        }
        else
        {
            float spread = 2.5f + crouch * 0.6f;
            footF = new Vector2(OX + f * spread, OY);
            footB = new Vector2(OX - f * (spread - 0.5f), OY);
        }

        // saç (en arkada)
        DrawChain(_hair, Hair, HairLight, 2);
        DrawChain(_band, Band, Band, 1);

        // arka kol
        var shB = new Vector2(OX + f * (lean - 1.5f), OY - 13 + crouch);
        var swing = running ? MathF.Sin(_runPhase + MathF.PI) * 2.5f : 0f;
        var handB = shB + new Vector2(-f * 1.5f + f * swing, 3.5f);
        Line(shB, handB, ArmDark, 2);
        Plot(handB, Glove);

        // arka bacak
        Leg(hip + new Vector2(-f * 1, 0), footB, PantsDark, f);

        // gövde ve kafa
        var torsoAt = new Vector2(hip.X + f * lean * 0.6f, hip.Y);
        Stamp(Torso, torsoAt, f < 0);

        Leg(hip + new Vector2(f * 1, 0), footF, Pants, f);

        var headAt = new Vector2(hip.X + f * lean, hip.Y - 7);
        Stamp(Head, headAt, f < 0);

        // ön kol + kılıç
        float rad = p.Ang * MathF.PI / 180f;
        var dir = new Vector2(MathF.Cos(rad) * f, MathF.Sin(rad));
        var shF = new Vector2(OX + f * (lean * 0.9f + 1.5f), OY - 13 + crouch);
        var hand = shF + dir * 5 * p.Reach;
        Line(shF, hand, Arm, 2);

        bool fire = _move?.Fire == true && _moveT > 0.1f && _moveT < 0.8f;
        var perp = new Vector2(-dir.Y, dir.X);
        var guard = hand + dir * 1.5f;
        var tip = hand + dir * 13.5f;
        Line(hand + dir * 2, tip, fire ? FireEdge : BladeEdge, 2);
        Line(hand + dir * 2, tip - dir * 0.5f, fire ? FireBlade : Blade, 1);
        Line(guard - perp * 2, guard + perp * 2, Gold, 1);
        Plot(hand - dir * 1.5f, Gold);
        Plot(hand, Glove);

        // dünya koordinatında kılıç (iz ve kıvılcım için)
        _handW = new Vector2(X - OX + hand.X, Y - OY + hand.Y);
        _tipW = new Vector2(X - OX + tip.X, Y - OY + tip.Y);

        // tek parça kontur
        Array.Copy(_buf, _solid, _buf.Length);
        for (int y = 0; y < BH; y++)
            for (int x = 0; x < BW; x++)
            {
                int i = y * BW + x;
                if (_solid[i] != 0) continue;
                if ((x > 0 && _solid[i - 1] != 0) || (x < BW - 1 && _solid[i + 1] != 0) ||
                    (y > 0 && _solid[i - BW] != 0) || (y < BH - 1 && _solid[i + BW] != 0))
                    _buf[i] = Outline;
            }
    }

    private void Leg(Vector2 hip, Vector2 foot, uint col, int f)
    {
        var mid = (hip + foot) * 0.5f;
        float bend = MathF.Max(0.5f, 3.5f - Vector2.Distance(hip, foot) * 0.45f);
        var knee = mid + new Vector2(f * bend, 0);
        Line(hip, knee, col, 2);
        Line(knee, foot + new Vector2(0, -1), col, 2);
        Stamp(Boot, foot + new Vector2(f * 0.5f, 0), f < 0);
    }

    private void DrawChain(Vector2[] n, uint col, uint light, int thick)
    {
        float dx = X - OX, dy = Y - OY;
        for (int i = 1; i < n.Length; i++)
        {
            var a = new Vector2(n[i - 1].X - dx, n[i - 1].Y - dy);
            var b = new Vector2(n[i].X - dx, n[i].Y - dy);
            int t = i < n.Length - 2 ? thick : 1;
            Line(a, b, i == 2 ? light : col, t);
        }
    }

    private void Stamp(Sprite s, Vector2 at, bool flip)
    {
        int ax = (int)MathF.Round(at.X), ay = (int)MathF.Round(at.Y);
        int x0 = ax - (flip ? s.W - 1 - s.AX : s.AX), y0 = ay - s.AY;
        for (int j = 0; j < s.H; j++)
            for (int i = 0; i < s.W; i++)
            {
                uint c = s.P[j * s.W + (flip ? s.W - 1 - i : i)];
                if (c != 0) Set(x0 + i, y0 + j, c);
            }
    }

    private void Plot(Vector2 p, uint c) => Set((int)MathF.Round(p.X), (int)MathF.Round(p.Y), c);

    private void Set(int x, int y, uint c)
    {
        if ((uint)x < BW && (uint)y < BH) _buf[y * BW + x] = c;
    }

    private void Line(Vector2 a, Vector2 b, uint c, int thick)
    {
        int x0 = (int)MathF.Round(a.X), y0 = (int)MathF.Round(a.Y);
        int x1 = (int)MathF.Round(b.X), y1 = (int)MathF.Round(b.Y);
        int dx = Math.Abs(x1 - x0), sx = x0 < x1 ? 1 : -1;
        int dy = -Math.Abs(y1 - y0), sy = y0 < y1 ? 1 : -1;
        int err = dx + dy;
        while (true)
        {
            Set(x0, y0, c);
            if (thick > 1)
            {
                if (dx > -dy) Set(x0, y0 + 1, c);
                else Set(x0 + 1, y0, c);
            }
            if (x0 == x1 && y0 == y1) break;
            int e2 = 2 * err;
            if (e2 >= dy) { err += dy; x0 += sx; }
            if (e2 <= dx) { err += dx; y0 += sy; }
        }
    }
}
