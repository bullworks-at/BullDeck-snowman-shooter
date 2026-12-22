namespace SnowmanShooter;

/// <summary>Schneemann im weichen 3D-Stil (eigene Zeichnung): zwei Kugeln mit Licht von links oben, schwarzer Zylinder und blauer Schal.</summary>
public static class Sprites3D
{
    public const int DesignW = 100, DesignH = 130;
    delegate double Sdf(double x, double y);
    delegate uint Paint(double x, double y);

    static double Circle(double x, double y, double cx, double cy, double r) => Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r;
    static double Ellipse(double x, double y, double cx, double cy, double rx, double ry)
    { double k = Math.Sqrt((x - cx) * (x - cx) / (rx * rx) + (y - cy) * (y - cy) / (ry * ry)); return (k - 1) * Math.Min(rx, ry); }
    static double Capsule(double x, double y, double ax, double ay, double bx, double by, double r)
    {
        double px = x - ax, py = y - ay, dx = bx - ax, dy = by - ay;
        double h = Math.Clamp((px * dx + py * dy) / (dx * dx + dy * dy), 0, 1);
        return Math.Sqrt((px - dx * h) * (px - dx * h) + (py - dy * h) * (py - dy * h)) - r;
    }
    static double SMin(double a, double b, double k) { double h = Math.Clamp(0.5 + 0.5 * (b - a) / k, 0, 1); return b * (1 - h) + a * h - k * h * (1 - h); }
    static double Tri(double x, double y, double ax, double ay, double bx, double by, double cx, double cy)
    {
        double E(double x0, double y0, double x1, double y1) { double dx = x1 - x0, dy = y1 - y0; return ((x - x0) * dy - (y - y0) * dx) / Math.Sqrt(dx * dx + dy * dy); }
        double o = Math.Sign((bx - ax) * (cy - ay) - (by - ay) * (cx - ax));
        return Math.Max(Math.Max(o * E(ax, ay, bx, by), o * E(bx, by, cx, cy)), o * E(cx, cy, ax, ay));
    }

    static double Box(double x, double y, double x0, double y0, double x1, double y1)
    {
        double qx = Math.Abs(x - (x0 + x1) / 2) - (x1 - x0) / 2, qy = Math.Abs(y - (y0 + y1) / 2) - (y1 - y0) / 2;
        return Math.Sqrt(Math.Max(qx, 0) * Math.Max(qx, 0) + Math.Max(qy, 0) * Math.Max(qy, 0)) + Math.Min(Math.Max(qx, qy), 0);
    }

    /// <summary>Schwarzer, leicht glänzender Zylinder: hell links, dunkel rechts.</summary>
    static uint Cyl(double x, double cx, double r, double k)
    {
        double n = Math.Clamp((x - cx) / r, -1, 1), l = Math.Clamp(-0.6 * n + 0.8 * Math.Sqrt(1 - n * n), 0, 1);
        double v = (14 + 40 * l + 120 * Math.Pow(Math.Max(0, 1 - Math.Abs(n + 0.45) * 5), 2)) * k;
        return Rgb(v, v, v + 6);
    }

    static uint Rgb(double r, double g, double b) =>
        0xFF000000u | ((uint)Math.Clamp(r, 0, 255) << 16) | ((uint)Math.Clamp(g, 0, 255) << 8) | (uint)Math.Clamp(b, 0, 255);

    /// <summary>Kugel-Beleuchtung: Licht von links oben vorne, weicher Schatten, Glanzpunkt.</summary>
    static uint Shade(double x, double y, double cx, double cy, double r, (double R, double G, double B) lit, (double R, double G, double B) dark, double gloss)
    {
        double nx = (x - cx) / r, ny = (y - cy) / r, nn = nx * nx + ny * ny;
        double nz = nn < 1 ? Math.Sqrt(1 - nn) : 0;
        double l = Math.Clamp(-0.45 * nx - 0.55 * ny + 0.70 * nz, 0, 1);
        double t = 0.15 + 0.85 * l;
        double spec = Math.Pow(Math.Max(0, -0.35 * nx - 0.45 * ny + 0.82 * nz), 30) * gloss;
        return Rgb(dark.R + (lit.R - dark.R) * t + 255 * spec, dark.G + (lit.G - dark.G) * t + 255 * spec, dark.B + (lit.B - dark.B) * t + 255 * spec);
    }

