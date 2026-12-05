#!/usr/bin/env bash
# tss.sh - run NASA's Telemetry Stream Server (TSS) on this machine with one command.
#
#   tools/tss/tss.sh up        get, build, start, register this machine, start the EVA, verify
#   tools/tss/tss.sh help      everything else
#
# Written for macOS (bash 3.2, BSD tools) and Linux. Needs bash, git, a C compiler, curl and
# python3 (standard library only). Everything this script creates lives in <repo>/.tss/,
# including its own clone of TSS, because TSS rewrites files inside its source folder while
# it runs. The script talks only to the TSS it started, on this machine's own address.
# What TSS does and why some steps look odd: docs/shared/tss-reference.md.

set -euo pipefail

# ----------------------------------------------------------------------------------------------
# Settings
# ----------------------------------------------------------------------------------------------

# The TSS version the team's documents describe (NASA's commit of 2026-12-03). TSS_COMMIT in the
# environment overrides it.
TSS_PINNED_COMMIT="0fa19a4"
# Where TSS is cloned from. TSS_REPO in the environment overrides it (a fork or a local mirror).
TSS_REPO_URL="https://github.com/SUITS-Techteam/TSS2027"
# The compile line of TSS's own build.bat at the pinned commit, without compiler and output name.
TSS_BUILD_ARGS=(-g -Isrc/lib/cjson
  src/network.c src/data.c src/groups.c
  src/lib/ssu_simulation/ssu_sim.c src/lib/spm_simulation/spm_sim.c
  src/server.c src/lib/simulation/throw_errors.c src/lib/cjson/cJSON.c
  src/lib/simulation/sim_engine.c src/lib/simulation/sim_algorithms.c)
# The one file of that line that is compiled from a corrected copy (see step_build).
SSU_SIM="src/lib/ssu_simulation/ssu_sim.c"

PORT=14141                                   # TSS: HTTP on TCP, stream protocol on UDP
SECTIONS="uia dcu telemetry error imu status ssu spm spec"

