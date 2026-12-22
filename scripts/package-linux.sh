#!/usr/bin/env bash
# Build .deb, .rpm and Arch .pkg.tar.zst from a linux release archive (linux-x64 or linux-arm64, taken from its name; one binary in /usr/bin).
# Usage: scripts/package-linux.sh <geeratya-VERSION-linux-x64|linux-arm64.tar.gz> <version> <out-dir>
# Needs tar, ar, zstd and rpmbuild (Debian/Ubuntu: apt install rpm zstd). The .deb is assembled
# with ar and tar, so dpkg-deb is not needed; the Arch package is a zstd tarball with a
# .PKGINFO (makepkg is not needed). A pre-release version (1.2.3-rc.1) becomes 1.2.3~rc.1 in
# .deb and .rpm and 1.2.3_rc.1 in the Arch package (same pkgver as the AUR PKGBUILD).
set -euo pipefail

if [ "$#" -ne 3 ]; then
  echo "usage: $0 <archive.tar.gz> <version> <out-dir>" >&2
  exit 2
fi
archive=$(cd "$(dirname "$1")" && pwd)/$(basename "$1")
version=$2
mkdir -p "$3"
out=$(cd "$3" && pwd)
pkgver=${version//-/\~}
case $(basename "$archive") in
  *-linux-x64.tar.gz) deb_arch=amd64; rpm_arch=x86_64; arch_arch=x86_64 ;;
  *-linux-arm64.tar.gz) deb_arch=arm64; rpm_arch=aarch64; arch_arch=aarch64 ;;
  *) echo "archive name must end in -linux-x64.tar.gz or -linux-arm64.tar.gz: $archive" >&2; exit 2 ;;
esac
url=https://github.com/Aleksanderis/Geeratya
summary="Keyboard-first terminal client for Jira Cloud"

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
tar -xzf "$archive" -C "$work"
src=$(echo "$work"/geeratya-*)
[ -x "$src/geeratya" ] || { echo "no geeratya binary in $archive" >&2; exit 1; }

# --- .deb ---
root="$work/deb-root"
mkdir -p "$root/usr/bin" "$root/usr/share/doc/geeratya" "$work/deb-ctl"
install -m 0755 "$src/geeratya" "$root/usr/bin/geeratya"
install -m 0644 "$src/LICENSE" "$root/usr/share/doc/geeratya/copyright"
size=$(( ($(stat -c %s "$src/geeratya") + 1023) / 1024 ))
cat > "$work/deb-ctl/control" <<CTL
Package: geeratya
Version: $pkgver
Depends: libc6, libssl3 | libssl3t64, zlib1g
Recommends: libsecret-tools
Section: utils
Priority: optional
Architecture: $deb_arch
Installed-Size: $size
Maintainer: Aleksandras T. <noreply@users.noreply.github.com>
Homepage: $url
Description: $summary
 Kanban board, backlog, issues and JQL in the terminal, with vim-style keys.
CTL
printf '2.0\n' > "$work/debian-binary"
tar --owner=0 --group=0 --numeric-owner -C "$work/deb-ctl" -czf "$work/control.tar.gz" ./control
tar --owner=0 --group=0 --numeric-owner -C "$root" -czf "$work/data.tar.gz" ./usr
deb="$out/geeratya_${pkgver}_${deb_arch}.deb"
rm -f "$deb"
(cd "$work" && ar rc "$deb" debian-binary control.tar.gz data.tar.gz)
echo "$deb"

# --- .rpm ---
top="$work/rpm"
mkdir -p "$top/SPECS"
cat > "$top/SPECS/geeratya.spec" <<SPEC
Name: geeratya
Version: $pkgver
Release: 1
Summary: $summary
License: MIT
URL: $url
BuildArch: $rpm_arch
AutoReqProv: no
Requires: openssl-libs, zlib
Recommends: libsecret

%description
Kanban board, backlog, issues and JQL in the terminal, with vim-style keys.

%install
mkdir -p %{buildroot}/usr/bin
install -m 0755 $src/geeratya %{buildroot}/usr/bin/geeratya
mkdir -p %{buildroot}/usr/share/licenses/geeratya
install -m 0644 $src/LICENSE %{buildroot}/usr/share/licenses/geeratya/LICENSE

%files
%license /usr/share/licenses/geeratya/LICENSE
/usr/bin/geeratya
SPEC
rpmbuild -bb --define "_topdir $top" --define "_build_id_links none" \
  --define "debug_package %{nil}" --define "__strip /bin/true" "$top/SPECS/geeratya.spec" >/dev/null
for f in "$top"/RPMS/*/*.rpm; do cp "$f" "$out/"; echo "$out/$(basename "$f")"; done

# --- Arch .pkg.tar.zst ---
root="$work/arch-root"
mkdir -p "$root/usr/bin" "$root/usr/share/licenses/geeratya"
install -m 0755 "$src/geeratya" "$root/usr/bin/geeratya"
install -m 0644 "$src/LICENSE" "$root/usr/share/licenses/geeratya/LICENSE"
cat > "$root/.PKGINFO" <<INFO
pkgname = geeratya
pkgbase = geeratya
pkgver = ${version//-/_}-1
pkgdesc = $summary
url = $url
builddate = ${SOURCE_DATE_EPOCH:-$(date +%s)}
packager = Aleksandras T. <noreply@users.noreply.github.com>
size = $(stat -c %s "$src/geeratya")
arch = $arch_arch
license = MIT
depend = openssl
depend = zlib
optdepend = libsecret: keep the API token in the secret store (secret-tool)
INFO
pkg="$out/geeratya-${version//-/_}-1-$arch_arch.pkg.tar.zst"
rm -f "$pkg"
tar --owner=0 --group=0 --numeric-owner -C "$root" -cf - .PKGINFO usr | zstd -q -19 -o "$pkg"
echo "$pkg"
