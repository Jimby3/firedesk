#!/usr/bin/env bash
# Publish the companion to C:\Users\jimmy\firedesk-run and (re)start it in the background.
# Runs from a separate folder so builds and tests never hit a locked exe.
set -euo pipefail
cd "$(dirname "$0")/.."
# Stop the old exe first: it locks its DLLs, and publish would silently keep the old build.
ssh jimmy-pc-wsl '/mnt/c/Windows/System32/taskkill.exe /IM FireDesk.Companion.exe /F >/dev/null 2>&1' || true
scripts/sync-pc.sh publish src/FireDesk.Companion -c Release -o ../../firedesk-run | grep -E "error|->" || true
ssh jimmy-pc-wsl 'cd /mnt/c/Users/jimmy/firedesk && /mnt/c/Windows/System32/WindowsPowerShell/v1.0/powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$(wslpath -w scripts/install-pc-startup.ps1)"' | tr -d '\r'
ssh jimmy-pc-wsl 'cd /mnt/c/Users/jimmy/firedesk-run && (nohup ./FireDesk.Companion.exe > /tmp/firedesk.log 2>&1 < /dev/null &); sleep 4
curl -fsS -o /dev/null http://10.0.0.77:47800/ || { echo "companion does not respond" >&2; exit 1; }
n=$(/mnt/c/Windows/System32/tasklist.exe /FI "IMAGENAME eq FireDesk.Companion.exe" /NH | tr -d "\r" | grep -c FireDesk.Companion.exe)
[ "$n" = 1 ] || { echo "expected 1 companion process, found $n" >&2; exit 1; }
echo "companion running"'
