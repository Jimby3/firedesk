#!/bin/sh
# FireDesk device settings (Slice 2). Run with adb on PATH. Undo: restore-debloat.sh.
# Prints the old values first. Record them in NOTES.md before you change the undo lines.
set -e
SVC=com.jimby.firedesk/com.jimby.firedesk.HomeService
for k in "secure enabled_accessibility_services" "secure accessibility_enabled" "global stay_on_while_plugged_in"; do
  echo "old $k: $(adb shell settings get $k | tr -d '\r')"
done
echo "old lockscreen disabled: $(adb shell locksettings get-disabled | tr -d '\r')"
adb shell settings put secure enabled_accessibility_services "$SVC"
adb shell settings put secure accessibility_enabled 1
# 7 = stay on while charging on AC, USB, and wireless.
adb shell settings put global stay_on_while_plugged_in 7
# No lock screen at boot or wake. Works only while no PIN is set.
adb shell locksettings set-disabled true
