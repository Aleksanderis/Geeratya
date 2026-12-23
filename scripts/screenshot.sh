#!/usr/bin/env bash
# Screenshots of the real binary for pull requests (skill: screenshots).
#   scripts/screenshot.sh render --binary <geeratya> [--out <dir>] [--scenarios a,b]
#   scripts/screenshot.sh publish --pr <n> [--out <dir>]
#   scripts/screenshot.sh clean
# render: starts tools/FakeJira (never a real site), runs the binary in a private tmux server with private XDG
#   directories, captures the pane with colours, converts it with tools/AnsiToSvg and rsvg-convert to <dir>/<name>.png.
# publish: pushes every PNG in <dir> to pr-<n>/<short sha>/ on main of the separate screenshots repository
#   (default <owner>/<repo>-screenshots, override with GEERATYA_SCREENSHOTS_REPO=owner/name) and prints markdown.
# clean: removes pr-<n> directories whose PR is merged or closed.
# Exit codes: 2 bad arguments, 3 missing tool (named on stderr), 4 screenshots repository cannot be cloned.
# Linux only for now (GNU date, tmux, rsvg-convert); macOS and Windows are unsupported and fail at the date check.
set -euo pipefail

root=$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)
default_out=${TMPDIR:-/tmp}/geeratya-screenshots
timeout_ms=${TIMEOUT_MS:-5000}