    static readonly (double, double, double) Snow = (255, 255, 255), SnowDark = (176, 196, 222);
    static readonly (double, double, double) Blue = (84, 160, 245), BlueDark = (24, 78, 170);

    static readonly (Sdf, Paint)[] Shapes =
    {
        // Zweigarme (hinter dem Körper)
        ((x, y) => Math.Min(Capsule(x, y, 26, 84, 6, 70, 2.3), Capsule(x, y, 11, 74, 7, 62, 1.8)), (x, y) => Rgb(58, 52, 50)),
        ((x, y) => Math.Min(Capsule(x, y, 74, 84, 94, 70, 2.3), Capsule(x, y, 89, 74, 93, 62, 1.8)), (x, y) => Rgb(58, 52, 50)),
        // Körper: zwei weich verbundene Kugeln
        ((x, y) => SMin(Circle(x, y, 50, 96, 31), Circle(x, y, 50, 54, 26), 6),
         (x, y) => y > 76 ? Shade(x, y, 50, 96, 31, Snow, SnowDark, 0.5) : Shade(x, y, 50, 54, 26, Snow, SnowDark, 0.6)),
        // Schal: Band um den Hals und herabhängendes Ende
        ((x, y) => Capsule(x, y, 63, 78, 67, 96, 5.5), (x, y) => Shade(x, y, 64, 86, 14, Blue, BlueDark, 0.2)),
        ((x, y) => Ellipse(x, y, 50, 77, 27, 7.5), (x, y) => Shade(x, y, 50, 72, 27, Blue, BlueDark, 0.35)),
        // Schwarzer Zylinder: Krempe, Hut mit Licht von links, blaues Band
        ((x, y) => Ellipse(x, y, 50, 31.5, 21, 4.6), (x, y) => Cyl(x, 50, 21, 0.9)),
        ((x, y) => Math.Max(Box(x, y, 36, 4, 64, 31), Ellipse(x, y, 50, 18, 14, 40)), (x, y) => Cyl(x, 50, 14, 1)),
        ((x, y) => Ellipse(x, y, 50, 4.6, 14, 2.6), (x, y) => Rgb(70, 72, 80)),
        ((x, y) => Box(x, y, 36, 22, 64, 27.5), (x, y) => Shade(x, 25, 50, 25, 14.5, Blue, BlueDark, 0.3)),
        // Augen mit Glanzpunkt
        ((x, y) => Math.Min(Ellipse(x, y, 41.5, 50, 3, 3.7), Ellipse(x, y, 58.5, 50, 3, 3.7)), (x, y) => Rgb(35, 35, 40)),
        ((x, y) => Math.Min(Circle(x, y, 40.6, 48.7, 1), Circle(x, y, 57.6, 48.7, 1)), (x, y) => Rgb(255, 255, 255)),
        // Karottennase mit Verlauf
        ((x, y) => Tri(x, y, 49, 55, 73, 59.5, 49, 61.5), (x, y) => Rgb(255, 150 - (y - 55) * 9, 40)),
    };

    public static uint[] Snowman(int w, int h, bool mirrored)
    {
        var px = new uint[w * h];
        double s = (double)w / DesignW;
        for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                double x = (i + 0.5) / s, y = (j + 0.5) * DesignH / h;
                if (mirrored) x = DesignW - x;
                uint c = 0;
                foreach (var (shape, paint) in Shapes)
                {
                    double cov = Math.Clamp(0.5 - shape(x, y) * s, 0, 1);
                    if (cov > 0) c = Sprites.Over(c, paint(x, y), cov);
                }
                px[j * w + i] = c;
            }
        return px;
    }
}
