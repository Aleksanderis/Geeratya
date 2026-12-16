#!/usr/bin/env bash
# Fails unless every InstallerUrl in the manifests under <dir> resolves (HTTP 200 after redirects) and the downloaded
# file's SHA256 equals the InstallerSha256 next to it (#1110: the first winget PR named a v0.1.0 that was never released).
# Usage: scripts/check-manifest-urls.sh <manifest-dir>   (every *.installer.yaml below it is checked)
# file:// URLs work too, which is how scripts/test-check-manifest-urls.sh runs it offline.
set -euo pipefail
if [ "$#" -ne 1 ] || [ ! -d "$1" ]; then
  echo "usage: $0 <manifest-dir>" >&2
  exit 2
fi
tmp=$(mktemp -d); trap 'rm -rf "$tmp"' EXIT
checked=0
bad=0
while IFS= read -r f; do
  url=""
  while IFS= read -r line; do
    case $line in
      *InstallerUrl:*) url=$(printf '%s' "${line#*InstallerUrl:}" | tr -d ' \r"') ;;
      *InstallerSha256:*)
        want=$(printf '%s' "${line#*InstallerSha256:}" | tr -d ' \r"' | tr 'A-F' 'a-f')
        checked=$((checked + 1))
        if [ -z "$url" ]; then
          echo "FAIL: $f: InstallerSha256 without a preceding InstallerUrl" >&2; bad=$((bad + 1)); continue
        fi
        if ! curl -fsSL --retry 2 -o "$tmp/dl" "$url" 2>"$tmp/err"; then
          echo "FAIL: $url does not resolve ($(tr '\n' ' ' < "$tmp/err"))" >&2; bad=$((bad + 1)); url=""; continue
        fi
        got=$(sha256sum "$tmp/dl" | awk '{print $1}')
        if [ "$got" != "$want" ]; then
          echo "FAIL: $url sha256 is $got, manifest says $want" >&2; bad=$((bad + 1))
        else
          echo "ok: $url"
        fi
        url="" ;;
    esac
  done < "$f"
done < <(find "$1" -name '*.installer.yaml' | sort)
[ "$checked" -gt 0 ] || { echo "FAIL: no InstallerUrl/InstallerSha256 pair found under $1" >&2; exit 1; }
[ "$bad" -eq 0 ] || exit 1