ME="tss.sh"
# The repository is found from where this file really is, also when it is run through a
# symbolic link, so that .tss/ is never created anywhere else.
SELF="${BASH_SOURCE[0]}"
while [ -L "$SELF" ]; do
  LINK=$(readlink "$SELF")
  case "$LINK" in /*) SELF="$LINK" ;; *) SELF="$(dirname "$SELF")/$LINK" ;; esac
done
SCRIPT_DIR=$(cd "$(dirname "$SELF")" && pwd -P)
REPO=$(cd "$SCRIPT_DIR/../.." && pwd -P)
[ -f "$REPO/tools/tss/$ME" ] || { printf '%s: run this script from its place in the repository, tools/tss/%s; a copy elsewhere does not work.\n' "$ME" "$ME" >&2; exit 1; }
STATE="$REPO/.tss"                           # everything this script creates
RUN="$STATE/run"                             # what is running, and the logs
BUILD="$STATE/build"                         # the compiled server
BIN="$BUILD/server.exe"
LOG="$RUN/tss.log"

# Set while a command runs.
TEAM=""; ADDR=""; SRC=""; COMMIT=""; GROUPS_JSON=""; EVA_JSON=""; HTTP_ERROR_AT=""

# ----------------------------------------------------------------------------------------------
# Messages
# ----------------------------------------------------------------------------------------------

say()  { printf '%s\n' "$*"; }
warn() { printf '%s: warning: %s\n' "$ME" "$*" >&2; }
die()  { printf '%s: %s\n' "$ME" "$*" >&2; exit 1; }

# fail_step NUMBER NAME OBSERVED TRY: the one line "up" prints when a step fails.
fail_step() {
  printf '%s: step %s of 8 (%s) failed: %s Try: %s\n' "$ME" "$1" "$2" "$3" "$4" >&2
  exit 1
}

usage() {
  cat <<EOF
Usage: $0 [--team N] COMMAND

  up              Get, build and start TSS, register this machine as a team device,
                  start the EVA and verify that telemetry arrives. Safe to run again.
  down            Stop the TSS this script started.
  status          Running or not, address, team, EVA started, UIA and DCU switches, device.
  set PATH VALUE  Set one value in the team's EVA.json and read it back.
                  A switch or flag takes true or false only.
                  PATH has no leading "eva.":  set uia.eva_power true
                                               set dcu.oxy false
                                               set error.fan_error true
  get [SECTION]   Print the team's EVA.json, or one section of it:
                  $SECTIONS
  restart-eva     Reset the EVA simulation and start it again.
  help            This text.

  --team N        Team 0 to 9 (default: the team of the last "up", else 0). Also TSS_TEAM.

Environment:
  TSS_TEAM        Team number, when --team is not given.
  TSS_COMMIT      TSS commit to check out instead of $TSS_PINNED_COMMIT.
  TSS_DIR         Use this existing TSS checkout. It is built and run, never updated.
  TSS_CC          C compiler to build with, instead of gcc or cc. Example: TSS_CC=gcc-14
  TSS_REPO        Clone from here instead of $TSS_REPO_URL.

Files are kept in $STATE. More: tools/tss/README.md
EOF
}

# ----------------------------------------------------------------------------------------------
# Dependencies
# ----------------------------------------------------------------------------------------------

# have TOOL: true when TOOL can really be run.
have() {
  local path
  path=$(command -v "$1" 2>/dev/null) || return 1
  # On macOS /usr/bin/git, gcc, cc and python3 are placeholders until the Xcode Command Line
  # Tools are installed. Running one opens an install dialog instead of doing the work.
  if [ "$1" != "curl" ] && [ "$(uname -s)" = "Darwin" ] && [ "$path" = "/usr/bin/$1" ]; then
    xcode-select -p >/dev/null 2>&1 || return 1
  fi
  return 0
}

# need TOOL: stop with install instructions when TOOL is missing.
need() {
  local how
  have "$1" && return 0
  case "$1" in
    git)     how="macOS: xcode-select --install (Xcode Command Line Tools). Ubuntu: sudo apt-get install git" ;;
    curl)    how="macOS: it ships with the system, check your PATH. Ubuntu: sudo apt-get install curl" ;;
    python3) how="macOS: xcode-select --install (Xcode Command Line Tools). Ubuntu: sudo apt-get install python3" ;;
    *)       how="see tools/tss/README.md" ;;
  esac
  die "missing dependency: $1. $how"
}

# c_compiler: print the compiler to use: TSS_CC when set, gcc as in TSS's build.bat, else cc.
c_compiler() {
  if [ -n "${TSS_CC:-}" ]; then
    have "$TSS_CC" || die "TSS_CC=$TSS_CC is not a program that can be run. Give a compiler's name or full path, for example TSS_CC=gcc-14."
    say "$TSS_CC"; return 0
  fi
  if have gcc; then say gcc; return 0; fi
  if have cc; then say cc; return 0; fi
  die "missing dependency: a C compiler (gcc or cc). macOS: xcode-select --install (Xcode Command Line Tools). Ubuntu: sudo apt-get install build-essential"
}

# ----------------------------------------------------------------------------------------------
# Python helpers. Each is a small program on standard input; -I keeps Python from importing
# files that happen to lie in the current directory.
# ----------------------------------------------------------------------------------------------

# local_addresses: this machine's IPv4 addresses, one per line, the one TSS most likely
# binds first. TSS binds the last non-loopback address getifaddrs() reports, so ask the
# same function; ifconfig, ip and the default route are fallbacks.
local_addresses() {
  python3 -I - <<'PY'
import ctypes, re, socket, struct, subprocess, sys

def from_getifaddrs():
    class ifaddrs(ctypes.Structure):
        pass
    # Only the first four fields are read; they are the same on Linux and macOS.
    ifaddrs._fields_ = [("ifa_next", ctypes.POINTER(ifaddrs)), ("ifa_name", ctypes.c_char_p),
                        ("ifa_flags", ctypes.c_uint), ("ifa_addr", ctypes.c_void_p)]
    libc = ctypes.CDLL(None)
    head = ctypes.POINTER(ifaddrs)()
    if libc.getifaddrs(ctypes.byref(head)) != 0:
        return []
    found, node = [], head
    while node:
        sockaddr = node.contents.ifa_addr
        if sockaddr:
            raw = ctypes.string_at(sockaddr, 8)
            # Linux: 2-byte family. macOS and the BSDs: 1-byte length, then 1-byte family.
            family = struct.unpack("=H", raw[:2])[0] if sys.platform.startswith("linux") else raw[1]
            if family == socket.AF_INET:
                found.append(socket.inet_ntoa(raw[4:8]))
        node = node.contents.ifa_next
    libc.freeifaddrs(head)
    return found

def from_command(*command):
    try:
        text = subprocess.run(command, stdout=subprocess.PIPE, stderr=subprocess.DEVNULL,
                              timeout=5).stdout.decode("ascii", "replace")
    except (OSError, subprocess.SubprocessError):
        return []
    return re.findall(r"\binet (?:addr:)?(\d+\.\d+\.\d+\.\d+)", text)

def from_default_route():
    # connect() on a UDP socket sends nothing; it only makes the system pick a source address.
    try:
        probe = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
        probe.connect(("192.0.2.1", 9))
        return [probe.getsockname()[0]]
    except OSError:
        return []

try:
    system_order = from_getifaddrs()
except Exception:
    system_order = []
others = (from_command("ifconfig") + from_command("/sbin/ifconfig")
          + from_command("ip", "-4", "-o", "addr", "show") + from_default_route())

ordered = []
for address in list(reversed(system_order)) + others + ["127.0.0.1"]:
    if address not in ordered and address != "0.0.0.0":
        ordered.append(address)
# Loopback last: TSS uses 127.0.0.1 only when the machine has no other IPv4 address.
ordered = [a for a in ordered if not a.startswith("127.")] + [a for a in ordered if a.startswith("127.")]
print("\n".join(ordered))
PY
}

# is_local_address ADDR: true when ADDR is an IPv4 address of this machine.
is_local_address() {
  python3 -I - "$1" <<'PY'
import socket, sys
try:
    socket.inet_aton(sys.argv[1])
    socket.socket(socket.AF_INET, socket.SOCK_DGRAM).bind((sys.argv[1], 0))   # only works for our own addresses
except OSError:
    sys.exit(1)
PY
}

# ports_in_use PORT ADDR...: print what already holds TSS's ports (TCP PORT, UDP PORT to
# PORT+10) on the given addresses; exit 1 when something does.
ports_in_use() {
  python3 -I - "$@" <<'PY'
import errno, socket, sys
port, addresses = int(sys.argv[1]), sys.argv[2:] + ["0.0.0.0"]
busy = []

def try_bind(kind, address, number):
    sock = socket.socket(socket.AF_INET, kind)
    if kind == socket.SOCK_STREAM:
        # As TSS does. Lets connections still closing from a previous run pass.
        sock.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
    try:
        sock.bind((address, number))
    except OSError as error:
        if error.errno == errno.EADDRINUSE:
            name = "TCP" if kind == socket.SOCK_STREAM else "UDP"
            busy.append("%s %s:%d" % (name, address, number))
    finally:
        sock.close()

for address in addresses:
    try_bind(socket.SOCK_STREAM, address, port)
    for number in range(port, port + 11):          # 14141 and the ten team ports
        try_bind(socket.SOCK_DGRAM, address, number)
print(", ".join(busy[:4]) + (" and more" if len(busy) > 4 else ""))
sys.exit(1 if busy else 0)
PY
}

# subscribe_uia ADDR SECONDS MODE: send one Subscribe-UIA packet to ADDR and listen.
#   MODE ack        wait for any Ack                          (registers this machine)
#   MODE telemetry  wait for Ack 0, then one UIA telemetry packet   (end-to-end check)
# Prints ack=<result or none> and uia=<12 hex digits or none>; exit 0 when MODE was satisfied.
subscribe_uia() {
  python3 -I - "$1" "$PORT" "$2" "$3" <<'PY'
import socket, struct, sys, time

host, port, seconds, mode = sys.argv[1], int(sys.argv[2]), float(sys.argv[3]), sys.argv[4]
TEAM_DEVICE, UIA = 15, 2
SUBSCRIBE, TELEMETRY, ACK = 1, 3, 4

def xor(data):
    value = 0
    for byte in data:
        value ^= byte
    return value

def packet(code, data=b""):
    # timestamp u32, total length u16, device id u16, message code u16, data, XOR checksum
    body = struct.pack(">IHHH", int(time.time()), 10 + len(data) + 1, TEAM_DEVICE, code) + data
    return body + bytes([xor(body)])

sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)   # one socket: TSS replies to the sender
sock.connect((host, port))                                 # and only this TSS may answer
subscribe = packet(SUBSCRIBE, struct.pack(">H", UIA))
sock.send(subscribe)

ack, uia = None, None
deadline = time.monotonic() + seconds
while time.monotonic() < deadline:
    sock.settimeout(max(0.05, min(1.0, deadline - time.monotonic())))
    try:
        d = sock.recv(2048)
    except socket.timeout:
        # TSS sends telemetry to whoever sent last from this address. If a client on this
        # machine got in between, asking again puts this socket back in line.
        if mode == "telemetry":
            sock.send(subscribe)
        continue
    except OSError:                # nothing listens on that UDP port
        break
    if len(d) < 11 or struct.unpack(">H", d[4:6])[0] != len(d) or xor(d[:-1]) != d[-1]:
        continue                   # not a valid stream packet
    device, code = struct.unpack(">HH", d[6:10])
    if code == ACK and device == TEAM_DEVICE and len(d) == 12 and ack is None:
        ack = d[10]
        if mode == "ack" or ack != 0:
            break
    elif code == TELEMETRY and device == UIA and len(d) == 17 and ack == 0:
        uia = d[10:16]
        break

print("ack=%s" % ("none" if ack is None else ack))
print("uia=%s" % ("none" if uia is None else uia.hex()))
ok = ack is not None if mode == "ack" else (ack == 0 and uia is not None)
sys.exit(0 if ok else 1)
PY
}

# groups_summary ADDR: read $GROUPS_JSON (TSS's /data/groups.json) and print, as name=value
# lines, this machine's device row and the team of each group. -1 means none.
groups_summary() {
  GROUPS_JSON="$GROUPS_JSON" python3 -I - "$1" "$PORT" <<'PY'
import json, os, socket, sys
tss, port = sys.argv[1], int(sys.argv[2])
try:
    doc = json.loads(os.environ["GROUPS_JSON"])
    groups, devices = doc["groups"], doc["devices"]
except (ValueError, KeyError, TypeError):
    sys.exit("groups.json from TSS is not what was expected")

# TSS knows a device by the source address of its packets. Ask the system which one it
# would use towards TSS; connect() on a UDP socket sends nothing.
probe = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
probe.connect((tss, port))
mine = probe.getsockname()[0]

index, group = -1, -1
for i, device in enumerate(devices):
    if device.get("address") == mine and device.get("type") == "TEAM":
        index, group = i, int(device.get("group", -1))
        break

def team_of(i):
    return int(groups[i].get("assigned_team", -1)) if i < len(groups) else -1

print("device_address=%s" % mine)
print("device_index=%d" % index)
print("device_group=%d" % group)
print("group_a_team=%d" % team_of(0))
print("group_b_team=%d" % team_of(1))
PY
}

# eva_query MODE [ARG...]: read $EVA_JSON (a team's EVA.json).
#   value PATH        print the value at the dotted PATH as JSON; exit 3 when there is none
#   section [NAME]    print one section, or everything, as indented JSON
#   problem PATH NEW  print why NEW must not be written at PATH; nothing when it may be
#   check PATH WANT   print the value at PATH; exit 0 when it is what TSS stores for WANT
#   switches          print the UIA and DCU switches, one line each
eva_query() {
  EVA_JSON="$EVA_JSON" python3 -I - "$@" <<'PY'
import json, math, os, re, sys

try:
    eva = json.loads(os.environ["EVA_JSON"])
except ValueError:
    sys.exit("EVA.json from TSS is not valid JSON")
mode, args = sys.argv[1], sys.argv[2:]

def at(path):
    node = eva
    for part in path.split("."):
        if isinstance(node, dict) and part in node:
            node = node[part]
        elif isinstance(node, list) and part.isdigit() and int(part) < len(node):
            node = node[int(part)]
        else:
            sys.exit(3)
    return node

def as_tss_stores(text):
    # The same rule as TSS (update_json_file in src/data.c): true, false, a number, else text.
    if text in ("true", "false"):
        return text == "true"
    if re.match(r"^[+-]?(\d+\.?\d*|\.\d+)([eE][+-]?\d+)?$", text):
        return float(text)
    return text

def same(actual, wanted):
    if isinstance(wanted, bool) or isinstance(actual, bool):
        return actual is wanted
    if isinstance(wanted, float):
        return isinstance(actual, (int, float)) and abs(actual - wanted) <= 1e-6 * max(1.0, abs(wanted))
    return actual == wanted

if mode == "value":
    print(json.dumps(at(args[0])))
elif mode == "section":
    print(json.dumps(at(args[0]) if args else eva, indent=2))
elif mode == "problem":
    # TSS stores whatever it is sent. A word that is not exactly true or false becomes text,
    # and the UDP stream then reports that switch as 0, so a typing mistake must not go out.
    current, new = at(args[0]), as_tss_stores(args[1])
    if isinstance(current, bool) and not isinstance(new, bool):
        print("%s holds true or false, so VALUE must be true or false; got '%s'." % (args[0], args[1]))
    elif isinstance(current, (int, float)) and isinstance(new, str):
        print("%s holds a number, so VALUE must be a number; got '%s'." % (args[0], args[1]))
    elif isinstance(new, float) and math.isinf(new):
        print("VALUE '%s' is too large for a number; TSS would store null." % args[1])
elif mode == "check":
    actual = at(args[0])
    print(json.dumps(actual))
    sys.exit(0 if same(actual, as_tss_stores(args[1])) else 4)
elif mode == "switches":
    for section in ("uia", "dcu"):
        switches = eva.get(section, {})
        print(" ".join("%s=%s" % (name, json.dumps(value)) for name, value in switches.items()))
PY
}

# field NAME TEXT: the value of NAME in name=value lines.
field() { printf '%s\n' "$2" | sed -n "s/^$1=//p" | head -n 1; }

# ----------------------------------------------------------------------------------------------
# HTTP. --noproxy: TSS is on this machine, never behind the proxy in the environment.
# --data-raw sends the body as given, with the exact Content-Length TSS requires.
# ----------------------------------------------------------------------------------------------

http_get() {   # ADDR PATH [CONNECT_SECONDS]
  curl -fsS --noproxy '*' --connect-timeout "${3:-2}" --max-time 8 "http://$1:$PORT$2"
}

http_post() {  # ADDR PATH BODY -> prints the HTTP status, 000 when there was no reply
  curl -sS --noproxy '*' --connect-timeout 2 --max-time 8 -o /dev/null -w '%{http_code}' \
    --data-raw "$3" "http://$1:$PORT$2" 2>/dev/null || true
}

fetch_groups() { GROUPS_JSON=$(http_get "$ADDR" /data/groups.json 2>/dev/null) && [ -n "$GROUPS_JSON" ]; }
fetch_eva()    { EVA_JSON=$(http_get "$ADDR" "/data/instances/$TEAM/EVA.json" 2>/dev/null) && [ -n "$EVA_JSON" ]; }

eva_started() { [ "$(eva_query value status.started 2>/dev/null || true)" = "true" ]; }

# ----------------------------------------------------------------------------------------------
# The TSS process this script started. Recorded under .tss/run/: pid, started (the start time
# ps reports), bin (the program), src, commit, addr, team, stdin (the pipe that keeps it alive).
# ----------------------------------------------------------------------------------------------

recorded() { cat "$RUN/$1" 2>/dev/null || true; }

# start_time PID: when the process started, as ps prints it. Fixed locale and time zone, so
# the text is the same in every terminal and across a clock change.
start_time() { LC_ALL=C TZ=UTC0 ps -p "$1" -o lstart= 2>/dev/null | sed 's/^ *//; s/ *$//' || true; }