# Scenario table: name;columns;rows;theme;keys;wait-for. Keys are sent to tmux one by one (`|` sends Enter, `~` Ctrl-s, `!` Esc);
# wait-for is text that must be on screen after the keys before the frame is captured (before them the "Connected" banner or the board picker is awaited, because the profile line is cut off at 100 columns or fewer),
# because data loads asynchronously and the settle check alone only compares two captures 0.15 s apart.
# Scenarios named detail-relations-*, comment-recorded-* and detail-epic-* run against a second fake on the recorded fixtures (no --issues), because only
# those carry sub-tasks, links, attachments and epic children; `:jql key = KEY` opens one recorded issue there.
# demo-* scenarios run against a fake started with --demo (the demo board is the one with query swimlanes).
# sprint-no-active runs against a third fake started with --no-active-sprint (the generated Scrum board without an active sprint).
# In keys, `}` sends Alt-j and `{` sends Alt-k (rank down and up), `^` sends Alt-m (mark), `<` sends Left (the prompt
# caret), `>` sends Ctrl-j (focus the pane below) and `]` sends Ctrl-l (focus the pane to the right, the Details sidebar), `\\` sends Tab, `[` sends Shift-Left and `_` Ctrl-Shift-Left (select text in an editor).
# Add a row per new screen.
profile_ready="Connected|Open a view"
all_scenarios=(
  "default;120;36;dark;;Connected as"
  "help;120;36;dark;?;Help"
  "help-list;120;36;dark;:jql project = GCM|?;Help"
  "actions-menu;120;36;dark;:jql project = GCM| a;Actions"
  "whichkey;120;36;dark;:jql project = GCM| ;<space>"
  "search;120;36;dark;/;Search issues"
  "search-edit;120;36;dark;:jql project = GCM|/;Edit search"
  "help-kanban;120;36;dark;:board GCM|?;Help"
  "whichkey-kanban;120;36;dark;:board GCM| ;<space>"
  "whichkey-issue;120;36;dark;:board GCM| ;<space>i"
  "narrow;64;30;dark;;Connected"
  "light;120;36;light;;Connected as"
  "list;120;36;dark;:jql project = GCM|;issues"
  "list-narrow;64;24;dark;:jql project = GCM|jjjj;issues"
  "list-flash;120;36;dark;:jql project = GCM| jea;issues"
  "tabs-same;120;36;dark;:jql project = GCM|:jql project = GCM|:jql project = GCM|:tab rename Release 12|;Release 12"
  "list-sprint;160;36;dark;:board GEN|:layout list|;Sprint"
  "sprint-switcher;120;36;dark;:board GEN| sv;Generated Sprint"
  "sprint-columns;120;36;dark;:board GEN| sv|;Generated issue"
  # sprint-subtasks: the sub-task counter on the cards (generated sub-task stubs), then one card expanded with z a
  "sprint-subtasks;120;36;dark;:board GEN| sv|;▸1/3"
  # h moves from the Unmapped column (where the cursor starts) to a card with sub-tasks
  "sprint-subtasks-expanded;120;36;dark;:board GEN| sv|hza;Generated sub-task"
  # wide enough for the status chip and the assignee chip to fit beside the type word (#911); the person arrives after
  # the one parent = KEY search, so the capture waits for a chip
  "sprint-subtasks-assignee;180;36;dark;:board GEN| sv|hza;[--]"
  # sprint-points reuses the columns view and waits for a card estimate
  "sprint-points;120;36;dark;:board GEN| sv|;p [--]"
  "sprint-no-active;120;36;dark;:board GEN|;No open sprint on this board."
  "sprint-goal;120;36;dark;:board GEN| sv| sg;Sprint goal"
  # done-cutoff*: the recorded Kanban board 4 (the fake serves the recorded gateway chain: Jira says 14 days); the picker
  # opens the palette on the Done cutoff rows
  "done-cutoff;120;36;dark;:board GCM|;Done (14d)"
  "done-cutoff-picker;120;36;dark;:board GCM| vd;2 weeks, from Jira)"
  "list-selection;120;36;dark;:jql project = GCM|^^jvjj;2 selected"
  "jql-history;120;36;dark;:jql project = GCM|:jql|;Recent"
  "palette;120;36;dark;:jql project = GCM|:;Commands"
  "palette-filtered;80;24;dark;:jql project = GCM|:rank;Rank"
  "palette-caret;100;24;dark;:jql project = GCM|:rank<<;Rank"
  "palette-run;120;36;dark;:jql project = GCM|:hide help|;Help"
  "profile-list;120;36;dark;:profile|;Details"
  "settings;120;36;dark;:settings|;Settings"
  "detail;120;36;dark;:jql project = GEN|jjjj|;moves via"
  "detail-formatting;120;36;dark;:jql project = GEN|jjjj|> z;Struck"
  "detail-narrow;64;24;dark;:jql project = GEN|jjjj|;Description"
  "detail-dropdown-narrow;80;30;dark;:jql project = GEN|jjjj:priority|;Highest"
  "detail-panes;120;36;dark;:jql project = GEN|jjjj|>;more lines"
  "detail-overlay;160;36;dark;:jql project = GEN|jjjj|;moves via"
  "detail-section;120;36;dark;:jql project = GEN|jjjj|>>>>jj;Generated comment 119"
  "detail-comments;120;36;dark;:jql project = GEN|jjjj|>>>>j;oldest first"
  "detail-comments-thread;120;36;dark;:jql project = GEN||>>>>j;oldest first"
  "detail-comment-reply;120;36;dark;:jql project = GEN||>>>>jj mr;Reply to"
  "detail-comments-newest;120;36;dark;:jql project = GEN|jjjj|>>>> mo;newest first"
  # detail-zoom: Ctrl-j to the Description pane, <space>z zooms it; detail-comments-zoom: the same on the Comments pane
  "detail-zoom;120;36;dark;:jql project = GEN|jjjj|> z;zoomed"
  "detail-comments-zoom;120;36;dark;:jql project = GEN|jjjj|>>>> z;Comments"
  "detail-field;120;36;dark;:jql project = GEN|jjjj|]jj;moves via"
  # detail-dropdown: the Details sidebar has the focus (Ctrl-l), j moves to Priority, Enter opens its dropdown
  "detail-dropdown;120;36;dark;:jql project = GEN|jjjj|]j|;Highest"
  # detail-edit-summary: <space>ie on a list row opens the detail with the title pane in the edit state;
  # detail-edit-description-zoom: Ctrl-j (>) to Description, <space>z zooms it, Enter (|) starts the large editor
  "detail-edit-summary;120;36;dark;:jql project = GEN|jjjj| ie;editing"
  "detail-edit-description-zoom;120;36;dark;:jql project = GEN|jjjj|> z|;editing"
  # editor-select: Shift-Left and Ctrl-Shift-Left select text in the comment editor
  "detail-edit-summary-select;120;36;dark;:jql project = GEN|jjjj| ie_[[;editing"
  # form-create-select: the create form's Description (Tab from the Summary) with a word and two characters selected
  "form-create-select;120;36;dark;:jql key = GTM-11| ic|Fix login redirect\\First line|Second line here_[[;Second line"
  "comment-editor-select;120;36;dark;:jql project = GEN|jjjj| maLooks good to me|Second line, with wide 日本語_[[;Second line"
  "comment-editor;120;36;dark;:jql project = GEN|jjjj| maLooks good to me|Second line, with wide 日本語;Second line"
  "comment-editor-mention;120;36;dark;:jql project = GEN|jjjj| maThanks @test;Tab/Enter choose"
  "comment-editor-issue;120;36;dark;:jql project = GEN|jjjj| maSee #GEN;Tab/Enter choose"
  # comment-delete: three pane jumps (Ctrl-j each) put the cursor on a comment
  "comment-delete;120;36;dark;:jql project = GEN|jjjj|>>>>>> md;Jira cannot undo"
  "comment-recorded-saved;120;36;dark;:jql key = GTM-11|| maLooks good to me~;Added a comment to"
  "comment-recorded-edit;120;36;dark;:jql key = GTM-11||>>>>>>>>>>>> me;Editing a comment"
  "detail-relations-gtm;120;36;dark;:jql key = GTM-11||>>>>;Remote"
  "detail-relations-gcm;120;36;dark;:jql key = GCM-10||>>>>;Remote"
  "detail-relations-gtm-epic;120;36;dark;:jql key = GTM-9||;Child issues"
  "detail-relations-gcm-epic;120;36;dark;:jql key = GCM-8||;Child issues"
  # the cursor on a child row of the epic popup: the row menu marker at the right edge (#1171)
  "detail-relations-gtm-epic-child;120;36;dark;:jql key = GTM-9||>>;Child issues"
  # the cursor on an assigned sub-task row: the person chip stays a chip (#1171)
  "detail-subtask-focus;120;36;dark;:jql project = GEN|jjjj|>>;Generated sub-task"
  # detail-epic-edit: Enter on the Epic row of a story opens the parent chooser under it (#784)
  "detail-epic-edit;120;36;dark;:jql key = GCM-10||]jjjjj|;Type to search"
  # detail-epic-suggest: the same chooser with GCM- typed, the rows show the issue type of each suggestion (#793, #794);
  # the fake answers the recorded epics for the epic-scoped picker search, the only parents a story accepts (#795)
  "detail-epic-suggest;120;36;dark;:jql key = GCM-10||]jjjjj|GCM-;[Epic]"
  "detail-relations-delete-confirm;120;36;dark;:jql key = GTM-9| id;Jira cannot undo"
  "detail-relations-create-type;120;36;dark;:jql key = GTM-11| ic;Choose the issue type"
  "detail-relations-create-subtask;120;36;dark;:jql key = GCM-10| iC|;Not editable here"
  # form-create-panes: the create form as panes in the wide overlay (type picked with Enter), then the narrow variant
  "form-create-panes;120;36;dark;:jql key = GTM-11| ic|;Not editable here"
  "form-create-panes-narrow;100;28;dark;:jql key = GTM-11| ic|;Create"
  # form-create-navigate: Esc, then j twice from Summary: past the Description to the first Details field (#1071)
  "form-create-navigate;120;36;dark;:jql key = GTM-11| ic|!jj;[navigate]"
  "link-form;120;36;dark;:jql key = GTM-11|| il;Link GTM-11"
  "link-unlink-confirm;120;36;dark;:jql key = GTM-11||>>>j iu;Jira cannot undo"
  "picker;120;36;dark;:tab new|;Open a view"
  "which-key;120;36;dark;:jql project = GCM| ;+issue"
  "which-key-columns;160;24;dark;:jql project = GCM| ;+issue"
  "jump;120;36;dark;:jql project = GEN| ggen-1;Jump to an issue"
  "profile-add;120;36;dark;:profile add|work\https://example.atlassian.net\me@example.com\hidden-token;Add profile"
  "profile-edit;120;36;dark;:profile edit|;Edit profile"
  "form;120;36;dark;:jql project = GEN|:labels|urgent;Edit GEN-"
  "form-narrow;64;24;dark;:jql project = GEN|:labels|urgent;Edit GEN-"
  "form-suggest;120;36;dark;:jql project = GEN|:labels|geer;geeratya-seed"
  "form-choice;120;36;dark;:jql project = GEN|:priority|h;Edit GEN-"
  "form-edit;120;36;dark;:jql project = GEN|:labels|;Edit GEN-"
  "assign;120;36;dark;:jql project = GEN| iatest;Test User 1"
  "assign-quick;120;36;dark;:jql project = GEN| ia;Me ("
  "status-picker;120;36;dark;:board GCM|j is;Change status of"
  "status-confirm;120;36;dark;:board GCM|j isDon|;Move GCM-"
  "status-moved;120;36;dark;:board GCM|j isIn P|;Moved GCM-"
  "board;120;36;dark;:board GCM|;In Progress 4"
  "board-lanes;120;36;dark;:board GCM| vs;1 lane ("
  "board-filter;120;36;dark;:board GCM| vf;Quick filter: Recently Updated"
  "board-lanes-stacked;120;36;dark;:board GCM| vs vs vl;Lanes stacked"
  "board-lanes-folded;120;36;dark;:board GCM| vs vs vlzc;Folded lane"
  "board-lanes-labels;120;36;dark;:board GCM| vs vs vs vl;Lanes stacked"
  "board-lanes-parent;120;36;dark;:board GCM| vs vs vs vs vl;No parent"
  "demo-lanes-queries;120;36;dark;:board Wayfinder board|:lanes queries| vl;Lanes stacked"
  "board-team;120;36;dark;:board GTM|l;In Progress"
  # board-team-subtasks: a sub-task the board returns as a card, folded under its parent (#1172), then unfolded with z a
  "board-team-subtasks;120;36;dark;:board GTM|j;▸0/1"
  "board-team-subtasks-open;120;36;dark;:board GTM|jza;▾0/1"
  "board-narrow;40;10;dark;:board GCM|l;To Do"
  "board-lanes;120;36;dark;:board GCM| vs;Swimlanes by assignee"
  "backlog;120;36;dark;:backlog GCM|;GCM"
  "filter;120;36;dark;:filter Filter for GCM|;GCM"
  "backlog-sprints;120;36;dark;:backlog GEN board|;Generated Sprint 3"
  "sprint-move;120;36;dark;:backlog GEN board| sm;Move to sprint"
  "backlog-sprints-collapsed;120;36;dark;:backlog GEN board|za]];Generated Sprint 3"
  "sprint-form-create;120;36;dark;:backlog GCS board| snSprint 4|Ship it|2026-12-01 09:00;Create sprint"
  "sprint-form-edit;120;36;dark;:backlog GCS board| se;Edit sprint"
  "sprint-created;120;36;dark;:backlog GCS board| snSprint 4~;Created sprint"
  "sprint-complete-form;120;36;dark;:backlog GCS board| sc;Open issues go to"
  "sprint-view-complete-form;120;36;dark;:board GEN| sv| sc;Open issues go to"
  "sprint-complete-confirm;120;36;dark;:backlog GCS board| sc~;Jira cannot undo"
  "rank-backlog;120;36;dark;:backlog GCM|};Ranked GCM-1"
  "rank-across-sections;120;36;dark;:backlog GEN board|]]^j^{;Jira cannot undo"
  "rank-board;120;36;dark;:board GCM|};Ranked"
  "rank-board-team;120;36;dark;:board GTM|};Ranked"
  "board-status-picker;120;36;dark;:board GCM| is;Status"
  "theme-latte;120;36;light;:board GCM|:theme catppuccin-latte|;Theme catppuccin-latte."
  "theme-high-contrast;120;36;dark;:board GCM|:theme high-contrast|;Theme high-contrast."
  "theme-gruvbox;120;36;dark;:board GCM|:theme gruvbox-dark-medium|;Theme gruvbox-dark-medium."
  "theme-help-mocha;120;36;dark;:board GCM|:theme catppuccin-mocha|?;Help"
  "theme-help-latte;120;36;light;:board GCM|:theme catppuccin-latte|?;Help"
  "theme-help-contrast;120;36;dark;:board GCM|:theme high-contrast|?;Help"
  "transparent-board;120;36;light;:board GCM|:set transparent on|;transparent on."
  "transparent-palette;120;36;light;:board GCM|:set transparent on|:;Command"
  "theme-list;120;36;dark;:theme|;Themes:"
  "tabs;120;36;dark;:jql project = GCM|:jql assignee = currentUser() order by key|;2 JQL assignee"
  "tab-list;120;36;dark;:jql project = GCM|:jql assignee = currentUser() order by key| T;Open tabs"
  # The discard questions of every editor (#1031); `!` sends Esc: the first leaves field editing, the next asks.
  "detail-relations-create-discard;120;36;dark;:jql key = GTM-11| ic|Hello!!;Nothing has been saved"
  "detail-edit-discard;120;36;dark;:jql project = GEN|jjjj| iex!;Nothing has been saved"
  "comment-discard;120;36;dark;:jql project = GEN|jjjj| maHello!;Nothing has been saved"
  "profile-discard;120;36;dark;:profile add|work!!;Discard the changes"
)

