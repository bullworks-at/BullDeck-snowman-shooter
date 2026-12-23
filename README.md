# Snowman Shooter für BullDeck

*[English version](README.en.md)*

Ein kleines Spiel als Plugin im **Stream-Deck-Plugin-Format** für [BullDeck](https://github.com/bullworks-at/bulldeck) und OpenDeck (Windows): Taste drücken, und schon fliegen **Schneemänner über den Bildschirm**. Mit der Maus anklicken, und sie zerplatzen in einer Schneewolke.

**Läuft nur unter Windows** (10/11).

| Aktion | Was sie macht | Was die Taste zeigt |
|---|---|---|
| **Schneemänner abschießen** | drücken → Spiel startet, nochmal drücken oder **Esc** → Spiel endet | vor dem Spiel Schneemann und Rekord (bzw. „Start“), beim Spielen blauer Hintergrund mit Treffern und Restzeit |

## So geht's

- Die Schneemänner fliegen über allen Fenstern, schaukeln dabei und werden mit der Zeit schneller. Kleine sind schneller als große.
- Ein Klick auf einen Schneemann gibt einen Treffer. Über einem Schneemann wird der Mauszeiger zum Fadenkreuz.
- Klicks neben die Schneemänner gehen ganz normal an die Programme darunter. Du kannst also nebenbei weiterarbeiten.
- Oben in der Mitte stehen Treffer und Restzeit. Am Ende erscheint das Ergebnis, ein neuer Rekord wird gespeichert.

## Einstellungen

- **Spieldauer:** 30 Sekunden, 1 Minute (Standard), 2 Minuten oder endlos.
- **Schneemänner gleichzeitig:** 1 bis 15 (Standard 5).
- **Tempo:** langsam, normal, schnell.
- **Bildschirm:** nur Hauptbildschirm oder alle Bildschirme.
- **Schneeflocken fallen lassen:** an (Standard) oder aus. Die Flocken sind Eiskristalle in drei Formen und Größen und drehen sich beim Fallen.
- **Text unten:** ersetzt Rekord bzw. „Start“.

## Voraussetzungen

- Windows 10/11, .NET 10 Runtime oder neuer.
- Die Schneemänner werden vom Plugin selbst gezeichnet. Es werden keine Bilder geladen und nichts ins Internet geschickt.

## Ausprobieren ohne BullDeck

Doppelklick auf `SnowmanShooter.exe` startet ein Spiel über 60 Sekunden. Mit Zusatz geht es auch anders: `SnowmanShooter.exe 30` (30, 60, 120 Sekunden oder `0` = endlos), `SnowmanShooter.exe test` = 30 Sekunden. Der ganze Plugin-Ordner muss dabei sein, und .NET 10 muss installiert sein.

Protokoll: `%LOCALAPPDATA%\bullworks-at\SnowmanShooter\snowman-shooter.log`, Rekord: `rekord.txt` im selben Ordner.

## Datenschutz

Das Plugin **sammelt keine Daten**, enthält keine Statistik oder Telemetrie und **überträgt nichts** – weder an mich (den Entwickler, bullworks-at) noch an irgendeinen anderen Web-Dienst.

## Lizenz

[PolyForm Strict 1.0.0](LICENSE)
