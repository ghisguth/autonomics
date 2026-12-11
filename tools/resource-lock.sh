#!/usr/bin/env bash
# A first-come-first-served lock on one shared resource, for agents and scripts that must not run at the same time
# (production, the local cluster, the dev server, the task test gate). Copied from LetUsCook (ported there from local-ai-bench); usage and
# failure modes: docs/infra/RESOURCE-LOCKS.md. Everything is plain files under one directory; waiting is done by this script,
# so it costs no tokens.
#
# Usage: resource-lock.sh <resource> run <label> <cmd...>   queue, run cmd holding the lock, release when it ends (any way); exit = cmd's exit
#        resource-lock.sh <resource> hold <slug> [ttl]      queue, then a detached keeper owns the lock; exit 0 once held (1 timeout).
#                                                           The lock is freed by `release`, or when `renew` was not called for ttl
#                                                           (default 2h; 90m, 2h, 30s or plain seconds). Preferred for multi-step holds.
#        resource-lock.sh <resource> renew <slug>           touch the lease of a hold (owner only)
#        resource-lock.sh <resource> release <slug>         release (owner only)
#        resource-lock.sh <resource> wait <slug> [max-hours]  queue, exit 0 once held. NOT process-bound: nothing frees it if the
#                                                           holder dies, so prefer `hold`.
#        resource-lock.sh <resource> status                 holder, mode, age, alive/DEAD, OVERDUE, waiters, busy markers
#        resource-lock.sh status                            the same for every resource
# Resources: prod local-cluster dev-server tests visual (anything else: usage, exit 2).
#
# Env: LOCK_ROOT (default /tmp/autonomics-locks; one directory per resource), LOCK_POLL seconds between checks (60), LOCK_STALE seconds
# after which an untouched queue entry is a dead waiter (300), LOCK_SLUG overrides the slug of `run` (default <checkout>:<label>).
# `run` exports AUT_LOCK_<resource, - as _>=<slug> to the command; a nested `run` on the same resource then just runs the command.
# A lock is dead (and the next waiter breaks it) when the machine rebooted, no process has the recorded pgid, or the pgid leader's start time changed.
# Busy markers: while $LOCK_ROOT/<resource>/busy.<name> exists, no waiter takes the lock.
set -u

RESOURCES="prod local-cluster dev-server tests visual"
ROOT=${LOCK_ROOT:-/tmp/autonomics-locks}
POLL=${LOCK_POLL:-60}
STALE=${LOCK_STALE:-300}
SELF=$(cd "$(dirname "$0")" && pwd)/$(basename "$0")
export LOCK_ROOT=$ROOT LOCK_POLL=$POLL LOCK_STALE=$STALE

usage() { sed -n '2,/^[^#]/{/^#/s/^# \{0,1\}//p;}' "$SELF" >&2; exit 2; }
say() { printf '%s %s\n' "$(date +%T)" "$*" >&2; }
now() { date +%s; }
if [[ $(uname) == Darwin ]]; then mtime() { stat -f %m "$1" 2>/dev/null || echo 0; }; else mtime() { stat -c %Y "$1" 2>/dev/null || echo 0; }; fi
alive() { [[ -n ${1:-} ]] && kill -0 "$1" 2>/dev/null; }
rd() { cat "$LOCK/$1" 2>/dev/null; }
valid_resource() { local r; for r in $RESOURCES; do [[ $r == "$1" ]] && return 0; done; return 1; }
expected_secs() { case $1 in prod) echo 7200 ;; *) echo 0 ;; esac; }
dur() { [[ ${1:-} =~ ^([0-9]+)([smh]?)$ ]] || return 1; case ${BASH_REMATCH[2]} in h) echo $((BASH_REMATCH[1] * 3600)) ;; m) echo $((BASH_REMATCH[1] * 60)) ;; *) echo "${BASH_REMATCH[1]}" ;; esac; }
fmt_age() { local s=$1; if ((s >= 3600)); then printf '%dh%02dm' $((s / 3600)) $((s % 3600 / 60)); elif ((s >= 60)); then printf '%dm' $((s / 60)); else printf '%ds' "$s"; fi; }
sanitise() { printf '%s' "$1" | tr -c 'A-Za-z0-9._-' '_'; }

