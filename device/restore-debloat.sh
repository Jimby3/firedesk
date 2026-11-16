#!/bin/sh
# Undo the FireDesk debloat (2026-11-15). Run with adb on PATH.
for p in com.amazon.kindle com.audible.application.kindle amazon.speech.sim \
  com.amazon.alexa.multimodal.gemini com.amazon.dee.app com.amazon.imdb.tv.mobile.app \
  com.amazon.photos com.amazon.kindle.unifiedSearch com.amazon.comms.kids; do
  adb shell pm enable "$p"
done
adb shell settings put global window_animation_scale 1.0
adb shell settings put global animator_duration_scale 1.0
# Alexa and Show Mode settings (old values from 2026-11-15)
adb shell settings put secure alexa_enabled 1
adb shell settings put secure multimodal_enabled 1
adb shell settings put secure screensaver_enabled 0
adb shell settings put secure screensaver_activate_on_dock 1
# FireDesk Home hijack (apply-setup.sh). Old values from 2026-11-15: services unset, accessibility_enabled 0.
# stay_on_while_plugged_in was already 7 before apply-setup.sh, so it needs no undo.
adb shell settings delete secure enabled_accessibility_services
adb shell settings put secure accessibility_enabled 0
# Lock screen (apply-setup.sh). Old value 2026-11-15: false.
adb shell locksettings set-disabled false
