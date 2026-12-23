# Decisions archive

Superseded, closed and purely historical entries from `../decisions.md`, moved here word for word. Not required reading.

## Superseded 2026-11-09 (#909)

**Process:** CI never runs automatically; local build and tests are the gate, and CI is dispatched by hand (before closing a milestone). Why: CI minutes are scarce (carried over from Gitunia).

## 2026-12-17 (swimlanes by any Jira group option, #1115)

**UI:** `<space>vs` also cycles sub-task parent, components and fix versions; `<space>vg` / `:lanes` pick any of them or a custom select-type field of the site (single or multiple select, radio buttons, checkboxes). Why: the owner's Jira Group menu offers them and the cycle alone could not hold an unbounded list of site fields. Components, fix versions and the chosen field are read onto the rows only when that grouping is on (the load stamps `GroupFieldId`, one extra field in the same request, never a request per card), so the board loads again on choosing one; the picker's field list is the site's `/field` answer already kept per connection. The cache rows carry no such values, so such a load skips the cache. Lanes by Jira query stay unavailable (private endpoint); the status line says so. Parent lanes group sub-tasks with the parent card; epics are not sub-task parents. Picker rows run `:lanes <field id>` (ids win over names, so two fields of one name, or a field named like a grouping, stay reachable). Going back to a grouping whose field the rows already carried (components, then none, then components) loads the board once more: simpler than tracking what the rows were loaded with.

## 2026-11-02 (superseded 2026-12-22, #1154)

**Stack:** Secret store: `secret-tool` on Linux (token on stdin), advapi32 Credential Manager on Windows, no store on macOS yet (`GEERATYA_TOKEN`). The store is tried first, the variable is the fallback. Why: no native library dependency, AOT-safe, and a keychain binding can come later.

## 2026-11-08 (Arch package, #861)

**Process:** The Arch/Omarchy `.pkg.tar.zst` is built by `scripts/package-linux.sh` itself (tar + zstd + `.PKGINFO`, no nfpm or makepkg, like the `.deb`) from the linux archive, so no extra tool is fetched in the release job. Install check: real `pacman -U` in `archlinux:latest` for x86_64; aarch64 has no official Arch image (Arch Linux ARM is third-party, not trusted in a release job), so the native arm64 runner unpacks the package, checks `.PKGINFO` and runs the packaged binary. The package is covered by `SHA256SUMS`; the AUR PKGBUILD already builds from the same archives for both arches and is unchanged. Gitunia (nfpm, no install check) was read for scope only.

Superseded 2026-12-23 (#1181): no Arch package or AUR files of ours.
