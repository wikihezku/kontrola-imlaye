#!/bin/bash
# Builds the self-contained Linux checker with its dictionary data into dist/imla-checker-linux-x64.tar.gz.
set -euo pipefail

cd "$(dirname "$0")/.."
DATA=engine/data
OUT=dist/imla-checker

rm -rf "$OUT" && mkdir -p "$OUT/data/wikiferheng" "$OUT/data/wikipedia"
dotnet publish checker/Imla.Checker -c Release -r linux-x64 --self-contained -p:PublishSingleFile=true -o "$OUT"
rm -f "$OUT"/*.pdb "$OUT"/*.xml
cp "$DATA"/wikiferheng/{ku_wikiferheng.aff,ku_wikiferheng.dic,ku_wikiferheng.def,LICENSE,SOURCE.md} "$OUT/data/wikiferheng/"
cp "$DATA"/wikipedia/{ku_wikipedia.names,SOURCE.md} "$OUT/data/wikipedia/"
tar -czf dist/imla-checker-linux-x64.tar.gz -C "$OUT" .
echo "dist/imla-checker-linux-x64.tar.gz"
