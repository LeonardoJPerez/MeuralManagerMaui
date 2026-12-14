#!/usr/bin/env bash
set -euo pipefail

publish_dir="$(cd "${1:?Pass the published directory for this host}" && pwd)"
work="$(mktemp -d)"
pid=""
cleanup() {
  if [[ -n "$pid" ]]; then
    kill -TERM "$pid" 2>/dev/null || true
    wait "$pid" || true
  fi
  if [[ -f "$work/log" ]]; then cat "$work/log"; fi
}
trap cleanup EXIT

start() {
  : > "$work/log"
  (
    cd "$work"
    exec env -i PATH=/usr/bin:/bin HOME="$work" DOTNET_ROOT="$work/no-dotnet" \
      Meural__DataRoot="$work/data" "$publish_dir/MeuralManager.Web" --urls http://127.0.0.1:0
  ) > "$work/log" 2>&1 &
  pid=$!
  for ((attempt=0; attempt<40; attempt++)); do
    url="$(sed -n 's/.*Now listening on: \(http:\/\/127\.0\.0\.1:[0-9]*\).*/\1/p' "$work/log" | head -n 1)"
    if [[ -n "$url" ]]; then return; fi
    kill -0 "$pid"
    sleep 0.25
  done
  echo "Web executable did not start" >&2
  return 1
}

stop() {
  kill -TERM "$pid"
  wait "$pid"
  pid=""
  grep -q 'Application is shutting down' "$work/log"
}

start
curl -fsS -D "$work/headers" "$url/" -o "$work/index"
grep -qi 'set-cookie: meuralmanager.sid=.*samesite=strict; httponly' "$work/headers"
asset="$(sed -n 's/.*src="\(_framework\/blazor\.web\.[^"]*\)".*/\1/p' "$work/index" | head -n 1)"
test -n "$asset"
curl -fsS "$url/$asset" -o "$work/blazor.js"
test -s "$work/blazor.js"
test "$(curl -s -o /dev/null -w '%{http_code}' -H 'Host: remote.example.test' "$url/")" = 403
test "$(curl -s -o /dev/null -w '%{http_code}' -H 'Origin: https://remote.example.test' "$url/_blazor/negotiate")" = 403
test "$(curl -s -o /dev/null -w '%{http_code}' "$url/image-cache/1")" = 401
stop
key="$(find "$work/data/keys" -type f -name 'key-*.xml' -print)"
test -n "$key"

start
curl -fsS "$url/" -o /dev/null
test "$key" = "$(find "$work/data/keys" -type f -name 'key-*.xml' -print)"
stop
echo "Verified startup, shared assets, shutdown, and restart."