# our_tss_running: true when the recorded process is alive and is the program this script
# started (same pid, same start time, same binary), not another process that reused the pid.
our_tss_running() {
  local pid started command
  pid=$(recorded pid)
  case "$pid" in ''|*[!0-9]*) return 1 ;; esac
  kill -0 "$pid" 2>/dev/null || return 1
  case "$(ps -p "$pid" -o stat= 2>/dev/null || true)" in *Z*) return 1 ;; esac   # exited, not yet reaped
  started=$(start_time "$pid")
  [ -n "$started" ] && [ "$started" = "$(recorded started)" ] || return 1
  command=$(ps -ww -p "$pid" -o command= 2>/dev/null || true)
  case "$command" in "$(recorded bin)"*) return 0 ;; esac
  return 1
}

clear_run_record() {
  rm -f "$RUN/pid" "$RUN/started" "$RUN/bin" "$RUN/src" "$RUN/commit" "$RUN/addr" "$RUN/team" "$RUN/stdin"
}

# lock: let one "up" or "down" at a time work on .tss/run/. mkdir either creates the folder
# or fails, so two runs cannot both get it. It is removed when this script exits, also after
# Ctrl-C. A lock whose owner was killed outright is taken over.
lock() {
  local owner
  if ! mkdir "$RUN/lock" 2>/dev/null; then
    owner=$(cat "$RUN/lock/pid" 2>/dev/null || true)
    case "$owner" in *[!0-9]*) owner="" ;; esac
    if [ -z "$owner" ] || kill -0 "$owner" 2>/dev/null; then
      die "another $ME is running up or down in this checkout${owner:+ (pid $owner)}. Wait for it to finish, then run this again. If none is running, remove $RUN/lock."
    fi
    rm -rf "$RUN/lock"
    mkdir "$RUN/lock" 2>/dev/null || die "another $ME is running up or down in this checkout. Wait for it to finish, then run this again."
  fi
  printf '%s\n' "$$" > "$RUN/lock/pid"
  trap 'rm -rf "$RUN/lock"' EXIT
  trap 'exit 130' INT
  trap 'exit 143' HUP TERM
}

