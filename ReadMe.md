# DGTranslate

DGTranslate is a Windows desktop utility for fast text translation and keyboard layout conversion via global hotkeys.  
The project targets users who need functionality similar to QTranslate and Punto Switcher.

**Author:** Dmitrii Gavrilov  
**Year:** 2026  
**Location:** Novi Sad, Serbia

---

## Project Purpose

DGTranslate was built as a lightweight tool for everyday text work:
- fast translation of selected text via Double Ctrl;
- layout conversion of the last typed word or selected text;
- quick switching of the active keyboard layout;

Compared to Punto Switcher, it does not continuously listen to or store the input stream in memory.

Operational details:
- Uses global keyboard event tracking.
- The app does not log typed characters and does not store input history in memory or elsewhere.
- By default, the app logs errors to "%LOCALAPPDATA%\DGTranslate\logs", and in Debug builds also logs key processing events and cleanup of the pressed-keys collection by TTL (characters are not recorded in this collection).
- Hotkey recognition accounts for both key press and key release, and for the absence of other key presses immediately before or during the combination. This minimizes false positives.
- Triggering a hotkey does not prevent other globally tracking applications from handling the same key event.

---

## Key Features

### Text Translation
- **Double Ctrl** — translate selected text.

### Layout Conversion
- **Break (Pause)** — convert the layout of the last typed word.
- **Shift + Break (Pause)** — convert the layout of selected text.

### Keyboard Layout Switching
(The hotkey scheme can be selected in Settings.)
- **Left Ctrl** — English (US)
- **Right Ctrl** — Russian (RU)

---

## Settings

Open Settings via the gear icon in the main window.

Available options:
- enable/disable quick translate (Double Ctrl);
- Double Ctrl delay;
- enable/disable layout switching via hotkeys;
- switching scheme;
- select left/right layouts from the list installed in the system;
- UI language (en, ru, sr, uk).

---

## Auto-Start

The app can be minimized to the system tray.  
Auto-start is enabled via the tray icon context menu.

---

## Configuration

### Files
- `appsettings.json`
- `appsettings.Local.json`

### API Key

Translation uses an external API. Set the key in `appsettings.Local.json`
so it is not stored in the repository.

```json
{
  "Translator": {
    "ApiKey": "YOUR_KEY_HERE"
  }
}
```

### DoubleCtrlDelayMs

Delay (in milliseconds) between two Ctrl presses that is recognized as Double Ctrl.

```json
{
  "Keyboard": {
    "DoubleCtrlDelayMs": 500
  }
}
```

### HKL Layout Codes

- `00000419` — Russian
- `00000409` — English (US)
- `0000081A` — Serbian Latin
- `00000C1A` — Serbian Cyrillic

### UI Language

```json
{
  "UI": {
    "Language": "en"
  }
}
```

Available values: `en`, `ru`, `sr`, `uk`.  
Default is `en`.

---

### AllowQuickTranslate

```json
{
  "AllowQuickTranslate": true
}
```

- `true` — quick translate is enabled
- `false` — disabled

---

### AllowSwitchLanguage

```json
{
  "AllowSwitchLanguage": true
}
```

- `true` — Ctrl-based switching is enabled
- `false` — disabled

---

## Project Status

Beta. UI and settings may change.

---

## Requirements

- Windows 10/11
- .NET SDK 9.0 (for building from source)

---

## Roadmap / Known Issues

- More stable metrics/logging are needed to diagnose rare global hotkey issues.
- Rare periods (up to 2s) where shortcuts do not work may occur due to missed key-release events.
- Holding Ctrl for a long time with selected text can trigger an unintended translation.
- Only Windows is supported for now (WinAPI hook and layout switching). Linux support is planned.

---

## License

This project is licensed under the MIT License — see the LICENSE file for details.

---

## Changelog

### 0.10.0
- Reworked hotkey processing: trigger on key release, reset after unrelated keys.
- Reload handlers when settings change (without restarting the app).
- Clarified privacy logic: typed characters are not stored.
- Added tests for hotkey processing and modifier normalization.
- Expanded comments for keyboard hook constants.
- Added license info (MIT).
