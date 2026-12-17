# Key reference

Generated from `src/Geeratya.Core/Keymap/keymap.default.json` by `scripts/gen-keymap-doc.sh`; do not edit by hand. The Id column is the action id to use in `keymap.json` (`docs/customising-keys.md`). Design rules are in `docs/internal/ux-keymap.md`. Level: everyday actions show in help, the palette, which-key and the hints by default; advanced ones show when the command level is advanced (`<space>*` or `:set commandlevel`). A level hides, it never disables: every key works at either level.

## Normal mode

| Keys | Action | Id | Level |
|---|---|---|---|
| `j` | Move down | `nav.down` | everyday |
| `Down` | Move down | `nav.down` | everyday |
| `k` | Move up | `nav.up` | everyday |
| `Up` | Move up | `nav.up` | everyday |
| `h` | Move left | `nav.left` | everyday |
| `Left` | Move left | `nav.left` | everyday |
| `l` | Move right | `nav.right` | everyday |
| `Right` | Move right | `nav.right` | everyday |
| `gg` | Go to the top | `nav.top` | everyday |
| `Home` | Go to the top | `nav.top` | everyday |
| `G` | Go to the bottom | `nav.bottom` | everyday |
| `End` | Go to the bottom | `nav.bottom` | everyday |
| `Ctrl-d` | Page down | `nav.page-down` | everyday |
| `PageDown` | Page down | `nav.page-down` | everyday |
| `Ctrl-u` | Page up | `nav.page-up` | everyday |
| `PageUp` | Page up | `nav.page-up` | everyday |
| `?` | Toggle help | `help.toggle` | everyday |
| `:` | Command palette | `palette.open` | everyday |
| `Ctrl-p` | Command palette | `palette.open` | everyday |
| `q` | Close one level, or quit | `nav.close` | everyday |
| `Esc` | Cancel or close | `mode.cancel` | everyday |
| `Ctrl-c` | Quit | `app.quit` | everyday |
| `Enter` | Open | `item.open` | everyday |
| `0` | Go to the first column | `nav.first-column` | everyday |
| `$` | Go to the last column | `nav.last-column` | everyday |
| `]]` | Next section or swimlane | `detail.section-next` | everyday |
| `[[` | Previous section or swimlane | `detail.section-previous` | everyday |
| `za` | Expand or collapse sub-tasks | `section.toggle` | everyday |
| `zc` | Fold lane | `lane.fold` | everyday |
| `zo` | Unfold next lane | `lane.unfold` | everyday |
| `Ctrl-h` | Focus left pane | `pane.focus-left` | everyday |
| `Ctrl-Backspace` | Focus left pane | `pane.focus-left` | everyday |
| `Ctrl-w h` | Focus left pane | `pane.focus-left` | everyday |
| `Ctrl-j` | Focus lower pane | `pane.focus-down` | everyday |
| `Ctrl-w j` | Focus lower pane | `pane.focus-down` | everyday |
| `Ctrl-k` | Focus upper pane | `pane.focus-up` | everyday |
| `Ctrl-w k` | Focus upper pane | `pane.focus-up` | everyday |
| `Ctrl-l` | Focus right pane | `pane.focus-right` | everyday |
| `Ctrl-w l` | Focus right pane | `pane.focus-right` | everyday |
| `<space>z` | Zoom pane | `pane.zoom` | everyday |
| `Tab` | Next tab | `tab.next` | everyday |
| `gt` | Next tab | `tab.next` | everyday |
| `Shift-Tab` | Previous tab | `tab.previous` | everyday |
| `gT` | Previous tab | `tab.previous` | everyday |
| `L` | Next tab | `tab.next` | everyday |
| `H` | Previous tab | `tab.previous` | everyday |
| `Ctrl-^` | Previously active tab | `tab.last-active` | everyday |
| `<space><Tab>` | Previously active tab | `tab.last-active` | everyday |
| `Alt-1` | Go to tab 1 | `tab.go-to.1` | everyday |
| `Alt-2` | Go to tab 2 | `tab.go-to.2` | everyday |
| `Alt-3` | Go to tab 3 | `tab.go-to.3` | everyday |
| `Alt-4` | Go to tab 4 | `tab.go-to.4` | everyday |
| `Alt-5` | Go to tab 5 | `tab.go-to.5` | everyday |
| `Alt-6` | Go to tab 6 | `tab.go-to.6` | everyday |
| `Alt-7` | Go to tab 7 | `tab.go-to.7` | everyday |
| `Alt-8` | Go to tab 8 | `tab.go-to.8` | everyday |
| `Alt-9` | Go to tab 9 | `tab.go-to.9` | everyday |
| `Ctrl-t` | New tab | `tab.new` | everyday |
| `Ctrl-w r` | Rename tab | `tab.rename` | everyday |
| `Ctrl-w c` | Close tab | `tab.close` | everyday |
| `<space>T` | List tabs | `tab.list` | everyday |
| `<space>r` | Refresh | `view.refresh` | everyday |
| `<space>l` | Toggle list or columns | `view.layout-toggle` | everyday |
| `<space>vf` | Cycle quick filter | `view.quick-filter` | everyday |
| `<space>vs` | Group into lanes | `view.swimlane` | everyday |
| `<space>vl` | Stack or single lane | `view.swimlane-stack` | everyday |
| `<space>vd` | Done issues cutoff | `view.done-cutoff` | everyday |
| `<space>o` | Open in browser | `issue.open-in-browser` | everyday |
| `<space>p` | Open parent | `issue.open-parent` | everyday |
| `<space>a` | Issue actions menu | `menu.context` | everyday |
| `<space>A` | Tab and view menu | `menu.view` | everyday |
| `<space>,` | Settings | `settings.open` | everyday |
| `Alt-r` | Reset to default | `settings.reset` | everyday |
| `<space>ma` | Add comment | `comment.add` | everyday |
| `<space>me` | Edit comment | `comment.edit` | everyday |
| `<space>mr` | Reply | `comment.reply` | everyday |
| `<space>md` | Delete comment | `comment.delete` | advanced |
| `<space>mo` | Reverse comment order | `comment.order` | everyday |
| `<space>is` | Change status | `issue.transition` | everyday |
| `Alt-l` | Move to next column | `issue.transition-next` | everyday |
| `Alt-h` | Move to previous column | `issue.transition-previous` | everyday |
| `Alt-k` | Rank up | `rank.up` | everyday |
| `Alt-j` | Rank down | `rank.down` | everyday |
| `v` | Visual mode | `selection.visual` | everyday |
| `Alt-m` | Mark row | `selection.mark` | everyday |
| `<space>sv` | Switch sprint | `sprint.switch` | everyday |
| `/` | Search issues | `view.search` | everyday |
| `<space>vv` | Open saved view | `view.saved-open` | everyday |
| `<space>vw` | Save view | `view.saved-save` | everyday |
| `<space>sm` | Move to sprint | `sprint.move-issues` | everyday |
| `<space>sb` | Move to backlog | `sprint.move-to-backlog` | everyday |
| `<space>sn` | Create sprint | `sprint.create` | everyday |
| `<space>se` | Edit sprint | `sprint.edit` | advanced |
| `<space>ss` | Start sprint | `sprint.start` | everyday |
| `<space>sc` | Complete sprint | `sprint.complete` | everyday |
| `<space>sg` | Show goal | `sprint.goal` | everyday |
| `<space>kt` | Rank to top | `rank.top` | advanced |
| `<space>kb` | Rank to bottom | `rank.bottom` | advanced |
| `<space>kk` | Pick up, then drop | `rank.to` | advanced |
| `<space>id` | Delete | `issue.delete` | advanced |
| `<space>ic` | Create issue | `issue.create` | everyday |
| `<space>iC` | Create sub-task | `issue.create-subtask` | everyday |
| `<space>il` | Link | `issue.link` | advanced |
| `<space>iu` | Remove link | `issue.unlink` | advanced |
| `<space>ie` | Edit title | `issue.edit` | everyday |
| `i` | Edit in place | `detail.edit` | everyday |
| `y` | Copy | `detail.yank` | everyday |
| `<space>yy` | Copy key | `yank.key` | everyday |
| `<space>yu` | Copy link | `yank.link` | everyday |
| `<space>ys` | Copy key and summary | `yank.summary` | everyday |
| `<space>ia` | Assign | `issue.assign` | everyday |
| `<space>im` | Assign to me | `issue.assign-me` | everyday |
| `<space>ip` | Change parent | `issue.parent` | everyday |
| `<space>it` | Change type | `issue.type` | everyday |
| `<space>g` | Jump to issue | `issue.jump` | everyday |
| `<space>j` | Jump to row | `nav.row-jump` | everyday |
| `<space>n` | Message history | `status.history` | everyday |
| `<space>x` | Dismiss message | `status.dismiss` | everyday |
| `<space>*` | Switch command level | `view.cycle-command-level` | everyday |

