#!/usr/bin/env bash
# Build the UI, copy the repo to the PC, and run `dotnet <args>` there.
# Example: scripts/sync-pc.sh test
set -euo pipefail
cd "$(dirname "$0")/.."
[ -f ui/package.json ] && npm --prefix ui run build >/dev/null
rsync -a --delete --exclude node_modules --exclude bin --exclude obj --exclude .git \
  ./ jimmy-pc2-wsl:/mnt/c/Users/jimmy/firedesk/
[ $# -eq 0 ] && exit 0
ssh jimmy-pc2-wsl "cd /mnt/c/Users/jimmy/firedesk/companion && '/mnt/c/Program Files/dotnet/dotnet.exe' $*" | tr -d '\r'