usage() {
  sed -n '2,12p' "${BASH_SOURCE[0]}" | sed 's/^# \{0,1\}//' >&2
  exit 2
}

if [ "$(uname -s)" != Linux ]; then
  echo "screenshot.sh: only Linux is supported" >&2
  exit 3
fi

need() {
  for tool in "$@"; do
    if ! command -v "$tool" > /dev/null; then
      echo "screenshot.sh: required tool not found: $tool" >&2
      exit 3
    fi
  done
}

now_ms() { echo $(($(date +%s%N) / 1000000)); }

# Prints the colour capture of the pane once two consecutive captures are equal and non-empty.
settled_capture() {
  local socket=$1 previous="" current start
  start=$(now_ms)
  while true; do
    current=$(tmux -L "$socket" capture-pane -t s -p -e 2> /dev/null || true)
    if [ "$current" = "$previous" ] && printf '%s' "$current" | grep -q '[^[:space:]]'; then
      printf '%s\n' "$current"
      return 0
    fi
    previous=$current
    if [ $(($(now_ms) - start)) -gt "$timeout_ms" ]; then
      echo "screenshot.sh: the frame did not settle within ${timeout_ms} ms" >&2
      return 1
    fi
    sleep 0.15
  done
}

# Waits until the pane shows the text (fixed string, or an extended regular expression with a third argument E; empty text: no wait); fails after the timeout.
wait_for_text() {
  local socket=$1 text=$2 start
  [ -n "$text" ] || return 0
  start=$(now_ms)
  while ! tmux -L "$socket" capture-pane -t s -p 2> /dev/null | grep "-q${3:-F}" -- "$text"; do
    if [ $(($(now_ms) - start)) -gt "$timeout_ms" ]; then
      echo "screenshot.sh: '$text' did not appear within ${timeout_ms} ms" >&2
      echo "--- screen at the timeout ---" >&2
      tmux -L "$socket" capture-pane -t s -p >&2 2> /dev/null || true
      return 1
    fi
    sleep 0.15
  done
}

