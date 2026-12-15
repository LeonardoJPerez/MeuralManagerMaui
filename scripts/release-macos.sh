#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."

usage() {
  echo "Usage: bash scripts/release-macos.sh <version> <build-number> [--publish]" >&2
  exit 2
}

(( $# >= 2 && $# <= 3 )) || usage
version="$1"
build_number="$2"
publish="${3:-}"
[[ "$version" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]] || usage
[[ "$build_number" =~ ^[1-9][0-9]*$ ]] || usage
[[ -z "$publish" || "$publish" == "--publish" ]] || usage

bundle_id="com.leonardojperez.meuralmanager"
signing_identity="${MACOS_DEVELOPER_ID_APPLICATION_IDENTITY:-}"
profile_uuid="${MACOS_DEVELOPER_ID_PROFILE_UUID:-}"
notary_key_id="${APPSTORE_API_KEY_ID:-}"
notary_issuer_id="${APPSTORE_ISSUER_ID:-}"
notary_key_path="${APPSTORE_API_PRIVATE_KEY_PATH:-}"

[[ "$signing_identity" == "Developer ID Application: "* ]] || {
  echo "Set MACOS_DEVELOPER_ID_APPLICATION_IDENTITY to the Developer ID Application identity in Keychain Access." >&2
  exit 1
}
[[ -n "$profile_uuid" ]] || {
  echo "Set MACOS_DEVELOPER_ID_PROFILE_UUID to the UUID of the Developer ID profile for $bundle_id." >&2
  exit 1
}
[[ -n "$notary_key_id" && -n "$notary_issuer_id" && -f "$notary_key_path" ]] || {
  echo "Set APPSTORE_API_KEY_ID, APPSTORE_ISSUER_ID, and APPSTORE_API_PRIVATE_KEY_PATH for notarytool." >&2
  exit 1
}

identity_list="$(security find-identity -v -p codesigning)"
if ! grep -Fq "$signing_identity" <<< "$identity_list"; then
  echo "The requested Developer ID Application identity is not installed in a signing Keychain." >&2
  exit 1
fi

profile_dir="$HOME/Library/MobileDevice/Provisioning Profiles"
profile_path="$(find "$profile_dir" -maxdepth 1 -type f -iname "$profile_uuid.*" -print -quit 2>/dev/null || true)"
[[ -n "$profile_path" ]] || {
  echo "Could not find provisioning profile $profile_uuid in $profile_dir." >&2
  exit 1
}

temporary="$(mktemp -d "${TMPDIR:-/tmp}/meural-release.XXXXXX")"
trap 'rm -rf "$temporary"' EXIT
decoded_profile="$temporary/profile.plist"
security cms -D -i "$profile_path" > "$decoded_profile"
actual_profile_uuid="$(/usr/libexec/PlistBuddy -c 'Print :UUID' "$decoded_profile")"
profile_team="$(/usr/libexec/PlistBuddy -c 'Print :TeamIdentifier:0' "$decoded_profile")"
profile_app_id="$(/usr/libexec/PlistBuddy -c 'Print :Entitlements:application-identifier' "$decoded_profile")"
profile_app_id_expected="$profile_team.$bundle_id"
if [[ "$actual_profile_uuid" != "$profile_uuid" || "$profile_app_id" != "$profile_app_id_expected" ]]; then
  echo "The selected profile must be a Developer ID Mac Catalyst profile for $bundle_id." >&2
  echo "Found profile UUID $actual_profile_uuid with application identifier $profile_app_id." >&2
  exit 1
fi

tag="v$version"
if [[ "$publish" == "--publish" ]] && ! git rev-parse --verify --quiet "refs/tags/$tag" >/dev/null; then
  echo "Push tag $tag before publishing the GitHub Release." >&2
  exit 1
fi
if [[ "$publish" == "--publish" ]]; then
  command -v gh >/dev/null || {
    echo "Install the GitHub CLI before creating a GitHub Release." >&2
    exit 1
  }
  gh auth status >/dev/null || {
    echo "Authenticate the GitHub CLI before creating a GitHub Release." >&2
    exit 1
  }
  if gh release view "$tag" >/dev/null 2>&1; then
    echo "GitHub Release $tag already exists; refusing to replace it." >&2
    exit 1
  fi
fi

echo "Building and signing $bundle_id $version ($build_number) with $signing_identity"
scripts/publish-macos.sh arm64 \
  -p:EnableCodeSigning=true \
  -p:CodesignKey="$signing_identity" \
  -p:CodesignProvision="$profile_uuid" \
  -p:CodesignEntitlements="$PWD/src/MeuralManager.Maui/Platforms/MacCatalyst/Entitlements.plist" \
  -p:UseHardenedRuntime=true \
  -p:ApplicationDisplayVersion="$version" \
  -p:ApplicationVersion="$build_number"

app="$PWD/publish/macos-arm64/MeuralManager.app"
zip="$PWD/publish/macos-arm64/MeuralManager-macos-arm64.zip"
codesign --verify --deep --strict "$app"
codesign_info="$(codesign -dv --verbose=4 "$app" 2>&1)"
grep -Fq "Authority=$signing_identity" <<< "$codesign_info"

submission="$temporary/MeuralManager-notarization.zip"
ditto -c -k --keepParent "$app" "$submission"
notary_output="$(xcrun notarytool submit "$submission" \
  --key "$notary_key_path" \
  --key-id "$notary_key_id" \
  --issuer "$notary_issuer_id" \
  --wait --output-format json)"
printf '%s\n' "$notary_output"
if ! grep -Eq '"status"[[:space:]]*:[[:space:]]*"Accepted"' <<< "$notary_output"; then
  echo "Apple did not accept this app for notarization; the GitHub Release was not created." >&2
  exit 1
fi

xcrun stapler staple "$app"
xcrun stapler validate "$app"
spctl --assess --type execute --verbose=4 "$app"
package="$temporary/MeuralManager"
mkdir -p "$package"
ditto "$app" "$package/MeuralManager.app"
cp LICENSE "$package/LICENSE"
cp docs/app/README.md "$package/README.md"
ditto -c -k --keepParent "$package" "$zip"

if [[ "$publish" == "--publish" ]]; then
  gh release create "$tag" "$zip" \
    --verify-tag \
    --title "MeuralManager $tag" \
    --generate-notes
  echo "Published https://github.com/$(gh repo view --json nameWithOwner --jq .nameWithOwner)/releases/tag/$tag"
else
  echo "Signed and notarized package ready: $zip"
  echo "After pushing tag $tag, run this command with --publish to create the GitHub Release."
fi
