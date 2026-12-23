# Snowman Shooter (BullDeck-Plugin)

Spiel: Schneemänner fliegen über den Bildschirm und werden mit der Maus abgeschossen. Kennung `com.github.bullworks-at.snowmanshooter`, Aktion `…snowmanshooter.play`. Allgemeine Regeln: siehe `..\..\CLAUDE.md`.

## Funktion

- Taste drücken → Spiel starten, nochmal drücken oder Esc (RegisterHotKey, nur während des Spiels) → beenden. Nur ein Spiel gleichzeitig.
- Jeder Schneemann ist ein eigenes Layered Window (TOPMOST, TOOLWINDOW, NOACTIVATE): Klicks auf durchsichtige Pixel gehen an die Fenster darunter. Treffer per WM_LBUTTONDOWN, WM_MOUSEACTIVATE → MA_NOACTIVATE (Fokus bleibt), Cursor Fadenkreuz. Getroffene werden durchklickbar und zerplatzen (Partikel, 0,6 s).
- Schneeflocken und Punkteanzeige (oben Mitte) sind eigene, durchklickbare Fenster (WS_EX_TRANSPARENT). Flocken = Eiskristalle (`Crystals`: 3 Formen, 3 Größen 22/32/46 px × DPI, 12 Drehstufen vorab gezeichnet), drehen sich beim Fallen, 20 Bilder/s.
- Schneemann selbst gezeichnet im weichen 3D-Stil (`Sprites3D`: zwei verbundene Kugeln mit Licht von links oben, schwarzer Zylinder mit blauem Band, blauer Schal, Zweigarme; Abstandsfunktionen, Entwurfsraster 100×130, vormultipliziertes BGRA) – keine fremden Bilder, kein Microsoft-Emoji.
- Einstellungen: `duration` (30|60|120|0 = endlos), `count` (1–15), `speed` (slow|normal|fast), `screens` (primary|all), `flakes` (bool), `label`.
- Taste: vor dem Spiel Symbol + Rekord/„Start“, beim Spielen blauer Hintergrund (#1E5A96), Treffer groß, Restzeit unten. Rekord in `%LOCALAPPDATA%\bullworks-at\SnowmanShooter\rekord.txt`.

## Aufbau

- `src/Game.cs` – Spiellogik ohne Fenster (testbar); `src/Sprites3D.cs` – Schneemann, `src/Sprites.cs` – Zeichenhilfen; `src/Overlay.cs` – Fenster und Spielschleife (eigener STA-Thread); `src/KeyImages.cs`; `src/ShooterPlugin.cs` – Protokoll.
- Tests: `tests/SnowmanShooter.Tests` (`test.bat`). Ohne BullDeck (kein `-port`): `SnowmanShooter.exe [Sekunden|test]`, Doppelklick = 60 s. Protokoll: `%LOCALAPPDATA%\bullworks-at\SnowmanShooter\snowman-shooter.log`.
- Hochladen und Release: `push.bat` eine Ebene höher in `BullDeck-Projekte`. `.github\workflows\release.yml` wie bei Dictation.
