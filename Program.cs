using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Tasklings;

public sealed class Settings
{
    public int Population { get; set; } = 5;
    public bool Peace { get; set; }
    public bool Numbers { get; set; }

    /// <summary>Ayar dosyası yoktu: program bu bilgisayarda ilk kez açılıyor.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public bool IsNew { get; private set; }

    private static readonly string Dir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Tasklings");
    private static readonly string File_ = Path.Combine(Dir, "ayarlar.json");

    public static Settings Load()
    {
        try
        {
            if (File.Exists(File_))
            {
                var s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(File_)) ?? new();
                if (s.Population is not (3 or 5 or 8)) s.Population = 5;
                return s;
            }
        }
        catch { return new(); }
        return new() { IsNew = true };
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(File_, JsonSerializer.Serialize(this));
        }
        catch { }
    }
}

public static class Startup
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public static bool Enabled
    {
        get
        {
            using var k = Registry.CurrentUser.OpenSubKey(RunKey);
            return k?.GetValue("Tasklings") != null;
        }
        set
        {
            using var k = Registry.CurrentUser.OpenSubKey(RunKey, true);
            if (k == null) return;
            if (value) k.SetValue("Tasklings", $"\"{Environment.ProcessPath}\"");
            else k.DeleteValue("Tasklings", false);
        }
    }

    public static void Register(string exe)
    {
        using var k = Registry.CurrentUser.OpenSubKey(RunKey, true);
        k?.SetValue("Tasklings", $"\"{exe}\"");
    }
}

/// <summary>Eski adla ("Barbarlar") kurulmuş sürümden ayarları ve başlangıç kaydını devralır.</summary>
internal static class Legacy
{
    private const string Old = "Barbarlar";

    public static void Migrate()
    {
        try
        {
            string app = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string oldFile = Path.Combine(app, Old, "ayarlar.json");
            string newDir = Path.Combine(app, "Tasklings");
            string newFile = Path.Combine(newDir, "ayarlar.json");
            if (File.Exists(oldFile) && !File.Exists(newFile))
            {
                Directory.CreateDirectory(newDir);
                File.Copy(oldFile, newFile);
            }
            if (File.Exists(newFile) && Directory.Exists(Path.Combine(app, Old)))
                Directory.Delete(Path.Combine(app, Old), true);
        }
        catch { }

        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true);
            if (k?.GetValue(Old) == null) return;
            k.DeleteValue(Old, false);
            Startup.Enabled = true; // kullanıcı eskisinde açık bırakmıştı
        }
        catch { }
    }
}

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        if (args.Length == 2 && args[0] == "--preview")
        {
            Preview.Save(args[1]);
            return;
        }
        if (args.Length == 2 && args[0] == "--hero")
        {
            Preview.Hero(args[1]);
            return;
        }

        if (args.Length == 3 && args[0] == "--showcase")
        {
            Showcase.Record(args[1], args[2]);
            return;
        }
        if (args.Length == 2 && args[0] == "--icon")
        {
            Showcase.Icon(args[1]);
            return;
        }

        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        if (args.Contains("--uninstall"))
        {
            Installer.Uninstall(args.Contains("--quiet"));
            return;
        }
        if (!args.Contains("--portable") && Installer.ShouldInstall())
        {
            try
            {
                Installer.Install();
                return;
            }
            catch
            {
                // kurulamadıysa olduğu yerden çalışmaya devam et
            }
        }

        using var mutex = new Mutex(true, Installer.MutexName, out bool first);
        if (!first) return;
        using var quit = new EventWaitHandle(false, EventResetMode.AutoReset, Installer.QuitEvent);

        Legacy.Migrate();
        var cfg = Settings.Load();
        try
        {
            // İlk açılışta Windows ile başlamayı aç. Sonraki açılışlarda, kullanıcı açık
            // bıraktıysa kayıttaki yolu tazele: exe başka klasöre taşınmış olabilir.
            if (cfg.IsNew) { Startup.Enabled = true; cfg.Save(); }
            else if (Startup.Enabled) Startup.Enabled = true;
        }
        catch { }
        var overlay = new Overlay(cfg);
        using var tray = new Tray(overlay, cfg);

        // Kurulum ya da kaldırma sırasında yeni sürüm bu örneğin kapanmasını isteyebilir
        new Thread(() =>
        {
            quit.WaitOne();
            try { overlay.BeginInvoke(Application.Exit); } catch { }
        }) { IsBackground = true }.Start();

        if (args.Contains("--welcome")) overlay.Shown += (_, _) => tray.Welcome();
        Application.Run(overlay);
    }
}