## Help mode

| Keys | Action | Id | Level |
|---|---|---|---|
| `j` | Move down | `nav.down` | everyday |
| `Down` | Move down | `nav.down` | everyday |
| `k` | Move up | `nav.up` | everyday |
| `Up` | Move up | `nav.up` | everyday |
| `?` | Toggle help | `help.toggle` | everyday |
| `/` | Filter help | `help.filter` | everyday |
| `J` | Scroll down a line | `help.scroll-down` | everyday |
| `K` | Scroll up a line | `help.scroll-up` | everyday |
| `D` | Scroll down half a page | `help.half-page-down` | everyday |
| `Ctrl-d` | Scroll down half a page | `help.half-page-down` | everyday |
| `U` | Scroll up half a page | `help.half-page-up` | everyday |
| `Ctrl-u` | Scroll up half a page | `help.half-page-up` | everyday |
| `gg` | Scroll to the top | `help.top` | everyday |
| `G` | Scroll to the bottom | `help.bottom` | everyday |
| `Tab` | Next help section | `help.page-next` | everyday |
| `Shift-Tab` | Previous help section | `help.page-previous` | everyday |
| `<space>*` | Switch command level | `view.cycle-command-level` | everyday |
| `Esc` | Close help | `help.close` | everyday |
| `q` | Close help | `help.close` | everyday |
| `Ctrl-c` | Quit | `app.quit` | everyday |

