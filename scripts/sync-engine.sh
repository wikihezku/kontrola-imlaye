#!/bin/bash
# Copies the KurdiSpell engine (KurdiSpell.Core, its tests) and the Wîkîferheng and Wikipedia data
# from a clone of kurmancispellchecker into engine/; no Word add-in, tools or Weqf files.
# Usage: scripts/sync-engine.sh <path to kurmancispellchecker> [git ref, default HEAD]
set -euo pipefail

SRC="${1:?usage: scripts/sync-engine.sh <path to kurmancispellchecker> [ref]}"
REF="${2:-HEAD}"
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
NEW="$ROOT/engine.new"

COMMIT="$(git -C "$SRC" rev-parse --verify "$REF^{commit}")"
SUBJECT="$(git -C "$SRC" log -1 --format=%s "$COMMIT")"

rm -rf "$NEW" && mkdir -p "$NEW"
git -C "$SRC" archive "$COMMIT" -- \
    Directory.Build.props \
    src/KurdiSpell.Core \
    tests/KurdiSpell.Core.Tests \
    tests/fixtures/kurmanci_words.tsv \
    data/wikiferheng/ku_wikiferheng.aff \
    data/wikiferheng/ku_wikiferheng.dic \
    data/wikiferheng/ku_wikiferheng.def \
    data/wikiferheng/SOURCE.md \
    data/wikipedia/ku_wikipedia.names \
    | tar -x -C "$NEW"

# Licence notes of this repository replace the source repository's, whose code licence differs.
cp "$ROOT/scripts/engine-notes/WIKIFERHENG-LICENSE" "$NEW/data/wikiferheng/LICENSE"
cp "$ROOT/scripts/engine-notes/WIKIPEDIA-SOURCE.md" "$NEW/data/wikipedia/SOURCE.md"
printf '%s\n%s\n' "$COMMIT" "$SUBJECT" > "$NEW/VERSION"

# Nothing of the Weqf may come along.
if find "$NEW" \( -iname '*mezopotamya.*' -o -iname '*.xlsx' -o -iname '*.trans' \) | grep -q .; then
    echo "Weqf files found in the copy; stopped" >&2
    exit 1
fi

rm -rf "$ROOT/engine"
mv "$NEW" "$ROOT/engine"
echo "engine/ is now $COMMIT ($SUBJECT)"