# Writes the profiles file of the one active fake profile (site = the fake's loopback address) into the private
# configuration directory, so the binary connects to the fake and no real profile is read.
seed_fake_profile() {
  local config=$1 url=$2
  mkdir -p "$config/geeratya"
  printf '{"activeName":"fake","profiles":[{"name":"fake","siteUrl":"%s","email":"fake@example.com"}]}\n' "$url" \
    > "$config/geeratya/profiles.json"
}

capture_scenario() {
  local spec=$1 binary=$2 out=$3 work=$4 ansitosvg=$5
  local name columns rows theme keys waitfor socket key
  IFS=";" read -r name columns rows theme keys waitfor <<< "$spec"
  socket=geeratya-shot-$$-$name
  # Remembered tabs (#542) must not carry over from the previous scenario.
  rm -rf "$work/state" "$work/cache"
  mkdir -p "$work/state" "$work/cache"
  tmux -L "$socket" -f /dev/null new-session -d -s s -x "$columns" -y "$rows" \
    "env -u GEERATYA_LIVE_HOSTS COLORTERM=truecolor TERM=tmux-256color \
      GEERATYA_TOKEN=fake XDG_CONFIG_HOME=$work/config XDG_STATE_HOME=$work/state \
      XDG_CACHE_HOME=$work/cache '$binary'"
  sockets+=("$socket")
  wait_for_text "$socket" "$profile_ready" E
  settled_capture "$socket" > /dev/null
  # With no remembered tabs the board picker opens once the connection check succeeds (#542) and would take the
  # scenario's keys as filter text: close it first (it never shows within 3 s only on a site that fails to connect).
  if (timeout_ms=3000; wait_for_text "$socket" "Open a view" 2> /dev/null); then
    tmux -L "$socket" send-keys -t s Escape
    sleep 0.3
  fi
  for ((index = 0; index < ${#keys}; index++)); do
    key=${keys:index:1}
    if [ "$key" = "|" ]; then
      tmux -L "$socket" send-keys -t s Enter
    elif [ "$key" = "!" ]; then
      tmux -L "$socket" send-keys -t s Escape
    elif [ "$key" = "~" ]; then
      tmux -L "$socket" send-keys -t s C-s
    elif [ "$key" = "}" ]; then
      tmux -L "$socket" send-keys -t s M-j
    elif [ "$key" = "{" ]; then
      tmux -L "$socket" send-keys -t s M-k
    elif [ "$key" = "^" ]; then
      tmux -L "$socket" send-keys -t s M-m
    elif [ "$key" = "<" ]; then
      tmux -L "$socket" send-keys -t s Left
    elif [ "$key" = ">" ]; then
      tmux -L "$socket" send-keys -t s C-j
    elif [ "$key" = "]" ]; then
      tmux -L "$socket" send-keys -t s C-l
    elif [ "$key" = "\\" ]; then
      tmux -L "$socket" send-keys -t s Tab
    elif [ "$key" = "[" ]; then
      tmux -L "$socket" send-keys -t s S-Left
    elif [ "$key" = "_" ]; then
      tmux -L "$socket" send-keys -t s C-S-Left
    else
      tmux -L "$socket" send-keys -t s -l "$key"
    fi
    sleep 0.2
  done
  wait_for_text "$socket" "$waitfor"
  settled_capture "$socket" > "$work/$name.ansi"
  local cursor
  cursor=$(tmux -L "$socket" display-message -p -t s '#{cursor_flag} #{cursor_x} #{cursor_y} #{cursor_shape}')
  tmux -L "$socket" kill-server 2> /dev/null || true
  rm -f "$out/$name.png"
  dotnet "$ansitosvg/ansitosvg.dll" --cols "$columns" --rows "$rows" --theme "$theme" \
    < "$work/$name.ansi" > "$work/$name.svg"
  draw_bar_cursor "$work/$name.svg" "$cursor" "$theme"
  rsvg-convert "$work/$name.svg" -o "$out/$name.png"
  echo "wrote $out/$name.png"
}

# A capture holds no cursor, so the bar cursor of a typed field (tmux's cursor flag, place and shape) is drawn onto
# the image. The cell size is the one of tools/AnsiToSvg.
draw_bar_cursor() {
  local svg=$1 theme=$3 flag x y shape fill="#d0d0d0"
  read -r flag x y shape <<< "$2"
  [ "$flag" = 1 ] && [ "$shape" = bar ] || return 0
  if [ "$theme" = light ]; then fill="#303030"; fi
  sed -i "s|</svg>|<rect x=\"$((x * 10))\" y=\"$((y * 20))\" width=\"2\" height=\"20\" fill=\"$fill\"/></svg>|" "$svg"
}

render() {
  local binary="" out=$default_out wanted=""
  while [ $# -gt 0 ]; do
    case $1 in
      --binary) binary=${2:-}; shift 2 ;;
      --out) out=${2:-}; shift 2 ;;
      --scenarios) wanted=${2:-}; shift 2 ;;
      *) usage ;;
    esac
  done
  [ -n "$binary" ] || usage
  need tmux rsvg-convert dotnet
  if [ ! -x "$binary" ]; then echo "binary not found or not executable: $binary" >&2; exit 2; fi

  work=$(mktemp -d)
  fake_pid=""
  recorded_pid=""
  noactive_pid=""
  demo_pid=""
  sockets=()
  trap stop_render EXIT
  trap 'exit 130' INT; trap 'exit 143' TERM; trap 'exit 129' HUP # The EXIT trap runs on exit; bash skips it on a bare signal
  mkdir -p "$out" "$work/config" "$work/state" "$work/cache"

  dotnet build "$root/tools/AnsiToSvg" -c Release -o "$work/ansitosvg" -v q --nologo > "$work/build.log" 2>&1 \
    || { tail -20 "$work/build.log" >&2; exit 1; }
  dotnet build "$root/tools/FakeJira" -c Release -o "$work/fakejira" -v q --nologo >> "$work/build.log" 2>&1 \
    || { tail -20 "$work/build.log" >&2; exit 1; }

  # The deterministic dataset is the generated one; only the detail-relations scenarios use the scrubbed recorded fixtures.
  dotnet "$work/fakejira/fakejira.dll" --issues 40 --parent-pid $$ > "$work/fake.url" &
  fake_pid=$!
  for _ in $(seq 1 50); do [ -s "$work/fake.url" ] && break; sleep 0.1; done
  fake_url=$(head -n 1 "$work/fake.url")
  case $fake_url in http://127.0.0.1:* | http://localhost:*) ;; *) echo "unexpected fake Jira address" >&2; exit 1 ;; esac

  # The recorded dataset is scrubbed fixtures; only the relations scenarios use it.
  # Started only when a selected scenario needs it.
  if [ -z "$wanted" ] || [[ $wanted == *detail-relations-* || $wanted == *comment-recorded-* || $wanted == *detail-epic-* ]]; then
    dotnet "$work/fakejira/fakejira.dll" --parent-pid $$ > "$work/fake-recorded.url" &
    recorded_pid=$!
    for _ in $(seq 1 50); do [ -s "$work/fake-recorded.url" ] && break; sleep 0.1; done
    recorded_url=$(head -n 1 "$work/fake-recorded.url")
    case $recorded_url in http://127.0.0.1:* | http://localhost:*) ;; *) echo "unexpected fake Jira address" >&2; exit 1 ;; esac
  fi

  # The generated Scrum board without an active sprint; started only for the scenario that needs it.
  if [ -z "$wanted" ] || [[ $wanted == *sprint-no-active* ]]; then
    dotnet "$work/fakejira/fakejira.dll" --issues 40 --no-active-sprint --parent-pid $$ > "$work/fake-noactive.url" &
    noactive_pid=$!
    for _ in $(seq 1 50); do [ -s "$work/fake-noactive.url" ] && break; sleep 0.1; done
    noactive_url=$(head -n 1 "$work/fake-noactive.url")
    case $noactive_url in http://127.0.0.1:* | http://localhost:*) ;; *) echo "unexpected fake Jira address" >&2; exit 1 ;; esac
  fi

  # The demo dataset; started only for the scenarios that need it.
  if [ -z "$wanted" ] || [[ $wanted == *demo-* ]]; then
    dotnet "$work/fakejira/fakejira.dll" --demo --parent-pid $$ > "$work/fake-demo.url" &
    demo_pid=$!
    for _ in $(seq 1 50); do [ -s "$work/fake-demo.url" ] && break; sleep 0.1; done
    demo_url=$(head -n 1 "$work/fake-demo.url")
    case $demo_url in http://127.0.0.1:* | http://localhost:*) ;; *) echo "unexpected fake Jira address" >&2; exit 1 ;; esac
  fi

  local rendered=0
  for spec in "${all_scenarios[@]}"; do
    name=${spec%%;*}
    if [ -n "$wanted" ] && [[ ",$wanted," != *",$name,"* ]]; then continue; fi
    if [[ $name == detail-relations-* || $name == comment-recorded-* || $name == detail-epic-* ]]; then
      seed_fake_profile "$work/config" "$recorded_url"
    elif [[ $name == demo-* ]]; then
      seed_fake_profile "$work/config" "$demo_url"
    elif [[ $name == sprint-no-active ]]; then
      seed_fake_profile "$work/config" "$noactive_url"
    else
      seed_fake_profile "$work/config" "$fake_url"
    fi
    capture_scenario "$spec" "$binary" "$out" "$work" "$work/ansitosvg"
    rendered=$((rendered + 1))
  done
  if [ "$rendered" -eq 0 ]; then echo "no scenario matches '$wanted'" >&2; exit 2; fi
}