## Command mode

| Keys | Action | Id | Level |
|---|---|---|---|
| `Enter` | Run the command | `palette.submit` | everyday |
| `Backspace` | Delete the character before the caret | `palette.backspace` | everyday |
| `Up` | Previous row in the picker | `picker.previous` | everyday |
| `Ctrl-p` | Previous row in the picker | `picker.previous` | everyday |
| `Down` | Next row in the picker | `picker.next` | everyday |
| `Ctrl-n` | Next row in the picker | `picker.next` | everyday |
| `Ctrl-j` | Next row in the picker | `picker.next` | everyday |
| `Ctrl-k` | Previous row in the picker | `picker.previous` | everyday |
| `Ctrl-l` | Run the command | `palette.submit` | everyday |
| `Esc` | Cancel or close | `mode.cancel` | everyday |
| `Ctrl-c` | Quit | `app.quit` | everyday |
| `Alt-Left` | Move the cursor to the start of the word | `editor.word-left` | everyday |
| `Alt-Right` | Move the cursor to the end of the word | `editor.word-right` | everyday |
| `Alt-b` | Move the cursor to the start of the word | `editor.word-left` | everyday |
| `Alt-f` | Move the cursor to the end of the word | `editor.word-right` | everyday |
| `Ctrl-w` | Delete the word before the cursor | `editor.delete-word-before` | everyday |
| `Ctrl-Backspace` | Delete the word before the cursor | `editor.delete-word-before` | everyday |
| `Alt-Backspace` | Delete the word before the cursor | `editor.delete-word-before` | everyday |
| `Alt-d` | Delete the word after the cursor | `editor.delete-word-after` | everyday |
| `Ctrl-Delete` | Delete the word after the cursor | `editor.delete-word-after` | everyday |
| `Ctrl-u` | Delete from the cursor to the start of the line | `editor.delete-to-start` | everyday |
| `Left` | Move the cursor left | `editor.left` | everyday |
| `Right` | Move the cursor right | `editor.right` | everyday |
| `Home` | Move the cursor to the start of the row | `editor.row-start` | everyday |
| `End` | Move the cursor to the end of the row | `editor.row-end` | everyday |
| `Ctrl-a` | Move the cursor to the start of the row | `editor.row-start` | everyday |
| `Ctrl-e` | Move the cursor to the end of the row | `editor.row-end` | everyday |
| `Delete` | Delete the character under the cursor | `editor.delete` | everyday |
| `Ctrl-Left` | Move the cursor to the start of the word | `editor.word-left` | everyday |
| `Ctrl-Right` | Move the cursor to the end of the word | `editor.word-right` | everyday |

