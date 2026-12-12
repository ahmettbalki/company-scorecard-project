#!/bin/sh
set -eu

root=$(CDPATH= cd -- "$(dirname -- "$0")/.." && pwd)
probe=$(mktemp -d)
launcher=
container=

cleanup() {
  trap '' INT TERM
  if [ -n "$launcher" ]; then
    kill -TERM "$launcher" 2>/dev/null || :
    wait "$launcher" 2>/dev/null || :
  fi
  if [ -z "$container" ] && [ -s "$probe/container" ]; then container=$(cat "$probe/container"); fi
  if [ -n "$container" ]; then docker rm -f "$container" >/dev/null 2>&1 || :; fi
  if [ -s "$probe/descendants" ]; then
    while read -r pid original_name; do
      current_name=$(ps -p "$pid" -o comm= 2>/dev/null | awk '{$1=$1; print}')
      if [ "$current_name" = "$original_name" ]; then kill -TERM "$pid" 2>/dev/null || :; fi
    done < "$probe/descendants"
  fi
  rm -f "$probe/container" "$probe/chromium-ready" "$probe/descendants" "$probe/run.log"
  rmdir "$probe"
}
trap cleanup EXIT
trap 'exit 130' INT
trap 'exit 143' TERM

fail() {
  printf 'Demo interruption check failed: %s\n' "$1" >&2
  if [ -f "$probe/run.log" ]; then tail -25 "$probe/run.log" >&2; fi
  exit 1
}

SCORECARD_INTERRUPT_PROBE_DIR="$probe" sh "$root/scripts/demo-scorecard" --test-browser >"$probe/run.log" 2>&1 &
launcher=$!

attempt=0
while [ ! -s "$probe/chromium-ready" ]; do
  if ! kill -0 "$launcher" 2>/dev/null || [ "$attempt" -ge 90 ]; then
    fail "Chromium did not load the demo before cancellation."
  fi
  attempt=$((attempt + 1))
  sleep 1
done
container=$(cat "$probe/container")

ps -eo pid=,ppid=,stat=,comm= | awk -v root="$launcher" '
  { parent[$1] = $2; state[$1] = $3; name[$1] = $4 }
  END {
    for (pid in parent) {
      for (cursor = pid; cursor in parent && parent[cursor] != cursor; cursor = parent[cursor]) {
        if (parent[cursor] == root) {
          if (state[pid] !~ /^Z/) print pid, name[pid]
          break
        }
      }
    }
  }
' > "$probe/descendants"
grep -Eq ' (chrome|chromium)' "$probe/descendants" || fail "No running Chromium descendant was observed."

started=$(date +%s)
kill -TERM "$launcher"
status=0
wait "$launcher" || status=$?
launcher=
[ "$status" -eq 143 ] || fail "The interrupted launcher exited with $status instead of 143."
[ "$(($(date +%s) - started))" -le 20 ] || fail "Launcher cleanup exceeded 20 seconds."

attempt=0
while ps -eo pid=,stat=,comm= | awk '
  NR == FNR { tracked[$1] = $2; next }
  $1 in tracked && $2 !~ /^Z/ && $3 == tracked[$1] { found = 1 }
  END { exit !found }
' "$probe/descendants" -; do
  if [ "$attempt" -ge 5 ]; then fail "A launched application or browser process is still running."; fi
  attempt=$((attempt + 1))
  sleep 1
done

remaining=$(docker ps -aq --filter "id=$container")
[ -z "$remaining" ] || fail "The demo PostgreSQL container still exists."
echo "Demo interruption: TERM closed Chromium, the API and PostgreSQL."
