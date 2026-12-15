#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
if (( $# == 0 )); then
  set -- osx-arm64 osx-x64 linux-arm64 linux-x64 win-x64
fi
for rid in "$@"; do
  case "$rid" in
    osx-arm64|osx-x64|linux-arm64|linux-x64|win-x64) ;;
    *) echo "Unsupported web runtime: $rid" >&2; exit 2 ;;
  esac
  output="$PWD/publish/web-$rid"
  dotnet publish src/MeuralManager.Web -c Release -r "$rid" --self-contained true \
    -m:1 -p:PublishSingleFile=false -o "$output"
  cp LICENSE "$output/LICENSE"
  cp docs/app/README.md "$output/README.md"
  if [[ "$rid" == win-* ]]; then
    cp scripts/start-web.ps1 "$output/"
  else
    cp scripts/start-web.sh "$output/"
  fi
done