# Stops everything render started, also after a failure.
stop_render() {
  local socket
  for socket in "${sockets[@]}"; do tmux -L "$socket" kill-server 2> /dev/null || true; done
  if [ -n "$fake_pid" ]; then kill "$fake_pid" 2> /dev/null || true; fi
  if [ -n "$recorded_pid" ]; then kill "$recorded_pid" 2> /dev/null || true; fi
  if [ -n "${noactive_pid:-}" ]; then kill "$noactive_pid" 2> /dev/null || true; fi
  if [ -n "${demo_pid:-}" ]; then kill "$demo_pid" 2> /dev/null || true; fi
  rm -rf "$work"
}

screenshots_repo() {
  cd "$root"
  if [ -n "${GEERATYA_SCREENSHOTS_REPO:-}" ]; then echo "$GEERATYA_SCREENSHOTS_REPO"; return; fi
  echo "$(gh repo view --json nameWithOwner -q .nameWithOwner)-screenshots"
}

clone_repo() {
  local repo=$1 target=$2
  if ! gh repo clone "$repo" "$target" -- --quiet 2> /dev/null; then
    echo "screenshot.sh: cannot clone $repo (create it first; that is the owner's call)" >&2
    exit 4
  fi
}

commit_and_push() {
  local checkout=$1 message=$2 role=${GEERATYA_AGENT_ROLE:-implementer}
  git -C "$checkout" add -A
  if git -C "$checkout" diff --cached --quiet; then return 0; fi
  git -C "$checkout" -c "user.name=Claude ($role)" commit --quiet -m "$message" -m "Agent: $role"
  if ! git -C "$checkout" push --quiet origin HEAD:main 2> /dev/null; then
    git -C "$checkout" pull --quiet --rebase origin main
    git -C "$checkout" push --quiet origin HEAD:main
  fi
}