/// <summary>Bildirim alanı simgesi ve koyu temalı menü.</summary>
internal sealed class Tray : IDisposable
{
    private readonly NotifyIcon _icon;
    private readonly Overlay _overlay;
    private readonly Settings _cfg;
    private readonly ContextMenuStrip _menu;
    private readonly ToolStripMenuItem _summon, _champ, _peace, _pause, _startup, _nums;
    private readonly ToolStripMenuItem[] _pop;

    public Tray(Overlay overlay, Settings cfg)
    {
        _overlay = overlay;
        _cfg = cfg;

        _menu = new ContextMenuStrip
        {
            Renderer = new DarkRenderer(),
            Font = new Font("Segoe UI", 9.5f),
            ShowImageMargin = false,
            ShowCheckMargin = true,
            Padding = new Padding(2, 4, 2, 4),
        };

        var title = new ToolStripMenuItem("Tasklings") { Enabled = false, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) };
        _champ = new ToolStripMenuItem("No champion yet") { Enabled = false };
        var summon = _summon = new ToolStripMenuItem("Summon a creature", null, (_, _) => _overlay.World.Spawn());

        var popMenu = new ToolStripMenuItem("Max creatures");
        _pop = new[] { ("Few (3)", 3), ("Some (5)", 5), ("Many (8)", 8) }
            .Select(p =>
            {
                var it = new ToolStripMenuItem(p.Item1) { Tag = p.Item2 };
                it.Click += (_, _) =>
                {
                    _cfg.Population = p.Item2;
                    _overlay.World.Population = p.Item2;
                    _cfg.Save();
                    Sync();
                };
                return it;
            }).ToArray();
        popMenu.DropDownItems.AddRange(_pop);
        popMenu.DropDown.Renderer = _menu.Renderer;
        ((ToolStripDropDownMenu)popMenu.DropDown).ShowImageMargin = false;
        ((ToolStripDropDownMenu)popMenu.DropDown).ShowCheckMargin = true;

        _nums = new ToolStripMenuItem("Damage numbers", null, (_, _) =>
        {
            _cfg.Numbers = !_cfg.Numbers;
            _overlay.World.ShowNumbers = _cfg.Numbers;
            _cfg.Save();
            Sync();
        });

        _peace = new ToolStripMenuItem("Peace mode", null, (_, _) =>
        {
            _cfg.Peace = !_cfg.Peace;
            _overlay.World.Peace = _cfg.Peace;
            _cfg.Save();
            Sync();
        });
        _pause = new ToolStripMenuItem("Pause", null, (_, _) =>
        {
            _overlay.SetPaused(!_overlay.Paused);
            Sync();
        });
        _startup = new ToolStripMenuItem("Start with Windows", null, (_, _) =>
        {
            try { Startup.Enabled = !Startup.Enabled; } catch { }
            Sync();
        });
        var quit = new ToolStripMenuItem("Quit", null, (_, _) => Application.Exit());
        var uninstall = new ToolStripMenuItem("Uninstall Tasklings…", null, (_, _) =>
        {
            var ok = MessageBox.Show("Remove Tasklings from this computer?", "Tasklings",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
            if (ok == DialogResult.Yes) Installer.StartUninstall();
        }) { Visible = Installer.IsInstalledCopy };

        _menu.Items.AddRange(new ToolStripItem[]
        {
            title, _champ, new ToolStripSeparator(),
            summon, popMenu, _nums, _peace, _pause, new ToolStripSeparator(),
            _startup, uninstall, quit,
        });
        foreach (ToolStripItem it in _menu.Items) it.ForeColor = Color.FromArgb(240, 240, 240);
        foreach (var it in _pop) it.ForeColor = Color.FromArgb(240, 240, 240);
        title.ForeColor = Color.FromArgb(124, 255, 176);
        _champ.ForeColor = Color.FromArgb(255, 213, 74);

        _menu.Opening += (_, _) => Sync();

        _icon = new NotifyIcon
        {
            Icon = BuildIcon(),
            Text = "Tasklings",
            Visible = true,
            ContextMenuStrip = _menu,
        };
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left) { _overlay.SetPaused(!_overlay.Paused); Sync(); }
        };

        _overlay.ContextRequested += (x, y) => _menu.Show(x, y);
        _overlay.ChampionHook = Hook;
        Hook();
        Sync();
    }

    private void Hook() => _overlay.World.ChampionChanged += Sync;

    public void Welcome() => _icon.ShowBalloonTip(6000, "Tasklings is running",
        "Your creatures are on the taskbar. Right-click one of them, or this icon, for options.", ToolTipIcon.None);

    private void Sync()
    {
        var c = _overlay.World.Champion;
        _champ.Text = c == null ? "No champion yet" : $"Champion: {c.Name} ({c.Sp.Name}) · Lv {c.Lv} · {c.Kills} wins";
        string tip = c == null ? "Tasklings" : $"Tasklings · Champion: {c.Name} Lv {c.Lv}";
        _icon.Text = tip.Length > 63 ? tip[..63] : tip;
        _peace.Checked = _cfg.Peace;
        bool full = _overlay.World.Mobs.Count(m => m.State != St.Dead) >= World.HardCap;
        _summon.Enabled = !full;
        _summon.Text = full ? $"Summon a creature (max {World.HardCap})" : "Summon a creature";
        _pause.Checked = _overlay.Paused;
        try { _startup.Checked = Startup.Enabled; } catch { }
        foreach (var it in _pop) it.Checked = (int)it.Tag! == _cfg.Population;
        _nums.Checked = _cfg.Numbers;
    }

    private static Icon BuildIcon()
    {
        var s = Art.Species[Kind.Jole].Idle0;
        const int size = 32;
        int scale = 2;
        using var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        int ox = (size - s.W * scale) / 2, oy = (size - s.H * scale) / 2 + 1;
        for (int y = 0; y < s.H; y++)
            for (int x = 0; x < s.W; x++)
            {
                uint c = s.P[y * s.W + x];
                if (c == 0) continue;
                var col = Color.FromArgb((int)(c >> 24), (int)((c >> 16) & 255), (int)((c >> 8) & 255), (int)(c & 255));
                for (int j = 0; j < scale; j++)
                    for (int i = 0; i < scale; i++)
                        bmp.SetPixel(ox + x * scale + i, oy + y * scale + j, col);
            }
        return Icon.FromHandle(bmp.GetHicon());
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
        _menu.Dispose();
    }
}

