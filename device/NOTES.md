# Tablet debloat findings (2026-11-15)

Device: KFONWI (onyx), Fire OS 7.3.2.9 (PS7329.3856N), Android 9 / API 28, bootloader locked.

- `pm disable-user --user 0` persists across reboot. Wait about 30 s before a reboot. Android writes the change to disk with a delay. An immediate `adb reboot` loses it.
- Exception: `com.amazon.alexa.multimodal.gemini` is re-enabled at every boot, even after a saved disable.
- `cmd appops ... RUN_IN_BACKGROUND ignore` was lost in an immediate reboot. Not retested with a delay.
- `pm uninstall -k --user 0` on an updated Amazon app only removed the update. The factory version stays. It hung on four packages. Do not use it.
- Protected, cannot disable: `com.amazon.client.metrics`, `com.amazon.kindle.kso`. `com.amazon.wirelessmetrics.service` fails uninstall but disables.
- Disabled now: kindle, audible, speech.sim, dee.app (Alexa), imdb, photos, kindle.unifiedSearch, comms.kids.
- Result: MemAvailable 695 MB before, 961 MB after a reboot with the debloat in place.

## Launcher (2026-11-15)

- `cmd package set-home-activity` reports Success, but Fire OS keeps `com.amazon.firelauncher` as home.
- `com.amazon.firelauncher` is protected and cannot be disabled.
- Decision: the FireDesk Kotlin shell gets its own accessibility service that catches Home and opens FireDesk. No Fire Toolbox.
- KISS launcher 3.27.0 (F-Droid, GPG-checked) is installed but unused. Remove: `adb uninstall fr.neamar.kiss`.

## Monitor test, spacedesk over Wi-Fi (2026-11-15)

- PC: spacedesk driver 2.2.35.0 (winget `Datronicsoft.SpacedeskDriver.Server`). Tablet: `ph.spacedesk.beta` from the Amazon Appstore.
- The installer's program firewall rule did not open the port to the LAN. Fix: Jimmy added `FireDesk spacedesk TCP/UDP` rules for port 28252, Private profile. Remove: `Remove-NetFirewallRule -DisplayName "FireDesk spacedesk*"`.
- Result: Windows shows `\\.\DISPLAY5` 1280x800 at 2560,0, extended to the right of the main monitor. A genuine extended display: Path A works.
- Rollback point: Windows Update restore point 2026-11-14 00:09.

## Alexa dock fix (2026-11-15)

- The Alexa dock came back at boot because Alexa and Show Mode were on in settings.
- Fix: `settings put secure` with `alexa_enabled 0`, `multimodal_enabled 0`, `screensaver_enabled 0`,
  `screensaver_activate_on_dock 0`, `screensaver_activate_on_sleep 0`. Old values: 1, 1, 0, 1, (unset).
- After a reboot: all 9 packages stay disabled, including gemini. `amazon.speech.sim` still runs but uses 0% CPU.
- No ADB step is needed after boot.

## FireDesk Home hijack and settings (2026-11-15, Slice 2 Task 5)

- `device/apply-setup.sh` old values: `enabled_accessibility_services` unset, `accessibility_enabled 0`, `stay_on_while_plugged_in 7`.
- Android 9 holds every app start for 5 s after Home (app-switch delay). A PendingIntent start waits too.
- Catching Home with an accessibility key filter fails: Fire OS starts the launcher before the filter sees the key.
- Fix: `HomeService` draws a full-screen accessibility overlay ("FireDesk" cover) about 0.1 s after the launcher shows. An overlay is not an app start, so no delay. FireDesk returns about 5 s later and removes the cover.
- Fire OS dims despite `stay_on_while_plugged_in`. `MainActivity` sets `FLAG_KEEP_SCREEN_ON`.
- Once, `enabled_accessibility_services` was found empty after on/off tests. Cause unknown. A reinstall does not clear it. Rerun `apply-setup.sh` if Home stops returning to FireDesk.
- Boot fix: Android ignores accessibility services that are not direct-boot aware at boot, and then drops them from `enabled_accessibility_services`. `HomeService` is now `directBootAware`, Kiosk uses device-protected storage, and the service opens FireDesk on `ACTION_USER_UNLOCKED`.
- Lock screen: `locksettings set-disabled true` (old value `false`). No PIN is set. Undo in `restore-debloat.sh`.
- Verified 2026-11-15: reboot after a 30 s wait opens FireDesk with media and no taps.
- Exit gesture verified 2026-11-15: hold the clock 3 s, OK, and the launcher stays through Home. Reopening FireDesk re-arms the hijack. The WebView needs a WebChromeClient, or confirm() returns false silently.

## VPN proxy (2026-11-18)

- Global HTTP proxy: `adb shell settings put global http_proxy 10.0.0.195:8888`. Undo: `settings put global http_proxy :0`.
- The proxy is gluetun `HTTPPROXY` in `services/media`, pinned to `ch-zrh-wg-403`. `FIREWALL_OUTBOUND_SUBNETS: "10.0.0.0/24"` lets it reach the companion at `10.0.0.221`. If the `mullvad` container is down, the tablet has no web and no companion.
- Firefox 160 froze and crashed here; removed. Brave 1.80.126 (`BraveMonoarm.apk`, last build for Android 9) is the browser, for its ad blocker. It will not get updates.
- Audio goes to the PC over Bluetooth A2DP. The PC runs the Store app "Bluetooth Audio Receiver". Click Open Connection after each reconnect.

## New PC (2026-12-10)

- The companion moved to `jimmy-pc2` (`ssh jimmy-pc2-wsl`), LAN IP `10.0.0.221`. The IP is in `Program.cs`, `build.gradle.kts`, `vite.config.ts`, and `scripts/run-pc.sh`.
- Installed with winget: `Google.PlatformTools`, `Microsoft.DotNet.SDK.8`.
- Admin setup: Wi-Fi profile set to Private, and inbound firewall rule `FireDesk` for TCP 47800 (Private).
- Router (Xfinity, `10.0.0.1`): DHCP reservation `jimmy-pc2` `3C:EF:A5:C0:33:97` → `10.0.0.221`.
- Bluetooth: tablet `08:7C:39:32:71:66` paired with the PC (`3C:EF:A5:C0:33:98`). The Store app "Bluetooth Audio Receiver" (`9N9WCLWDQS5J`) is installed. Its Open Connection button can be clicked with UI Automation (InvokePattern).
