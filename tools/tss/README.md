# tools/tss: run NASA's telemetry server locally

`tss.sh` gets NASA's Telemetry Stream Server (TSS), builds it and starts it in the background on your machine.
It then registers your machine as a team device, assigns it to a team, starts the EVA and checks that telemetry arrives.
After that a client on this machine can subscribe and get data, and you can flip switches from the command line without hardware.

## The one command

From the repository root:

```bash
tools/tss/tss.sh up
```

Run it again whenever you are unsure of the state. It skips what is already done and verifies again. The first run clones and compiles and took 16 s here; a repeat run took 3 s.

## What the output means

```text
[1/8] TSS source: <repository>/.tss/src at 0fa19a4
[2/8] Build: compiling with gcc
[3/8] Start: TSS started in the background (pid 10520)
[4/8] Address: TSS answers on 192.0.2.2:14141
[5/8] Device: this machine (192.0.2.2) is device 0 in TSS's list
[6/8] Assignment: device in group A, group A feeds team 0 (device put in group A, group A now feeds team 0)
[7/8] EVA: started for team 0
[8/8] Verified: Ack 0 and UIA telemetry 000000000000 received over UDP

TSS is up and verified.
  Address      192.0.2.2:14141   (UDP stream protocol and HTTP; this address only, not localhost)
  Web page     http://192.0.2.2:14141/
  Team         0   (this machine is a device in group A, which feeds team 0)
  Legacy UDP   192.0.2.2:14142   (request/reply port of team 0)
  EVA.json     http://192.0.2.2:14141/data/instances/0/EVA.json
  Log          <repository>/.tss/run/tss.log   (TSS writes it in blocks, so it lags)
```

| Line | Meaning |
|---|---|
| Address | The only address TSS listens on. Give this address and port 14141 to your client, for the UDP stream protocol and for HTTP. Your address will differ from the one shown. |
| Web page | NASA's control page, the one staff use at Test Week. Open it in a browser to see and flip switches. |
| Team | The team whose data your device receives. TSS holds ten teams, 0 to 9. |
| Legacy UDP | The request/reply port for this team: 14142 plus the team number. |
| EVA.json | The team's whole state as JSON over HTTP. |
| Log | TSS's own output. It appears in 4 KB blocks and when TSS stops, so it is usually behind. Error messages appear at once. |
| `[8/8] Verified` | The script did what a client does first: it sent Subscribe UIA, got Ack 0 and then a UIA telemetry packet. The twelve hex digits are the six UIA switch bytes. |

If this machine has more than one address, a `Note` follows the summary. It names the addresses TSS is not on. Read it before you give the address to a headset: see the VPN row under Troubleshooting.

If a step fails, `up` prints one line that names the step, what it saw and what to try, and exits with status 1. TSS is left running if it had started, so you can look at it; `down` stops it. If `up` was interrupted before step 4, `status` says that the address was not found yet; run `up` again and it finishes the job.

Only one `up` or `down` runs at a time in a checkout. A second one stops at once with `another tss.sh is running`.

## The other commands

| Command | Example | What it does |
|---|---|---|
| `status` | `tools/tss/tss.sh status` | Running or not, address, team, EVA started or not, the UIA and DCU switch values, and whether this machine is an assigned device. Exits 1 when TSS is not running. |
| `set PATH VALUE` | `tools/tss/tss.sh set uia.eva_power true` | Sets one value in the team's `EVA.json`, reads it back and prints it. Fails if the value did not change to what you asked. A switch or flag takes `true` or `false` only. |
| `get [SECTION]` | `tools/tss/tss.sh get uia` | Prints one section of the team's `EVA.json` as JSON, or all of it with no section. Sections: `uia dcu telemetry error imu status ssu spm spec`. |
| `restart-eva` | `tools/tss/tss.sh restart-eva` | Resets the EVA simulation and starts it again. Switches keep their positions. |
| `down` | `tools/tss/tss.sh down` | Stops the TSS this script started and waits until it has exited. Fine to run when nothing is running. |
| `help` | `tools/tss/tss.sh help` | Usage. |

More `set` examples: `set dcu.oxy false`, `set error.fan_error true`, `set imu.posx -5600.5`. `PATH` is the key in `EVA.json` without the leading `eva.`; `get` shows the names. `VALUE` is `true`, `false`, a number or a plain word, and it must be the kind the field holds now.

`set` refuses, before sending anything:

