#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
architecture="${1:-arm64}"
if (( $# > 0 )); then shift; fi
case "$architecture" in
  arm64) runtime=maccatalyst-arm64; target=(-p:PublishProfile=MacOSArm64) ;;
  x64) runtime=maccatalyst-x64; target=(-p:RuntimeIdentifier="$runtime") ;;
  universal) runtime=''; target=(-p:MeuralUniversal=true) ;;
  *) echo "Expected arm64, x64, or universal" >&2; exit 2 ;;
esac
output="$PWD/publish/macos-$architecture"
build="$PWD/src/MeuralManager.Maui/bin/Release/net10.0-maccatalyst"
dotnet publish src/MeuralManager.Maui -c Release -f net10.0-maccatalyst -m:1 \
  "${target[@]}" -p:CreatePackage=false "$@"
bundle="$build/$runtime/MeuralManager.app"
if [[ "$architecture" == universal ]]; then
  bundle="$build/MeuralManager.app"
  slices="$(lipo -archs "$bundle/Contents/MacOS/MeuralManager")"
  [[ " $slices " == *" arm64 "* && " $slices " == *" x86_64 "* ]]
fi
test -x "$bundle/Contents/MacOS/MeuralManager"
mkdir -p "$output"
staging="$(mktemp -d "$output/.bundle.XXXXXX")"
trap 'rm -rf "$staging"' EXIT
ditto "$bundle" "$staging/MeuralManager.app"
# Replacing the bundle keeps stale files from invalidating the new signature.
if [[ -e "$output/MeuralManager.app" ]]; then
  mv "$output/MeuralManager.app" "$staging/previous.app"
fi
if ! mv "$staging/MeuralManager.app" "$output/MeuralManager.app"; then
  if [[ -e "$staging/previous.app" ]]; then
    mv "$staging/previous.app" "$output/MeuralManager.app"
  fi
  exit 1
fi
cp LICENSE "$output/LICENSE"
cp docs/app/README.md "$output/README.md"
package="$staging/MeuralManager"
mkdir -p "$package"
ditto "$bundle" "$package/MeuralManager.app"
cp LICENSE "$package/LICENSE"
cp docs/app/README.md "$package/README.md"
ditto -c -k --keepParent "$package" "$output/MeuralManager-macos-$architecture.zip"
