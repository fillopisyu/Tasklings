using System;
using System.Diagnostics;
using System.Windows.Forms;
using Microsoft.Win32;
using static Tasklings.Native;

namespace Tasklings;

/// <summary>
/// Görev çubuğunun hemen üstüne oturan, saydam, tıklamayı geçiren katmanlı pencere.
/// Çizim UpdateLayeredWindow ile doğrudan yapılır; boş pikseller tıklamayı alttaki pencereye bırakır.
/// </summary>
public sealed class Overlay : Form
{
    private const int OverlapArt = 2; // görev çubuğunun içine taşan satır (gölgeler için)

    private readonly Settings _cfg;
    public World World { get; private set; } = null!;
    private Canvas _canvas = null!;
    private int _scale, _screenX, _screenW, _worldTopPx;

    private IntPtr _memDC, _dib, _oldBmp, _bits;
    private int _dibH;

    private readonly Timer _frame = new() { Interval = 15 };
    private readonly Timer _slow = new() { Interval = 1500 };
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private double _lastFrame;
    private int _bandTop;
    private float _shrinkDelay;
    private bool _mouseDown, _fullscreenHidden;

    public bool Paused { get; private set; }
    public event Action<int, int>? ContextRequested;

    public Overlay(Settings cfg)
    {
        _cfg = cfg;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Text = "Tasklings";

        Setup();

        _frame.Tick += (_, _) => Tick();
        _slow.Tick += (_, _) => SlowTick();

        MouseDown += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                _mouseDown = true;
                Capture = true;
                var (x, y) = CursorArt();
                World.MouseDown(x, y);
            }
        };
        MouseUp += (_, e) =>
        {
            if (e.Button == MouseButtons.Left && _mouseDown) ReleaseMouse();
            else if (e.Button == MouseButtons.Right)
            {
                GetCursorPos(out var p);
                ContextRequested?.Invoke(p.X, p.Y);
            }
        };

        // Fare başka bir pencereye kaçarsa bırakma olayı gelmeyebilir: tutulan yaratık havada kalmasın
        MouseCaptureChanged += (_, _) =>
        {
            if (_mouseDown && !Capture) ReleaseMouse();
        };

        SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TOPMOST;
            cp.Style = unchecked((int)WS_POPUP);
            return cp;
        }
    }

    protected override bool ShowWithoutActivation => true;
    protected override void OnPaintBackground(PaintEventArgs e) { }
    protected override void OnPaint(PaintEventArgs e) { }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        _lastFrame = _clock.Elapsed.TotalSeconds;
        _frame.Start();
        _slow.Start();
    }

    private void Setup()
    {
        var scr = Screen.PrimaryScreen!;
        var b = scr.Bounds;
        var wa = scr.WorkingArea;

        float dpi = GetDpiForSystem() / 96f;
        _scale = Math.Max(2, (int)Math.Round(2 * dpi));

        int groundPx = wa.Bottom < b.Bottom ? wa.Bottom : b.Bottom;
        int bottomPx = Math.Min(b.Bottom, groundPx + OverlapArt * _scale);
        int h = (bottomPx - b.Top) / _scale;
        int w = (b.Width + _scale - 1) / _scale;

        _worldTopPx = bottomPx - h * _scale;
        _screenX = b.Left;
        _screenW = b.Width;

        var old = World;
        World = new World(w, h, h - 1 - Math.Min(OverlapArt, bottomPx == groundPx ? 0 : OverlapArt))
        {
            Population = _cfg.Population,
            Peace = _cfg.Peace,
            ShowNumbers = _cfg.Numbers,
        };
        if (old != null) World.Fights = old.Fights;
        _canvas = new Canvas(w, h);
        _bandTop = h - 48;

        FreeDib();
    }

    private void OnDisplayChanged(object? sender, EventArgs e)
    {
        if (IsDisposed) return;
        BeginInvoke(() =>
        {
            Setup();
            ChampionHook?.Invoke();
        });
    }

    public Action? ChampionHook;

    private void ReleaseMouse()
    {
        _mouseDown = false;
        Capture = false;
        var (x, y) = CursorArt();
        World.MouseUp(x, y);
    }


    private (float x, float y) CursorArt()
    {
        GetCursorPos(out var p);
        return ((p.X - _screenX) / (float)_scale, (p.Y - _worldTopPx) / (float)_scale);
    }

    private void Tick()
    {
        double now = _clock.Elapsed.TotalSeconds;
        double target = World.Busy || _mouseDown ? 1 / 30.0 : 1 / 20.0;
        if (now - _lastFrame < target - 0.002) return;
        float dt = (float)Math.Min(0.05, now - _lastFrame);
        _lastFrame = now;

        var (mx, my) = CursorArt();
        if (_mouseDown && (MouseButtons & MouseButtons.Left) == 0) ReleaseMouse();
        if (_mouseDown) World.MouseMove(mx, my, dt);
        World.Hovered = World.At(mx, my);
        World.HeroHovered = World.Hovered == null && World.Hero.HitTest(mx, my);

        World.Update(dt);

        int need = World.TopNeeded() / 8 * 8;
        if (need < _bandTop)
        {
            _bandTop = need;
            _shrinkDelay = 1.5f;
        }
        else if (need > _bandTop + 8)
        {
            _shrinkDelay -= dt;
            if (_shrinkDelay <= 0) _bandTop = need;
        }

        _canvas.Clear(_bandTop);
        World.Render(_canvas);
        Present();
    }

    private void SlowTick()
    {
        // Tam ekran oyun / video açıkken tamamen gizlen ve dur
        bool fullscreen = SHQueryUserNotificationState(out int state) == 0 && state is 2 or 3 or 4;
        if (fullscreen && !_fullscreenHidden)
        {
            _fullscreenHidden = true;
            if (!Paused) Sleep();
        }
        else if (!fullscreen && _fullscreenHidden)
        {
            _fullscreenHidden = false;
            if (!Paused) Wake();
        }

        if (Visible) SetWindowPos(Handle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
    }

    public void SetPaused(bool paused)
    {
        Paused = paused;
        if (paused) Sleep();
        else if (!_fullscreenHidden) Wake();
    }

    private void Sleep()
    {
        _frame.Stop();
        Hide();
    }

    private void Wake()
    {
        Show();
        _lastFrame = _clock.Elapsed.TotalSeconds;
        _frame.Start();
    }

    private unsafe void Present()
    {
        int rows = _canvas.H - _bandTop;
        if (rows <= 0) return;
        int pxH = rows * _scale;
        EnsureDib(pxH);

        int sw = _screenW, s = _scale, cw = _canvas.W;
        long rowBytes = (long)sw * 4;
        uint* dst = (uint*)_bits;
        fixed (uint* src = _canvas.Px)
        {
            for (int r = 0; r < rows; r++)
            {
                uint* drow = dst + (long)r * s * sw;
                uint* srow = src + (long)(_bandTop + r) * cw;
                int dx = 0;
                for (int x = 0; x < cw && dx < sw; x++)
                {
                    uint c = srow[x];
                    for (int k = 0; k < s && dx < sw; k++) drow[dx++] = c;
                }
                for (int k = 1; k < s; k++)
                    Buffer.MemoryCopy(drow, drow + (long)k * sw, rowBytes, rowBytes);
            }
        }

        var pos = new POINT(_screenX, _worldTopPx + _bandTop * _scale);
        var size = new SIZE(sw, pxH);
        var srcPt = new POINT(0, 0);
        var blend = new BLENDFUNCTION { BlendOp = AC_SRC_OVER, SourceConstantAlpha = 255, AlphaFormat = AC_SRC_ALPHA };
        UpdateLayeredWindow(Handle, IntPtr.Zero, ref pos, ref size, _memDC, ref srcPt, 0, ref blend, ULW_ALPHA);
    }

    private void EnsureDib(int h)
    {
        if (_dib != IntPtr.Zero && h <= _dibH) return;
        FreeDib();
        if (_memDC == IntPtr.Zero) _memDC = CreateCompatibleDC(IntPtr.Zero);
        _dibH = Math.Max(h, 48 * _scale);
        var bmi = new BITMAPINFOHEADER
        {
            biSize = (uint)System.Runtime.InteropServices.Marshal.SizeOf<BITMAPINFOHEADER>(),
            biWidth = _screenW,
            biHeight = -_dibH,
            biPlanes = 1,
            biBitCount = 32,
        };
        _dib = CreateDIBSection(IntPtr.Zero, ref bmi, DIB_RGB_COLORS, out _bits, IntPtr.Zero, 0);
        _oldBmp = SelectObject(_memDC, _dib);
    }

    private void FreeDib()
    {
        if (_dib == IntPtr.Zero) return;
        SelectObject(_memDC, _oldBmp);
        DeleteObject(_dib);
        _dib = IntPtr.Zero;
        _dibH = 0;
    }

    protected override void Dispose(bool disposing)
    {
        SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
        _frame.Dispose();
        _slow.Dispose();
        FreeDib();
        if (_memDC != IntPtr.Zero) { DeleteDC(_memDC); _memDC = IntPtr.Zero; }
        base.Dispose(disposing);
    }
}
