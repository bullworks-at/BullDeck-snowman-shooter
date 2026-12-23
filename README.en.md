# Snowman Shooter for BullDeck

*[Deutsche Version](README.md)*

A small game as a plugin in **Stream Deck plugin format** for [BullDeck](https://github.com/bullworks-at/bulldeck) and OpenDeck (Windows): press the key and **snowmen fly across your screen**. Click them with the mouse and they burst into a puff of snow.

**Windows only** (10/11).

| Action | What it does | What the key shows |
|---|---|---|
| **Shoot snowmen** | press → game starts, press again or **Esc** → game ends | before the game a snowman and your record (or "Start"); while playing a blue background with hits and remaining time |

## How it works

- Snowmen fly above all windows, sway and get faster over time. Small ones are faster than big ones.
- Clicking a snowman scores a hit. Over a snowman the cursor becomes a crosshair.
- Clicks next to the snowmen go to the programs underneath, so you can keep working.
- Hits and remaining time are shown at the top centre. At the end the result appears; a new record is saved.

## Settings

- **Duration:** 30 seconds, 1 minute (default), 2 minutes or endless.
- **Snowmen at once:** 1 to 15 (default 5).
- **Speed:** slow, normal, fast.
- **Screen:** primary screen only or all screens.
- **Falling snowflakes:** on (default) or off. The flakes are ice crystals in three shapes and sizes that spin as they fall.
- **Text at the bottom:** replaces the record or "Start".

## Requirements

- Windows 10/11, .NET 10 runtime or later.
- The plugin draws the snowmen itself. No images are loaded and nothing is sent to the internet.

## Try it without BullDeck

Double-click `SnowmanShooter.exe` to start a 60-second game. Optionally pass a duration: `SnowmanShooter.exe 30` (30, 60, 120 seconds or `0` = endless); `test` = 30 seconds. Keep the whole plugin folder together; .NET 10 must be installed.

Log: `%LOCALAPPDATA%\bullworks-at\SnowmanShooter\snowman-shooter.log`, record: `rekord.txt` in the same folder.

## Privacy

The plugin **collects no data**, contains no statistics or telemetry and **transmits nothing** – neither to me (the developer, bullworks-at) nor to any other web service.

## License

[PolyForm Strict 1.0.0](LICENSE)
