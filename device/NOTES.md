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
