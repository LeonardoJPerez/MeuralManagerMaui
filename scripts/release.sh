#!/bin/bash
# MeuralManager macOS release automation. Compatible with macOS Bash 3.2.
set -euo pipefail

fail() { printf '\nERROR: %s\n' "$*" >&2; exit 1; }
step() { printf '\n==> %s\n' "$*"; }
usage() {
  echo "Usage: $0 VERSION [arm64|x64|universal] [--publish|--local-only]"
}
[[ $# -ge 1 ]] || { usage; exit 1; }
VERSION="$1"; shift
[[ "$VERSION" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]] || fail 'Use a numeric version such as 1.19.0.'
ARCH=arm64
case "${1:-}" in arm64|x64|universal) ARCH="$1"; shift;; esac
MODE=draft
case "${1:-}" in --publish) MODE=publish; shift;; --local-only) MODE=local; shift;; esac
[[ $# -eq 0 ]] || { usage; exit 1; }

ROOT="$(git -C "$(dirname "$0")" rev-parse --show-toplevel)"
cd "$ROOT"
PROJECT=src/MeuralManager.Maui/MeuralManager.Maui.csproj
TFM=net10.0-maccatalyst
TEAM=BGK6K7MJU8
SIGN_ID="${MEURAL_SIGN_ID:-Developer ID Application: CRANKYSOFTWARE LLC (BGK6K7MJU8)}"
NOTARY="${MEURAL_NOTARY_PROFILE:-CrankySoftware-Notary}"
REPO="${MEURAL_GITHUB_REPO:-LeonardoJPerez/MeuralManagerMaui}"
TAG="v$VERSION"
RID="maccatalyst-$ARCH"
[[ "$ARCH" != universal ]] || RID=universal
PUBLISHED="$ROOT/publish/$TFM/$RID"
OUT="$ROOT/publish"
DMG="$OUT/MeuralManager-$VERSION-macos-$ARCH.dmg"
CHECKSUM="$DMG.sha256"
NOTARY_JSON="$DMG.notary.json"
NOTARY_LOG="$DMG.notary-log.json"

step 'Checking release prerequisites'
[[ "$(uname -s)" == Darwin ]] || fail 'Run this script on macOS.'
for tool in dotnet git security codesign xcrun hdiutil ditto plutil lipo shasum spctl; do
  command -v "$tool" >/dev/null || fail "Missing tool: $tool"
done
[[ -f "$PROJECT" ]] || fail "Missing project: $PROJECT"
[[ -f README.md && -f LICENSE ]] || fail 'README.md or LICENSE missing.'
[[ -z "$(git status --porcelain)" ]] || fail 'Commit your changes and ignore generated artifacts before releasing.'
COMMIT="$(git rev-parse HEAD)"
IDENTITIES="$(security find-identity -v -p codesigning)"
printf '%s\n' "$IDENTITIES" | grep -F "$SIGN_ID" >/dev/null || fail 'Developer ID signing identity not found.'
xcrun notarytool history --keychain-profile "$NOTARY" >/dev/null
if [[ "$MODE" != local ]]; then
  command -v gh >/dev/null || fail 'Install GitHub CLI.'
  gh auth status
  gh repo view "$REPO" --json nameWithOwner,url
  REMOTE_COMMIT="$(gh api "repos/$REPO/commits/$COMMIT" --jq .sha)"
  [[ "$REMOTE_COMMIT" == "$COMMIT" ]] || fail 'Push the source commit to GitHub first.'
  # List remote tags via GitHub API; a failed API call must not be treated as absence.
  EXISTING_TAG="$(gh api "repos/$REPO/git/matching-refs/tags/$TAG" --jq ".[] | select(.ref == \"refs/tags/$TAG\") | .ref")"
  [[ -z "$EXISTING_TAG" ]] || fail "Tag $TAG already exists; use a new version."
  RELEASES="$(gh api --paginate "repos/$REPO/releases?per_page=100" --jq ".[] | select(.tag_name == \"$TAG\") | .tag_name")"
  [[ -z "$RELEASES" ]] || fail "Release $TAG already exists; review it manually."
fi
[[ ! -e "$DMG" ]] || fail "Artifact already exists: $DMG. Move it aside before retrying."
mkdir -p "$OUT"

step "Building $VERSION ($ARCH)"
# Remove only this architecture's prior staging directory to prevent stale bundles.
rm -rf "$PUBLISHED"
BUILD_ARGS=("$PROJECT" -f "$TFM" -c Release -p:MeuralSign=true "-p:ApplicationDisplayVersion=$VERSION")
if [[ "$ARCH" == universal ]]; then
  BUILD_ARGS+=(-p:MeuralUniversal=true)
else
  BUILD_ARGS+=(-r "$RID")
fi
dotnet publish "${BUILD_ARGS[@]}"

step 'Verifying published application'
APP="$PUBLISHED/MeuralManager.app"
[[ -d "$APP" ]] || fail "Expected post-build output missing: $APP"
INFO="$APP/Contents/Info.plist"
[[ "$(plutil -extract CFBundleShortVersionString raw "$INFO")" == "$VERSION" ]] || fail 'App version mismatch.'
[[ "$(plutil -extract CFBundleIdentifier raw "$INFO")" == com.crankysoftware.meuralmanager ]] || fail 'Unexpected bundle identifier.'
EXECUTABLE="$(plutil -extract CFBundleExecutable raw "$INFO")"
ARCHS="$(lipo -archs "$APP/Contents/MacOS/$EXECUTABLE")"
case "$ARCH" in
  arm64) [[ "$ARCHS" == arm64 ]] || fail "Unexpected architectures: $ARCHS";;
  x64) [[ "$ARCHS" == x86_64 ]] || fail "Unexpected architectures: $ARCHS";;
  universal) [[ " $ARCHS " == *' arm64 '* && " $ARCHS " == *' x86_64 '* ]] || fail "Not universal: $ARCHS";;