# wait_gone SECONDS: true once the recorded process has exited.
wait_gone() {
  local tries=$(( $1 * 5 ))
  while [ "$tries" -gt 0 ]; do
    our_tss_running || return 0
    sleep 0.2
    tries=$((tries - 1))
  done
  return 1
}

# use_running_tss: for status, get, set and restart-eva. Sets ADDR, or stops with a reason.
# The address comes only from the record of the TSS this script started and must be one of
# this machine's own, so these commands cannot be pointed at another host.
use_running_tss() {
  need curl; need python3
  our_tss_running || die "TSS is not running. Start it with: $0 up"
  ADDR=$(recorded addr)
  case "$ADDR" in
    ''|*[!0-9.]*) die "TSS is running (pid $(recorded pid)), but its address was not found yet: an earlier up did not finish. Run: $0 up" ;;
  esac
  is_local_address "$ADDR" || die "the recorded TSS address $ADDR is not an address of this machine (did the network change?). Run: $0 down, then $0 up"
}

# ----------------------------------------------------------------------------------------------
# up, step by step
# ----------------------------------------------------------------------------------------------

# Step 1: sets SRC (the TSS checkout) and COMMIT.
step_source() {
  local name="get TSS" wanted head pin
  pin="${TSS_COMMIT:-$TSS_PINNED_COMMIT}"

  if [ -n "${TSS_DIR:-}" ]; then
    SRC=$(cd "$TSS_DIR" 2>/dev/null && pwd -P) || fail_step 1 "$name" "TSS_DIR=$TSS_DIR is not a directory." "point TSS_DIR at a TSS checkout, or unset it to let this script clone one."
    [ -f "$SRC/src/server.c" ] || fail_step 1 "$name" "TSS_DIR=$SRC has no src/server.c." "point TSS_DIR at the top folder of a TSS checkout."
    COMMIT=$(git -C "$SRC" rev-parse --short=7 HEAD 2>/dev/null) || COMMIT="unknown"
    say "[1/8] TSS source: $SRC at $COMMIT (TSS_DIR, used as it is)"
    return 0
  fi

  need git
  SRC="$STATE/src"
  if [ ! -d "$SRC/.git" ]; then
    [ ! -e "$SRC" ] || fail_step 1 "$name" "$SRC exists but is not a git clone." "remove $SRC and run up again."
    say "[1/8] TSS source: cloning ${TSS_REPO:-$TSS_REPO_URL}"
    if ! git clone --quiet "${TSS_REPO:-$TSS_REPO_URL}" "$SRC" >"$RUN/clone.log" 2>&1; then
      rm -rf "$SRC"
      fail_step 1 "$name" "git clone of ${TSS_REPO:-$TSS_REPO_URL} failed: $(tail -n 1 "$RUN/clone.log")." "check the network, or set TSS_DIR to a TSS checkout you already have."
    fi
  fi

  if ! wanted=$(git -C "$SRC" rev-parse --verify --quiet "$pin^{commit}"); then
    git -C "$SRC" fetch --quiet origin >"$RUN/clone.log" 2>&1 || true
    wanted=$(git -C "$SRC" rev-parse --verify --quiet "$pin^{commit}") || fail_step 1 "$name" "commit $pin is not in $SRC." "check TSS_COMMIT, or remove $SRC to clone again."
  fi
  head=$(git -C "$SRC" rev-parse HEAD)
  if [ "$head" != "$wanted" ]; then
    git -C "$SRC" checkout --quiet --detach "$wanted" >"$RUN/clone.log" 2>&1 || fail_step 1 "$name" "git checkout of $pin failed: $(tail -n 1 "$RUN/clone.log")." "remove $SRC and run up again."
  fi
  # Files deleted from the clone are put back. Files TSS has rewritten (data/) are left alone.
  if [ -n "$(git -C "$SRC" ls-files --deleted | head -n 1)" ]; then
    say "[1/8] TSS source: restoring files that are missing from $SRC"
    git -C "$SRC" ls-files -z --deleted | xargs -0 git -C "$SRC" checkout --quiet "$wanted" -- >"$RUN/clone.log" 2>&1 \
      || fail_step 1 "$name" "$SRC is incomplete and git could not restore it: $(tail -n 1 "$RUN/clone.log")." "remove $SRC and run up again."
  fi
  COMMIT=$(git -C "$SRC" rev-parse --short=7 HEAD)
  say "[1/8] TSS source: $SRC at $COMMIT"
}

