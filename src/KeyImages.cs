using System.Globalization;
using System.Security;
using System.Text;

namespace SnowmanShooter;

/// <summary>Was die Taste zeigt.</summary>
/// <param name="Running">Spiel läuft: blauer Hintergrund, große Trefferzahl.</param>
/// <param name="Big">Große Zahl in der Mitte (nur beim Spielen).</param>
/// <param name="Status">Zeile unten, z. B. „0:43“, „Rekord 23“ oder „Start“.</param>
public sealed record KeyView(bool Running, string Big, string Status);

/// <summary>Tastenbild als SVG (144×144).</summary>
public static class KeyImages
{
    const string Fg = "#FFFFFF", Muted = "#9AA0A8", Live = "#1E5A96";

    /// <summary>
    /// Schneemann im 24er-Raster, wie im Spiel (Sprites3D): Kugeln mit Licht von links oben, schwarzer Zylinder
    /// mit blauem Band, blauer Schal. Verläufe zeichnet BullDeck mit, weil die Oberfläche SVG im Browser rastert.
    /// </summary>
    public static string Icon =>
        "<defs>" +
        "<radialGradient id='snS' cx='0.36' cy='0.3' r='0.75'><stop offset='0' stop-color='#FFFFFF'/><stop offset='0.55' stop-color='#EEF3F9'/><stop offset='1' stop-color='#AFC3DC'/></radialGradient>" +
        "<radialGradient id='snB' cx='0.35' cy='0.25' r='0.85'><stop offset='0' stop-color='#6FB2FA'/><stop offset='1' stop-color='#1C52AE'/></radialGradient>" +
        "<linearGradient id='snH' x1='0' x2='1'><stop offset='0' stop-color='#18181C'/><stop offset='0.28' stop-color='#6A6A72'/><stop offset='0.55' stop-color='#26262B'/><stop offset='1' stop-color='#0D0D10'/></linearGradient>" +
        "<linearGradient id='snN' x1='0' y1='0' x2='0' y2='1'><stop offset='0' stop-color='#FF9A2A'/><stop offset='1' stop-color='#FF5A24'/></linearGradient>" +
        "</defs>" +
        "<g transform='translate(2.77 0) scale(0.1846)'>" +
        "<path d='M26 84L6 70M74 84L94 70' stroke='#3A3432' stroke-width='4.6' stroke-linecap='round'/>" +
        "<path d='M11 74L7 62M89 74L93 62' stroke='#3A3432' stroke-width='3.6' stroke-linecap='round'/>" +
        "<circle cx='50' cy='96' r='31' fill='url(#snS)'/><circle cx='50' cy='54' r='26' fill='url(#snS)'/>" +
        "<path d='M63 78L67 96' stroke='url(#snB)' stroke-width='11' stroke-linecap='round'/>" +
        "<ellipse cx='50' cy='77' rx='27' ry='7.5' fill='url(#snB)'/>" +
        "<ellipse cx='50' cy='31.5' rx='21' ry='4.6' fill='url(#snH)'/><rect x='36' y='4' width='28' height='27' fill='url(#snH)'/>" +
        "<rect x='36' y='22' width='28' height='5.5' fill='url(#snB)'/><ellipse cx='50' cy='4.6' rx='14' ry='2.6' fill='#464850'/>" +
        "<ellipse cx='41.5' cy='50' rx='3' ry='3.7' fill='#232328'/><ellipse cx='58.5' cy='50' rx='3' ry='3.7' fill='#232328'/>" +
        "<circle cx='40.6' cy='48.7' r='1' fill='#FFFFFF'/><circle cx='57.6' cy='48.7' r='1' fill='#FFFFFF'/>" +
        "<path d='M49 55L73 59.5L49 61.5Z' fill='url(#snN)'/>" +
        "</g>";

    public static string Svg(KeyView v)
    {
        var sb = new StringBuilder("<svg xmlns='http://www.w3.org/2000/svg' width='144' height='144' viewBox='0 0 144 144'>");
        if (v.Running)
        {
            sb.Append("<rect width='144' height='144' fill='").Append(Live).Append("'/>");
            sb.Append("<g transform='translate(8 8) scale(1.5)' opacity='0.9'>").Append(Icon).Append("</g>");
            float size = v.Big.Length <= 2 ? 64 : v.Big.Length == 3 ? 52 : 40;
            sb.Append(Text(v.Big, 76, 88, size, Fg, "700"));
        }
        else if (v.Status.Length == 0) sb.Append("<g transform='translate(23 23) scale(4.0833)'>").Append(Icon).Append("</g>");
        else sb.Append("<g transform='translate(45.6 20) scale(2.2)'>").Append(Icon).Append("</g>");
        if (v.Status.Length > 0)
        {
            var status = Fit(v.Status, 11);
            float size = status.Length <= 6 ? 30 : status.Length <= 9 ? 24 : 20;
            sb.Append(Text(status, 72, v.Running ? 128 : 112, v.Running ? Math.Min(size, 24) : size, v.Running ? Fg : Muted, "700"));
        }
        return sb.Append("</svg>").ToString();
    }

    public static string DataUrl(KeyView v) => "data:image/svg+xml;base64," + Convert.ToBase64String(Encoding.UTF8.GetBytes(Svg(v)));

    static string Text(string s, float x, float y, float size, string color, string weight) =>
        $"<text x='{F(x)}' y='{F(y)}' font-family='Segoe UI, Arial, sans-serif' font-size='{F(size)}' font-weight='{weight}' fill='{color}' text-anchor='middle'>{SecurityElement.Escape(s)}</text>";

    static string F(float f) => f.ToString("0.##", CultureInfo.InvariantCulture);

    public static string Fit(string s, int max) => s.Length <= max ? s : s[..(max - 1)].TrimEnd() + "…";

    /// <summary>Anzeige je Zustand: läuft → Treffer und Restzeit, sonst Rekord oder „Start“.</summary>
    public static KeyView View(bool running, int score, int remaining, int record, string label) =>
        running ? new KeyView(true, score.ToString(CultureInfo.InvariantCulture), remaining >= 0 ? Game.Clock(remaining) : "endlos")
                : new KeyView(false, "", label.Length > 0 ? label : record > 0 ? $"Rekord {record}" : "Start");
}
