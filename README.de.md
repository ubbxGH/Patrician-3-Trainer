# Patrician III – Einzelspieler-Trainer 2.1

[English](README.md) · [简体中文](README.zh-CN.md) · **Deutsch**

Mit diesem Trainer für die **englische Steam-Version von Patrician III unter Windows** kannst du deine Flotte, deine Kontore und die Stadtverteidigung über 21 Schalter und 14 Zahlenfelder steuern.

[**Version 2.1 als ZIP herunterladen**](release/P3Trainer-Steam-v2.1.zip) · [SHA-256-Prüfsumme](release/SHA256SUMS.txt) · [Vollständige Anleitung](P3Trainer/Guide.de.txt)

> **Lege zuerst einen separaten Spielstand an.** In der mitgelieferten Konfiguration sind 20 Funktionen aktiv. Nur „Warenvorrat fixieren“ ist aus. Wenn du Bargeld, Waffen, Besatzung und Baufortschritt behalten möchtest, klicke vor dem Laden auf **Alle aus** und wähle dann die gewünschten Funktionen.

![Deutsche Oberfläche mit den mitgelieferten Einstellungen](screenshots/panel-de.png)

## Installation und Update

1. Beende Spiel und Trainer. Entpacke das [Release-Archiv](release/P3Trainer-Steam-v2.1.zip) in den Ordner mit `Patrician3.exe`. Behalte den Unterordner `Win32` bei. **Behalte bei einem Update deine bisherige `P3Trainer.ini`**, um deine Einstellungen zu übernehmen.
2. Starte `P3Trainer.exe`, bevor du einen Spielstand lädst. Wähle oben rechts **简体中文**, **English** oder **Deutsch**. Prüfe die Schalter. Änderungen werden sofort gespeichert.
3. Starte das Spiel über Steam und öffne eine Einzelspielerpartie. Bestätige geänderte Zahlen mit der **Eingabetaste** oder mit **Übernehmen**. Lass die Zeit im Spiel weiterlaufen, damit die Änderungen wirksam werden.

Version 2.1 ergänzt die Oberfläche um Deutsch und Englisch. Beim ersten Start folgt sie der Windows-Anzeigesprache, bei anderen Sprachen als Deutsch und Chinesisch verwendet sie Englisch. Der Trainer speichert deine Auswahl in `P3Trainer.ini`. Beim Sprachwechsel bleiben offene Eingaben erhalten. Für die Sichtweite kannst du **1,5** oder **1.5** eingeben.

## Funktionen

- **Spieler und Flotte** – Bargeld, Ansehen, unverwundbare Schiffe, Besatzung, Moral, Laderaum, Reise- und Gefechtstempo, Ladetempo und Sichtweite.
- **Städte und Kontore** – Lagerkapazität, Waren, Waffen, Lagermiete, Sofortbau, Produktion, Abriss fremder Gebäude und Abstimmungen.
- **Als Bürgermeister** – Schaden der Stadtwache sowie Reichweite und Schaden von Hafenkanonen und Wehrtürmen.

Die Funktionen bleiben nach dem Schließen des Fensters aktiv. Entlade überschüssige Fracht, bevor du den Laderaum verkleinerst. Bereits gespeicherte Änderungen bleiben auch nach dem Abschalten erhalten.

## Kompatibilität und Deinstallation

Die Sprachwahl betrifft nur den Trainer. Das Plugin aus Version 2.0 prüft die Spielversion und 125 Stellen im Programmcode. Andere Versionen, darunter eine deutsche Spieldatei, wurden nicht geprüft. Im Mehrspielermodus ist der Trainer inaktiv.

SHA-256 der unterstützten `Patrician3.exe`

```text
21ACA7AE64AB3B8C8D55C9C4E547E311EE4EDE4E9E62BB6E8B7FD8DE180EA60A
```

Beende zur Deinstallation Spiel und Trainer. Entferne `P3Trainer.exe`, `P3Trainer.ini`, `Win32/P3Trainer.asi` und den Ordner `P3Trainer`. Behalte die übrigen Dateien in `Win32`.

## Quellcode und Tests

Das Archiv enthält die [Standardkonfiguration](defaults/P3Trainer.ini), die Anleitungen und den [Quellcode](P3Trainer/Source). Zum Kompilieren und Testen der Oberfläche brauchst du .NET Framework 4. Öffne Windows PowerShell im Stammordner des Projekts und führe diese Befehle aus.

```powershell
Set-Location .\P3Trainer\Source
.\build.ps1 -CheckPanel
```

Für das 32-Bit-Plugin brauchst du Zig 0.13.0. Die separaten Plugin-Tests nutzen Python 3, pefile 2024.8.26 und unicorn 2.1.4. Weitere Hinweise findest du in der [englischen Bauanleitung](README.md#build-and-test). Alle drei Übersetzungen stehen in [PanelText.cs](P3Trainer/Source/PanelText.cs).