## Confirm mode

| Keys | Action | Id | Level |
|---|---|---|---|
| `y` | Confirm | `confirm.yes` | everyday |
| `n` | Decline | `confirm.no` | everyday |
| `Esc` | Decline | `confirm.no` | everyday |
| `q` | Decline | `confirm.no` | everyday |
| `Ctrl-c` | Quit | `app.quit` | everyday |

## Insert mode

| Keys | Action | Id | Level |
|---|---|---|---|
| `Enter` | Accept, next field | `form.next` | everyday |
| `Backspace` | Delete the character before the caret | `form.backspace` | everyday |
| `Esc` | Cancel or close | `mode.cancel` | everyday |
| `Ctrl-c` | Cancel or close | `mode.cancel` | everyday |
| `Up` | Previous row in the picker | `picker.previous` | everyday |
| `Ctrl-p` | Previous row in the picker | `picker.previous` | everyday |
| `Down` | Next row in the picker | `picker.next` | everyday |
| `Ctrl-n` | Next row in the picker | `picker.next` | everyday |
| `Ctrl-t` | Open in new tab | `picker.open-new-tab` | everyday |
| `Ctrl-j` | Next row in the picker | `picker.next` | everyday |
| `Ctrl-k` | Previous row in the picker | `picker.previous` | everyday |
| `Ctrl-l` | Accept, next field | `form.next` | everyday |
| `Ctrl-x` | Remove profile | `profile.remove` | everyday |
| `Ctrl-a` | Add profile | `profile.add` | everyday |
| `Ctrl-e` | Edit profile | `profile.edit` | everyday |
| `Alt-t` | Test connection | `profile.test` | everyday |
| `Tab` | Next field of the form | `form.field-next` | everyday |
| `Shift-Tab` | Previous field of the form | `form.field-previous` | everyday |
| `Ctrl-s` | Save the form | `form.submit` | everyday |
| `Ctrl-g` | Open after create | `form.open-after` | everyday |
| `Ctrl-f` | Toggle optional fields | `form.more-fields` | everyday |
| `Alt-Enter` | Save the form | `form.submit` | everyday |
| `Left` | Move the cursor left | `editor.left` | everyday |
| `Right` | Move the cursor right | `editor.right` | everyday |
| `Home` | Move the cursor to the start of the row | `editor.row-start` | everyday |
| `End` | Move the cursor to the end of the row | `editor.row-end` | everyday |
| `Delete` | Delete the character under the cursor | `editor.delete` | everyday |
| `PageUp` | Move the cursor up half a screen | `editor.page-up` | everyday |
| `PageDown` | Move the cursor down half a screen | `editor.page-down` | everyday |
| `Ctrl-Left` | Move the cursor to the start of the word | `editor.word-left` | everyday |
| `Ctrl-Right` | Move the cursor to the end of the word | `editor.word-right` | everyday |
| `Ctrl-o` | Open in browser | `form.open-browser` | everyday |
| `Alt-Left` | Move the cursor to the start of the word | `editor.word-left` | everyday |
| `Alt-Right` | Move the cursor to the end of the word | `editor.word-right` | everyday |
| `Alt-b` | Move the cursor to the start of the word | `editor.word-left` | everyday |
| `Alt-f` | Move the cursor to the end of the word | `editor.word-right` | everyday |
| `Ctrl-w` | Delete the word before the cursor | `editor.delete-word-before` | everyday |
| `Ctrl-Backspace` | Delete the word before the cursor | `editor.delete-word-before` | everyday |
| `Alt-Backspace` | Delete the word before the cursor | `editor.delete-word-before` | everyday |
| `Alt-d` | Delete the word after the cursor | `editor.delete-word-after` | everyday |
| `Ctrl-Delete` | Delete the word after the cursor | `editor.delete-word-after` | everyday |
| `Ctrl-u` | Delete from the cursor to the start of the line | `editor.delete-to-start` | everyday |
| `Alt-e` | Edit in external editor | `editor.external` | everyday |
| `Shift-Left` | Select one character to the left of the cursor | `editor.select-left` | everyday |
| `Shift-Right` | Select one character to the right of the cursor | `editor.select-right` | everyday |
| `Shift-Up` | Extend the selection one row up | `editor.select-up` | everyday |
| `Shift-Down` | Extend the selection one row down | `editor.select-down` | everyday |
| `Shift-Home` | Select to the start of the row | `editor.select-row-start` | everyday |
| `Shift-End` | Select to the end of the row | `editor.select-row-end` | everyday |
| `Ctrl-Shift-Left` | Select to the start of the word | `editor.select-word-left` | everyday |
| `Ctrl-Shift-Right` | Select to the end of the word | `editor.select-word-right` | everyday |
| `Alt-a` | Select all the text | `editor.select-all` | everyday |
| `Alt-w` | Copy the selected text to the clipboard | `editor.copy` | everyday |
| `Alt-x` | Cut the selected text to the clipboard | `editor.cut` | everyday |
| `Ctrl-z` | Undo the last edit of the text | `editor.undo` | everyday |
| `Ctrl-y` | Redo the edit that was undone | `editor.redo` | everyday |

