#!/usr/bin/env bash
# Tests scripts/package-linux.sh offline with a fake linux archive: the .deb and .rpm names, the .deb control
# and payload, and no other package (rpmbuild is needed; skipped with a note when it is missing).
# Run: scripts/test-package-linux.sh
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
tmp="$(mktemp -d)"; trap 'rm -rf "$tmp"' EXIT
fail() { echo "FAIL: $*" >&2; exit 1; }
command -v rpmbuild >/dev/null || { echo "skip: rpmbuild not found"; exit 0; }

check() { # <rid> <deb arch> <rpm arch> <version> <pkgver>
  local d="$tmp/geeratya-$4-$1" out="$tmp/out-$4-$1"
  mkdir -p "$d" "$out"
  printf '#!/bin/sh\necho %s\n' "$4" > "$d/geeratya"; chmod +x "$d/geeratya"; echo MIT > "$d/LICENSE"
  tar -czf "$tmp/geeratya-$4-$1.tar.gz" -C "$tmp" "geeratya-$4-$1"
  "$root/scripts/package-linux.sh" "$tmp/geeratya-$4-$1.tar.gz" "$4" "$out" >/dev/null
  local deb="geeratya_$5_$2.deb" rpm="geeratya-$5-1.$3.rpm"
  [ "$(cd "$out" && ls | LC_ALL=C sort | tr '\n' ' ')" = "$(printf '%s\n' "$deb" "$rpm" | LC_ALL=C sort | tr '\n' ' ')" ] \
    || fail "packages: $(ls "$out")"
  local info; info=$(ar p "$out/$deb" control.tar.gz | tar -xzOf - ./control)
  grep -qx "Version: $5" <<<"$info" || fail "version: $info"
  grep -qx "Architecture: $2" <<<"$info" || fail "arch: $info"
  [ "$(ar p "$out/$deb" data.tar.gz | tar -xzOf - ./usr/bin/geeratya)" = "$(cat "$d/geeratya")" ] || fail "binary differs"
}
# rpmbuild builds for the host architecture only, so each runner checks its own; the release legs are native.
case $(uname -m) in
  aarch64) host=(linux-arm64 arm64 aarch64) ;;
  *) host=(linux-x64 amd64 x86_64) ;;
esac
check "${host[@]}" 1.2.3 1.2.3
check "${host[@]}" 1.2.3-rc.1 '1.2.3~rc.1'
echo ok
