# UX: look (frame, chips, focus, overlays, chrome)

*Internal design note for maintainers and agents. Not needed to use or contribute to Geeratya.*

Part of the interface specification; start at [ux.md](ux.md). This is the visual contract for the rendering layer: what a screen looks like, in every colour tier. Behaviour (keys, modes, workflows) stays in the other parts; colours by role and the theme files stay in [ux.md](ux.md), "Colour tiers". The reference is Gitunia's `docs/internal/ux-look.md` (read-only; the code is rewritten, not copied). Mockups are 80 columns wide and are excerpts: rows are elided where the content repeats (a full screen at 24 rows has a 22-row frame between the tab row and the status bar), accent colour and fills cannot be drawn so each mockup says in its caption or surrounding text what is accent, and the selected row is drawn in the selection role (mockups in this file may still show an older `>`; since #772 there is no such mark) (in the colour tiers the selection is a tint and the marker is drawn in every tier as a second cue). Overlay mockups show the box on a few rows of the muted view, without bars. They show the glyph tier with rounded corners and were checked against the real render of the fake Jira (gap list at the end).

## 1. Principles

- **One frame, split into panes.** The screen between the tab row and the status bar is one box; panes share edges (section 2). No loose boxes with gaps, no title line outside the frame.
- **Titles are chips in the top edge** (section 3). Focus is the box and the chip; the cursor row has no `>` mark anywhere (#772): it is the `Selected` role, which is the selection tint plus bold, and reverse video where the tint is not drawn.
- **Overlays float over a visible view** (section 7). They never erase the view.
- **Quiet by default.** Border, hints and counts are muted; the accent is for the focused box, chips, keys and the selection.
- **Meaning never rests on colour or glyph alone.** Every tier (24-bit, 16-colour, no colour, ASCII glyphs) keeps focus, selection and severity readable (section 8).
- **Not a Git client.** The look borrows Gitunia's chrome (frame, chips, popups, bars) and nothing of its content: no commit graph, lanes, branch labels, hashes or diff colours; the accent is Jira-flavoured (status categories, issue-type colours, keys such as `GEN-5`) and every chip names a Jira thing (column, sprint, issue key and type, comments). Mode badge words, key hints and the palette are shared UX, not Git look.

## 2. Frame (`FrameGrid`; #524)

Implemented (#524): `FrameGrid` (pane rectangles, plain junctions, rounded outer corners, chips written into top edges) draws the board; `PaneFrame` draws the one-column screens (list, backlog, empty states) around their content lines, with shared edges where a section starts; the issue detail document carries its own sides and shared edges (`Panel`) and the renderer adds the top and bottom edge (a document shorter than the pane is not padded: the bottom edge sits directly under the last line, #649). Differences from the mockups below, kept on purpose: the backlog's top edge carries the source and count (the first sprint's header is the shared edge under the column titles) so that the list and the backlog keep one geometry; the title chips, focus box and quiet borders were added by #526 (section 4); the board's title line moved to the status bar, which gives it what the key hints leave over (the mode badge, hints and colours of the bars are #527); in the detail the first pane's title is the top edge of the frame and a long document shows the title of the pane in view there; the first padding cell stays blank (no cursor mark since #772). The start screen (chip `Geeratya`, the active profile name as the dim right-hand chip, the block centred inside) and the messages screen (chip `Messages` or `Settings`, dim `N messages` on the right) are framed by #537.

Every pane is a box and neighbouring boxes share their edge, so the body is one frame divided into panes. A `FrameGrid` (Tui layer, pure geometry plus a draw function; `--print-frame` uses the same) takes the body rectangle and a list of pane rectangles that tile it, and draws each shared edge once with the right junction.

```
 1 Board GCM   2 JQL project = GEN   +                        <space>g jump   <- tab row (bar)
╭─ To Do 5 ────────────────┬─ In Progress 4 ──────────┬─ Done 3 ───────────────╮
│ ┌──────────────────────┐ │ ┌──────────────────────┐ │ ┌────────────────────┐ │
│ │ GCM-8   Epic         │ │ │ GCM-9   Epic         │ │ │ GCM-10  Story      │ │
│ │ Seed: Onboarding     │ │ │ Seed: Reporting      │ │ │ Sign up with email │ │
│ └──────────────────────┘ │ └──────────────────────┘ │ └────────────────────┘ │
│ ┌──────────────────────┐ │ ┌──────────────────────┐ │                        │
│ │ GCM-11  Story        │ │ │ GCM-14  Task         │ │                        │
│ └──────────────────────┘ │ └──────────────────────┘ │                        │
╰──────────────────────────┴──────────────────────────┴────────────────────────╯
 NORMAL  GCM board 24  ·  GCM-12 In Progress     ? help  : commands  q back
```

| Part | Unicode tier | ASCII tier |
|---|---|---|
| Outer corners | `╭ ╮ ╰ ╯` (rounded) | `+` |
| Edges | `─ │` | `- \|` |
| Junctions (T and cross) | `┬ ┴ ├ ┤ ┼` (plain) | `+` |
| Card box (board) | `┌ ┐ └ ┘` | `+` |

- Rounded outer corners, plain junctions. Where two panes meet there is one line, not two, and a junction glyph where the line meets another (also against the outer frame: `┬` on the top edge, `┴` on the bottom, `├ ┤` on the sides).
- The first and last column and the top and bottom row of the body belong to the frame. Content is padded by one column inside each pane (two from 100 columns of width, `PanePadding`, as Gitunia); the padding column of a cursor row stays blank (no `>`, #772) and the border is never overwritten.
- Cards on the board keep the content and height of `ux-screens.md` ("Columns layout": summary, label chips, then key, type word, priority glyph and assignee chip, five to nine rows with a blank row between the parts, #731, #725). The priority glyph has its own roles (`PriorityHigh` bad and bold, `PriorityMedium` warn, `PriorityLow` info; the glyph shapes `▲ = ▼` carry the tier without colour). Only the border changes to the frame family: plain `┌ ┐ └ ┘`; the selected card keeps its heavier border (`┏ ┓ ┗ ┛`, ASCII `+` with `#` edges), only in the focused column (rule of `ux-screens.md` stays), and gets the tint. The mockups draw shorter cards to fit the page.
- The rows the frame uses are the body: with 24 rows that is 22 (row 0 tab row, rows 1 to 22 frame, row 23 status bar). The line "`GCM board · 24 issues`" that sits above the board today moves into the chrome (the active tab chip names the source; the count goes to the status bar left, section 5). It is not a row of its own.
- Resize: the grid is recomputed from the size; a pane that would get fewer than 3 rows collapses to its title edge; board columns keep the rules of `ux-screens.md` (at least 20 cells wide, below 60 columns exactly one column, the hidden-column marks `‹2` and `1›` move to the ends of the top edge, dim chips). Below 20 columns or 5 rows the body is drawn without a frame, as the content alone.

### Screen layouts

**Board (columns layout).** Panes are the columns, side by side, titles in the top edge (above). The focused column's box is accent. Sprint boards add the sprint name and dates to the status bar left, not a title row.

**Issue detail (#702).** Panes stacked vertically, each with a rounded frame of its own and its chip (section 3); the layout, sizes and the planned sidebar are in `ux-screens.md`, "Pane layout for the issue detail, board cards and forms":

```
╭─ GEN-5 · Story ──────────────────────────────────────────────────────────────╮
│ Generated issue 5                                                      To Do │
╰──────────────────────────────────────────────────────────────────────────────╯
╭─ Description ─────────────────────────────────────────────────── 1-3 of 14 ─╮
│ This is generated issue 5. It has formatted text,                          ▲ │
│ … 11 more lines   Enter expand                                             ▼ │
╰──────────────────────────────────────────────────────────────────────────────╯
╭─ Comments 50 of 120 ─────────────────────────────────────────────────────────╮
│ Generated Writer 0 · 4 d ago                                                 │
╰──────────────────────────────────────────────────────────────────────────────╯
```

The detail stays one scrolling document with one cursor: the panes are how that document is drawn, the `Top/NN%/Bot` ruler is in the status bar, `j`/`k` cross from one pane to the next, `Ctrl-j`/`Ctrl-k` jump between panes, and the focused pane is the one holding the cursor. Inner scroll per pane (Comments, #703), the sidebar (#704) and zoom (#705, the section strip is `ChipFocus` for the current section and `Muted` for the others) are built; the Description's inner scroll is #729.

**Backlog (Scrum and Kanban).** Panes are the sprint sections and the Backlog section, stacked; each pane's chip carries the sprint name and state, its right-hand chip dates and points:

```
 1 Backlog GEN board   2 Board GEN   +                       <space>g jump
╭─ Sprint 2 · active ── 19 Jan - 1 Feb ── 11 issues · 41 pts ──────────────────╮
│  Key    T Summary                                          Status         Pts│
│> GEN-12 T Generated issue 12                               Backlog          3│
│  GEN-13 B Generated issue 13                               To Do            5│
│  GEN-14 S Generated issue 14                               In Progress      8│
├─ Sprint 3 ── 2 Feb - 15 Feb ── 10 issues · 38 pts ───────────────────────────┤
│  GEN-23 S Generated issue 23                               Done             5│
│  GEN-24 T Generated issue 24                               Backlog          8│
├─ Backlog ── 8 issues ────────────────────────────────────────────────────────┤
│  GEN-31 B Generated issue 31                               To Do            2│
│  GEN-32 S Generated issue 32                               Backlog          3│
╰──────────────────────────────────────────────────────────────────────────────╯
 NORMAL  GEN board 29  ·  GEN-12 In Progress     ? help  : commands  q back
```

The mockup draws the first sprint's chip in the top edge; the render keeps the source and count there and the first sprint's chip on the shared edge under the column titles, so the list and the backlog share one geometry (decided in #537, see `ux-screens.md` for the snapshot). The sprint goal is the pane's first content line (`Goal: ...`, muted) when set. The column header line (`Key T Summary ...`) is shown once in the top pane's first content row and repeats nowhere. A section collapsed with `za` stays a pane that is only its title edge, with `▸` (ASCII `>`) before the chip text; `j`/`k` step over all sections as in `ux-screens.md`.

**List (JQL and filters).** One pane; chip: the source (`project = GCM`), right-hand chip the count `40 issues`. Header row inside the pane as in the backlog.

**Start and empty screens.** The centred text stays; it sits inside the frame with the chip of the profile (`Geeratya`).

## 3. Title chips (#525)

A chip is the text of a title, written into a top edge as `─ text ─` (one `─` of the border before and after, and a space inside each side). The edge continues as border on both sides. A chip never contains more than one noun and one count; the text is truncated with `…` from the right when the pane is narrower than the chip plus 4 columns, and dropped (plain edge) under 8 columns.

| Screen | Pane | Chip text | Right-hand chip (only when it fits) |
|---|---|---|---|
| Board | column | `To Do 5` (name, issue count, `/limit` when the column has a WIP limit: `In Progress 4/3`, over the limit in the `warn` role) | none |
| Board (Scrum) | column | as above; `Done 3 · 12 pts` when the board estimates in points | |
| Issue detail | header | `GEN-5 · Story` (key bold, type in the issue-type colour) | `In Progress` (status chip in its category colour) |
| Issue detail | other panes | `Description`, `Comments 50 of 120`, then one pane per relation kind with its count: `Sub-tasks 1`, `Child issues 2`, `Linked issues 2`, `Remote links 1`, `Attachments 2` (there is no merged `Relations` pane) | none |
| Backlog | sprint (shared edge under the column titles) | `Sprint 2 · active` | `19 Jan - 1 Feb · 11 issues · 41 pts`; the frame's own top edge carries the source and count (kept on purpose, #537: list and backlog share one geometry) |
| Backlog | backlog | `Backlog` | `8 issues` |
| List | list | the source (`project = GCM`, filter name) | `40 issues` |
| Overlay | box | its title (section 7), always the accent chip | optional right-hand count (`12/87` in the palette) |

Chip kinds: the **focused** pane's chip is the filled accent chip (accent background, chip text colour, bold); every other chip is a dim chip (muted text on the page background, no fill). Right-hand chips are always dim. Colour inside a chip text (issue-type colour, status colour) is used only in the dim state and in the focused state turns into the chip text colour, so a filled chip has one foreground.

## 4. Focus and selection (#525)

- **Focused pane**: the whole box (the pane's own edges; where panes share an edge, as on the board, the shared edge on the sides that belong to it) is drawn in the accent colour, bold; its chip is the filled accent chip. Every other pane's lines are the quiet border colour with dim chips. A shared edge between a focused and a quiet pane is drawn in the accent colour (the focused pane wins).
- **Selected row/card**: a background tint (the theme's `selection` role), never inverse video, so the row keeps its colours. In an opened issue too: on the cursor line a label or person chip keeps its own fill, and the key, status, type, priority and `[--]` keep their colour over the tint (#1171). The selection is one tint in every pane (the quieter `SelectedDim` tint of #526 was unused after #673 and removed in #680). On the board an unfocused column keeps the remembered row (`Wanted` clamped to the column) for when the cursor moves back, but draws no mark for it (the quiet `>` of #644 was removed in #673), so the cursor card is the one highlighted card on the board; the other screens have one selection too. The selected card's text sits on the selection tint with its own colours kept (the issue-type name or marker keeps its type colour in every tier that has colour, where it reaches contrast 3.0 on the tint; without colour the card is reversed). The selected card on the board also has an accent border (heavy glyphs, accent, bold) while its column is focused.
- **Visual range** (#568): the rows of a range are drawn stronger than the selected row, with or without pane focus: the `Range` role is the selection tint moved towards the accent (the step shrinks per theme until the text, moved towards black or white, keeps contrast 4.5, or 7 on a high-contrast theme), bold in every tier; at 16 colours reverse video of the page (black on gray, white on black on a light theme) instead of the selection's blue; without colour reversed and bold. The row under the cursor (the moving end) is underlined in every tier, the other rows of the range are not. The `+` in the second cell stays (`*` for a marked row, which keeps the range look too). List and backlog rows are built from the row's own spans over the tint (`SpanGround.Selection`, `Range`, `Cursor`), so a selected or in-range row keeps its status and issue-type colours wherever they reach contrast 3.0 on the tint (else the tint's text colour); the no-colour tier reverses the whole row. The type marker `B S T E s` of list and backlog rows has the issue-type colour, as the board cards' type word.
- **No colour** (`NO_COLOR`): the focused box is bold, its chip reversed-bold, the selected row reversed; quiet panes are plain and their chips plain. The cursor row is the `Selected` role in every tier (reverse + bold without colour and in the ASCII tier), never a `>` mark (#772).
- **Focus never relies on colour alone**: besides colour there is always boldness (box), fill (chip) and, without colour, reversal. A test checks each tier.
- **One focus.** Exactly one pane has focus in a tab; an overlay takes focus while open and gives it back unchanged on close (a closed overlay never moves the selection).

### Pane navigation (no new keys)

Moving between panes uses the keys the views already have, so `ux-keymap.md` does not change: on the board `h`/`l` move to the previous/next column; in the Scrum backlog the chords `] ]` and `[ [` (`detail.section-next`, `detail.section-previous`) jump to the next and previous pane, and in the issue detail `Ctrl-j`/`Ctrl-k` (`pane.focus-down`, `pane.focus-up`, #702) do; `j`/`k` move the cursor and cross pane edges, so the focused pane follows the cursor. A click focuses the pane it lands in by placing the cursor there (the existing column, row and line targets; no pane-focus target of its own, so `ux-mouse.md` is unchanged). The hints `]] pane` (backlog) and `Ctrl-j/k/↓/↑ pane` (detail), last of the screen hints, name the keys. The wheel scrolls the document as today.

## 5. Chrome: tab row, status bar, key hints (#527)

Both bars use the **bar background** (`barBackground` role), one step lighter than the page on a dark theme and darker on a light one (contrast against the page base at least 1.15:1; a theme that does not reach it is nudged, like the selection step). They are a full row each, exactly the terminal width, never wrapped.

**Tab row** (row 0):

```
 1 Board GCM   2 JQL project = GEN   3 Backlog GEN board   +            <space>g jump
 ^^^^^^^^^^^^^ filled accent chip, bold; the rest buttons on the bar
```

- One chip per tab: ` <number> <kind> <name> `, the active tab the filled accent chip (bold), others a button on the bar (the bar moved halfway towards the selection tint, text in the base colour; derived like Gitunia's tab button, which is a per-theme colour there). The `+` button and the right-hand `: commands` and `<space>g jump` chips are bold accent text on the bar (`TextRole.BarButton`, Gitunia's `BarButton`; bracketed in the ASCII tier). Kind words are Jira nouns (`Board`, `Backlog`, `JQL`, `Filter`, `Issue`); a tab label is at most 24 columns, truncated with `…`. **Identical labels (#574).** A tab shows the name the user gave it (`tab.rename`, `Ctrl-w r`, `:tab rename <name>`, the tab menu; an empty name restores the source label; the name is kept with the remembered tabs in `tabs.json`, at most 40 characters) in place of the kind and source. Tabs whose shown labels are equal are told apart by a qualifier from the second one on (`2 JQL project = GEN (2)`); the qualifier is never cut away, the label gives up its own cells for it. The tab list shows the same text. Rename opens the command line with `tab rename <current label>` typed, ready to edit (the same way `view.saved-save` opens `view save `).
- After the last chip a `+` target (opens the source picker, same as `Ctrl-t`). The right end holds two accent buttons (`BarButton`): from 44 columns ` : commands ` (`CommandsChip`, opens the command palette; the tabs leave its cells free, so it always shows; the key comes from the keymap) and after it the jump chip (`JumpChip`, opens the jump prompt, ` <space>g jump `), which shows when a spare cell remains. The close affordance (new mouse target) `x` shows on the active chip when the width is 80 or more (` 1 Board GCM x `), and on a hovered chip; middle-click closes any chip (#547).
- Mouse targets (`ux-mouse.md`, tab targets): a chip switches, `x` closes (at once, like `tab.close`), `+` opens the picker; the targets are exactly the cells the chip occupies (the `x` target is the `x` and the pad after it).
- Overflow: the active chip is always visible; chips that do not fit are hidden behind the `‹n` and `+n ›` tab buttons (a click opens the tab list in the picker, `tab.list`, also `<space>T`). Under 40 columns only the active chip and `+` remain. The hovered chip also shows the `x` from 80 columns (the pointer moves are reported by the terminal; where it reports none the `x` stays on the active chip), and a middle click closes the chip under it.
- ASCII tier: chips are bracketed, `[1 Board GCM]`: the padding cells of the chip become the brackets, so a chip keeps its width and its mouse cells. No-colour tier: the bar is reversed and the active chip is bold without reverse, so it reads as the one normal-video chip on the reversed bar (a reversed chip on a reversed bar would vanish).

**Status bar** (last row):

```
 NORMAL  GCM board 24 · GCM-12 In Progress    ? help  : commands  q back
 ^^^^^^^ mode badge       ^ message / state                  ^ hint chips
```

- Column 0: a one-space-padded **mode badge** (` NORMAL `, then one more space before the text) as a filled chip, bold: `NORMAL` accent, `VISUAL` the `remote` role, `INSERT` `good`, `COMMAND` `warn`, `CONFIRM` `bad` for a write to Jira and `warn` for a question (discard, quit), `HELP` `info`. Text on a badge is the theme's chip text colour. Without colour the badge is reversed-bold and the word tells the mode.
- Then the message or state text: the pending keys in Normal mode; otherwise the message of the status history, coloured by severity (info normal text, warning `warn`, error `bad` bold, success `good`; a message always carries a word as well, `Failed:`, `Warning:`, so colour is not the only carrier). When there is none: the source and its count (`GCM board 24`, sprint name for a sprint board, `GEN-5 13%` in the detail), the selected issue (`GCM-12 In Progress`: key and status of the row under the cursor, in a list, backlog or board; nothing with no row to stand on; #646, replacing the cursor counters `5/40` and `col 2/4  card 3/7` of #569), and the connection state only when it is abnormal or still being checked (`Checking site...`, `Offline`, `Rate limited, retry in 12 s`, an auth or other check error; a healthy connection shows nothing, the profile screens still show `Connected as ...`). The network word stays first. On a Sprint board the sprint goal (one line) ends the board text (#610): it shows only whole and only in cells left after the hints and the rest of the board text, never cut, never taking hint cells, and it ranks above the selected issue (an issue text that would push it out stays hidden). The selected issue is shown last in priority: it appears only when the line, the screen hints and the global hints all still fit, and on a board it takes cells from the board text (which is cut with an ellipsis) before a hint is dropped; on a short line it is the first part to go.
- After a background check found a newer release (#913), the short `update 1.2.3 available` is the last part of the text in Normal mode (after the view text and the connection state, dropped while a message, pending keys or selected rows own the line; the full sentence with the command was posted once as a message and is in the Messages overlay). It is short on purpose so the key hints keep their room.
- **Key hints** (right side, `HintBar`): chips `key label`, the key bold in the accent colour on the bar (Gitunia's `StatusKey`; overlay footers and menus use the same bold accent key since #707, the `Key` role), the label muted, the bar text muted too (at 16 colours: the bar has no fill, like Gitunia: the accent as bold key and the muted colour as label on the terminal ground, #691), two spaces between chips, right-aligned, within the keymap rules of `ux.md`, "Hints". When the width is short, chips drop from the right end towards the left (the global `? help  : commands  q back` are dropped last and never partly). In the other modes the same bar shows that mode's hints (`Tab/Shift-Tab field  Ctrl-s save  Esc cancel`).
- Whole-line fallbacks: 16-colour draws the bar unfilled (page ground, muted text, bold accent keys; #691); no colour: the bar is reversed.

## 6. Colour and glyph tiers (all sections)

| Element | 24-bit | 16-colour | No colour (`NO_COLOR`) | ASCII glyphs (classic consoles; combinable with any colour tier) |
|---|---|---|---|---|
| Focused box | accent, bold | bright cyan (dark) or blue (light), bold | bold | same as the colour tier |
| Quiet box | `border` role | bright black / gray | plain | `+ - \|` |
| Focused chip | accent fill, chip text | cyan/blue fill, black text, bold | reversed, bold | plain `- text -` in an edge, bracketed only in the bars (section 10) |
| Dim chip | muted on page | bright black on default | plain | plain, muted |
| Selected row | `selection` tint | white on blue | reversed + bold | reversed + bold |
| Visual range row | `selection` tint moved towards the accent, bold, own colours kept | reverse video (black on gray; white on black on a light theme), bold | reversed, bold, `+` in the second cell (same reversal as the selected row, the `+` and the underline on the cursor row tell them apart) | `+` marker |
| Bars | `barBackground` | unfilled (page ground), muted text, hint keys bold accent | reversed | unchanged |
| Overlay box | accent frame, the theme's own page colour as fill | bright cyan frame, default background | bold frame | `+ - \|` frame |
| View behind an overlay | muted and darker (the page background moved 60 percent towards black, 15 percent on a light theme, the scrim; foreground blended about 30 percent towards the scrim, lowered until the muted text keeps contrast 3.0; cells with a fill of their own, such as the selected row, chips and the bars at 24 bits, keep it; a form or editor box under a dialog is part of this view and is scrimmed like the list, #1031) | faint (SGR 2) on terminals that are not classic consoles, else bright black | unchanged | unchanged |
| Terminal background (`:set transparent on`, #566) | page roles (text, dividers, cards) take the default background (SGR 49); fills (selection, range, chips; the bars at 24 bits) and the overlay box stay painted | the same: page roles take the default background instead of black or white | unchanged (already the terminal's) | same as the colour tier |
| Field label, section title | `FieldLabel`, `Heading`: accent (not teal: it reads as green next to the `INSERT` badge) | bright cyan / blue | plain, heading bold | same |
| Group header inside Help (#1149) | `GroupHeading`: the second accent (`remote`), bold, so it does not read as a key | bright magenta or magenta, bold | bold underlined | same as the colour tier |
| Label chip | `LabelChip0..4`: chip text on one of the theme's accent colours (accent, good, remote, warn, info), picked by a stable hash of the label text (`LabelChips`) | the same fills at 16 colours | reversed, underlined, bold (no brackets: the fill, or reverse plus underline without colour, marks the chip; one padding cell each side). **Rounded caps (#869, `ChipCaps`):** the two padding cells become Powerline half circles U+E0B6 and U+E0B4 (`LabelCap0..4`: the chip's fill colour as text on the surrounding background, which the neighbouring span's ground gives, so it also meets a selected or dimmed row), same width. A post pass over the finished frame, so cards, the Details pane and the create form all get them. Only on a Unicode terminal with colours and `labels.caps` on (default; off or any other tier keeps the padded chip). Reusable for other chips by listing the chip role in `ChipCaps.CapRole`; the person chips of #871 reuse the label chip roles, so they are already listed. Rule of Gitunia's `labelCaps` (U+E0B6, U+E0B4). | no brackets, #745 |
| Initials chip (assignee, reporter, relation row, form person, listed sub-task row next to its status #911; #871) | `PersonChips.For(name)` picks one of the five `LabelChip0..4` fills (accent, good, remote, warn, info) by the same stable hash as labels, keyed by the display name so one person is one colour in every view (five fills, so two people on one board can share one); text is one space, the initials, one space (no brackets), rounded with `ChipCaps` like a label chip; contrast per fill is the label chips' (tested on every theme) | the same fills at 16 colours | reversed, underlined, bold like a label chip | `labels.caps` off or another tier: padded chip, same width as the old `[JD]` |
| `--` chip (unassigned) | `UnassignedChip`: muted text on the page, no fill (the outline is the renderer's brackets) | muted | plain | same |
| Filled value block | `ValueBlock`: text on the page moved halfway towards the selection tint (quieter than the selection) | no fill (page ground) | plain | same |
| Typed text and caret (every text surface: prompts, filters, form fields, in-place Summary and Description, profile form, comment editor; #996, #1033, #1168) | typed text is `Body` (`CaretText.TypedRole`), on the plain page: no field fill, no underline; the caret is the terminal's own cursor as a thin blinking bar (as in Gitunia), placed before the character at the caret; no cell is painted (`EditCaret` only marks the cell). No cursor outside editing: the accent frame of the focused field and the mode badge show where the keys go | the same | the same | the same |
| Selection accent bar | `SelectionBar`: bold accent on the page, the left-half-block glyph beside the selection tint | bright cyan / blue | bold | bold |
| Priority, status dot, dropdown glyphs | `Glyphs.PriorityHigh/Medium/Low`: `▲ = ▼`, `StatusDot` `●`, `Dropdown` `▾` | same | same | `^ = v`, `*`, `v` |
| Confirm frame | `bad` for a write Jira cannot undo (delete, start or complete a sprint, type change, sub-task conversion) and a removed profile, `warn` for a discard, quit, profile switch, unlink and a multi-issue move or rank; the one warning line "Jira cannot undo this." exists only in a red frame and is `Error` | red / yellow | bold | as above |
| Editable value (a Details or form value that opens an editor, not yet being edited) | `Editable`: the body text colour | normal text | underlined | field label bold, value underlined, read-only value plain |
| Empty value | the shared words `Unassigned` (people) and `None` (everything else), `Muted`; never drawn as typed text | muted | plain | same |

Contrast: chip text on the accent fill, text on the bar background, the quiet border (3.0) and the dimmed view (muted text on the page, 3.0 as a floor so the view stays readable) are covered by the existing role contrast tests plus the roles added by #707 (key, field label, label chips, initials, `--`, value block, selection bar), all tested in every built-in theme at 24 bits, 16 colours and the high-contrast 7:1 floor.

## 7. Overlays (#526)

Every overlay is one component, `OverlayBox`, with the same look; palette, help, confirm, forms, pickers and the profile screens differ in content only.

- **Placement.** A floating box centred horizontally; vertically centred, except the palette and the pickers, which are anchored 2 rows below the top of the body so their height does not jump while filtering (they keep the height of the unfiltered list, up to their limit).
- **Over a visible view.** Only the box's cells are drawn; the rest of the screen keeps the view, but muted (table in section 6). It is never erased: today rows are blanked left and right of the box. The tab row and status bar stay (the status bar shows the overlay's mode and hints).
- **Frame.** Rounded accent frame, bold; the title is the filled accent chip in the top edge (left aligned, one `─` in). The interior has the **surface** background: the theme's own page colour (or the optional `overlayBackground` of the theme file), so the box shows the palette as published and the dimmed view around it is the same hue only darker, never a second gray (#559; the first version filled the box with a tint of `selection`, which read as a gray step on the page, contrast against the scrim at least 1.15:1 is tested); in the no-colour tier the frame is bold and the box cells are cleared, nothing else changes.
- **Size limits.** Width: content width plus 4, at most 100 columns (the form 90 and more for a long label, the comment editor 80, the source picker 76, #562) and at least 30 where the terminal is 34 columns or wider, never more than the terminal width minus 4. Height: content plus 2, at most the body height minus 2, at most 18 for the palette and pickers. The box shrinks to content (a confirm is as wide as its longest line up to 64). Long content scrolls inside the box with a `▲`/`▼` marker (ASCII `^`/`v`) in the right padding column.
- **Too small.** Below 34 columns or 8 rows the overlay is drawn without a frame filling the body (title as the first line, hints on the status bar), as the repository picker of Gitunia does; below 12 columns it shows only the title.
- **Mouse.** The area outside the box is the **Backdrop**: a click on it closes the overlay as `Esc` does (confirm: cancels like `n`, as today; any form or editor with typed text asks first, as `Esc` does; the tab row and the status bar are not Backdrop, a click there works as always, and the overlay closes first only for a tab click). Clicks inside the box that hit no row do nothing. Rows and chips inside are mouse targets as today (`ux-mouse.md`); the Backdrop target replaces the "click outside" rules listed per overlay there (#526 updates them).
- **Footer.** The last interior row is a hint line of dim chips (`Up/Down move   Enter run   Esc close`; typed `HintChip` values through `DialogFooter`, the words from `HintLabels`, three spaces between chips), separated from the rows by a `─` rule across the box; the status line shows only the keys the box does not draw (#1164).
- **Selected row** in lists: the focus tint, the same on every screen (list, board, backlog, Settings, forms, jump, source picker, palette, menus, Help menu), no `>` mark; the prompt `> ` of the jump and source picker input line is an input prompt, not a cursor, and stays (#772).

**Hint popups and Help (#647, #648; Gitunia roles).** In the which-key popup, the actions menu (`<space>a`) and the right-click menu the key is the `Key` role (bold accent since #707, no longer `warn`; Gitunia's `StatusKey`), the label body text. Rows are grouped under header rows in the `Heading` role (bold accent, Gitunia's `SectionTitle`): the which-key popup headers (only from five rows, #1118) are the `HintGroups` headings (`Workflow`, `People`, `Create`, ...) or the action id prefixes (`Rank`), then `Other` for lone actions and `More` for the `+noun (n)` groups, with a blank row before each header but the first and no header at all when only one part exists; the context menu and actions menu put a header wherever the prefix changes once it has six or more items, with the same blank row before each header but the first. A which-key popup taller than the body drops the blank rows and flows the rows into columns (each as wide as its longest row, three spaces apart, filled top to bottom, #658); only when the columns exceed the body width does it drop the headers and replace the rows that still do not fit by one muted `… n more` row (ASCII `. n more`); the right-click and actions menus keep their headers and scroll. In Help the group headers are `GroupHeading` (#1149), not `Heading`; the focused sidebar entry is the `Selected` role (#772; no `> ` mark), the others muted.

Mockups below show the box on a few rows of the muted view.

### Command palette (`:`; #527)

```
 1 JQL project = GCM   +                                     <space>g jump
╭─ project = GCM ─ 24 issues ──────────────────────────────────────────────────╮
│ GCM-8   E Seed: Onboarding flow                         Backlog              │
│ GCM-9  ╭─ Commands ───────────────────────────────────────── 12/87 ─╮        │
│ GCM-10 │ : rank_                                                    │        │
│ GCM-11 ├────────────────────────────────────────────────────────────┤        │
│ GCM-12 │ Issue                                                      │        │
│ GCM-13 │ > Rank up                                            Alt-k │        │
│ GCM-14 │   Rank down                                          Alt-j │        │
│ GCM-15 │ Backlog                                                    │        │
│ GCM-16 │   Rank to top                                              │        │
│ GCM-17 ├────────────────────────────────────────────────────────────┤        │
│ GCM-18 │ Up/Down move   Enter run   Esc close                        │        │
│ GCM-19 ╰────────────────────────────────────────────────────────────╯        │
╰──────────────────────────────────────────────────────────────────────────────╯
 COMMAND :rank
```

- Title chip `Commands`; right-hand dim chip `shown/total` in the top edge. Query line directly under it: the prompt `:` in the accent colour, the typed text, a caret. A rule below the query line.
- Rows are grouped; each group has a **subheader** line (the group name, accent, bold, not selectable, not counted; shown only while the filter matches rows of the group). A row: title (plain), then the main key right-aligned in the muted accent (`<space>im`), nothing when unbound. Disabled actions (not applicable to the current view) are muted and skipped by selection. A title that does not fit is truncated with `…`, never the key.
- The selected row is the tint; `Enter` runs it. A typed command line (`:jql ...`, `:board GEN`) shows its usage line as the single row, and `Enter` runs the command (unchanged behaviour, `ux.md` "Command palette").
- No match: one muted row `No command matches "rank"`.

### Help (`?`)

```
╭─ Help ────────────────────────────────────────────────────────── / filter ───╮
│ > List        │  j/↓        Move down                                │
│   Global      │  k/↑        Move up                                          │
│   All actions │  gg         Go to the top  (Home)                            │
│   Commands    │  <space>a   Open the actions menu of the selected issue      │
│               │  <space>ie  Edit the issue title in place (opens the detail  │
│               │             from a list or board)                            │
│               │  <space>o   Open the issue in the browser                    │
│ ──────────────┴────────────────────────────────────────────────────────────  │
│ j/k/↓/↑ move  / filter  J/K scroll  Ctrl-j/k/↓/↑ section  Esc close          │
╰──────────────────────────────────────────────────────────────────────────────╯
```

Inside the box the page menu and the page text are two panes split by one plain `│` junction (`┴` in the footer rule). The active page is the tint row (accent text, bold); the keys column is the accent role and a group header the `GroupHeading` role (second accent, `remote`, bold; `ux.md`, "Help"). Everything else as in the general rules; sized up to 96 columns.

### Confirm

```
          ╭─ Delete GCM-8 ───────────────────────────────────────╮
          │ Delete GCM-8 (Fix the login)? It has no sub-tasks.   │
          │                                                      │
          │ Jira cannot undo this.                               │
          │                                                      │
          │  y  Delete issue      n  Cancel                      │
          ╰──────────────────────────────────────────────────────╯
```

The frame and chip use the `bad` role for a write Jira cannot undo (delete, type change, sub-task conversion, complete and start a sprint) and a removed profile, and `warn` for the rest (a discard, quit, a profile switch, remove a link, moving or ranking several issues); the chip names the action and its target, the body says exactly what will change, and a red dialog adds the one line `Jira cannot undo this.` (`ConfirmWording`; a question never writes its own claim about undo, `CLAUDE.md`). Answers are two chips on one line (`y`/`n` keys bold, label plain; the default `n` has no tint, `y` never does), both clickable. Wider than 64 columns the text wraps.

### Field form (edit, assign, labels, comment editor, link form) and suggestions

```
      ╭─ Edit GEN-1 · Labels ───────────────────────────────────────╮
      │ ╭─ Labels ────────────────────────────────────────────────╮ │
      │ │ urgent_                                                 │ │
      │ ╰─────────────────────────────────────────────────────────╯ │
      │   > urgent (new)                                            │
      │     geeratya-seed                                           │
      ├─────────────────────────────────────────────────────────────┤
      │ Up/Down move  Enter choose  Esc close                    │
      ╰─────────────────────────────────────────────────────────────╯
```

**Form fields (#651; the multi-field edit form is gone, #762).** Every field of a form is a labelled box: the label sits in the top edge (`╭─ Summary * ──╮`; `FieldLabels` puts the one required mark, ` *`, directly after the label, in every presentation), the value rows inside the walls, the validation error (a `bad` line) under the box. The frame is `FieldBox`, the rounded border of the detail's panes and of the create form's Summary and Description boxes (`ui-consistency.md`, component 3, #1034), so the same box is the same cells in every place. An open picker is a second box under it, titled with the field name (input line, quick rows, results; #1027). The focused box has the focus border and a filled label chip, so focus also shows without colour; other boxes have the plain border; a read-only field is a plain box with `(not editable here)` in the label and the browser link as value. No label or box title carries the state of the form: `[navigate]` is in the status line only, `[editing]` nowhere (owner-visible decision of #1034, P1). Each field costs two rows more than its value (the box edges), so the form scrolls to keep the focused box in view, with the same `▲`/`▼` scroll marker as every list; label and value text that does not fit ends in `…`. The ASCII tier maps the border to `+-|` like every frame.

Single-field forms (labels, priority, assign, link, transition pickers) use the same box. An open picker is a titled box under the field's box (#1027, the one look of `ui-consistency.md`, component 3); the selection is the tint. `Tab`/`Shift-Tab` move the focus (accent box follows). The comment editor is the same box with a taller input pane (at most body height minus 6).

### Pickers (source picker `Ctrl-t`, jump `<space>g`, status, assignee, sprint)

```
  ╭─ Open a view ──────────────────────────────────────────── 12 ──╮
  │ > _                                                            │
  │ ────────────────────────────────────────────────────────────── │
  │ Boards                                                         │
  │ > Board   GCM board (kanban, GCM)                              │
  │   Backlog GCM board (kanban, GCM)                              │
  │ Filters                                                        │
  │   Filter  Filter for GCM board (Test User 1)                   │
  │ Recent                                                         │
  │   Recent  project = GCM                                        │
  │ ────────────────────────────────────────────────────────────── │
  │ Up/Down move  Enter open in a new tab  Esc close               │
  ╰────────────────────────────────────────────────────────────────╯
```

Same anatomy as the palette: query line, subheaders (`Boards`, `Filters`, `Recent`), rows with a kind column in the muted role, tint selection, footer hints, count chip.

### Profile manager and profile form (#528)

The manager is a full-body screen, not an overlay (it is also the first-run screen when there is no profile): a frame with two panes, the list and the details of the highlighted profile.

```
 Profiles                                                      <space>g jump
╭─ Profiles 2 ───────────────────┬─ Details ───────────────────────────────────╮
│ ● work       me@acme.com       │ Site     https://acme.atlassian.net         │
│ > personal   me@home.net       │ Account  me@home.net                        │
│                                │ Token    OS secret store (stored)           │
│                                │ Status   Connected as Me (checked 2 min ago)│
│ Add   Edit                     │                                             │
│ Up/Down move   Esc close       │                                             │
╰────────────────────────────────┴─────────────────────────────────────────────╯
 NORMAL  Active: work       Enter switch  Ctrl-a add  Ctrl-e edit  Ctrl-x remove
```

`●` (ASCII `*`) marks the active profile, in the `good` role. The tab row shows a single `Profiles` chip while the screen is open (it is not a tab of the active site; it can be opened without a connection). The details pane never shows a token, only its source (`OS secret store`, `env GEERATYA_TOKEN`, `not set`). Keys are proposed here; #528 settled them (see the end of this section). Remove asks (confirm box above: `Remove profile "personal"? Deletes the entry and its stored token. Jira data is untouched.`).

The add and edit form is one overlay with labelled fields (a form box as above, size 56 to 72 columns):

```
        ╭─ Edit profile · personal ────────────────────────────────╮
        │ ╭─ Profile name * ─────────────────────────────────────╮ │
        │ │ personal                                             │ │
        │ ╰──────────────────────────────────────────────────────╯ │
        │ ╭─ Site URL * ─────────────────────────────────────────╮ │
        │ │ https://home.atlassian.net                           │ │
        │ ╰──────────────────────────────────────────────────────╯ │
        │ ╭─ Account email * ────────────────────────────────────╮ │
        │ │ me@home.net                                          │ │
        │ ╰──────────────────────────────────────────────────────╯ │
        │ ╭─ API token (hidden) ──────────────────────── stored ─╮ │
        │ │ kept (type or paste to replace)                      │ │
        │ ╰──────────────────────────────────────────────────────╯ │
        │ Ctrl-v/Ctrl-Shift-v paste token                          │
        │ Test connection   Save   Cancel                          │
        │ Tab/Shift-Tab field   Ctrl-s save   Esc stop editing     │
        ╰──────────────────────────────────────────────────────────╯
```

Each field is a box with its label on the top edge (`FieldBox`, as in the other field forms); the focused one has the caret; validation (URL shape, email shape) is a `bad` note under the fields while typing; the buttons are chips (the focused one filled accent) and are mouse targets; the result line is `good` or `bad` with a word (`Connected`, `Failed: 401`). Editing never shows an existing token; "kept" means the stored one stays unless the field is typed in.

## 8. Differences from Gitunia, and why

| Gitunia | Geeratya | Why |
|---|---|---|
| Fixed pane set (sidebar, history, detail, diff) | Panes per screen: columns, sections, sprints | Jira screens differ per view; the grid is the same |
| Sidebar chip shows the repository name | Tab chip names the source; count in the status bar | Several sources per site, no repository |
| Overlay is erased background with a frame in some places | Overlay always over a muted visible view, one component | Owner intent: see the view behind; fewer variants |
| Mode badge only in the status bar | Same, plus overlays keep the badge | Same |
| Pane resize keys, drag | None | Layouts are content-driven; no resize keys are in the keymap |
| Branch and commit colours, graph lanes | Issue-type and status-category colours | Must not look like a Git client |
| Theme roles for the graph | Roles unchanged; new roles `surface`, `dim view` derived, not themed by file | Existing theme files keep working |
| Repository picker overlay | Source picker and profile manager | Jira nouns |

## 9. What the render shows today (gap list)

The per-screen delivery record of this section is in [history/ux.md](history/ux.md).

## 10. Reconciliation with the other parts, and what stays open

The look changes how screens are drawn, not what they do. Where this part and an older paragraph differ, this part wins for drawing and the older part for behaviour:

- **`ux-screens.md`**: the board's title line, the tab bar rows and the "Detail" box layout are replaced by sections 2 and 5 here (the paragraphs are updated by #524 and #527 when they land); cards, column widths, scroll and cursor rules stay as written there (see section 2). The detail is one document with one cursor.
- **Pane keys**: there are none beyond the existing ones (`h`/`l`, `] ]`, `[ [`). `ux.md` "Not adopted from Gitunia" ("pane focus keys, no panes to resize") stays true: no resize keys, no direct pane-focus keys. "Focus model" stays: one focus place, the overlay or the body; the focused pane inside the body is a drawing detail of the cursor.
- **Profile manager and form (#528).** Settled by #528: the keys (no bare letters, `ux-keymap.md` rule; `Ctrl-x` remove, `Enter` and click switch stay, `Ctrl-a` add, `Ctrl-e` edit, `Alt-t` test), a Name field (kept, editable, unique), and no token source row in the form (see the section above). The two-pane screen and its status line (only what is already known for the active profile) were delivered by #535, which also made the manager the first screen when there is no profile.
- **Mouse** (`ux-mouse.md`): new targets are listed here and added there by the implementing issue: Backdrop (#526, replaces the per-overlay "click outside" lines), tab close `x`, middle-click close and the `+N` overflow chip (#527).
- **Network banner and stale row, issue-stack breadcrumb, which-key popup** (not placed above): the banner stays one row directly under the tab row (it shifts the frame down by one row); the breadcrumb (`GCM board › GCM-12`) goes to the status bar left in the detail, before the ruler; the which-key popup is an `OverlayBox` anchored at the bottom right without a Backdrop (it closes on any key as today). #525 and #527 may refine these.
- **Mode badges**: `MESSAGES` (the messages overlay) uses the `info` role like `HELP`.
- **Destructive vs warn confirm frame**: `bad` for the destructive list in `CLAUDE.md` (delete, bulk edits, many-issue assignee or sprint changes); `warn` otherwise. A plain transition has no confirm (#1120).
- **Palette**: the mockup shows an advanced command; by default the list holds the everyday level only (`ux-keymap.md` rule 4).
- **ASCII tier**: a quiet pane edge is `+--- To Do 5 ---+`: the chip text sits in a plain `- text -` edge; the filled accent chip is the same with bold or reversed text (`NO_COLOR`), and the glyph tier brackets chips only in the status and tab bars (` [1 Board GCM] `), never in a frame edge, so edges stay unambiguous.
