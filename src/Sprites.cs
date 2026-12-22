namespace SnowmanShooter;

/// <summary>Hilfen zum Zeichnen in vormultipliziertes BGRA (wie es UpdateLayeredWindow braucht).</summary>
public static class Sprites
{
    /// <summary>Farbe (ARGB, deckend) mit Deckkraft a über vormultipliziertes BGRA legen.</summary>
    public static uint Over(uint dst, uint argb, double a)
    {
        double ia = 1 - a;
        uint B(int sh) => (uint)Math.Round(((argb >> sh) & 0xFF) * a + ((dst >> sh) & 0xFF) * ia);
        return (B(24) << 24) | (B(16) << 16) | (B(8) << 8) | B(0);
    }

    /// <summary>Weiche Kreisscheibe (Schneeflocke, Splitter) in ein Bild zeichnen.</summary>
    public static unsafe void Dot(uint* px, int w, int h, double cx, double cy, double r, uint argb, double alpha)
    {
        if (alpha <= 0.01) return;
        int x0 = Math.Max(0, (int)(cx - r - 1)), x1 = Math.Min(w - 1, (int)(cx + r + 1));
        int y0 = Math.Max(0, (int)(cy - r - 1)), y1 = Math.Min(h - 1, (int)(cy + r + 1));
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                double d = Math.Sqrt((x + 0.5 - cx) * (x + 0.5 - cx) + (y + 0.5 - cy) * (y + 0.5 - cy)) - r;
                double cov = Math.Clamp(0.5 - d, 0, 1) * alpha;
                if (cov > 0) px[y * w + x] = Over(px[y * w + x], argb, cov);
            }
    }
}
