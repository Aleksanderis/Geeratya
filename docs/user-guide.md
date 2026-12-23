# Geeratya user guide

Geeratya is a keyboard-first terminal client for Jira Cloud. This page gets you from nothing to a board on screen and shows the everyday keys. The scope is in the [README](../README.md).

## Install

Needs a Jira Cloud site, an Atlassian account on it and an API token (below). Any terminal works; truecolor looks best.

One command installs the latest release; run it again (or `geeratya update`, see [Updating](#updating)) to update.

### Linux and macOS

In a shell (x64 or arm64 with glibc, so not Alpine; macOS on Apple silicon):

```sh
curl -fsSL https://raw.githubusercontent.com/Aleksanderis/Geeratya/main/scripts/install.sh | sh
```

The script checks the download against the release's `SHA256SUMS` and puts `geeratya` in `~/.local/bin` (no root or sudo; `GEERATYA_INSTALL_DIR` changes the folder). Failed downloads are retried. On macOS it prints the Gatekeeper hint (see [macOS (Gatekeeper)](#macos-gatekeeper)). To pin a version, set the variable on the `sh` side of the pipe:

```sh
curl -fsSL https://raw.githubusercontent.com/Aleksanderis/Geeratya/main/scripts/install.sh \
  | GEERATYA_VERSION=0.1.0 sh
```

For a native package use the `.deb`, `.rpm` or the AUR package below.

### Windows

In PowerShell (Windows PowerShell 5.1 or pwsh, x64 or arm64):

```powershell
irm https://raw.githubusercontent.com/Aleksanderis/Geeratya/main/scripts/install.ps1 | iex
```

The script checks the download against the release's `SHA256SUMS`, installs to `%LOCALAPPDATA%\Geeratya` and adds it to your user `PATH`, no admin rights. A download that fails with a server error (for example `504 Gateway Time-out`) is retried up to four times with growing waits; if it still fails, run the command again in a minute. To pin a version:

```powershell
$env:GEERATYA_VERSION = '0.1.0'
irm https://raw.githubusercontent.com/Aleksanderis/Geeratya/main/scripts/install.ps1 | iex
```

#### Other ways

All files are on the [Releases](https://github.com/Aleksanderis/Geeratya/releases) page unless noted.

- Homebrew (macOS and Linux): `brew install aleksanderis/tap/geeratya`.
- Windows, winget: `winget install Geeratya.Geeratya`. Not available until winget accepts the package; until then use the PowerShell line above or the archive. The version winget carries can be older than the latest release; the update hint in the status bar tells you, and `winget upgrade Geeratya.Geeratya` follows once a newer one is in winget.
- Debian / Ubuntu: `sudo apt install ./geeratya_<version>_amd64.deb` (`_arm64.deb` on arm64).
- Fedora / RHEL: `sudo dnf install ./geeratya-<version>-1.x86_64.rpm` (`.aarch64.rpm` on arm64).
- Arch / Omarchy: `yay -S geeratya-bin` (or another AUR helper; x64 and arm64). The [AUR package](https://aur.archlinux.org/packages/geeratya-bin) is maintained by the community and installs the release binary. It can be a release behind. If you installed the `.pkg.tar.zst` from an earlier release, the same command replaces it.
- Windows and Linux archives (x64 and arm64): the `.zip` or `.tar.gz`; unpack it and put `geeratya` (`geeratya.exe`) in a folder on your `PATH`.
- macOS archive (Apple silicon): `tar xzf geeratya-<version>-osx-arm64.tar.gz`, then put `geeratya` on your `PATH`. macOS should work but is the least tested system, and the binary is unsigned (see [macOS (Gatekeeper)](#macos-gatekeeper)).
- From source: see [CONTRIBUTING.md](../CONTRIBUTING.md).

Where the token is kept: in the system's own secret store, with no extra program to install. Linux uses the keyring through libsecret (GNOME Keyring, KWallet or another secret service; the `libsecret` library is on every desktop, the packages recommend it), Windows uses Credential Manager, macOS uses the Keychain.

When the secret store cannot be used (no keyring, as on many servers and over SSH, or a locked or refused one), the profile form says why and offers **Keep the token in a file** (Linux and macOS): tick the box with `Alt-k` or a click, then save. The file is `tokens.json` in the state folder (`~/.local/state/geeratya/`, or under `XDG_STATE_HOME`), readable only by you but **not encrypted**. Nothing is written there unless you tick the box. A token kept in the file is used even after the keyring works again (an older copy for that profile is then removed from the keyring); paste a token and save to move it into the keyring. You can instead set the environment variable `GEERATYA_TOKEN` (it works while exactly one profile exists) and save the profile with the Token field empty.

The token is looked up in this order: secret store, `GEERATYA_TOKEN`, file; a token in the file is newer than any copy in the secret store, so that copy is then skipped: `GEERATYA_TOKEN`, then the file. Saving a token to the secret store later removes the file copy (the save fails if an older copy cannot be removed), and removing a profile removes its token from both. A keyring that cannot be reached at that moment (for example over SSH) keeps its entry until you delete it with the desktop's password manager.

#### Updating

A new release shows up as `update <version> available` in the status bar (and once as a message, `<space>n`). After the first frame, and at most once a day after a successful answer (a failed try is repeated at the next start), Geeratya asks GitHub for the latest release tag in the background; it never delays the start and sends nothing but a `User-Agent` (`Geeratya/<version>`), no account or site data. Turn it off with `:set update.check off` (or the settings screen), or set `GEERATYA_NO_UPDATE_CHECK=1`. Development builds never check.

`geeratya update` brings an install to the latest release, outside the terminal UI and without PowerShell or any other tool: the program downloads the archive itself, checks it against the release's `SHA256SUMS`, starts the new binary with `--version`, and only then replaces the old one (on Windows the running `.exe` is renamed aside and removed on a later start). It follows the system proxy settings. Which route applies depends on how Geeratya was installed (the install scripts leave a `geeratya.install-source` file next to the binary):

- Installed by the install scripts: `geeratya update` replaces the binary, and says the version change and the source. If something fails (a checksum mismatch, no network, a folder you cannot write to) nothing is changed and the direct archive URL and the manual steps are printed.
- Installed by a package manager (Homebrew, winget, `.deb`, `.rpm`, AUR): `geeratya update` prints the command to run (`brew upgrade geeratya`, `winget upgrade Geeratya.Geeratya`, your AUR helper, for example `yay -Syu`, or download the new `.deb`/`.rpm` and install it) and touches no file. A copy from the Arch package of an earlier release is told to switch with `yay -S geeratya-bin`.
- Anything else (an unpacked archive, a build from source): it prints where to download the new archive.

`geeratya update --check` only looks and sets the exit code for scripts: 0 up to date, 1 a newer release exists, 2 it could not check. `GEERATYA_RELEASES_URL` points both at another release endpoint (a mirror); the checksums come from the same endpoint as the archive, so they guard against a damaged download, not against a hostile mirror.

#### macOS (Gatekeeper)

The macOS binary is **not notarised** and not signed with an Apple developer identity (at most the linker's ad-hoc signature). Homebrew (the tap `Aleksanderis/homebrew-tap` serves the Apple silicon build) downloads without the quarantine flag, so Gatekeeper does not block it. If you download the release archive in a browser instead, macOS marks it as quarantined and Gatekeeper asks you to allow it or refuses to run it; clear the flag once after unpacking:

```sh
xattr -d com.apple.quarantine geeratya
```

## Start and connect

1. Create an API token at <https://id.atlassian.com/manage-profile/security/api-tokens> (a plain token without scopes; scoped tokens are not supported yet). The token is a secret: never paste it into an issue, a screenshot or a shared terminal log.
2. Run `geeratya`. Add a profile with `:profile add` (or `Ctrl-a` in the profile manager): a name, the site (`your-site.atlassian.net`), your account email and the token (paste it with `Ctrl-v` or the terminal's paste, usually `Ctrl-Shift-v`). `Ctrl-s` saves and then says whether the token was stored and Jira accepted it; `Alt-t` tests the connection before saving. The token goes to the system secret store (or, if you choose it because there is none, the token file); `profiles.json` holds only site and email.
3. Open a board: `:board` (a name picks it), or `geeratya --board <name>`. After the connection check, a first start shows the board picker.

Start from the command line (opens as a tab on top of the restored ones): `geeratya GEN-123`, `--board <name>`, `--backlog <name>`, `--jql <query>`, `--filter <name>`, and `--profile <name>` to use another saved profile for the run. `geeratya --help` lists everything, `--version` prints the version.

Lost? `?` shows the basic keys (the next section of the help lists the current screen's), `:` opens the command palette, `q` closes one level and quits at the main view.

## The screen

- A tab row on top (one tab per view of the active site), the view in the middle, a status bar with hints below.
- A view is a source (board, backlog, JQL, saved filter) shown as columns or a list. `Enter` opens an issue; the detail shows description, comments, sub-tasks, links and attachments (attachments are listed with a link that opens in the browser, never drawn).
- `Ctrl-w h/j/k/l` (or `Ctrl-h/j/k/l`) moves between panes, `<space>z` zooms one. The open issue is at most 176 columns wide on a wide terminal; `<space>Z` switches it to the full width and back. `Tab` and `Shift-Tab` switch tabs.

| Key | Does |
|---|---|
| `?` | Keys of the current screen |
| `:` or `Ctrl-p` | Command palette |
| `Esc` or `q` | Close one level (popup, form, overlay, issue); `q` quits at the main view |
| `<space>,` | Settings |
| `<space>*` | Show or hide the rarer commands |

Movement is vim-style: `h j k l`, `gg`, `G`, `Ctrl-d`, `Ctrl-u`. Full table: [keymap.md](keymap.md). To rebind: [customising-keys.md](customising-keys.md).

## Everyday tasks

- **Move a card:** `Alt-l` / `Alt-h` to the next or previous column, or `<space>c` (also `<space>is`) to pick a status. A transition that asks for fields shows a form.
- **Sub-tasks and child issues:** the `<space>i` keys act on what is under the cursor: on a sub-task or child issue row of an issue or epic, or on a sub-task listed under a board card, `<space>is` changes that issue's status, `<space>ip` moves it to another parent, and so on; on any other line they act on the open issue. The popup after `<space>i` names the target and lists only what works on it.
- **Open an issue:** `Enter`; `<space>g` jumps to a key; `<space>o` opens it in the browser; `<space>p` opens its parent.
- **Search:** `/` (or `:search words`) searches issues by words or JQL and opens the result in a new tab; `:jql <query>`, `:filter <name>`; on a search or JQL tab `/` (or `:jql` alone) types its query for editing and Enter reruns it in the same tab; saved views: `<space>vw` saves the tab, `<space>vv` opens one.
- **Tabs:** `Ctrl-t` opens a new one, `gt` / `gT`, `L` / `H` (next and previous) or `Alt-1`..`Alt-9` switch, `Ctrl-w c` closes. The tabs are restored on the next start.
- **Create:** `<space>ic` an issue (type, then the form with the project's required fields), `<space>in` a child issue of an epic (an issue one level below it: story, task, bug), `<space>iC` or the shorter `<space>u` a sub-task (on an epic only in company-managed projects). Child issues and sub-tasks are different things and have their own sections in the issue view; a new one is listed there at once. Assign has short keys too: `<space>w` picks a person, `<space>W` assigns you.
- **Edit:** `i` edits the title or description in place, `<space>ie` the title, `:edit` the fields, `:assign-me`, `:labels`, `:priority`, `<space>ip` or `:parent` (move to another parent or epic), `<space>it` or `:type` (change the issue type, for example to Story; asks first, because Jira may drop parent links; on a sub-task it converts it to a story, bug or task, which removes it from its parent).
- **Comments:** `<space>ma` adds, `<space>me` edits, `<space>mr` replies to the comment under the cursor, `<space>md` deletes, replies show indented under their parent, `<space>mo` reverses the order (oldest first by default; the choice is saved, setting `comments.order`).
- **Backlog and ranking:** `:backlog`, then `Alt-k` / `Alt-j` rank up and down.
- **Scrum:** `<space>sm` moves the selected issues to a sprint, `<space>sb` to the backlog, `<space>sn` creates a sprint, `<space>ss` starts it, `<space>sc` completes it (the confirmation says where open issues go), `<space>sv` switches the sprint shown.
- **Kanban Done cutoff:** the Done column follows Jira's "Hide done work items after"; `<space>vd` picks 1 to 4 weeks or all for the tab.
- **Copy text:** in the issue detail, `v` (or the mouse) selects, `y` copies to the system clipboard.
- **Several sites:** `:profile switch <name>`. One site is active at a time; switching drops the other site's views.
- **Undo:** Jira has no undo. Deleting an issue or a comment, completing a sprint and similar actions ask first and say what changes.

The mouse works everywhere but is optional.

## Swimlanes

A board in the columns layout can be split into lanes.

- **Group:** `<space>vs` steps through the groupings (assignee, epic, labels and so on); `<space>vg` or `:lanes <word>` picks one (`:lanes none` turns them off). A board with "Queries" swimlanes in Jira also offers those.
- **Switch lane:** `]]` and `[[` go to the next and previous lane, or click a lane in the row above the columns.
- **Stack:** `<space>vl` shows every lane at once, one under another, each with all its cards; the whole board scrolls as one and follows the cursor. The current lane has a double rule beside its name. `j` and `k` carry on into the neighbouring lane at the end of a column (into its nearest column with cards when that one is empty there), except while cards are marked or one is picked up for ranking. `gg` (or `Home`) goes to the first card of the first open lane and `G` (or `End`) to the last card of the last one, with the same exceptions.
- **Fold:** with stacked lanes, `z c` folds the current lane to its header and `z o` opens the next folded one; a click on the `▾` / `▸` does the same.

## Configuration

| What | Linux and macOS | Windows |
|---|---|---|
| Config (`profiles.json`, `settings.json`, `keymap.json`, `themes/`) | `$XDG_CONFIG_HOME/geeratya`, else `~/.config/geeratya` | `%APPDATA%\Geeratya` |
| State (open tabs, history, saved views) | `$XDG_STATE_HOME/geeratya`, else `~/.local/state/geeratya` | `%LOCALAPPDATA%\Geeratya\State` |
| Cache | `$XDG_CACHE_HOME/geeratya`, else `~/.cache/geeratya` | `%LOCALAPPDATA%\Geeratya\Cache` |

The settings screen (`<space>,`) and `:set` change the options; see [settings.md](settings.md). Deleting the cache folder is always safe.

## Trouble

- `401` in the banner: the token or the email is wrong (they look the same to Jira). `:profile edit <name>` and paste the token again.
- "The proxy requires authentication (407)": a corporate proxy refused the call. Geeratya uses the system proxy (`HTTPS_PROXY` or the Windows proxy settings) and offers your Windows sign-in to it; a proxy that wants other credentials is not supported.
- Rate limited (`429`): Geeratya waits as Jira asks.
- Report a bug with the issue template; it asks for `geeratya --version`, your OS and terminal. Remove the site name, emails and any token from pasted text. Security problems: [SECURITY.md](../SECURITY.md).
