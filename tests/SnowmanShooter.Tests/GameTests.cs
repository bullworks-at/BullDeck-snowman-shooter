using System.Text.Json.Nodes;
using SnowmanShooter;
using Xunit;

public class GameTests
{
    static readonly (int, int)[] Sizes = { (70, 90), (92, 120), (115, 150) };

    static Game NewGame(int duration = 60, int count = 5) =>
        new(0, 0, 1920, 1080, ShooterSettings.Parse(new JsonObject { ["duration"] = duration, ["count"] = count }), Sizes, new Random(1));

    static void Run(Game g, double seconds) { for (double t = 0; t < seconds; t += 0.02) g.Update(0.02); }

    [Fact]
    public void Erscheinen_bis_zur_eingestellten_Anzahl()
    {
        var g = NewGame(count: 4);
        Run(g, 5);
        Assert.InRange(g.Snowmen.Count, 1, 4);
    }

    [Fact]
    public void Treffer_zaehlt_einmal_und_Schneemann_verschwindet()
    {
        var g = NewGame();
        Run(g, 1);
        var m = g.Snowmen[0];
        Assert.True(g.Hit(m.Id));
        Assert.False(g.Hit(m.Id));
        Assert.Equal(1, g.Score);
        Run(g, Game.PopTime + 0.1);
        Assert.DoesNotContain(g.Snowmen, x => x.Id == m.Id);
    }

    [Fact]
    public void Spiel_endet_nach_der_Dauer()
    {
        var g = NewGame(duration: 30);
        Run(g, 29);
        Assert.False(g.Finished);
        Assert.InRange(g.Remaining, 1, 2);
        Run(g, 1.5);
        Assert.True(g.Finished);
        Assert.False(g.Hit(1));
    }

    [Fact]
    public void Endlos_hat_keine_Restzeit()
    {
        var g = NewGame(duration: 0);
        Run(g, 200);
        Assert.False(g.Finished);
        Assert.Equal(-1, g.Remaining);
        Assert.True(g.SpeedUp <= 2.5);
    }

    [Fact]
    public void Nicht_getroffene_fliegen_hinaus()
    {
        var g = NewGame(count: 1);
        Run(g, 30);
        Assert.True(g.Missed > 0);
        Assert.All(g.Snowmen, m => Assert.InRange(m.X, -m.W - 1, 1921));
    }

    [Fact]
    public void Einstellungen_mit_Ersatzwerten()
    {
        var s = ShooterSettings.Parse(null);
        Assert.Equal((60, 5, 1.0, false, true), (s.Duration, s.Count, s.Speed, s.AllScreens, s.Flakes));
        s = ShooterSettings.Parse(new JsonObject { ["duration"] = 45, ["count"] = 99, ["speed"] = "fast", ["screens"] = "all", ["flakes"] = false });
        Assert.Equal((60, 15, 1.45, true, false), (s.Duration, s.Count, s.Speed, s.AllScreens, s.Flakes));
    }

    [Fact]
    public void Schneemann_hat_durchsichtige_Ecken_und_deckende_Mitte()
    {
        int w = 77, h = 100;
        var px = Sprites3D.Snowman(w, h, false);
        Assert.Equal(0u, px[0]);
        Assert.Equal(0u, px[w - 1]);
        Assert.Equal(0xFFu, px[(h * 3 / 4) * w + w / 2] >> 24);
        // Gespiegelt: Nase links statt rechts
        var mir = Sprites3D.Snowman(w, h, true);
        Assert.NotEqual(px[(int)(h * 0.45) * w + (int)(w * 0.66)], mir[(int)(h * 0.45) * w + (int)(w * 0.66)]);
    }

    [Fact]
    public void Taste_zeigt_Treffer_Zeit_und_Rekord()
    {
        Assert.Equal(new KeyView(true, "17", "0:43"), KeyImages.View(true, 17, 43, 0, ""));
        Assert.Equal(new KeyView(true, "3", "endlos"), KeyImages.View(true, 3, -1, 0, ""));
        Assert.Equal("Rekord 23", KeyImages.View(false, 0, 0, 23, "").Status);
        Assert.Equal("Start", KeyImages.View(false, 0, 0, 0, "").Status);
        Assert.Contains(">17<", KeyImages.Svg(KeyImages.View(true, 17, 43, 0, "")));
    }
}
