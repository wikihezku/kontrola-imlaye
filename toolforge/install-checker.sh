#!/bin/bash
# Installs the checker from imla-checker-linux-x64.tar.gz (a path or an https URL) into $HOME/checker; run as the tool.
set -euo pipefail

SOURCE="${1:?usage: install-checker.sh <imla-checker-linux-x64.tar.gz path or URL>}"
DEST="${DEST:-$HOME/checker}"

rm -rf "$DEST.new" && mkdir -p "$DEST.new"
if [[ "$SOURCE" == https://* ]]; then
    curl -fsSL "$SOURCE" | tar -xz -C "$DEST.new"
else
    tar -xzf "$SOURCE" -C "$DEST.new"
fi
chmod 750 "$DEST.new"
rm -rf "$DEST.old"
if [ -d "$DEST" ]; then mv "$DEST" "$DEST.old"; fi
mv "$DEST.new" "$DEST"
"$DEST/imla-checker" --data "$DEST/data" <<< '{"ping":true}'