# Step 2: compile into .tss/build/ when the binary is missing or older than its sources.
step_build() {
  local name="build TSS" compiler stamp expected actual arg
  local -a args
  stamp="$SRC $COMMIT"
  if [ -x "$BIN" ] && [ "$(cat "$BUILD/stamp" 2>/dev/null || true)" = "$stamp" ] \
     && [ -z "$(find "$SRC/src" -type f -newer "$BIN" 2>/dev/null | head -n 1)" ]; then
    say "[2/8] Build: up to date"
    return 0
  fi

  compiler=$(c_compiler)
  expected="gcc ${TSS_BUILD_ARGS[*]} -o server.exe -lm"
  actual=$(tr -d '\r' 2>/dev/null < "$SRC/build.bat" | sed -n '1p' | sed 's/[[:space:]]*$//' || true)
  if [ "$actual" != "$expected" ]; then
    warn "build.bat in $SRC differs from the compile line in this script (written for $TSS_PINNED_COMMIT). If the build fails, update TSS_BUILD_ARGS in $0."
  fi

  say "[2/8] Build: compiling with $compiler"
  mkdir -p "$BUILD"
  rm -f "$BIN" "$BUILD/stamp"

  # TSS's ssu_sim.c has a declaration directly after "case SSU_OFF:". Compilers before gcc 11
  # and clang 18 (Apple clang 17) stop there with "expected expression". So that file is
  # compiled from a copy in .tss/build/ with an empty statement after the label, which changes
  # nothing in what the program does. The checkout is not edited.
  args=()
  for arg in "${TSS_BUILD_ARGS[@]}"; do
    if [ "$arg" = "$SSU_SIM" ] && [ -f "$SRC/$SSU_SIM" ]; then
      sed 's/^\([[:space:]]*case SSU_OFF:\)[[:space:]]*$/\1;/' "$SRC/$SSU_SIM" > "$BUILD/ssu_sim.c"
      args+=("-I$(dirname "$SSU_SIM")" "$BUILD/ssu_sim.c")
    else
      args+=("$arg")
    fi
  done

  if ! (cd "$SRC" && "$compiler" "${args[@]}" -o "$BIN" -lm) >"$RUN/build.log" 2>&1; then
    grep -m 5 'error:' "$RUN/build.log" >&2 || tail -n 15 "$RUN/build.log" >&2
    fail_step 2 "$name" "$compiler stopped with an error, shown above (full output: $RUN/build.log)." "if the error is in TSS's own code, this compiler does not accept it: update it (macOS: Software Update, Command Line Tools) or name another one, for example TSS_CC=gcc-14 $0 up. If a file is missing, the TSS checkout $SRC is incomplete."
  fi
  printf '%s\n' "$stamp" > "$BUILD/stamp"
}

# in_own_session PROGRAM: become PROGRAM, in a new session. The process id stays the same.
# A program in the terminal's session is listed when the terminal window is closed (macOS
# Terminal asks whether to terminate it) and gets the terminal's signals.
in_own_session() {
  exec python3 -I -c '
import os, sys
try:
    os.setsid()
except OSError:        # already leads a process group; TSS then relies on the ignored signals
    pass
os.execv(sys.argv[1], sys.argv[1:])' "$@"
}

# Step 3: start TSS in the background, unless the one this script started is still running.
step_start() {
  local name="start TSS" busy port pid addresses tries
  addresses=$(local_addresses | tr '\n' ' ')

  # shellcheck disable=SC2086  # the addresses are separate arguments
  if ! busy=$(ports_in_use "$PORT" $addresses); then
    port="${busy%%,*}"; port="${port%% and more}"; port="${port##*:}"
    fail_step 3 "$name" "port $PORT or a team port is already in use by another program ($busy)." "stop that program. If it is a TSS started by hand, press Enter in its terminal. If this script started it from another checkout or git worktree, run $ME down there. To see who has the port: lsof -nP -i :$port"
  fi

  # TSS exits when its standard input gets a line or closes. A named pipe that TSS itself
  # holds open for reading and writing never does either, until "down" writes a line to it.
  rm -f "$RUN/stdin"
  mkfifo "$RUN/stdin" || fail_step 3 "$name" "could not create the pipe $RUN/stdin." "check that $RUN is on a normal local disk."
  if [ -f "$LOG" ]; then mv -f "$LOG" "$LOG.previous"; fi
  : > "$LOG"

  # TSS finds data/ and frontend/ relative to its working directory, so it runs inside its
  # checkout. The subshell exits at once, which leaves TSS running on its own, in a session
  # of its own and with the hangup and interrupt signals ignored: closing the terminal or
  # pressing Ctrl-C there does not reach it.
  (
    trap '' HUP INT
    cd "$SRC" || exit 1
    [ -p "$RUN/stdin" ] || exit 1      # "<>" on a missing pipe would make a plain file: end-of-file for TSS
    in_own_session "$BIN" <> "$RUN/stdin" >> "$LOG" 2>&1 &
    printf '%s\n' "$!" > "$RUN/pid"
  ) || fail_step 3 "$name" "could not enter $SRC, or the pipe $RUN/stdin is gone." "run up again."
  pid=$(recorded pid)
  printf '%s\n' "$BIN" > "$RUN/bin"
  printf '%s\n' "$SRC" > "$RUN/src"
  printf '%s\n' "$COMMIT" > "$RUN/commit"
  start_time "$pid" > "$RUN/started"
  # The process starts as python3 (in_own_session) and becomes TSS a moment later.
  tries=25
  while [ "$tries" -gt 0 ] && ! our_tss_running && kill -0 "$pid" 2>/dev/null; do
    sleep 0.2
    tries=$((tries - 1))
  done
  say "[3/8] Start: TSS started in the background (pid $pid)"
}

# tss_died NUMBER NAME: stop with the reason when TSS is no longer running.
tss_died() {
  local reason
  our_tss_running && return 0
  reason=$(grep -E 'failed|Failed|rror' "$LOG" 2>/dev/null | tail -n 1 || true)
  clear_run_record
  fail_step "$1" "$2" "TSS exited right after it started (${reason:-no message}; log: $LOG)." "if the log says bind() failed, another program has port $PORT (lsof -nP -i :$PORT). Then run up again."
}

# Step 4: sets ADDR and GROUPS_JSON. An address counts when it answers on the TSS port with
# exactly the groups.json that lies in the checkout this script's TSS runs from.
answers_as_our_tss() {   # ADDR
  local on_disk status=0
  GROUPS_JSON=$(http_get "$1" /data/groups.json 1 2>/dev/null) || status=$?
  if [ "$status" -eq 22 ]; then HTTP_ERROR_AT="$1"; fi   # curl: a server answered, with an error such as 404
  [ "$status" -eq 0 ] || return 1
  on_disk=$(cat "$SRC/data/groups.json" 2>/dev/null) || return 1
  [ -n "$GROUPS_JSON" ] && [ "$GROUPS_JSON" = "$on_disk" ]
}

