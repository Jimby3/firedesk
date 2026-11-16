# FireDesk design

Date: 2026-11-15. Status: approved by Jimmy 2026-11-15.
Source brief: `docs/original-brief.md`. Device findings: `device/NOTES.md`.
Visual direction: `mockup/index.html`.

## 1. Intent

Jimmy has a 2020 Fire HD 8 that is too slow to use. FireDesk turns it into a
fixed touch panel on the desk next to his Windows gaming PC. He glances at it
and taps it to control music and trigger PC actions without leaving a game or
window. It must feel like a dedicated device, not like an Amazon tablet.

## 2. Goals

1. One fullscreen app on the tablet. Home opens FireDesk, not the Amazon launcher.
   Jimmy never opens anything by hand: FireDesk starts at boot and reconnects by itself.
2. Swipeable pages, in this order of priority:
   1. Media: now playing, art, play/pause, next/previous, seek, PC volume.
   2. Macros: a grid of configurable buttons that run PC actions.
3. Fast: taps show feedback at once. Pages swipe without stutter.
4. Self-healing: reconnects after PC sleep, reboot, or Wi-Fi drop. Shows a clear
   "reconnecting" state and never freezes.
5. Safe: only paired devices can run actions. Actions come from an allowlist.

## 3. Non-goals

- A custom ROM, root, or bootloader unlock. These are not possible (see `device/NOTES.md`).
- Any third-monitor feature. spacedesk works (`device/NOTES.md`), but the tablet cannot
  be the monitor and the control panel at once, and Jimmy found it laggy. Jimmy
  dropped the Monitor page on 2026-11-15.
- Mixer, telemetry, RGB, soundboard, context-aware layouts. These are later pages.
- A drag-and-drop layout editor. MVP config is a JSON file on the PC.
- Home server, Docker, AI agents, smart home, cloud services.

## 4. Anti-goals (failure even if it works)

- Lag on tap or swipe. Jimmy rejected the first mockup for "non responsive" feel.
- Any action that runs arbitrary shell text sent from the tablet.
- Amazon UI (Alexa dock, Fire launcher) showing during normal use.
- A change on the tablet or PC that cannot be undone.

## 5. Constraints

### Tablet (verified 2026-11-15)

- KFONWI (`onyx`), Fire OS 7.3.2.9, Android 9, API 28. Bootloader locked.
- 1.8 GB RAM. About 960 MB free after debloat.
- WebView: Amazon WebView 126 (Chromium 126). WebSockets work.
- Panel 1280x800 landscape, 213 dpi, CSS viewport about 961x601.
- `com.amazon.firelauncher` is protected. A launcher swap is not possible.
- The Alexa dock stays off after boot once the Alexa and Show Mode settings are off (`device/NOTES.md`).
- A `pm disable-user` change persists only if no reboot happens in the next 30 s.

### PC (verified 2026-11-15)

- Windows 11 Pro build 26300, Ryzen 5 3600, RTX 3070.
- Wi-Fi only (Intel AC 7265), LAN IP 10.0.0.77. Tablet LAN IP 10.0.0.144.
- .NET 8 runtime is installed. Discord and Sunshine are installed.
- spacedesk driver and firewall rules from the MVP 0 test are installed. They are not used.

## 6. Decisions made by Jimmy

- The tablet talks to the PC over Wi-Fi, not USB.
- No Monitor page. The tablet is only a control panel.
- FireDesk gets its own Home-button hijack. No Fire Toolbox.
- Aggressive, reversible debloat is approved.
- The mockup look is approved: dark surfaces, large rounded tiles, bottom page tabs.

## 7. Design (Claude's calls, open to change)

### 7.1 Parts

| Part | Tech | Job |
|---|---|---|
| Companion | C# .NET 8, tray app, Kestrel | Serves the UI. WebSocket API. Runs actions. Reads media state. |
| UI | Vite, TypeScript, Preact | The pages. Served by the companion. |
| Shell | Kotlin, one Activity with a WebView | Fullscreen, keep-awake, Home hijack, reconnect screen. |

Preact instead of React: same model, about 4 KB, less memory on 1.8 GB RAM.
A WebView shell instead of a kiosk browser: Home hijack and app launch need native code.

### 7.2 Protocol