esac
codesign --verify --deep --strict --verbose=2 "$APP"
SIGNATURE="$(codesign -dv --verbose=4 "$APP" 2>&1)"
printf '%s\n' "$SIGNATURE"
grep -F "Authority=$SIGN_ID" <<< "$SIGNATURE" >/dev/null || fail 'Wrong signing authority.'
grep -Fx "TeamIdentifier=$TEAM" <<< "$SIGNATURE" >/dev/null || fail 'Wrong signing team.'
grep -E '^CodeDirectory .*flags=.*\(.*runtime' <<< "$SIGNATURE" >/dev/null || fail 'Hardened Runtime missing.'
grep -E '^Timestamp=.' <<< "$SIGNATURE" >/dev/null || fail 'Secure timestamp missing.'
[[ -f "$PUBLISHED/README.md" && -f "$PUBLISHED/LICENSE" ]] || fail 'Post-build documentation missing.'

step 'Creating and signing DMG'
hdiutil create -volname 'Meural Manager' -srcfolder "$PUBLISHED" -format UDZO "$DMG"
codesign --timestamp --sign "$SIGN_ID" "$DMG"
codesign --verify --verbose=2 "$DMG"

step 'Submitting DMG for notarization'
NOTARY_EXIT=0
xcrun notarytool submit "$DMG" --keychain-profile "$NOTARY" --wait --output-format json > "$NOTARY_JSON" || NOTARY_EXIT=$?
cat "$NOTARY_JSON"
SUBMISSION="$(plutil -extract id raw "$NOTARY_JSON" 2>/dev/null || true)"
STATUS="$(plutil -extract status raw "$NOTARY_JSON" 2>/dev/null || true)"
if [[ -n "$SUBMISSION" ]]; then
  xcrun notarytool log "$SUBMISSION" --keychain-profile "$NOTARY" "$NOTARY_LOG" || echo 'Warning: could not retrieve notarization log.' >&2
fi
[[ "$NOTARY_EXIT" -eq 0 && "$STATUS" == Accepted ]] || fail "Notarization not accepted ($STATUS). See $NOTARY_JSON and $NOTARY_LOG."

step 'Stapling and verifying disk image'
xcrun stapler staple "$DMG"
xcrun stapler validate "$DMG"
codesign --verify --verbose=2 "$DMG"
spctl --assess --type open --context context:primary-signature --verbose=4 "$DMG"
(cd "$OUT" && shasum -a 256 "$(basename "$DMG")" > "$(basename "$CHECKSUM")")
cat "$CHECKSUM"

if [[ "$MODE" != local ]]; then
  step "Creating draft GitHub release $TAG"
  gh release create "$TAG" "$DMG" "$CHECKSUM" --repo "$REPO" --target "$COMMIT" --title "Meural Manager (Unofficial) $TAG" --generate-notes --draft
  if [[ "$MODE" == publish ]]; then
    step 'Publishing GitHub release'
    gh release edit "$TAG" --repo "$REPO" --draft=false
  fi
  gh release view "$TAG" --repo "$REPO" --json url,isDraft,assets
fi
step 'Release workflow completed'
printf 'DMG: %s\nChecksum: %s\nSource commit: %s\n' "$DMG" "$CHECKSUM" "$COMMIT"