step_find_address() {
  local name="find the TSS address" candidates candidate deadline before likely
  before=$(recorded addr)
  # Only this machine's own addresses are asked, the one TSS most likely bound first.
  candidates=$(local_addresses | tr '\n' ' ')

  deadline=$((SECONDS + 15))
  while [ "$SECONDS" -lt "$deadline" ]; do
    tss_died 4 "$name"
    for candidate in $candidates; do
      if answers_as_our_tss "$candidate"; then
        ADDR="$candidate"
        printf '%s\n' "$ADDR" > "$RUN/addr"
        say "[4/8] Address: TSS answers on $ADDR:$PORT"
        return 0
      fi
    done
    if [ -n "$HTTP_ERROR_AT" ] && [ ! -f "$SRC/data/groups.json" ]; then break; fi
    sleep 0.5
  done
  if [ -n "$HTTP_ERROR_AT" ]; then
    fail_step 4 "$name" "TSS answers on $HTTP_ERROR_AT:$PORT, but GET /data/groups.json fails with an HTTP error (404 when the file is missing): TSS serves its files from $SRC, and data/ or frontend/ there is missing or damaged." "$0 down, then $0 up, which puts missing files back in .tss/src. In a TSS_DIR checkout restore them yourself (git status shows what is gone)."
  fi
  if grep -q 'Failed to bind' "$LOG" 2>/dev/null; then
    fail_step 4 "$name" "TSS could not bind one of its UDP ports ($(grep 'Failed to bind' "$LOG" | tail -n 1))." "$0 down, stop the program that uses ports $PORT to $((PORT + 10)), then run up again."
  fi
  likely="TSS most likely bound ${candidates%% *}"
  if [ -n "$before" ]; then likely="TSS was on $before before, so the network has changed"; fi
  fail_step 4 "$name" "TSS (pid $(recorded pid)) is running but nothing answered GET /data/groups.json on port $PORT within 15 s on any of: $candidates($likely)." "if a VPN or a virtual machine adapter is active, disconnect or disable it first. Then $0 down and $0 up. See Troubleshooting in tools/tss/README.md."
}

# Step 5: make TSS list this machine as a team device. Sets the device_* variables.
step_register() {
  local name="register this machine" summary reply
  summary=$(groups_summary "$ADDR") || fail_step 5 "$name" "could not read TSS's device list." "open http://$ADDR:$PORT/data/groups.json in a browser and check it is JSON."
  if [ "$(field device_index "$summary")" = "-1" ]; then
    # Any valid packet from a new address registers it. The Ack shows TSS has handled it.
    reply=$(subscribe_uia "$ADDR" 4 ack) || fail_step 5 "$name" "no Ack from $ADDR:$PORT over UDP within 4 s ($(printf '%s' "$reply" | tr '\n' ' '))." "allow incoming connections for server.exe if a firewall asked, then run up again."
    fetch_groups || fail_step 5 "$name" "TSS stopped answering on http://$ADDR:$PORT." "$0 status"
    summary=$(groups_summary "$ADDR") || fail_step 5 "$name" "could not read TSS's device list." "run up again."
  fi
  DEVICE_ADDRESS=$(field device_address "$summary")
  DEVICE_INDEX=$(field device_index "$summary")
  DEVICE_GROUP=$(field device_group "$summary")
  GROUP_A_TEAM=$(field group_a_team "$summary")
  GROUP_B_TEAM=$(field group_b_team "$summary")
  [ "$DEVICE_INDEX" != "-1" ] || fail_step 5 "$name" "TSS acknowledged the packet but lists no TEAM device with address $DEVICE_ADDRESS." "look at http://$ADDR:$PORT/data/groups.json; a VPN or a second adapter can change the address packets leave from."
  say "[5/8] Device: this machine ($DEVICE_ADDRESS) is device $DEVICE_INDEX in TSS's list"
}

# Step 6: device -> group A -> team.
step_assign() {
  local name="assign the device" code summary did=""
  if [ "$DEVICE_GROUP" != "0" ]; then
    code=$(http_post "$ADDR" /groups "device=$DEVICE_INDEX&group=0")
    [ "$code" = "201" ] || fail_step 6 "$name" "POST /groups device=$DEVICE_INDEX&group=0 answered $code, expected 201." "assign the device on the web page http://$ADDR:$PORT/ and run up again."
    did="device put in group A"
  fi
  if [ "$GROUP_A_TEAM" != "$TEAM" ]; then
    [ "$GROUP_B_TEAM" != "$TEAM" ] || fail_step 6 "$name" "team $TEAM is already fed by group B, and TSS allows a team in one group only." "on the web page http://$ADDR:$PORT/ take team $TEAM off group B, or use another --team."
    code=$(http_post "$ADDR" /groups "group=0&team=$TEAM")
    [ "$code" = "201" ] || fail_step 6 "$name" "POST /groups group=0&team=$TEAM answered $code, expected 201." "set the team of group A on the web page http://$ADDR:$PORT/ and run up again."
    did="${did:+$did, }group A now feeds team $TEAM"
  fi
  if [ -n "$did" ]; then
    fetch_groups || fail_step 6 "$name" "TSS stopped answering on http://$ADDR:$PORT." "$0 status"
    summary=$(groups_summary "$ADDR") || fail_step 6 "$name" "could not read TSS's device list." "run up again."
    if [ "$(field device_group "$summary")" != "0" ] || [ "$(field group_a_team "$summary")" != "$TEAM" ]; then
      fail_step 6 "$name" "TSS answered 201 but groups.json still shows device group $(field device_group "$summary") and group A team $(field group_a_team "$summary")." "run up again; if it repeats, assign on the web page http://$ADDR:$PORT/."
    fi
  fi
  say "[6/8] Assignment: device in group A, group A feeds team $TEAM (${did:-already so})"
}

# set_started true|false: write status.started and confirm by reading back. TSS answers 304
# to this POST whether or not anything changed, so only the read-back counts.
set_started() {
  local code tries=5
  code=$(http_post "$ADDR" / "team=$TEAM&eva.status.started=$1")
  [ "$code" = "304" ] || { STARTED_PROBLEM="POST / team=$TEAM&eva.status.started=$1 answered $code, expected 304"; return 1; }
  while [ "$tries" -gt 0 ]; do
    if fetch_eva; then
      if eva_started; then [ "$1" = "true" ] && return 0; else [ "$1" = "false" ] && return 0; fi
    fi
    sleep 0.3
    tries=$((tries - 1))
  done
  STARTED_PROBLEM="TSS answered 304 but EVA.json still does not show status.started=$1"
  return 1
}

# Step 7: start the EVA simulation of the team.
step_start_eva() {
  local name="start the EVA"
  fetch_eva || fail_step 7 "$name" "could not read http://$ADDR:$PORT/data/instances/$TEAM/EVA.json." "$0 status"
  if eva_started; then
    say "[7/8] EVA: team $TEAM already started"
    return 0
  fi
  set_started true || fail_step 7 "$name" "$STARTED_PROBLEM." "run up again; if it repeats, look at $LOG."
  say "[7/8] EVA: started for team $TEAM"
}