- One WebSocket at `ws://<pc>:<port>/ws`. JSON messages.
- PC to tablet: `state` (media, volume, macro toggles), sent on change only. No polling.
- Tablet to PC: `action` with an action ID from the config and an optional argument.
- The PC replies with `ack` or `error`. The UI shows press feedback locally at once.
- Album art is served over HTTP with a cache key, not inside the WebSocket.

### 7.3 Pairing and security

- The companion binds to the LAN interface only.
- First run: the companion shows a 6-digit code in its tray window. The shell asks for
  it once and stores the returned device token.
- Every request must carry the token. Tokens can be revoked in the config file.
- Actions are entries in the companion config. The tablet sends only an action ID.
- Action types for MVP: `hotkey`, `launch` (exe path and fixed arguments from config),
  `media`, `volume`, `audioOutput`, `system` (lock via `LockWorkStation`, sleep,
  shutdown, restart). No `shell` type. (Claude's call: `system` type added because
  SendInput cannot send Win+L.)
- Shutdown, restart, and lock need a confirm tap on the tablet.

### 7.4 Media

- Use Windows `GlobalSystemMediaTransportControlsSessionManager`. It covers Spotify
  desktop, browsers, and most players. No Spotify Web API and no Spotify login.
- PC master volume via Core Audio.

### 7.5 Macros

- Toggle tiles (for example "Mic muted") show an optimistic local state. They can drift
  if Jimmy toggles in Discord itself. True state through Discord RPC is a later item.
  (Claude's call.)
- The companion runs non-elevated. Windows blocks injected input into an elevated
  foreground window. Test hotkeys in Jimmy's real games in Slice 3. If a game blocks
  them, add an opt-in elevated mode then. (Claude's call.)

- Discord mute and deafen: Discord global keybinds that the companion sends as hotkeys.
- Audio output switching: the undocumented `IPolicyConfig` COM interface. This is the
  common approach. If it breaks on build 26300, drop it from MVP.
- Config file: `%APPDATA%\FireDesk\config.json`. Grid size, labels, icons, actions.

### 7.6 Shell behavior

- Fullscreen immersive, landscape locked, screen on while charging.
- Accessibility service catches Home and brings FireDesk to the front.
- Finds the PC by its saved IP. If that fails, it tries mDNS (`_firedesk._tcp`).
- If the PC is not reachable: shows a "PC offline, retrying" screen with backoff.
  It never shows a blank or frozen WebView.
- Exit for maintenance: long-press the clock for 3 s, then confirm.

- Home hijack is unverified. An accessibility service may not consume Home, so the Fire
  launcher can flash briefly before FireDesk returns. Spike this at the start of
  Slice 2. A short flash is acceptable for MVP. (Claude's call.)
- FireDesk starts at boot through a `BOOT_COMPLETED` receiver.

### 7.7 Device setup

- `device/` holds a script that applies the debloat over ADB and a script that undoes it.
- Every step waits 30 s before any reboot, so changes persist.

## 8. Milestones

1. **Slice 1:** companion stub + UI served to the tablet browser + live media
   state + play/pause. Proves the full path end to end.
2. **Slice 2:** Kotlin shell: fullscreen, Home hijack, reconnect screen, pairing.
3. **Slice 3:** Macros page with config file. At least 6 macros, including one hotkey
   and one app launch.
4. **Slice 4:** Packaging: companion auto-start at Windows login, APK install script.
5. Later: mixer, telemetry, layout editor.

## 9. Build and test machines

- Repo lives on the home server (`~/code/firedesk`). Claude edits there.
- The companion builds and runs on the Windows PC (`ssh jimmy-pc-wsl`). Install the
  .NET 8 SDK there; only runtimes exist now.
- The APK builds on the home server (Android SDK, Gradle) and installs over ADB.
- ADB runs on the Windows PC (`adb.exe` from winget `Google.PlatformTools`).
  Claude runs device checks and screenshots over ADB. Jimmy judges feel.

## 10. Tests

- Companion (xUnit): action routing, allowlist rejects unknown IDs, token auth,
  config load and validation.
- UI (Vitest): page navigation, reconnect state, press feedback.
- Manual on device: tap latency, swipe smoothness, reconnect after PC sleep.

## 11. Left to the builder

- Port numbers, file layout, logging library.
- Icon set, as long as it matches the mockup.
- Reconnect backoff values.
- mDNS library choice.
