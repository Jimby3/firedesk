#!/usr/bin/env bash
# Build the debug APK, install it on the tablet through the PC's adb, and start it.
set -euo pipefail
cd "$(dirname "$0")/../android"
JAVA_HOME=~/.local/jdk-17 ./gradlew -q assembleDebug
scp -q app/build/outputs/apk/debug/app-debug.apk jimmy-pc2-wsl:/mnt/c/Users/jimmy/firedesk.apk
ssh jimmy-pc2-wsl 'A=/mnt/c/Users/jimmy/AppData/Local/Microsoft/WinGet/Packages/Google.PlatformTools_Microsoft.Winget.Source_8wekyb3d8bbwe/platform-tools/adb.exe
$A install -r C:/Users/jimmy/firedesk.apk && $A shell am start -n com.jimby.firedesk/.MainActivity' | tr -d '\r'
