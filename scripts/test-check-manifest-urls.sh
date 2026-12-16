#!/usr/bin/env bash
# Offline test of scripts/check-manifest-urls.sh with file:// installers (#1110).
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
tmp="$(mktemp -d)"; trap 'rm -rf "$tmp"' EXIT
fail() { echo "FAIL: $*" >&2; exit 1; }
printf 'zip-bytes' > "$tmp/a.zip"; printf 'other' > "$tmp/b.zip"
ha=$(sha256sum "$tmp/a.zip" | awk '{print $1}'); hb=$(sha256sum "$tmp/b.zip" | awk '{print $1}')
mk() {
  mkdir -p "$tmp/$1"
  printf 'Installers:\n- Architecture: x64\n  InstallerUrl: %s\n  InstallerSha256: %s\n- Architecture: arm64\n  InstallerUrl: %s\n  InstallerSha256: %s\n' \
    "$2" "$3" "$4" "$5" > "$tmp/$1/P.installer.yaml"
}
mk good "file://$tmp/a.zip" "$ha" "file://$tmp/b.zip" "$(echo "$hb" | tr a-f A-F)"
"$root/scripts/check-manifest-urls.sh" "$tmp/good" >/dev/null || fail "valid manifest rejected"
mk missing "file://$tmp/a.zip" "$ha" "file://$tmp/none.zip" "$hb"
if "$root/scripts/check-manifest-urls.sh" "$tmp/missing" >/dev/null 2>&1; then fail "unresolvable url accepted"; fi
mk badsha "file://$tmp/a.zip" "$ha" "file://$tmp/b.zip" "$ha"
if "$root/scripts/check-manifest-urls.sh" "$tmp/badsha" >/dev/null 2>&1; then fail "wrong sha accepted"; fi
mkdir -p "$tmp/nourl"; printf 'Installers:\n- InstallerSha256: %s\n' "$ha" > "$tmp/nourl/P.installer.yaml"
if "$root/scripts/check-manifest-urls.sh" "$tmp/nourl" >/dev/null 2>&1; then fail "sha without url accepted"; fi
mkdir -p "$tmp/quoted"; printf 'Installers:\n- InstallerUrl: "file://%s/a.zip"\n  InstallerSha256: "%s"\n' "$tmp" "$ha" > "$tmp/quoted/P.installer.yaml"
"$root/scripts/check-manifest-urls.sh" "$tmp/quoted" >/dev/null || fail "quoted values rejected"
mkdir "$tmp/empty"
if "$root/scripts/check-manifest-urls.sh" "$tmp/empty" >/dev/null 2>&1; then fail "empty dir accepted"; fi
echo "ok"