publish() {
  local pr="" out=$default_out
  while [ $# -gt 0 ]; do
    case $1 in
      --pr) pr=${2:-}; shift 2 ;;
      --out) out=${2:-}; shift 2 ;;
      *) usage ;;
    esac
  done
  [[ $pr =~ ^[0-9]+$ ]] || usage
  need gh git
  compgen -G "$out/*.png" > /dev/null || { echo "no PNG files in $out (run render first)" >&2; exit 2; }

  local repo sha directory commit file
  repo=$(screenshots_repo)
  sha=$(git -C "$root" rev-parse --short HEAD)
  checkout=$(mktemp -d) # Global on purpose: the EXIT trap reads it after the function returns
  trap 'rm -rf "$checkout"' EXIT
  clone_repo "$repo" "$checkout"
  directory=pr-$pr/$sha
  mkdir -p "$checkout/$directory"
  cp "$out"/*.png "$checkout/$directory/"
  commit_and_push "$checkout" "screenshots for PR #$pr @ $sha"
  commit=$(git -C "$checkout" rev-parse HEAD)
  for file in "$out"/*.png; do
    name=$(basename "$file" .png)
    echo "![$name](https://github.com/$repo/raw/$commit/$directory/$name.png)"
  done
}

clean() {
  need gh git
  local repo directory number state removed=0
  cd "$root"
  repo=$(screenshots_repo)
  checkout=$(mktemp -d) # Global on purpose: the EXIT trap reads it after the function returns
  trap 'rm -rf "$checkout"' EXIT
  clone_repo "$repo" "$checkout"
  for directory in "$checkout"/pr-*; do
    [ -d "$directory" ] || continue
    number=${directory##*/pr-}
    state=$(gh pr view "$number" --json state -q .state 2> /dev/null || echo UNKNOWN)
    if [ "$state" = MERGED ] || [ "$state" = CLOSED ]; then
      git -C "$checkout" rm -rq -- "pr-$number"
      removed=$((removed + 1))
    fi
  done
  commit_and_push "$checkout" "clean screenshots of finished PRs"
  echo "removed $removed finished PR directories"
}

[ $# -ge 1 ] || usage
command=$1
shift
case $command in
  render) render "$@" ;;
  publish) publish "$@" ;;
  clean) clean ;;
  *) usage ;;
esac
