# Patrician III Trainer 2.1

**English** · [简体中文](README.zh-CN.md) · [Deutsch](README.de.md)

A Windows trainer for single-player games on the **English Steam build of Patrician III**. Manage your fleet, trading offices and town defenses with 21 switches and 14 adjustable values.

[**Download the 2.1 ZIP**](release/P3Trainer-Steam-v2.1.zip) · [SHA-256](release/SHA256SUMS.txt) · [Full guide](P3Trainer/Guide.en.txt)

> **Make a separate save first.** The supplied settings enable 20 features. Only **Lock goods** is off. To keep your existing cash, weapons, crews and buildings unchanged, click **Disable all** before loading a save, then enable the features you want.

![English control panel with the default settings](screenshots/panel-en.png)

## Install or upgrade

1. Close the game and the trainer. Extract the [release ZIP](release/P3Trainer-Steam-v2.1.zip) into the folder containing `Patrician3.exe`. Keep the `Win32` subfolder. **When upgrading, keep your existing `P3Trainer.ini`** to preserve custom settings.
2. Run `P3Trainer.exe` before loading a save. Select **简体中文**, **English** or **Deutsch** in the upper right. Review the switches. They save immediately.
3. Start Patrician III through Steam and enter a single-player session. After editing a number, press **Enter** or click **Apply values**. Resume play to let changes take effect.

Version 2.1 adds English and German to the panel. On first launch it follows the Windows display language, with English as the fallback. Your selection is saved in `P3Trainer.ini`. You can switch languages without losing pending edits.

## What you can change

- **Player and fleet** — cash, reputation, ship protection, crew size and morale, cargo space, travel speed, battle speed, reloading and sight.
- **Towns and trading offices** — storage capacity, goods, weapons, rent, construction, production, demolition and voting.
- **As mayor** — guard damage and the range and damage of harbor guns and defense towers.

The plugin can keep working while the panel is closed. Unload excess cargo before disabling larger holds. Changes recorded in a save persist after you turn a feature off.

## Compatibility and removal

The panel language does not change the game language. The plugin checks the game version and 125 code locations before activation. Other game builds, including a German executable, are unverified. Multiplayer changes are disabled.

Supported `Patrician3.exe` SHA-256

```text
21ACA7AE64AB3B8C8D55C9C4E547E311EE4EDE4E9E62BB6E8B7FD8DE180EA60A
```

To uninstall, close both programs and remove `P3Trainer.exe`, `P3Trainer.ini`, `Win32/P3Trainer.asi` and the `P3Trainer` directory. Leave the other files in `Win32` in place.

## Build and test

The ZIP includes the compiled panel, the original 2.0 plugin, [default settings](defaults/P3Trainer.ini), the guides and [source code](P3Trainer/Source). The game and save files are excluded.

In Windows PowerShell, from the repository root, build the .NET Framework 4 panel and run the offline UI tests with

```powershell
Set-Location .\P3Trainer\Source
.\build.ps1 -CheckPanel
```

To also build the 32-bit plugin, put Zig 0.13.0 on your PATH. The plugin tests use Python 3 with `pefile==2024.8.26` and `unicorn==2.1.4`.

```powershell
.\build.ps1 -CheckPanel -Plugin
python -B .\check.py .\build\P3Trainer.asi
```

Build outputs go to `P3Trainer/Source/build`. Both test suites run without launching the game or loading a save. The [localization file](P3Trainer/Source/PanelText.cs) contains the three translations side by side. [Technical notes in Chinese](P3Trainer/Source/BUILD.txt) cover the plugin and INI format.