boot_id() {
	local b
	b=$(sysctl -n kern.boottime 2>/dev/null) && [[ -n $b ]] && { echo "$b"; return; }
	[[ -r /proc/sys/kernel/random/boot_id ]] && { cat /proc/sys/kernel/random/boot_id; return; }
	uptime -s 2>/dev/null || echo unknown
}
pgid_has_members() { ps -ax -o pgid= 2>/dev/null | awk -v p="$1" '$1 == p { f = 1; exit } END { exit !f }'; }
lstart_of() { ps -o lstart= -p "$1" 2>/dev/null | awk '{ $1 = $1 } 1'; }

setres() { RES=$1; B=$ROOT/$1; Q=$B/queue; LOCK=$B/lock; mkdir -p "$Q"; }
log() { printf '%s %s\n' "$(date '+%F %T')" "$*" >> "$B/events.log"; }

# Exit 0 and print the reason when the lock is dead; exit 1 when it is held by something alive (or free).
lock_dead() {
	[[ -d $LOCK ]] || return 1
	local boot pgid mode wpid lst rec
	if [[ ! -f $LOCK/boot ]]; then   # boot is written last: a lock without it is still being set up
		(($(now) - $(mtime "$LOCK") > 30)) && { echo "incomplete lock older than 30s"; return 0; }
		return 1
	fi
	boot=$(rd boot)
	[[ $boot != "$(boot_id)" ]] && { echo "boot changed (machine rebooted)"; return 0; }
	mode=$(rd mode); pgid=$(rd pgid)
	if [[ -z $pgid || $pgid == - ]]; then
		[[ $mode == wait ]] && return 1   # taken with wait: not process-bound
		wpid=$(rd wpid)
		alive "$wpid" || { echo "wrapper pid $wpid gone before its process group started"; return 0; }
		return 1
	fi
	pgid_has_members "$pgid" || { echo "pgid $pgid gone"; return 0; }
	lst=$(lstart_of "$pgid"); rec=$(rd lstart)
	if [[ -n $lst && -n $rec && $lst != "$rec" ]]; then echo "pgid $pgid leader pid reused (start time changed)"; return 0; fi
	return 1
}

# The mutex only serialises "check dead, break, acquire" between waiters, so a stale verdict can never break a fresh lock.
HAVE_MUTEX=
mutex_take() {
	local i
	for ((i = 0; i < 50; i++)); do
		if mkdir "$B/.mutex" 2>/dev/null; then HAVE_MUTEX=1; return 0; fi
		(($(now) - $(mtime "$B/.mutex") > 20)) && rm -rf "$B/.mutex"
		sleep 0.1
	done
	return 1
}
mutex_drop() { [[ -n $HAVE_MUTEX ]] && rmdir "$B/.mutex" 2>/dev/null; HAVE_MUTEX=; }

break_lock() {   # $1 = reason; atomic rename, only the winner logs
	local who d; who=$(rd owner); d=$B/lock.dead.$(now).$$
	if mv "$LOCK" "$d" 2>/dev/null; then log "broke ${who:-?}: $1"; say "$RES: broke dead lock of ${who:-?}: $1"; rm -rf "$d"; fi
}

write_meta() {   # $1 slug, $2 mode
	printf '%s\n' "$1" > "$LOCK/owner"; printf '%s\n' "$2" > "$LOCK/mode"; printf '%s\n' "$$" > "$LOCK/wpid"
	printf '%s\n' - > "$LOCK/pgid"; now > "$LOCK/since"; : > "$LOCK/lease"; boot_id > "$LOCK/boot"
}

