![FireDesk](docs/banner.svg)

Turns a Fire HD 8 tablet into a Wi-Fi media and volume panel for a Windows PC.

![The media page: a record with the album art, the track name, playback buttons, and volume sliders for the PC and Spotify.](docs/media/panel.png)

*The real UI at the tablet's 1280x800 size, with sample data.*

## What it does

- Shows what plays on the PC, with art and position. It works with any player that reports to Windows media controls.
- Plays, pauses, and skips tracks from the tablet.
- Sets and mutes the volume of the PC and of each app, and switches the audio output.
- Pairs with a 6-digit code. Only paired devices can send actions, and the PC accepts only a fixed list of them.
- Runs as a kiosk on the tablet. It opens after a reboot, replaces the Fire launcher, and reconnects after the PC sleeps.

## Quick start

You need Windows 10 (2004) or later, the .NET 8 SDK, and Node 20 or later. Run this in PowerShell:

```powershell
git clone https://github.com/Jimby3/firedesk.git; cd firedesk
npm --prefix ui ci; npm --prefix ui run build
cd companion
dotnet run --project src/FireDesk.Companion -- --urls http://127.0.0.1:47800
```

Open `http://127.0.0.1:47800` and enter the pair code from the console.

For the tablet, set `LanIp` in `companion/src/FireDesk.Companion/Program.cs` and `PC_URL` in `android/app/build.gradle.kts` to your PC's LAN address. Then start the companion without `--urls`, and build and install the Android shell with Gradle and `adb`.

## Test

```sh
(cd ui && npx vitest run)
(cd companion && dotnet test)
```

The companion tests need Windows. The UI tests run on any system.

## Architecture

```mermaid
flowchart LR
  S[Android shell: Kotlin WebView] --> U[UI: Preact and TypeScript]
  U <-->|WebSocket| C[Companion: C# .NET 8 tray app]
  C --> M[Windows media sessions]
  C --> A[Windows Core Audio]
```

The companion serves the UI and listens on one LAN address. It sends the full state when something changes, and the tablet never polls. The tablet sends an action ID, and the companion runs it only if the ID is on its list. It stores SHA-256 hashes of the device tokens, not the tokens. The device setup notes are in [device/NOTES.md](device/NOTES.md).

## Status

The media, volume, and kiosk features work. The Macros page is a placeholder.