# Step 8: the same thing a client does first: Subscribe UIA, expect Ack 0, then telemetry.
step_verify() {
  local name="verify telemetry" reply ack seen
  if reply=$(subscribe_uia "$ADDR" 5 telemetry); then
    say "[8/8] Verified: Ack 0 and UIA telemetry $(field uia "$reply") received over UDP"
    return 0
  fi
  ack=$(field ack "$reply")
  case "$ack" in
    none) seen="no Ack arrived from $ADDR:$PORT within 5 s" ;;
    0)    seen="Ack 0 arrived but no UIA telemetry packet followed within 5 s" ;;
    1)    seen="TSS answered Ack 1: this machine's address is not assigned to a group with a team" ;;
    *)    seen="TSS answered Ack $ack" ;;
  esac
  fail_step 8 "$name" "$seen." "run up again. If it repeats: another program on this machine may be talking to TSS and taking the replies (a backend or the Unity editor), or a firewall blocks UDP $PORT."
}

print_summary() {
  local reach="this address only, not localhost" address others=""
  case "$ADDR" in 127.*) reach="loopback only: this machine has no other IPv4 address" ;; esac
  for address in $(local_addresses); do
    case "$address" in "$ADDR"|127.*) ;; *) others="${others:+$others, }$address" ;; esac
  done
  cat <<EOF

TSS is up and verified.
  Address      $ADDR:$PORT   (UDP stream protocol and HTTP; $reach)
  Web page     http://$ADDR:$PORT/
  Team         $TEAM   (this machine is a device in group A, which feeds team $TEAM)
  Legacy UDP   $ADDR:$((PORT + 1 + TEAM))   (request/reply port of team $TEAM)
  EVA.json     http://$ADDR:$PORT/data/instances/$TEAM/EVA.json
  Log          $LOG   (TSS writes it in blocks, so it lags)
EOF
  if [ -n "$others" ]; then
    cat <<EOF

Note: this machine has more than one address. TSS answers on $ADDR only, not on $others.
  A headset or a second machine reaches TSS only on the network of $ADDR. If that is a VPN
  or a virtual machine adapter and not your Wi-Fi, disconnect or disable it, then run
  $0 down and $0 up.
EOF
  fi
  cat <<EOF

Next:
  $0 status                    what is running, switches, device
  $0 set uia.eva_power true    flip a switch without hardware
  $0 get uia                   print one section of EVA.json
  $0 restart-eva               reset and start the EVA again
  $0 down                      stop TSS
EOF
}

# ----------------------------------------------------------------------------------------------
# Commands
# ----------------------------------------------------------------------------------------------

cmd_up() {
  local wanted_src="$STATE/src"
  need curl; need python3
  mkdir -p "$RUN"
  lock

  if our_tss_running; then
    SRC=$(recorded src); COMMIT=$(recorded commit)
    say "[1/8] TSS source: $SRC at $COMMIT"
    say "[2/8] Build: not needed, TSS is running"
    say "[3/8] Start: already running (pid $(recorded pid))"
    if [ -n "${TSS_DIR:-}" ]; then wanted_src=$(cd "$TSS_DIR" 2>/dev/null && pwd -P) || wanted_src="$TSS_DIR"; fi
    if [ "$wanted_src" != "$SRC" ]; then
      warn "the running TSS comes from $SRC, not from ${TSS_DIR:+TSS_DIR=}$wanted_src. Run '$0 down' first to change it."
    fi
    case "${TSS_COMMIT:-$COMMIT}" in
      "$COMMIT"*) ;;
      *) case "$COMMIT" in
           "$TSS_COMMIT"*) ;;
           *) warn "the running TSS is commit $COMMIT, not TSS_COMMIT=$TSS_COMMIT. Run '$0 down' first to change version." ;;
         esac ;;
    esac
  else
    if [ -z "${TSS_DIR:-}" ]; then need git; fi
    clear_run_record
    step_source
    step_build
    step_start
  fi
  step_find_address
  step_register
  step_assign
  step_start_eva
  step_verify
  printf '%s\n' "$TEAM" > "$RUN/team"
  print_summary
}

cmd_down() {
  local pid
  if [ ! -d "$RUN" ]; then say "TSS is not running."; return 0; fi
  lock
  pid=$(recorded pid)
  if ! our_tss_running; then
    if [ -n "$pid" ]; then
      clear_run_record
      say "TSS is not running (the recorded process $pid is gone). Record cleared."
    else
      say "TSS is not running."
    fi
    return 0
  fi

  # The polite way: a line on its standard input. TSS notices within one loop pass (about 1.2 s).
  if [ -p "$RUN/stdin" ]; then
    printf 'quit\n' 1<> "$RUN/stdin" || true
  fi
  if ! wait_gone 10; then
    # Still the process this script started (checked again by wait_gone): signal that pid only.
    kill "$pid" 2>/dev/null || true
    if ! wait_gone 5; then
      kill -KILL "$pid" 2>/dev/null || true
      wait_gone 3 || die "TSS (pid $pid) did not stop. Check it with: ps -p $pid"
    fi
  fi
  clear_run_record
  say "TSS stopped (pid $pid). Log: $LOG"
}

cmd_status() {
  local summary index group team_of_group uia="" dcu=""
  if ! our_tss_running; then
    say "TSS       not running   (start it with: $0 up)"
    return 1
  fi
  if [ -z "$(recorded addr)" ]; then
    say "TSS       running, pid $(recorded pid), commit $(recorded commit); address not found yet   (an earlier up did not finish; run: $0 up)"
    return 1
  fi
  use_running_tss
  say "TSS       running, pid $(recorded pid), commit $(recorded commit)"
  say "Address   $ADDR:$PORT   web page http://$ADDR:$PORT/"
  say "Team      $TEAM   legacy UDP port $((PORT + 1 + TEAM))   http://$ADDR:$PORT/data/instances/$TEAM/EVA.json"
  if ! fetch_eva; then
    say "EVA       unknown: TSS did not answer on http://$ADDR:$PORT (try: $0 down, then $0 up)"
    return 1
  fi
  if eva_started; then say "EVA       started"; else say "EVA       not started   (start it with: $0 up)"; fi
  {
    IFS= read -r uia || true
    IFS= read -r dcu || true
  } <<EOF
$(eva_query switches)
EOF
  say "UIA       $uia"
  say "DCU       $dcu"

  if fetch_groups && summary=$(groups_summary "$ADDR"); then
    index=$(field device_index "$summary"); group=$(field device_group "$summary")
    case "$group" in
      0) team_of_group=$(field group_a_team "$summary"); group="A" ;;
      1) team_of_group=$(field group_b_team "$summary"); group="B" ;;
      *) team_of_group="-1" ;;
    esac
    if [ "$index" = "-1" ]; then
      say "Device    this machine ($(field device_address "$summary")) is not registered   (run: $0 up)"
    elif [ "$team_of_group" = "-1" ]; then
      say "Device    this machine ($(field device_address "$summary")) is registered but not assigned to a team   (run: $0 up)"
    else
      say "Device    this machine ($(field device_address "$summary")) is assigned: group $group, team $team_of_group"
    fi
  else
    say "Device    unknown: could not read http://$ADDR:$PORT/data/groups.json"
  fi
  say "Log       $LOG"
}