ME=; RELEASE_ON_EXIT=; MYSLUG=
release_mine() {
	[[ -d $LOCK && $(rd owner) == "$MYSLUG" && $(rd wpid) == "$$" ]] || return 0
	local d=$B/lock.rel.$(now).$$
	mv "$LOCK" "$d" 2>/dev/null && { rm -rf "$d"; log "released $MYSLUG"; }
}
cleanup() {
	mutex_drop
	[[ -n $ME ]] && rm -f "$ME"
	[[ -n $RELEASE_ON_EXIT ]] && release_mine
	return 0
}

ALREADY=
# LetUsCook watched for processes started outside the queue here; Autonomics has none, so nothing is ever busy that way.
unqueued_gate() { return 1; }

# acquire_loop <slug> <mode> <max-seconds>: 0 = lock is ours (meta written), 1 = gave up
acquire_loop() {
	local slug=$1 mode=$2 max=$3 start=$SECONDS e pid first ahead busy printed= got= owner n
	ALREADY=; MYSLUG=$slug
	if [[ $mode != run && -d $LOCK && $(rd owner) == "$slug" ]]; then ALREADY=1; say "$RES: $slug already holds the lock"; return 0; fi
	ME=$Q/$(now)-$$-$(sanitise "$slug")
	echo "$$" > "$ME"
	trap cleanup EXIT
	trap 'exit 1' INT TERM HUP
	while :; do
		touch "$ME"
		first=; ahead=0; n=$(now)
		for e in "$Q"/*; do   # names start with the epoch second, so glob order is arrival order
			[[ -e $e ]] || continue
			pid=$(cat "$e" 2>/dev/null)
			if ! alive "$pid" || ((n - $(mtime "$e") > STALE)); then rm -f "$e"; continue; fi
			[[ -z $first ]] && first=$e
			[[ $e == "$ME" ]] && break
			ahead=$((ahead + 1))
		done
		busy=$(ls -d "$B"/busy.* 2>/dev/null | head -1)
		[[ -z $busy ]] && busy=$(unqueued_gate)
		if mutex_take; then
			if [[ -d $LOCK ]]; then
				if reason=$(lock_dead); then break_lock "$reason"; fi
			fi
			if [[ ! -d $LOCK && $first == "$ME" && -z $busy ]] && mkdir "$LOCK" 2>/dev/null; then
				write_meta "$slug" "$mode"; got=1
			fi
			mutex_drop
		fi
		if [[ -n $got ]]; then
			rm -f "$ME"; ME=
			log "acquired $slug ($mode)"
			say "$RES: $slug holds the lock (waited $(((SECONDS - start) / 60)) min)"
			return 0
		fi
		if [[ -z $printed ]]; then
			printed=1; owner=$(rd owner); owner=${owner:-${busy##*/}}
			say "$slug waits for $RES (held by ${owner:-none}, $ahead ahead)"
		fi
		if ((SECONDS - start >= max)); then say "$RES: $slug gave up after $((max / 3600)) h; lock held by $(rd owner)"; return 1; fi
		sleep "$POLL" & wait $!   # a background sleep keeps the signal traps responsive
	done
}

wait_pgid() {   # wait until pid $1 leads its own process group; 1 if it already exited
	local i p
	for ((i = 0; i < 60; i++)); do
		p=$(ps -o pgid= -p "$1" 2>/dev/null | tr -d ' ')
		[[ -z $p ]] && return 1
		[[ $p == "$1" ]] && return 0
		sleep 0.1
	done
	return 1
}

