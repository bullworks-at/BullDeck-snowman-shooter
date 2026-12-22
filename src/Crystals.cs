namespace SnowmanShooter;

/// <summary>
/// Schneeflocken als Eiskristalle (eigene Zeichnung): sechs Arme mit Seitenästen, sechsfach symmetrisch.
/// Vorab in mehreren Größen, Formen und Drehungen gezeichnet, damit das Drehen beim Fallen nichts kostet.
/// </summary>
public sealed class Crystals
{
    public const int Designs = 3, Steps = 12;
    /// <summary>Bilder [Größe, Form, Drehschritt]; Drehung 0–60° (danach wiederholt sich der Kristall).</summary>
    public readonly uint[,,][] Images;
    public readonly int[] Sizes;

    public Crystals(double dpi)
    {
        Sizes = new[] { (int)Math.Round(22 * dpi), (int)Math.Round(32 * dpi), (int)Math.Round(46 * dpi) };
        Images = new uint[Sizes.Length, Designs, Steps][];
        for (int s = 0; s < Sizes.Length; s++)
            for (int d = 0; d < Designs; d++)
                for (int r = 0; r < Steps; r++)
                    Images[s, d, r] = Draw(Sizes[s], d, Math.PI / 3 * r / Steps);
    }

    static double Seg(double x, double y, double ax, double ay, double bx, double by, double r)
    {
        double px = x - ax, py = y - ay, dx = bx - ax, dy = by - ay;
        double h = Math.Clamp((px * dx + py * dy) / (dx * dx + dy * dy), 0, 1);
        return Math.Sqrt((px - dx * h) * (px - dx * h) + (py - dy * h) * (py - dy * h)) - r;
    }

    /// <summary>Abstand zum Kristall im Einheitskreis (Radius 1), Arm entlang der x-Achse.</summary>
    public static double Shape(double x, double y, int design)
    {
        // In einen 30°-Ausschnitt falten: sechs Arme, jeweils spiegelsymmetrisch
        double a = Math.Atan2(y, x), r = Math.Sqrt(x * x + y * y);
        a = Math.IEEERemainder(a, Math.PI / 3);
        double fx = r * Math.Cos(a), fy = Math.Abs(r * Math.Sin(a));
        const double c = 0.5, s = 0.8660254; // Äste im 60°-Winkel
        double w = 0.055;
        double d = Seg(fx, fy, 0, 0, 0.96, 0, w);
        switch (design)
        {
            case 0: // klassisch: zwei Astpaare
                d = Math.Min(d, Seg(fx, fy, 0.42, 0, 0.42 + 0.30 * c, 0.30 * s, w * 0.85));
                d = Math.Min(d, Seg(fx, fy, 0.68, 0, 0.68 + 0.20 * c, 0.20 * s, w * 0.8));
                break;
            case 1: // Farnkristall: drei kurze Astpaare, kleines Sechseck in der Mitte
                foreach (var (p, l) in new[] { (0.32, 0.20), (0.55, 0.24), (0.76, 0.15) })
                    d = Math.Min(d, Seg(fx, fy, p, 0, p + l * c, l * s, w * 0.75));
                d = Math.Min(d, Math.Max(Math.Abs(fx - 0.2) - w * 0.7, fy - 0.2 * 0.577)); // Sechseck-Ring
                break;
            default: // Plättchen: Arme mit Querstrich und Spitzen-Gabel
                d = Math.Min(d, Seg(fx, fy, 0.5, 0, 0.5, 0.16, w * 0.85));
                d = Math.Min(d, Seg(fx, fy, 0.8, 0, 0.8 + 0.16 * c, 0.16 * s, w * 0.8));
                d = Math.Min(d, Math.Max(Math.Abs(fx - 0.28) - w, fy - 0.28 * 0.577));
                break;
        }
        return Math.Min(d, r - 0.11); // Kern
    }

    static uint[] Draw(int size, int design, double rot)
    {
        var px = new uint[size * size];
        double half = size / 2.0, cr = Math.Cos(rot), sr = Math.Sin(rot);
        for (int j = 0; j < size; j++)
            for (int i = 0; i < size; i++)
            {
                double x = (i + 0.5 - half) / half, y = (j + 0.5 - half) / half;
                double rx = x * cr + y * sr, ry = -x * sr + y * cr;
                double d = Shape(rx, ry, design) * half;
                // weicher, bläulicher Rand (Leuchten), innen fast weiß
                double core = Math.Clamp(0.5 - d, 0, 1), glow = Math.Clamp(1 - d / 2.2, 0, 1) * 0.35;
                uint c = 0;
                if (glow > 0) c = Sprites.Over(c, 0xFFBFE3FF, glow);
                if (core > 0) c = Sprites.Over(c, 0xFFF4FBFF, core);
                px[j * size + i] = c;
            }
        return px;
    }

    /// <summary>Vormultipliziertes Bild mit Deckkraft alpha in den Puffer legen (Mittelpunkt cx, cy).</summary>
    public static unsafe void Blit(uint* dst, int w, int h, uint[] src, int size, double cx, double cy, double alpha)
    {
        int x0 = (int)(cx - size / 2.0), y0 = (int)(cy - size / 2.0);
        uint ia = (uint)(alpha * 256);
        for (int j = Math.Max(0, -y0); j < size && y0 + j < h; j++)
            for (int i = Math.Max(0, -x0); i < size && x0 + i < w; i++)
            {
                uint s = src[j * size + i];
                if (s == 0) continue;
                // Kanäle mit alpha skalieren, dann „über“ legen
                uint sa = ((s >> 24) * ia) >> 8;
                uint* d = &dst[(y0 + j) * w + x0 + i];
                uint inv = 255 - sa;
                uint r = ((((s >> 16) & 0xFF) * ia) >> 8) + ((((*d >> 16) & 0xFF) * inv) / 255);
                uint g = ((((s >> 8) & 0xFF) * ia) >> 8) + ((((*d >> 8) & 0xFF) * inv) / 255);
                uint b = (((s & 0xFF) * ia) >> 8) + (((*d & 0xFF) * inv) / 255);
                uint a = sa + (((*d >> 24) * inv) / 255);
                *d = (Math.Min(a, 255) << 24) | (Math.Min(r, 255) << 16) | (Math.Min(g, 255) << 8) | Math.Min(b, 255);
            }
    }
}