internal sealed class DarkRenderer : ToolStripProfessionalRenderer
{
    public DarkRenderer() : base(new DarkColors()) { RoundedEdges = false; }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        if (!e.Item.Enabled && e.Item.ForeColor == Color.FromArgb(240, 240, 240))
            e.TextColor = Color.FromArgb(150, 150, 150);
        else
            e.TextColor = e.Item.ForeColor;
        base.OnRenderItemText(e);
    }

    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
    {
        var r = e.ImageRectangle;
        using var pen = new Pen(Color.FromArgb(124, 255, 176), 2f);
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        int cx = r.Left + r.Width / 2, cy = r.Top + r.Height / 2;
        e.Graphics.DrawLines(pen, new[] { new Point(cx - 4, cy), new Point(cx - 1, cy + 3), new Point(cx + 4, cy - 3) });
    }

    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        e.ArrowColor = Color.FromArgb(200, 200, 200);
        base.OnRenderArrow(e);
    }

    private sealed class DarkColors : ProfessionalColorTable
    {
        private static readonly Color Bg = Color.FromArgb(32, 32, 34);
        private static readonly Color Hi = Color.FromArgb(56, 56, 60);
        public override Color ToolStripDropDownBackground => Bg;
        public override Color ImageMarginGradientBegin => Bg;
        public override Color ImageMarginGradientMiddle => Bg;
        public override Color ImageMarginGradientEnd => Bg;
        public override Color MenuBorder => Color.FromArgb(64, 64, 68);
        public override Color MenuItemBorder => Hi;
        public override Color MenuItemSelected => Hi;
        public override Color MenuItemSelectedGradientBegin => Hi;
        public override Color MenuItemSelectedGradientEnd => Hi;
        public override Color MenuItemPressedGradientBegin => Hi;
        public override Color MenuItemPressedGradientEnd => Hi;
        public override Color SeparatorDark => Color.FromArgb(60, 60, 64);
        public override Color SeparatorLight => Color.FromArgb(60, 60, 64);
        public override Color CheckBackground => Bg;
        public override Color CheckSelectedBackground => Hi;
        public override Color CheckPressedBackground => Hi;
    }
}

/// <summary>Geliştirme için: tüm kareleri tek bir PNG'ye döker.</summary>
internal static class Preview
{
    public static void Save(string path)
    {
        const int cw = 230, ch = 120, scale = 5;
        var c = new Canvas(cw, ch);
        c.Clear(0);
        c.Rect(0, 0, cw, ch, Col.Hex("#5A6270"));

        int y = 22;
        foreach (var kv in Art.Species)
        {
            var a = kv.Value;
            int x = 4;
            PixelFont.Draw(c, kv.Key.ToString(), x, y - 20, 0xFFFFFFFF, Col.Hex("#101010"));
            foreach (var s in new[] { a.Idle0, a.Idle1, a.Walk0, a.Walk1, a.Wind, a.Strike })
            {
                c.Sprite(s, x + s.W / 2, y, false);
                x += s.W + 3;
            }
            if (kv.Key == Kind.Mantar)
            {
                c.Sprite(Art.SwordUp, x + 2, y, false); x += 8;
                c.Sprite(Art.SwordFwd, x + 6, y, false); x += 14;
            }
            if (kv.Key == Kind.Vizviz)
            {
                c.Sprite(Art.WingsUp, x + 3, y, false); x += 8;
                c.Sprite(Art.WingsDown, x + 3, y, false); x += 8;
            }
            if (kv.Key == Kind.Kor) { c.Sprite(Art.Fireball, x + 4, y, false); x += 10; }
            y = 22 + ((int)kv.Key + 1) * 20;
        }
        int ex = 150, ey = 30;
        foreach (var s in new[] { Art.Crown, Art.Heart, Art.Ghost, Art.Star })
        {
            c.Sprite(s, ex, ey, false);
            ex += 12;
        }
        PixelFont.Draw(c, "ŞAMPİYON BIDIK SV3 12! ÇĞÖÜ", 120, 50, 0xFFFFFFFF, Col.Hex("#101010"));

        Write(c, scale, path);
    }