cmd_run() {
	local label=$1 slug child= pgid rc var
	shift
	slug=${LOCK_SLUG:-$(basename "$(git rev-parse --show-toplevel 2>/dev/null || pwd)"):$label}
	var=AUT_LOCK_${RES//-/_}
	[[ -n ${!var:-} ]] && exec "$@"
	if [[ -n ${LOCK_SLUG:-} && -d $LOCK && $(rd owner) == "$LOCK_SLUG" ]]; then export "$var=$slug"; exec "$@"; fi
	acquire_loop "$slug" run $((24 * 3600)) || exit 1
	RELEASE_ON_EXIT=1
	export "$var=$slug"
	on_sig() {
		trap '' INT TERM HUP
		local g=${pgid:-$child} i
		if [[ -n $child ]]; then
			kill -TERM -- "-$g" 2>/dev/null
			for ((i = 0; i < 100; i++)); do pgid_has_members "$g" || break; sleep 0.1; done
			pgid_has_members "$g" && kill -KILL -- "-$g" 2>/dev/null
		fi
		exit $((128 + $1))
	}
	trap 'on_sig 1' HUP; trap 'on_sig 2' INT; trap 'on_sig 15' TERM
	# new process group (macOS has no setsid); perl must be the backgrounded process itself so $! is the group leader
	perl -e '$SIG{INT} = "DEFAULT"; $SIG{QUIT} = "DEFAULT"; setpgrp(0, 0); exec @ARGV' -- "$@" <&0 &
	child=$!
	if wait_pgid "$child"; then
		lstart_of "$child" > "$LOCK/lstart"
		pgid=$child; printf '%s\n' "$pgid" > "$LOCK/pgid"
	fi
	wait "$child"; rc=$?
	say "$RES: $slug: command exited $rc"
	trap - INT TERM HUP
	exit "$rc"
}

cmd_hold() {
	local slug=$1 ttl kp
	ttl=$(dur "${2:-2h}") || { echo "bad ttl: $2" >&2; exit 2; }
	acquire_loop "$slug" hold $((24 * 3600)) || exit 1
	if [[ -n $ALREADY ]]; then touch "$LOCK/lease"; exit 0; fi
	printf '%s\n' "$ttl" > "$LOCK/ttl"
	nohup perl -e 'setpgrp(0, 0); exec @ARGV' -- bash "$SELF" "$RES" __keeper "$slug" > /dev/null 2>&1 < /dev/null &
	kp=$!
	if wait_pgid "$kp"; then
		lstart_of "$kp" > "$LOCK/lstart"; printf '%s\n' "$kp" > "$LOCK/pgid"
	else
		say "$RES: keeper failed to start"; RELEASE_ON_EXIT=1; exit 1
	fi
	say "$RES: $slug holds (ttl $(fmt_age "$ttl"), keeper pgid $kp); renew/release with: resource-lock.sh $RES renew|release $slug"
	exit 0
}

cmd_keeper() {   # internal: owns a hold lock until release or lease expiry
	local slug=$1 me=$$ pgid grace=0 ttl age
	trap 'exit 0' TERM INT HUP
	while :; do
		sleep 1 & wait $!
		[[ -d $LOCK ]] || exit 0
		pgid=$(rd pgid)
		if [[ $pgid != "$me" ]]; then
			[[ $pgid == - ]] && ((grace++ < 30)) && continue   # the starter has not recorded us yet
			exit 0
		fi
		[[ $(rd owner) == "$slug" ]] || exit 0
		ttl=$(rd ttl); age=$(($(now) - $(mtime "$LOCK/lease")))
		if ((age > ${ttl:-7200})); then
			if mutex_take; then
				if [[ -d $LOCK && $(rd pgid) == "$me" ]]; then
					d=$B/lock.expired.$(now).$$
					mv "$LOCK" "$d" 2>/dev/null && { log "expired $slug: lease not renewed for ${age}s (ttl ${ttl}s)"; rm -rf "$d"; }
				fi
				mutex_drop
			fi
			exit 0
		fi
	done
}

cmd_wait() {
	local max=$(((${2:-24}) * 3600))
	acquire_loop "$1" wait "$max" || exit 1
	exit 0
}

cmd_release() {
	local slug=$1 mode pgid d dead
	if [[ ! -d $LOCK ]]; then say "$RES: already free"; return 0; fi
	if [[ $(rd owner) != "$slug" ]]; then echo "$RES: lock is held by $(rd owner), not $slug: not released" >&2; return 1; fi
	mode=$(rd mode); pgid=$(rd pgid)
	lock_dead > /dev/null && dead=1
	d=$B/lock.rel.$(now).$$
	mv "$LOCK" "$d" 2>/dev/null || return 0
	rm -rf "$d"; log "released $slug (release command)"
	[[ $mode == hold && $pgid =~ ^[0-9]+$ && -z ${dead:-} ]] && kill -TERM -- "-$pgid" 2>/dev/null
	say "$RES: $slug released the lock"
	return 0
}

cmd_renew() {
	if [[ ! -d $LOCK ]]; then echo "$RES: not held; nothing to renew" >&2; return 1; fi
	if [[ $(rd owner) != "$1" ]]; then echo "$RES: lock is held by $(rd owner), not $1: not renewed" >&2; return 1; fi
	touch "$LOCK/lease"; say "$RES: $1 lease renewed"
}

cmd_status() {
	local owner mode since age verdict reason exp ttl e pid c n p
	n=$(now)
	if [[ -d $LOCK ]]; then
		owner=$(rd owner); mode=$(rd mode); since=$(rd since); age=$((n - ${since:-$n}))
		if reason=$(lock_dead); then
			verdict="DEAD ($reason; the next waiter breaks it)"
		else
			case $mode in
				run) verdict="alive (command group pgid $(rd pgid))" ;;
				hold) verdict="alive (keeper pgid $(rd pgid), lease renewed $(fmt_age $((n - $(mtime "$LOCK/lease")))) ago, ttl $(fmt_age "$(rd ttl)"))" ;;
				*) verdict="alive? (wait mode: not process-bound, the holder must release)" ;;
			esac
		fi
		exp=$(expected_secs "$RES")
		((exp > 0 && age > exp)) && verdict="$verdict OVERDUE (expected up to $(fmt_age "$exp"))"
		echo "$RES: held by ${owner:-?} ($mode) for $(fmt_age "$age"), $verdict"
	else
		echo "$RES: free"
	fi
	for e in "$Q"/*; do
		[[ -e $e ]] || continue
		pid=$(cat "$e" 2>/dev/null); age=$((n - $(mtime "$e")))
		c=; { ! alive "$pid" || ((age > STALE)); } && c=', DEAD'
		echo "  waiting: ${e##*/} (pid ${pid:-?}, checked $(fmt_age "$age") ago$c)"
	done
	for p in "$B"/busy.*; do [[ -e $p ]] && echo "  busy: ${p##*/}"; done
	[[ -d $LOCK ]] || { p=$(unqueued_gate) && echo "  busy: $p (no waiter starts until it exits)"; }
	return 0
}

[[ $# -ge 1 ]] || usage
if [[ $1 == status ]]; then
	for r in $RESOURCES; do setres "$r"; cmd_status; done
	exit 0
fi
valid_resource "$1" || { echo "unknown resource '$1' (one of: $RESOURCES)" >&2; usage; }
setres "$1"; verb=${2:-}
[[ $# -ge 2 ]] || usage
shift 2
case $verb in
	status) cmd_status ;;
	run) [[ $# -ge 2 ]] || usage; cmd_run "$@" ;;
	hold) [[ $# -ge 1 ]] || usage; cmd_hold "$@" ;;
	wait) [[ $# -ge 1 ]] || usage; cmd_wait "$@" ;;
	release) [[ $# -ge 1 ]] || usage; cmd_release "$1" ;;
	renew) [[ $# -ge 1 ]] || usage; cmd_renew "$1" ;;
	__keeper) cmd_keeper "$1" ;;
	*) usage ;;
esac