## Palette commands

| Command | What it does |
|---|---|
| `:search [words]` | Search issues by words in a new tab (no words: open the search prompt) |
| `:jql [query]` | Open a JQL query in a new tab (no query: pick from recent ones, or edit this tab's query) |
| `:filter [name]` | Open a saved filter in a new tab |
| `:board [name]` | Open a board as columns in a new tab |
| `:backlog [name]` | Open a board's backlog in a new tab |
| `:history clear` | Forget the recent JQL queries and issues of this profile |
| `:view [name]|save <name>|rename <old> <new>|delete <name>` | Open, save, rename or delete a saved view (source and layout) |
| `:tab new|rename [name]|close|next|prev|<n>` | Open the source picker, close or switch tabs |
| `:donecutoff [auto|1w|2w|3w|4w|all]` | Choose how long a Kanban board keeps Done issues for this tab (auto follows Jira) |
| `:edit` | Edit the fields of the selected or shown issue (field form) |
| `:status [next|prev]` | Change the status of the selected or shown issue; next or prev moves the card a column |
| `:labels` | Edit the labels of the selected or shown issue (field form) |
| `:create [subtask]` | Create an issue, or a sub-task of the selected issue (field form) |
| `:priority` | Change the priority of the selected or shown issue (field form) |
| `:parent` | Move the selected or shown issue to another parent or epic, or clear it (field form) |
| `:type` | Change the issue type (for example to Story) of the selected or shown issue |
| `:estimate` | Change the estimate (story points) of the selected or shown issue (field form) |
| `:assign` | Assign the selected or shown issue: search people, or unassign |
| `:assign-me` | Assign the selected or shown issue to me |
| `:settings` | Open the settings screen: change the theme and the options |
| `:profile [list]|add|edit [name]|switch <name>|remove <name>|check` | Open the profile manager, or add, edit, switch, remove or check a profile |
| `:set [hints.statusBar|hints.whichKey|commandlevel|theme|transparent|labels.caps|jump.target|startup.restore|update.check|board.done-cutoff|comments.order] [value]` | List the settings, show one, or change one (saved) |
| `:theme [name]` | Switch the colour theme (no name: list the families); saved |
| `:keys reload` | Read keymap.json again and apply it |
| `:help` | Show or hide help |
| `:quit` | Quit |
