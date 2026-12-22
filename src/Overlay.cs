using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace SnowmanShooter;

/// <summary>
/// Das Spiel am Bildschirm: jeder Schneemann ist ein eigenes kleines, durchsichtiges Fenster über allen anderen
/// (Layered Window mit Alphakanal). Windows leitet Klicks auf durchsichtige Pixel an die Fenster darunter weiter,
/// man kann also neben den Schneemännern ganz normal weiterarbeiten. Schneeflocken und Punkteanzeige liegen in
/// eigenen, durchklickbaren Fenstern. Alles läuft auf einem eigenen Thread mit Nachrichtenschleife.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed unsafe class Overlay
{
    static Overlay? _current;
    static readonly object Gate = new();

    readonly ShooterSettings _s;
    readonly Action _changed;
    readonly Action<int> _finished;
    readonly int _record;
    volatile bool _stop;
    uint _threadId;

    // Für die Taste (Lesen von anderen Threads)
    public static bool Running { get { lock (Gate) return _current != null; } }
    public static int Score => Volatile.Read(ref _score);
    public static int Remaining => Volatile.Read(ref _remaining);
    static int _score, _remaining;

    Overlay(ShooterSettings s, int record, Action changed, Action<int> finished) { _s = s; _record = record; _changed = changed; _finished = finished; }

    /// <summary>Startet ein Spiel; läuft schon eins, wird es beendet. Gibt true zurück, wenn jetzt eins läuft.</summary>
    public static bool Toggle(ShooterSettings s, int record, Action changed, Action<int> finished)
    {
        lock (Gate)
        {
            if (_current != null) { _current.Stop(); return false; }
            var o = new Overlay(s, record, changed, finished);
            _current = o;
            _score = 0; _remaining = s.Duration > 0 ? s.Duration : -1;
            var t = new Thread(o.Run) { IsBackground = true, Name = "schneemann-spiel" };
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            return true;
        }
    }

    public static void StopAll() { lock (Gate) _current?.Stop(); }

    void Stop()
    {
        _stop = true;
        if (_threadId != 0) PostThreadMessageW(_threadId, WM_NULL, 0, 0);
    }

    // ------------------------------------------------------------------ Fenster

    sealed class Layer
    {
        public IntPtr Hwnd, Dc, Bmp, Old;
        public uint* Bits;
        public int W, H;
        public int X, Y;
    }

    static WndProcDelegate? _proc; // muss am Leben bleiben
    static readonly string ClassName = "BullDeckSchneemann";
    static bool _registered;
    readonly Dictionary<IntPtr, int> _hwndToId = new();
    Game? _game;

    static IntPtr WndProc(IntPtr h, uint msg, IntPtr w, IntPtr l)
    {
        switch (msg)
        {
            case WM_MOUSEACTIVATE: return MA_NOACTIVATE; // Fokus bleibt im Programm des Benutzers
            case WM_SETCURSOR: SetCursor(LoadCursorW(IntPtr.Zero, IDC_CROSS)); return 1;
            case WM_LBUTTONDOWN:
                var o = _current;
                if (o?._game != null && o._hwndToId.TryGetValue(h, out var id) && o._game.Hit(id))
                {
                    Volatile.Write(ref _score, o._game.Score);
                    o._changed();
                }
                return 0;
        }
        return DefWindowProcW(h, msg, w, l);
    }

    Layer NewLayer(int x, int y, int w, int h, bool clickThrough)
    {
        uint ex = WS_EX_LAYERED | WS_EX_TOPMOST | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | (clickThrough ? WS_EX_TRANSPARENT : 0);
        var hwnd = CreateWindowExW(ex, ClassName, "", WS_POPUP, x, y, w, h, IntPtr.Zero, IntPtr.Zero, GetModuleHandleW(null), IntPtr.Zero);
        if (hwnd == IntPtr.Zero) throw new InvalidOperationException("Fenster konnte nicht angelegt werden: " + Marshal.GetLastWin32Error());
        var bi = new BITMAPINFOHEADER { biSize = (uint)sizeof(BITMAPINFOHEADER), biWidth = w, biHeight = -h, biPlanes = 1, biBitCount = 32 };
        var screen = GetDC(IntPtr.Zero);
        var dc = CreateCompatibleDC(screen);
        ReleaseDC(IntPtr.Zero, screen);
        var bmp = CreateDIBSection(dc, ref bi, 0, out var bits, IntPtr.Zero, 0);
        var l = new Layer { Hwnd = hwnd, Dc = dc, Bmp = bmp, Old = SelectObject(dc, bmp), Bits = (uint*)bits, W = w, H = h, X = x, Y = y };
        return l;
    }

    static void Push(Layer l)
    {
        var dst = new POINT { X = l.X, Y = l.Y };
        var size = new SIZE { cx = l.W, cy = l.H };
        var src = new POINT();
        var blend = new BLENDFUNCTION { BlendOp = 0, SourceConstantAlpha = 255, AlphaFormat = 1 };
        UpdateLayeredWindow(l.Hwnd, IntPtr.Zero, ref dst, ref size, l.Dc, ref src, 0, ref blend, ULW_ALPHA);
        ShowWindow(l.Hwnd, SW_SHOWNOACTIVATE);
    }

    static void Free(Layer l)
    {
        DestroyWindow(l.Hwnd);
        SelectObject(l.Dc, l.Old);
        DeleteObject(l.Bmp);
        DeleteDC(l.Dc);
    }

    // ------------------------------------------------------------------ Spielschleife

    void Run()
    {
        _threadId = GetCurrentThreadId();
        var layers = new Dictionary<int, Layer>();
        Layer? flakes = null, hud = null;
        bool hotkey = false;
        int result = 0;
        try
        {
            SetThreadDpiAwarenessContext(-4); // pro Monitor: echte Pixel
            if (!_registered)
            {
                _proc = WndProc;
                var wc = new WNDCLASSEXW { cbSize = (uint)Marshal.SizeOf<WNDCLASSEXW>(), lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_proc), hInstance = GetModuleHandleW(null), lpszClassName = ClassName };
                if (RegisterClassExW(ref wc) == 0) throw new InvalidOperationException("Fensterklasse: " + Marshal.GetLastWin32Error());
                _registered = true;
            }
            hotkey = RegisterHotKey(IntPtr.Zero, 1, 0x4000 /* MOD_NOREPEAT */, VK_ESCAPE);
            if (!hotkey) Log.Info("Esc konnte nicht belegt werden – Spiel mit der Taste beenden.");

            double dpi = GetDpiForSystem() / 96.0;
            int ax, ay, aw, ah;
            if (_s.AllScreens) { ax = GetSystemMetrics(76); ay = GetSystemMetrics(77); aw = GetSystemMetrics(78); ah = GetSystemMetrics(79); }
            else { ax = 0; ay = 0; aw = GetSystemMetrics(0); ah = GetSystemMetrics(1); }

            // Drei Größen, jeweils mit Nase nach rechts und nach links
            var sizes = new (int W, int H)[3];
            var sprites = new uint[3, 2][];
            for (int i = 0; i < 3; i++)
            {
                int h = (int)Math.Round((90 + 30 * i) * dpi), w = h * Sprites3D.DesignW / Sprites3D.DesignH;
                sizes[i] = (w, h);
                sprites[i, 0] = Sprites3D.Snowman(w, h, false);
                sprites[i, 1] = Sprites3D.Snowman(w, h, true);
            }
            _game = new Game(ax, ay, aw, ah, _s, sizes);
            Log.Info($"Spiel startet: {aw}×{ah} ab {ax},{ay}, Dauer {(_s.Duration > 0 ? _s.Duration + " s" : "endlos")}, bis zu {_s.Count} Schneemänner");

            var rnd = new Random();
            var flakeList = new List<(double X, double Y, int Size, int Design, double Rot, double Spin, double V, double Ph)>();
            Crystals? crystals = null;
            if (_s.Flakes)
            {
                flakes = NewLayer(ax, ay, aw, ah, clickThrough: true);
                crystals = new Crystals(dpi);
                int n = (int)Math.Clamp(aw * (double)ah / 45000, 25, 110);
                for (int i = 0; i < n; i++)
                {
                    int size = rnd.Next(3);
                    // große Kristalle fallen etwas schneller, alle drehen sich langsam
                    flakeList.Add((rnd.NextDouble() * aw, rnd.NextDouble() * ah, size, rnd.Next(Crystals.Designs), rnd.NextDouble(),
                        (rnd.NextDouble() - 0.5) * 0.5, (22 + size * 12 + rnd.NextDouble() * 25) * dpi, rnd.NextDouble() * 6.3));
                }
            }
            int hudW = (int)(520 * dpi), hudH = (int)(54 * dpi);
            hud = NewLayer(GetSystemMetrics(0) / 2 - hudW / 2, (int)(18 * dpi), hudW, hudH, clickThrough: true);
            string hudText = "";

            var clock = Stopwatch.StartNew();
            double last = 0, lastFlakes = -1, endAt = -1;
            var particles = new Dictionary<int, (double X, double Y, double Vx, double Vy, double R)[]>();
            while (!_stop)
            {
                while (PeekMessageW(out var msg, IntPtr.Zero, 0, 0, PM_REMOVE))
                {
                    if (msg.message == WM_HOTKEY) _stop = true;
                    TranslateMessage(ref msg); DispatchMessageW(ref msg);
                }
                if (_stop) break;
                double now = clock.Elapsed.TotalSeconds, dt = Math.Min(0.05, now - last);
                last = now;

                bool wasFinished = _game.Finished;
                _game.Update(dt);
                int rem = _game.Remaining;
                if (rem != Volatile.Read(ref _remaining)) { Volatile.Write(ref _remaining, rem); _changed(); }

                if (_game.Finished)
                {
                    if (!wasFinished)
                    {
                        endAt = now + 3.5;
                        foreach (var l in layers.Values) { _hwndToId.Remove(l.Hwnd); Free(l); }
                        layers.Clear();
                    }
                    if (now >= endAt) break;
                }
                else
                {
                    // Fenster an die Schneemänner anpassen
                    var alive = new HashSet<int>();
                    foreach (var m in _game.Snowmen)
                    {
                        alive.Add(m.Id);
                        if (!layers.TryGetValue(m.Id, out var l))
                        {
                            l = NewLayer((int)m.X, (int)m.Y, m.W, m.H, clickThrough: false);
                            var src = sprites[m.Size, m.Mirrored ? 1 : 0];
                            fixed (uint* p = src) Buffer.MemoryCopy(p, l.Bits, src.Length * 4L, src.Length * 4L);
                            layers[m.Id] = l;
                            _hwndToId[l.Hwnd] = m.Id;
                            Push(l);
                        }
                        if (m.Popping)
                        {
                            if (!particles.TryGetValue(m.Id, out var parts))
                            {
                                parts = new (double, double, double, double, double)[22];
                                for (int i = 0; i < parts.Length; i++)
                                {
                                    double a = rnd.NextDouble() * Math.PI * 2, v = (40 + rnd.NextDouble() * 120) * dpi;
                                    parts[i] = (m.W * (0.3 + rnd.NextDouble() * 0.4), m.H * (0.2 + rnd.NextDouble() * 0.6), Math.Cos(a) * v, Math.Sin(a) * v - 40 * dpi, (2 + rnd.NextDouble() * 5) * dpi * (1 + m.Size * 0.3));
                                }
                                particles[m.Id] = parts;
                                _hwndToId.Remove(l.Hwnd); // nicht zweimal treffen; Klicks gehen wieder durch
                                SetWindowLongW(l.Hwnd, GWL_EXSTYLE, (int)(GetWindowLongW(l.Hwnd, GWL_EXSTYLE) | WS_EX_TRANSPARENT));
                            }
                            double t = m.PopT / Game.PopTime;
                            new Span<uint>(l.Bits, l.W * l.H).Clear();
                            foreach (var p in parts)
                                Sprites.Dot(l.Bits, l.W, l.H, p.X + p.Vx * m.PopT, p.Y + p.Vy * m.PopT + 160 * dpi * m.PopT * m.PopT, p.R * (1 - 0.4 * t), 0xFFF7FAFD, 1 - t);
                            Push(l);
                        }
                        else if ((int)m.X != l.X || (int)m.Y != l.Y)
                        {
                            l.X = (int)m.X; l.Y = (int)m.Y;
                            SetWindowPos(l.Hwnd, HWND_TOPMOST, l.X, l.Y, 0, 0, SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOREDRAW);
                        }
                    }
                    foreach (var id in layers.Keys.Where(k => !alive.Contains(k)).ToList())
                    {
                        _hwndToId.Remove(layers[id].Hwnd);
                        Free(layers[id]);
                        layers.Remove(id);
                        particles.Remove(id);
                    }
                }

                // Schneeflocken: 20 Bilder pro Sekunde reichen
                if (flakes != null && now - lastFlakes >= 0.05)
                {
                    double fdt = lastFlakes < 0 ? 0 : now - lastFlakes;
                    lastFlakes = now;
                    new Span<uint>(flakes.Bits, flakes.W * flakes.H).Clear();
                    for (int i = 0; i < flakeList.Count; i++)
                    {
                        var f = flakeList[i];
                        f.Y += f.V * fdt;
                        f.Rot += f.Spin * fdt;
                        int sz = crystals!.Sizes[f.Size];
                        if (f.Y > flakes.H + sz) { f.Y = -sz; f.X = rnd.NextDouble() * flakes.W; }
                        flakeList[i] = f;
                        int step = (int)(((f.Rot % 1) + 1) % 1 * Crystals.Steps) % Crystals.Steps;
                        Crystals.Blit(flakes.Bits, flakes.W, flakes.H, crystals.Images[f.Size, f.Design, step], sz,
                            f.X + Math.Sin(now * 1.1 + f.Ph) * 14 * dpi, f.Y, 0.9);
                    }
                    Push(flakes);
                }

                // Punkteanzeige oben in der Mitte
                string text = _game.Finished
                    ? $"Spiel vorbei – {_game.Score} Treffer{(_game.Score > _record ? " – neuer Rekord!" : "")}"
                    : rem >= 0 ? $"Treffer: {_game.Score}     Zeit: {Game.Clock(rem)}     Esc beendet" : $"Treffer: {_game.Score}     Esc beendet";
                if (text != hudText) { hudText = text; DrawHud(hud, text, dpi); Push(hud); }

                MsgWaitForMultipleObjects(0, IntPtr.Zero, false, 12, QS_ALLINPUT);
            }
            result = _game.Score;
        }
        catch (Exception e) { Log.Error("Spiel: " + e.Message); }
        finally
        {
            foreach (var l in layers.Values) Free(l);
            if (flakes != null) Free(flakes);
            if (hud != null) Free(hud);
            if (hotkey) UnregisterHotKey(IntPtr.Zero, 1);
            _hwndToId.Clear();
            lock (Gate) if (_current == this) _current = null;
            Log.Info($"Spiel beendet: {result} Treffer");
            _finished(result);
            _changed();
        }
    }

    /// <summary>Halbdurchsichtige, abgerundete Leiste mit weißer Schrift (GDI-Text als Maske).</summary>
    static void DrawHud(Layer l, string text, double dpi)
    {
        new Span<uint>(l.Bits, l.W * l.H).Clear();
        var font = CreateFontW(-(int)(20 * dpi), 0, 0, 0, 600, 0, 0, 0, 1, 0, 0, 4 /* ANTIALIASED_QUALITY: Graustufen, keine Farbsäume */, 0, "Segoe UI");
        var oldFont = SelectObject(l.Dc, font);
        SetBkMode(l.Dc, 1);
        SetTextColor(l.Dc, 0x00FFFFFF);
        var rc = new RECT { Left = 0, Top = 0, Right = l.W, Bottom = l.H };
        DrawTextW(l.Dc, text, -1, ref rc, 0x25 /* CENTER | VCENTER | SINGLELINE */);
        GdiFlush();
        SelectObject(l.Dc, oldFont);
        DeleteObject(font);
        // Text liegt jetzt weiß auf Schwarz (Alpha 0): daraus Maske machen und über die Leiste legen
        double r = l.H / 2.0;
        for (int y = 0; y < l.H; y++)
            for (int x = 0; x < l.W; x++)
            {
                uint t = l.Bits[y * l.W + x] & 0xFF;
                double qx = Math.Max(Math.Abs(x + 0.5 - l.W / 2.0) - (l.W / 2.0 - r), 0), qy = y + 0.5 - r;
                double d = Math.Sqrt(qx * qx + qy * qy) - (r - 1);
                double cov = Math.Clamp(0.5 - d, 0, 1);
                uint c = cov > 0 ? Sprites.Over(0, 0xFF1E3A5F, cov * 0.78) : 0;
                if (t > 0) c = Sprites.Over(c, 0xFFFFFFFF, t / 255.0);
                l.Bits[y * l.W + x] = c;
            }
    }

    // ------------------------------------------------------------------ Win32

    delegate IntPtr WndProcDelegate(IntPtr h, uint msg, IntPtr w, IntPtr l);

    const uint WS_POPUP = 0x80000000, WS_EX_LAYERED = 0x80000, WS_EX_TOPMOST = 0x8, WS_EX_TOOLWINDOW = 0x80,
        WS_EX_NOACTIVATE = 0x08000000, WS_EX_TRANSPARENT = 0x20, ULW_ALPHA = 2, PM_REMOVE = 1, QS_ALLINPUT = 0x04FF,
        WM_NULL = 0, WM_HOTKEY = 0x312, WM_MOUSEACTIVATE = 0x21, WM_SETCURSOR = 0x20, WM_LBUTTONDOWN = 0x201,
        SWP_NOSIZE = 1, SWP_NOACTIVATE = 0x10, SWP_NOREDRAW = 8, VK_ESCAPE = 0x1B;
    const int GWL_EXSTYLE = -20, SW_SHOWNOACTIVATE = 4, MA_NOACTIVATE = 3;
    static readonly IntPtr HWND_TOPMOST = new(-1), IDC_CROSS = new(32515);

    [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct SIZE { public int cx, cy; }
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }
    [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr hwnd; public uint message; public IntPtr wParam, lParam; public uint time; public POINT pt; public uint priv; }
    [StructLayout(LayoutKind.Sequential)]
    struct BITMAPINFOHEADER { public uint biSize; public int biWidth, biHeight; public ushort biPlanes, biBitCount; public uint biCompression, biSizeImage; public int biXPelsPerMeter, biYPelsPerMeter; public uint biClrUsed, biClrImportant; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct WNDCLASSEXW { public uint cbSize, style; public IntPtr lpfnWndProc; public int cbClsExtra, cbWndExtra; public IntPtr hInstance, hIcon, hCursor, hbrBackground; public string? lpszMenuName; public string lpszClassName; public IntPtr hIconSm; }

    [DllImport("user32", CharSet = CharSet.Unicode, SetLastError = true)] static extern ushort RegisterClassExW(ref WNDCLASSEXW wc);
    [DllImport("user32", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateWindowExW(uint ex, string cls, string name, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr param);
    [DllImport("user32")] static extern IntPtr DefWindowProcW(IntPtr h, uint msg, IntPtr w, IntPtr l);
    [DllImport("user32")] static extern bool DestroyWindow(IntPtr h);
    [DllImport("user32")] static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint flags);
    [DllImport("user32")] static extern int GetWindowLongW(IntPtr h, int i);
    [DllImport("user32")] static extern int SetWindowLongW(IntPtr h, int i, int v);
    [DllImport("user32")] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dst, ref POINT pt, ref SIZE size, IntPtr src, ref POINT srcPt, uint key, ref BLENDFUNCTION blend, uint flags);
    [DllImport("user32")] static extern bool PeekMessageW(out MSG m, IntPtr h, uint min, uint max, uint remove);
    [DllImport("user32")] static extern bool TranslateMessage(ref MSG m);
    [DllImport("user32")] static extern IntPtr DispatchMessageW(ref MSG m);
    [DllImport("user32")] static extern bool PostThreadMessageW(uint thread, uint msg, nint w, nint l);
    [DllImport("user32")] static extern uint MsgWaitForMultipleObjects(uint n, IntPtr handles, bool all, uint ms, uint mask);
    [DllImport("user32")] static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
    [DllImport("user32")] static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32")] static extern int GetSystemMetrics(int i);
    [DllImport("user32")] static extern uint GetDpiForSystem();
    [DllImport("user32")] static extern IntPtr SetThreadDpiAwarenessContext(nint ctx);
    [DllImport("user32")] static extern IntPtr SetCursor(IntPtr c);
    [DllImport("user32")] static extern IntPtr LoadCursorW(IntPtr inst, IntPtr name);
    [DllImport("user32")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern int DrawTextW(IntPtr dc, string s, int n, ref RECT r, uint fmt);
    [DllImport("kernel32")] static extern uint GetCurrentThreadId();
    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandleW(string? name);
    [DllImport("gdi32")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32")] static extern IntPtr CreateDIBSection(IntPtr dc, ref BITMAPINFOHEADER bi, uint usage, out IntPtr bits, IntPtr sec, uint off);
    [DllImport("gdi32")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32")] static extern bool DeleteObject(IntPtr o);
    [DllImport("gdi32")] static extern int SetBkMode(IntPtr dc, int mode);
    [DllImport("gdi32")] static extern uint SetTextColor(IntPtr dc, uint c);
    [DllImport("gdi32")] static extern bool GdiFlush();
    [DllImport("gdi32", CharSet = CharSet.Unicode)] static extern IntPtr CreateFontW(int h, int w, int esc, int orient, int weight, uint italic, uint underline, uint strike, uint charset, uint outPrec, uint clipPrec, uint quality, uint pitch, string face);
}