cmd_get() {   # [SECTION]
  local section="${1:-}"
  if [ -n "$section" ]; then
    case " $SECTIONS " in
      *" $section "*) ;;
      *) die "unknown section '$section'. Sections: $SECTIONS" ;;
    esac
  fi
  use_running_tss
  fetch_eva || die "TSS did not answer on http://$ADDR:$PORT/data/instances/$TEAM/EVA.json. Try: $0 status"
  if [ -n "$section" ]; then eva_query section "$section"; else eva_query section; fi
}

cmd_set() {   # PATH VALUE
  local path="$1" value="$2" section before after code problem hint="" status=0

  path="${path#eva.}"
  # What may be sent is decided here, before anything goes to TSS.
  case "$path" in
    *[!0-9]*) ;;
    *) die "refused: '$path' looks like a legacy UDP command. This tool does not use the legacy write route; command 2020 crashes TSS (docs/shared/tss-reference.md, section 5)." ;;
  esac
  case "$path" in
    spec|spec.*) die "refused: this tool sends nothing under 'spec'. The bare spec.* routes crash TSS; eva.spec.* is safe and can be sent by hand (docs/shared/tss-reference.md, sections 5 and 6)." ;;
  esac
  case "$path" in
    *[!A-Za-z0-9_.]*|.*|*.|*..*) die "PATH must look like section.field, for example uia.eva_power; got '$path'." ;;
    *.*) ;;
    *) die "PATH must name a field inside a section, for example uia.eva_power; got '$path'." ;;
  esac
  section="${path%%.*}"
  case " $SECTIONS " in
    *" $section "*) ;;
    *) die "unknown section '$section'. Sections: ${SECTIONS% spec}" ;;
  esac
  [ "${#path}" -le 100 ] || die "PATH is too long."
  case "$value" in
    ''|*[!A-Za-z0-9_.+\ -]*) die "VALUE may contain letters, digits, spaces and _ . + - only; got '$value'. Use true, false, a number or a plain word." ;;
  esac
  case "$value" in
    ' '*|*' ') die "VALUE must not begin or end with a space; got '$value'." ;;
    [Ii][Nn][Ff]*|[+-][Ii][Nn][Ff]*|[Nn][Aa][Nn]*|[+-][Nn][Aa][Nn]*|0[xX]*|[+-]0[xX]*) die "VALUE '$value' is not supported; use a plain decimal number." ;;
  esac
  [ "${#value}" -le 100 ] || die "VALUE is too long."

  use_running_tss
  fetch_eva || die "TSS did not answer on http://$ADDR:$PORT/data/instances/$TEAM/EVA.json. Try: $0 status"
  before=$(eva_query value "$path") || die "there is no '$path' in team $TEAM's EVA.json, so nothing was sent. See the names with: $0 get $section"
  problem=$(eva_query problem "$path" "$value")
  [ -z "$problem" ] || die "$problem Nothing was sent."

  code=$(http_post "$ADDR" / "team=$TEAM&eva.$path=$value")
  [ "$code" = "304" ] || die "POST / team=$TEAM&eva.$path=$value answered $code, expected 304. Nothing was confirmed; try: $0 status"

  # 304 is also the answer when nothing changed, so read the value back.
  fetch_eva || die "the value was sent, but TSS did not answer the read-back. Try: $0 get $section"
  after=$(eva_query check "$path" "$value") || status=$?
  if [ "$status" -ne 0 ]; then
    case "$section" in
      telemetry|ssu|spm) hint=" TSS's simulation rewrites telemetry and some ssu and spm values on every pass." ;;
    esac
    die "$path did not change to '$value': team $TEAM's EVA.json now has $path = ${after:-nothing} (it was $before).$hint"
  fi
  say "$path = $after   (team $TEAM, was $before)"
}

cmd_restart_eva() {
  use_running_tss
  set_started false || die "reset failed: $STARTED_PROBLEM."
  set_started true || die "reset worked, but the start failed: $STARTED_PROBLEM."
  say "EVA restarted for team $TEAM: status.started went to false, then true. Switches keep their positions."
}

# ----------------------------------------------------------------------------------------------
# Main
# ----------------------------------------------------------------------------------------------

main() {
  local team_option="" command="" first="" second="" extra=0

  while [ $# -gt 0 ]; do
    case "$1" in
      --team)
        [ $# -ge 2 ] || die "--team needs a number from 0 to 9."
        team_option="$2"; shift 2; continue ;;
      --team=*)
        team_option="${1#--team=}"; shift; continue ;;
      -h|--help)
        if [ -z "$command" ]; then command="help"; shift; continue; fi ;;
      -*)
        [ -n "$command" ] || die "unknown option '$1'. Run: $0 help" ;;
    esac
    if [ -z "$command" ]; then command="$1"
    elif [ -z "$first" ]; then first="$1"
    elif [ -z "$second" ]; then second="$1"
    else extra=$((extra + 1)); fi
    shift
  done

  if [ -n "$team_option" ]; then TEAM="$team_option"
  elif [ -n "${TSS_TEAM:-}" ]; then TEAM="$TSS_TEAM"
  elif [ -f "$RUN/team" ]; then TEAM=$(recorded team)
  else TEAM="0"; fi
  case "$TEAM" in
    [0-9]) ;;
    *) die "the team must be one digit, 0 to 9; got '$TEAM'." ;;
  esac

  case "$command" in
    up)
      [ -z "$first" ] || die "up takes no arguments besides --team N."
      cmd_up ;;
    down)
      [ -z "$first" ] || die "down takes no arguments."
      cmd_down ;;
    status)
      [ -z "$first" ] || die "status takes no arguments besides --team N."
      cmd_status ;;
    get)
      [ -z "$second" ] || die "get takes at most one section. Run: $0 help"
      cmd_get "$first" ;;
    set)
      if [ -z "$first" ] || [ -z "$second" ] || [ "$extra" -ne 0 ]; then
        die "set needs PATH and VALUE, for example: $0 set uia.eva_power true"
      fi
      cmd_set "$first" "$second" ;;
    restart-eva)
      [ -z "$first" ] || die "restart-eva takes no arguments besides --team N."
      cmd_restart_eva ;;
    help)
      usage ;;
    "")
      usage >&2
      exit 2 ;;
    *)
      die "unknown command '$command'. Run: $0 help" ;;
  esac
}

main "$@"