    /// <summary>Şövalyenin koşu ve saldırı karelerini ızgara halinde döker.</summary>
    public static void Hero(string path)
    {
        var moves = new[] { Mv.Slash1, Mv.Slash2, Mv.Upper, Mv.Spin, Mv.Dash, Mv.Flame, Mv.Smash };
        const int cell = 56, cols = 8;
        int rows = moves.Length + 1;
        var sheet = new Canvas(cell * cols, cell * rows);
        sheet.Clear(0);
        sheet.Rect(0, 0, sheet.W, sheet.H, Col.Hex("#5A6270"));

        void Cell(int r, int col, Action<World> setup, string label)
        {
            var w = new World(cell, cell, cell - 8);
            setup(w);
            var c = new Canvas(cell, cell);
            c.Clear(0);
            c.Rect(0, 0, cell, cell, (r + col) % 2 == 0 ? Col.Hex("#5A6270") : Col.Hex("#525a68"));
            c.Rect(0, cell - 7, cell, 1, Col.Hex("#2A2E36"));
            w.Hero.Render(c, false);
            PixelFont.Draw(c, label, 2, 2, 0xFFFFFFFF, Col.Hex("#101010"));
            for (int y = 0; y < cell; y++)
                for (int x = 0; x < cell; x++)
                    sheet.Px[(r * cell + y) * sheet.W + col * cell + x] = c.Px[y * cell + x];
        }

        // ilk satır: duruş + koşu döngüsü
        Cell(0, 0, w => { w.Hero.X = cell / 2f; w.Hero.DebugPose(HSt.Patrol, 0); }, "IDLE");
        for (int i = 0; i < 7; i++)
        {
            float ph = i * MathF.Tau / 7f;
            Cell(0, i + 1, w => { w.Hero.X = cell / 2f; w.Hero.DebugPose(HSt.Run, ph); }, "RUN");
        }

        for (int r = 0; r < moves.Length; r++)
        {
            var mv = moves[r];
            for (int i = 0; i < cols; i++)
            {
                float target = (i + 0.5f) / cols;
                Cell(r + 1, i, w =>
                {
                    var h = w.Hero;
                    h.X = cell / 2f;
                    h.DebugPose(HSt.Patrol, 0);
                    h.StartMove(mv);
                    float dur = mv switch { Mv.Flame or Mv.Smash => 1.0f, Mv.Spin => 0.72f, Mv.Upper => 0.55f, Mv.Dash => 0.5f, _ => 0.42f };
                    int steps = (int)(target * dur * 60);
                    for (int s = 0; s < steps; s++)
                    {
                        h.Update(1 / 60f);
                        h.X = Math.Clamp(h.X, cell / 2f - 10, cell / 2f + 10);
                        // iz örneklemek için çizim de yapılmalı
                        var tmp = new Canvas(cell, cell);
                        tmp.Clear(0);
                        h.Render(tmp, false);
                    }
                }, i == 0 ? mv.ToString().ToUpperInvariant() : "");
            }
        }

        Write(sheet, 3, path);
    }

    private static void Write(Canvas c, int scale, string path)
    {
        int cw = c.W, ch = c.H;
        using var bmp = new Bitmap(cw * scale, ch * scale, PixelFormat.Format32bppArgb);
        for (int yy = 0; yy < ch; yy++)
            for (int xx = 0; xx < cw; xx++)
            {
                uint p = c.Px[yy * cw + xx];
                var col = Color.FromArgb(255, (int)((p >> 16) & 255), (int)((p >> 8) & 255), (int)(p & 255));
                for (int j = 0; j < scale; j++)
                    for (int i = 0; i < scale; i++)
                        bmp.SetPixel(xx * scale + i, yy * scale + j, col);
            }
        bmp.Save(path, ImageFormat.Png);
    }
}
