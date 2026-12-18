#!/bin/sh
# Started by X16M as it closes, when a newer version is known. Waits for that X16M to go,
# then updates the tool if no other X16M from the same install is still running. Short-lived:
# if others are running it just exits, and the last one to close tries again.
# apply-update.sh <parent pid> <store dir> <version> <state dir> [tool path] [feed]
PARENT=$1
STORE=${2%/}
VERSION=$3
STATE=$4
TOOLPATH=$5
FEED=$6

exec >>"$STATE/x16m.log" 2>&1 </dev/null

log() { echo "$(date '+%Y-%m-%d %H:%M:%S') [updater $$] $*"; }

# one update at a time, should two X16Ms close together. mkdir is atomic; a lock left by an
# updater that was killed is taken over after 10 minutes.
LOCK="$STATE/update.lock.d"
if ! mkdir "$LOCK" 2>/dev/null; then
    if [ -n "$(find "$LOCK" -maxdepth 0 -mmin +10 2>/dev/null)" ]; then
        rmdir "$LOCK" 2>/dev/null
        mkdir "$LOCK" 2>/dev/null || exit 0
    else
        log "another update is already running"
        exit 0
    fi
fi
trap 'rmdir "$LOCK" 2>/dev/null' EXIT

i=0
while kill -0 "$PARENT" 2>/dev/null; do
    i=$((i + 1))
    if [ $i -ge 60 ]; then
        log "X16M $PARENT still running after 30s, leaving the update for next time"
        exit 0
    fi
    sleep 0.5
done

# pids of processes called $1 running from the store folder
from_store() {
    for p in /proc/[0-9]*; do
        exe=$(readlink "$p/exe" 2>/dev/null) || continue
        case "$exe" in
            "$STORE"/*) [ "$(basename "$exe")" = "$1" ] && echo "${p#/proc/}" ;;
        esac
    done
}

others=$(from_store X16M)
if [ -n "$others" ]; then
    log "other X16Ms still running ($(echo $others)), leaving the update to the last one to close"
    exit 0
fi

# nothing but X16M starts the bundled X16D, so with no X16M left these are orphans
for p in $(from_store X16D); do
    log "stopping orphaned X16D $p"
    kill "$p" 2>/dev/null
done

set -- tool update
if [ -n "$TOOLPATH" ]; then set -- "$@" --tool-path "$TOOLPATH"; else set -- "$@" -g; fi
set -- "$@" BitMagic.X16M --version "$VERSION"
if [ -n "$FEED" ]; then set -- "$@" --add-source "$FEED"; fi

log "running dotnet $*"
cd "$STATE" || exit 1
dotnet "$@"
code=$?
log "dotnet exited with $code"
echo "$(date '+%Y-%m-%d %H:%M:%S') $VERSION exit $code" > "$STATE/last-update.txt"