- any path under `spec`. The tool refuses the whole section by design: the bare `spec.*` routes crash TSS ([reference, HTTP](../../docs/shared/tss-reference.md#http-tcp-14141)). `eva.spec.*` is safe; to put rock data in for a test, send those `POST /` requests by hand as [reference section 6](../../docs/shared/tss-reference.md#6-payload-devices) describes.
- a word other than `true` or `false` for a switch or flag (`True`, `on`, `1`, a typing mistake), and a word for a field that holds a number. TSS would store the word as text, and the UDP stream would then report the switch as 0.
- a value that begins or ends with a space, and a number too large to store (`1e400`), which TSS turns into `null`.
- legacy command numbers such as `2020`. This tool never writes through the legacy UDP route ([reference, legacy](../../docs/shared/tss-reference.md#legacy-requestreply-udp-14142--team-number)).
- a path that is not in the team's `EVA.json`, so a typing mistake is caught instead of being answered with `304`.

Team: `--team N` or the environment variable `TSS_TEAM` selects the team, 0 to 9, for any command, for example `tools/tss/tss.sh up --team 3`. Later commands use the team of the last `up`. After `down` the default is 0 again.

## Requirements

- bash, git, a C compiler (`gcc`, or `cc` when there is no `gcc`), curl, python3. No Python packages.
- macOS: the Xcode Command Line Tools provide git, the compiler and python3: `xcode-select --install`.
- Ubuntu: `sudo apt-get install git build-essential curl python3`.
- The script never uses `sudo`. It tells you which tool is missing.
- The compiler is needed only when TSS has to be built. `TSS_CC` names another one, for example `TSS_CC=gcc-14 tools/tss/tss.sh up`.
- Compiler version: TSS's `ssu_sim.c` has a declaration directly after a `case` label, which gcc before 11 and clang before 18 (Apple clang before 17, Command Line Tools before 16.3) reject with `expected expression`. The script compiles that one file from a copy in `.tss/build/` with a `;` added after the label, so those compilers work too. Built and run here with gcc 10 and 13 and clang 15, 17 and 18; the Apple version numbers are from Apple's published table, not from a run.

## Where things are kept

Everything is under `.tss/` at the repository root, which git ignores. Delete the folder to start from nothing (run `down` first).

| Path | Content |
|---|---|
| `.tss/src/` | The script's own clone of https://github.com/SUITS-Techteam/TSS2027 at commit `0fa19a4` (2026-12-03), the version the team's documents describe. TSS rewrites `data/groups.json` and `data/instances/` inside its source folder while it runs; that is why it gets its own clone. |
| `.tss/build/server.exe` | The compiled server. Rebuilt only when it is missing, the commit changed or a source file is newer. |
| `.tss/build/ssu_sim.c` | The corrected copy of one TSS source file that the build uses (see Requirements). |
| `.tss/run/tss.log` | TSS's output. The previous run is `tss.log.previous`. |
| `.tss/run/` (other files) | What is needed to find and stop TSS: process id, start time, address, team, and the pipe that keeps TSS's input open. `build.log` and `clone.log` hold the output of the last build and clone. `lock/` exists while an `up` or `down` runs. |

Environment variables:

| Variable | Effect |
|---|---|
| `TSS_TEAM` | Team number when `--team` is not given. |
| `TSS_COMMIT` | Check out this commit instead of `0fa19a4`, for example `TSS_COMMIT=7dfc42b` for the build the documents described before 2026-12-04. Run `down` first. |
| `TSS_DIR` | Use this existing TSS checkout instead of `.tss/src/`. The script never fetches, checks out, restores or edits anything in it. It compiles it into `.tss/build/` and runs TSS inside it, and a running TSS writes `data/groups.json` and `data/instances/` there. Run `down` first: while a TSS is running, `up` keeps using that one and warns. |
| `TSS_REPO` | Clone from this URL or path instead of GitHub. |
| `TSS_CC` | Build with this compiler instead of `gcc` or `cc`. Used only when a build is needed; remove `.tss/build/` to force one. |

The script talks only to the TSS it started, on this machine's own address. There is no option to name another host. `up` asks only this machine's own addresses, and `status`, `get`, `set` and `restart-eva` stop if the recorded address is not one of them. `down` stops only the recorded process, after checking the process id, start time and program path.

`.tss/` belongs to the checkout the script is in, also when the script is run through a symbolic link. Each git worktree has its own `.tss/`, but one machine runs one TSS: the ports are the same.

## TSS quirks, in practice

| Quirk | What it means for you | Reference |
|---|---|---|
| TSS binds one address, and it is not `localhost` unless the machine has no other IPv4 address (Wi-Fi off) | Use the address `up` prints, not `127.0.0.1`. TSS picks the last non-loopback IPv4 address it finds, so the address changes with the network you are on. If you change networks, run `down` and `up`. | [Running TSS for development](../../docs/shared/tss-reference.md#running-tss-for-development) |
| About 1.2 s between updates | TSS does everything in one loop that takes about 1.2 s. Telemetry packets arrive that far apart, a flipped switch shows up in the stream up to 1.2 s later, and each command of this script waits about a second per request. | [Behaviour](../../docs/shared/tss-reference.md#behaviour) |
| The simulation ignores switches | `set` changes the switch states that the stream and `EVA.json` report. Suit telemetry does not react: tanks do not vent or fill, and the suit does not pressurize. Rehearsing those steps needs a mock. | [Section 4](../../docs/shared/tss-reference.md#4-suit-telemetry-and-the-simulation) |
| The DCU battery byte is live only from `0fa19a4` | On the default build, `set dcu.batt true` changes `EVA.json` and byte 0 of the DCU packet: after `set dcu.batt true` and `set dcu.pump true` the DCU data was `010000000100` (measured 2026-12-05). On builds before `0fa19a4`, such as `TSS_COMMIT=7dfc42b`, byte 0 stays 0: the same two commands gave `000000000100`. A packet does not say which build sent it. | [DCU, device 1](../../docs/shared/tss-reference.md#dcu-device-1) |
| A device is its IP address | A client on this machine is the same device as this script. `up` sends a packet itself, so a running client loses the stream until its next Subscribe; clients should resend Subscribe every few seconds anyway. `status`, `get`, `set` and `restart-eva` use HTTP only and do not disturb a client. A headset has its own address: after it sends its first packet, put it in group A on the web page. | [Behaviour](../../docs/shared/tss-reference.md#behaviour) |
| A restart resets every team | After `down` and `up`, switches, position and payload progress are back at defaults. Device and team assignments survive. | [Behaviour](../../docs/shared/tss-reference.md#behaviour) |
| `304` means nothing | TSS answers `304` to a write whether or not it changed anything. That is why `set` and `restart-eva` read the value back. | [HTTP](../../docs/shared/tss-reference.md#http-tcp-14141) |
| The simulation owns some values | TSS rewrites `telemetry` and some `ssu` and `spm` values on every pass. A `set` there can be overwritten at once, and the script then reports that the value did not change. Seen here with `telemetry.heart_rate` and `ssu.status`; `spm.mode` and `ssu.power` kept the new value. | [Section 4](../../docs/shared/tss-reference.md#4-suit-telemetry-and-the-simulation) |

## Troubleshooting

| What you see | Cause | What to do |
|---|---|---|
| `step 3 of 8 (start TSS) failed: port 14141 or a team port is already in use` | Another program holds TCP 14141 or one of UDP 14141 to 14151. Usually a TSS started by hand, a TSS this script started from another checkout or git worktree, or one whose `.tss/` folder was deleted while it ran. | The message lists the busy ports and ends with the `lsof` command that shows the process. A TSS in a terminal stops when you press Enter there. One started from another checkout stops with `tools/tss/tss.sh down` there. Otherwise `kill` the process id that `lsof` shows. Then `up`. |
| `missing dependency: a C compiler (gcc or cc)` | No compiler. | macOS: `xcode-select --install`. Ubuntu: `sudo apt-get install build-essential`. |
| `step 2 of 8 (build TSS) failed` | The compiler rejected TSS's source, or a source file is missing. The first error lines are printed; the full output is in `.tss/run/build.log`. | `error: expected expression` or `a label can only be part of a statement` at `ssu_sim.c:275` means an old compiler met the line the script normally corrects (see Requirements); with `TSS_COMMIT` or `TSS_DIR` that line may differ. Update the Command Line Tools (Software Update) or name a newer compiler: `TSS_CC=gcc-14 tools/tss/tss.sh up`. `No such file` means the checkout is incomplete: `up` restores `.tss/src/` itself, a `TSS_DIR` checkout is yours to restore. |
| The address `up` prints is not your Wi-Fi address, the `Note` after the summary, or the headset cannot reach TSS | Another adapter comes after Wi-Fi, so TSS bound to it. On a Mac: Parallels or VMware host-only adapters (present even with no VM running), UTM (`bridge100`), a VPN or Tailscale (`utun`), iPhone tethering. On Linux: Docker's `docker0`. | `down`, disconnect the VPN or disable the adapter, `up`. Check that the printed address is on the network the headset uses. |
| `step 4 of 8 (find the TSS address) failed`, nothing answered within 15 s | On a TSS that was running: the network changed, or a VPN went up or down, and TSS is still bound to an address that is gone. On a fresh start: TSS bound an address this machine cannot reach itself, which a VPN adapter can cause. | Disconnect the VPN or disable the adapter, `down`, then `up`. |
| `step 4 of 8 (find the TSS address) failed: ... fails with an HTTP error` | `data/` or `frontend/` is missing from the checkout TSS runs in, so TSS answers 404. | `down`, then `up`: it puts missing files back in `.tss/src/`. A `TSS_DIR` checkout is yours to restore. |
| `another tss.sh is running up or down in this checkout` | Two commands at once, for example an editor task and a terminal. | Wait for the first one. If none is running, remove `.tss/run/lock`. |
| A client gets Ack 1, "not assigned" | The client's address is not in a group that feeds a team. The laptop's address changed, the client runs on another machine, or someone moved the device on the web page. | On this machine: `up`. For a headset or another machine: open the web page, find its address in the device list and put it in group A. |
| `step 8 of 8 (verify telemetry) failed: Ack 0 arrived but no UIA telemetry packet followed` | A client on this machine keeps sending packets, and TSS sends telemetry only to whoever sent last from an address. Reproduced here with a test client that sent Subscribe every 0.1 s. The script asks again once a second for 5 s, so a client that resubscribes every few seconds does not cause this. | Run `up` again, or stop the client first. |
| macOS asks "Do you want the application server.exe to accept incoming network connections?" | The macOS firewall saw TSS open its ports. | Allow. The headset cannot reach TSS otherwise. If you chose Deny: System Settings, Network, Firewall, Options, then allow `server.exe`, then `down` and `up`. Not tried by us; see Tested on. |
| `down` says `TSS is not running` but the port is in use | The TSS was not started by this script, or its record in `.tss/run/` is gone. The script stops only what it started. | Stop it as in the first row. |
| `tss.log` is empty | TSS writes its log in 4 KB blocks. | Nothing is wrong. The rest appears when TSS stops. |

## Tested on

Run for this file on 2026-12-04 on Linux only: Ubuntu 24.04, bash 5.2, gcc 13.3, curl 8.5, Python 3.13, git 2.43, in a sandbox with one network interface. TSS commit `7dfc42b`, the default at that time, was cloned from GitHub. From an empty state, these ran and passed: `up`, `status`, `set uia.eva_power true`, `get uia`, `restart-eva`, `up` again, `down`, `down` again, `up --team 3`, `status`, `down`. `shellcheck` 0.9.0 reports nothing.

Also run here:

- Compilers, each with `up`, a `set` and `down`: gcc 10.5, gcc 13.3, clang 15.0, clang 17.0, clang 18.1. Without the corrected copy, clang 15, clang 17 and gcc 10 stop at `ssu_sim.c:275`.
- A `PATH` without `ip`, `ifconfig`, `ss`, `timeout`, `stdbuf` and `setsid`, and one with `ifconfig` but no `ip`.
- Emulated adapters in a Linux network namespace: `en0` plus a VM bridge, `en0` plus a point-to-point VPN adapter (TSS bound the later adapter both times, and the `Note` appeared), loopback only, and the bound address removed while TSS ran.
- `TSS_DIR` with a separate checkout, a repository path with a space, the script run through a symbolic link, `up` in a pseudo-terminal (TSS ended up in a session of its own with no terminal).
- Failures: a port in use, each missing tool, no compiler, `data/` and a source file deleted from the checkout, two `up` at once, `down` during `up`, Ctrl-C during `up`, and the `set` refusals.

Not run: macOS, and bash 3.2. The script avoids bash 4 features and GNU-only options, but that was checked by reading it, not by running it. From reading or from Apple's documents, not from a test: the macOS firewall row, the Command Line Tools check, the Apple clang version numbers, how macOS orders its adapters, and whether Terminal still asks about `server.exe` when a window is closed. The first person to run it on a Mac should replace this paragraph with what happened.

The default commit changed to `0fa19a4` on 2026-12-05, after the team's documents were rechecked against it. With that default, on the same Linux machine with gcc 13.3 and from an empty state, these ran and passed: `up`, `status`, `set uia.eva_power true`, `set dcu.batt true`, `get dcu`, the refusal of `set dcu.batt True`, `restart-eva`, `up` again, `down`, `down` again. The compiler, adapter, `TSS_DIR` and failure cases listed above were run with `7dfc42b` and not repeated; `build.bat` is the same file at both commits, and `ssu_sim.c` has the same declaration after `case SSU_OFF:`.
