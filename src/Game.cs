using System.Globalization;
using System.Text.Json.Nodes;

namespace SnowmanShooter;

/// <summary>Einstellungen einer Taste (aus dem Property Inspector).</summary>
public sealed record ShooterSettings(int Duration, int Count, double Speed, bool AllScreens, bool Flakes, string Label)
{
    public static readonly int[] Durations = { 30, 60, 120, 0 };

    public static ShooterSettings Parse(JsonObject? s)
    {
        int Int(string k, int def) => s?[k] is JsonValue v && v.TryGetValue(out int i) ? i
            : s?[k] is JsonValue v2 && v2.TryGetValue(out string? t) && int.TryParse(t, NumberStyles.Integer, CultureInfo.InvariantCulture, out var j) ? j : def;
        bool Bool(string k, bool def) => s?[k] is JsonValue v && v.TryGetValue(out bool b) ? b : def;
        string Str(string k) => s?[k] is JsonValue v && v.TryGetValue(out string? t) ? t ?? "" : "";
        int dur = Int("duration", 60);
        if (Array.IndexOf(Durations, dur) < 0) dur = 60;
        double speed = Str("speed") switch { "slow" => 0.7, "fast" => 1.45, _ => 1.0 };
        return new ShooterSettings(dur, Math.Clamp(Int("count", 5), 1, 15), speed,
            Str("screens") == "all", Bool("flakes", true), Str("label").Trim());
    }
}

public sealed class Snowman
{
    public int Id;
    /// <summary>Linke obere Ecke in Bildschirm-Pixeln.</summary>
    public double X, Y;
    public double BaseY, Vx, Phase, Amp;
    /// <summary>Größenstufe 0 (klein) … 2 (groß).</summary>
    public int Size;
    public int W, H;
    public bool Popping;
    public double PopT;
    /// <summary>Fliegt nach links: Bild gespiegelt (Nase zeigt in Flugrichtung).</summary>
    public bool Mirrored => Vx < 0;
}

/// <summary>
/// Spiellogik ohne Fenster: Schneemänner erscheinen am Rand, fliegen schaukelnd über den Bereich,
/// werden mit der Zeit schneller und zerplatzen beim Treffer.
/// </summary>
public sealed class Game
{
    public const double PopTime = 0.6;
    public readonly int Left, Top, Width, Height;
    readonly ShooterSettings _s;
    readonly Random _rnd;
    readonly (int W, int H)[] _sizes;
    readonly List<Snowman> _men = new();
    double _nextSpawn = 0.3;
    int _nextId = 1;

    public double Elapsed { get; private set; }
    public int Score { get; private set; }
    public int Missed { get; private set; }
    public IReadOnlyList<Snowman> Snowmen => _men;

    /// <param name="sizes">Bildgröße je Größenstufe (klein, mittel, groß).</param>
    public Game(int left, int top, int width, int height, ShooterSettings s, (int W, int H)[] sizes, Random? rnd = null)
    {
        Left = left; Top = top; Width = width; Height = height; _s = s; _sizes = sizes; _rnd = rnd ?? new Random();
    }

    public bool Finished => _s.Duration > 0 && Elapsed >= _s.Duration;
    public int Remaining => _s.Duration <= 0 ? -1 : Math.Max(0, (int)Math.Ceiling(_s.Duration - Elapsed));

    /// <summary>Tempofaktor: steigt in 90 s um die Hälfte, höchstens auf das 2,5-fache.</summary>
    public double SpeedUp => Math.Min(2.5, 1 + Elapsed / 180);

    public void Update(double dt)
    {
        if (Finished) return;
        Elapsed += dt;
        for (int i = _men.Count - 1; i >= 0; i--)
        {
            var m = _men[i];
            if (m.Popping)
            {
                m.PopT += dt;
                if (m.PopT >= PopTime) _men.RemoveAt(i);
                continue;
            }
            m.X += m.Vx * dt;
            m.Y = m.BaseY + Math.Sin(m.Phase + Elapsed * 2.2) * m.Amp;
            if (m.Vx > 0 ? m.X > Left + Width : m.X + m.W < Left) { _men.RemoveAt(i); Missed++; }
        }
        _nextSpawn -= dt;
        if (_nextSpawn <= 0 && _men.Count(m => !m.Popping) < _s.Count)
        {
            Spawn();
            _nextSpawn = 0.35 + _rnd.NextDouble() * 0.9;
        }
    }

    void Spawn()
    {
        int size = _rnd.Next(3);
        var (w, h) = _sizes[size];
        bool right = _rnd.Next(2) == 0;
        // Durchquerung in etwa 8 s (normal), kleine Schneemänner etwas schneller
        double v = Width / 8.0 * _s.Speed * SpeedUp * (1.3 - 0.15 * size) * (0.85 + _rnd.NextDouble() * 0.3);
        double amp = h * (0.1 + _rnd.NextDouble() * 0.35);
        double baseY = Top + amp + _rnd.NextDouble() * Math.Max(1, Height - h - 2 * amp);
        var m = new Snowman
        {
            Id = _nextId++, Size = size, W = w, H = h,
            Vx = right ? v : -v, X = right ? Left - w : Left + Width,
            BaseY = baseY, Amp = amp, Phase = _rnd.NextDouble() * Math.PI * 2,
        };
        m.Y = m.BaseY + Math.Sin(m.Phase + Elapsed * 2.2) * m.Amp;
        _men.Add(m);
    }

    /// <summary>Treffer: der Schneemann zerplatzt, 1 Punkt.</summary>
    public bool Hit(int id)
    {
        if (Finished) return false;
        var m = _men.FirstOrDefault(x => x.Id == id);
        if (m == null || m.Popping) return false;
        m.Popping = true;
        Score++;
        return true;
    }

    public static string Clock(int sec) => $"{sec / 60}:{sec % 60:00}";
}
