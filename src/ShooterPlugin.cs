using System.Net.WebSockets;
using System.Runtime.Versioning;
using System.Text;
using System.Text.Json.Nodes;

namespace SnowmanShooter;

/// <summary>
/// Plugin im Stream-Deck/OpenDeck-Format für BullDeck: Taste drücken → Schneemänner fliegen über den Bildschirm
/// und lassen sich mit der Maus abschießen. Nochmal drücken oder Esc beendet das Spiel.
///
/// Start: SnowmanShooter.exe -port P -pluginUUID U -registerEvent registerPlugin -info {...}
///        SnowmanShooter.exe [Sekunden|test] → Spiel ohne BullDeck (Doppelklick = 60 s)
/// </summary>
[SupportedOSPlatform("windows")]
public static class ShooterPlugin
{
    public const string ActionUuid = "com.github.bullworks-at.snowmanshooter.play";

    sealed class Ctx { public JsonObject Settings = new(); public string? Image; }

    static readonly Dictionary<string, Ctx> Contexts = new();
    static readonly object Lock = new();
    static ClientWebSocket? _ws;
    static readonly SemaphoreSlim SendLock = new(1, 1);
    static string _recordFile = "";
    static int _record;

    public static int Main(string[] args)
    {
        if (!OperatingSystem.IsWindows()) { Console.Error.WriteLine("Nur unter Windows."); return 1; }
        var dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "bullworks-at", "SnowmanShooter");
        Log.ToFile(Path.Combine(dataDir, "snowman-shooter.log"));
        _recordFile = Path.Combine(dataDir, "rekord.txt");
        try { if (File.Exists(_recordFile)) int.TryParse(File.ReadAllText(_recordFile).Trim(), out _record); } catch (Exception) { }

        // Ohne die Angaben von BullDeck (Doppelklick, „test“ oder eine Dauer in Sekunden): Spiel direkt starten
        if (Array.IndexOf(args, "-port") < 0) return Standalone(args);

        string Arg(string n) { int i = Array.IndexOf(args, n); return i >= 0 && i + 1 < args.Length ? args[i + 1] : throw new ArgumentException($"{n} fehlt"); }
        var port = int.Parse(Arg("-port"));
        var uuid = Arg("-pluginUUID");
        var reg = Arg("-registerEvent");

        _ws = new ClientWebSocket();
        _ws.ConnectAsync(new Uri($"ws://127.0.0.1:{port}"), default).GetAwaiter().GetResult();
        Send(new JsonObject { ["event"] = reg, ["uuid"] = uuid });
        Log.Info("Schneemann-Plugin verbunden");

        var buf = new byte[1 << 16];
        while (_ws.State == WebSocketState.Open)
        {
            var ms = new MemoryStream();
            WebSocketReceiveResult r;
            try
            {
                do { r = _ws.ReceiveAsync(buf, default).GetAwaiter().GetResult(); ms.Write(buf, 0, r.Count); }
                while (!r.EndOfMessage && r.MessageType != WebSocketMessageType.Close);
            }
            catch (WebSocketException) { break; }
            if (r.MessageType == WebSocketMessageType.Close) break;
            try { Handle(JsonNode.Parse(Encoding.UTF8.GetString(ms.ToArray()))!.AsObject()); }
            catch (Exception e) { Log.Error("Nachricht: " + e.Message); }
        }
        Overlay.StopAll();
        Thread.Sleep(300);
        return 0;
    }

    static void Send(JsonObject m)
    {
        var ws = _ws;
        if (ws?.State != WebSocketState.Open) return;
        SendLock.Wait();
        try { ws.SendAsync(Encoding.UTF8.GetBytes(m.ToJsonString()), WebSocketMessageType.Text, true, default).GetAwaiter().GetResult(); }
        catch (Exception) { }
        finally { SendLock.Release(); }
    }

    static void Handle(JsonObject m)
    {
        var ev = (string?)m["event"]; var ctx = (string?)m["context"]; var action = (string?)m["action"];
        var settings = m["payload"]?["settings"] as JsonObject;
        switch (ev)
        {
            case "willAppear":
                if (action != ActionUuid) return;
                lock (Lock) Contexts[ctx!] = new Ctx { Settings = (JsonObject?)settings?.DeepClone() ?? new JsonObject() };
                UpdateKey(ctx!);
                break;
            case "willDisappear":
                lock (Lock) Contexts.Remove(ctx!);
                break;
            case "didReceiveSettings":
                lock (Lock) if (Contexts.TryGetValue(ctx!, out var c)) c.Settings = (JsonObject?)settings?.DeepClone() ?? new JsonObject();
                UpdateKey(ctx!);
                break;
            case "keyDown":
                ShooterSettings s;
                lock (Lock)
                {
                    // Einstellungen aus dem Tastendruck (aktueller als die gemerkten)
                    if (settings != null && Contexts.TryGetValue(ctx!, out var kc)) kc.Settings = (JsonObject)settings.DeepClone();
                    s = ShooterSettings.Parse(Contexts.TryGetValue(ctx!, out var k) ? k.Settings : settings);
                }
                try { Overlay.Toggle(s, _record, UpdateAll, Finished); }
                catch (Exception e) { Log.Error("Start: " + e.Message); Send(new JsonObject { ["event"] = "showAlert", ["context"] = ctx }); }
                UpdateAll();
                break;
        }
    }

    static void Finished(int score)
    {
        if (score <= _record) return;
        _record = score;
        try { File.WriteAllText(_recordFile, score.ToString()); } catch (Exception e) { Log.Error("Rekord speichern: " + e.Message); }
    }

    static void UpdateKey(string ctx)
    {
        string label;
        lock (Lock) { if (!Contexts.TryGetValue(ctx, out var c)) return; label = ShooterSettings.Parse(c.Settings).Label; }
        var img = KeyImages.DataUrl(KeyImages.View(Overlay.Running, Overlay.Score, Overlay.Remaining, _record, label));
        lock (Lock) { if (!Contexts.TryGetValue(ctx, out var c) || c.Image == img) return; c.Image = img; }
        Send(new JsonObject { ["event"] = "setImage", ["context"] = ctx, ["payload"] = new JsonObject { ["image"] = img, ["target"] = 0 } });
    }

    static void UpdateAll()
    {
        List<string> all;
        lock (Lock) all = Contexts.Keys.ToList();
        foreach (var c in all) UpdateKey(c);
    }

    /// <summary>
    /// Ohne BullDeck: SnowmanShooter.exe [Sekunden] – Standard 60 s (wie die Taste), „test“ = 30 s, 0 = endlos.
    /// Erlaubt sind dieselben Dauern wie in den Einstellungen (30, 60, 120, 0).
    /// </summary>
    static int Standalone(string[] args)
    {
        int duration = 60;
        if (args.Length > 0 && args[0] == "test") duration = 30;
        else if (args.Length > 0 && int.TryParse(args[0], out var d)) duration = d;
        var settings = ShooterSettings.Parse(new JsonObject { ["duration"] = duration });
        Console.WriteLine(settings.Duration > 0
            ? $"Spiel startet für {settings.Duration} Sekunden – Schneemänner anklicken, Esc beendet."
            : "Spiel startet ohne Zeitlimit – Schneemänner anklicken, Esc beendet.");
        using var done = new ManualResetEventSlim();
        int result = 0;
        Overlay.Toggle(settings, _record, () => { }, s => { result = s; Finished(s); done.Set(); });
        done.Wait();
        Console.WriteLine($"Ergebnis: {result} Treffer (Rekord {_record})");
        return 0;
    }
}
