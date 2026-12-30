"""40-second Mac-only LAN replay. Use a fresh directory and run one pair at a time."""
import argparse
import csv
import os
from pathlib import Path
import shutil
import subprocess as sp
import tempfile
import time
from threading import Event, Thread

ROOT = Path(__file__).resolve().parents[2]
DATA = Path.home() / "Library/Application Support/Godot/app_userdata/Overmatch"


def trace_stalls(host, out, done):
    """Capture only the spawned host during a stall. Normal timings exclude sampler overhead."""
    count = 0
    last = None
    with (out / "host.log").open() as stream:
        while not done.wait(.01) and host.poll() is None:
            for line in stream:
                if line.startswith("[Soak] End"):
                    return
                if line.startswith("[Pulse] "):
                    last = time.monotonic()
                    tick = line.split()[-1]
            if last is not None and time.monotonic() - last > .090:
                if host.poll() is not None:
                    return
                dest = out / f"host-{count}-tick-{tick}.txt"
                sp.run(["/usr/bin/sample", str(host.pid), "1", "1", "-file", str(dest)], check=False)
                count += 1
                if count == 4:
                    return
                last = None


def run(args):
    out = args.output.resolve()
    out.mkdir(mode=0o700)
    started = time.time()
    env = dict(os.environ, OVERMATCH_LAN_SOAK="quick")
    common = ["--path", str(ROOT / "game"), "--max-fps", "60"]
    with tempfile.TemporaryDirectory() as private, (out / "host.log").open("w") as log:
        invite = Path(private) / "invite"
        host_args = [os.getenv("GODOT_BIN", "godot-mono")]
        if args.windowed:
            host_args += ["--windowed", "--resolution", "2560x1600"]
        elif not (args.desktop or args.host_only):
            host_args.append("--headless")
        done = Event()
        trace = None
        host_env = dict(env, OVERMATCH_TRACE_HOST=str(int(args.trace_stalls)),
                        OVERMATCH_BENCH_WINDOW=str(int(args.windowed)))
        host = sp.Popen([*host_args, *common, "--script", str(ROOT / "tools/ipad/host.gd"),
                         "--", "127.0.0.1", str(invite)], env=host_env, stdout=log, stderr=sp.STDOUT)
        try:
            if args.trace_stalls:
                trace = Thread(target=trace_stalls, args=(host, out, done), daemon=True)
                trace.start()
            while not invite.exists():
                if host.poll() is not None or time.time() - started > 25:
                    raise SystemExit("No loopback invitation. Check host.log")
                time.sleep(.1)
            display = ["--resolution", "1366x1024", "--rendering-method", "mobile", "--", "--tablet"]
            if args.host_only:
                with (out / "guest.log").open("w") as guest_log:
                    sp.run([host_args[0], "--headless", *common, *display], check=True, timeout=100,
                           env=dict(env, OVERMATCH_LAN_INVITE=invite.read_text()),
                           stdout=guest_log, stderr=sp.STDOUT)
            else:
                sp.run(["open", "-g", "-j", "-n", "-W", args.godot, "--env", "OVERMATCH_LAN_SOAK=quick",
                        "--env", "OVERMATCH_LAN_INVITE="+invite.read_text(), "--args", *common,
                        "--log-file", str(out / "guest.log"), *display], check=True, timeout=100)
            if host.wait(timeout=12):
                raise SystemExit("Host failed. Check host.log")
        finally:
            done.set()
            if trace:
                trace.join(timeout=5)
            if host.poll() is None:
                host.terminate()
                host.wait(timeout=10)

    for role in ("host", "guest"):
        source = DATA / f"soak-{role}.csv"
        if source.stat().st_mtime < started:
            raise SystemExit(f"No new {role} data")
        shutil.copyfile(source, out / source.name)
        with source.open() as f:
            rows = list(csv.DictReader(f))
        if not rows or rows[-1]["tick"] != "801" or rows[-1]["finished"] != "True":
            raise SystemExit(f"Incomplete {role} run")
        fps = 1000 * sum(int(r["frames"]) for r in rows) / sum(float(r["elapsed_ms"]) for r in rows)
        worst = max(float(r["worst_ms"]) for r in rows)
        slow = sum(int(r["over50"]) for r in rows)
        print(f"{role} tick 801, {fps:.2f} FPS, worst {worst:.2f} ms, {slow} frames over 50 ms")
        for line in (out / f"{role}.log").read_text().splitlines():
            if line.startswith(("[Slow]", "[LAN] Graphics preparation", "WARNING:", "ERROR:")):
                print(line)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path)
    parser.add_argument("--godot", default="/Applications/Godot_mono.app")
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--host-only", action="store_true", help="Render the desktop host with a headless guest")
    mode.add_argument("--desktop", action="store_true", help="Render the desktop host alongside the mobile guest")
    parser.add_argument("--windowed", action="store_true", help="Use a 2560 × 1600 host window without saving preferences")
    parser.add_argument("--trace-stalls", action="store_true", help="Sample the rendered host on gaps over 90 ms. Alters timings.")
    args = parser.parse_args()
    if (args.trace_stalls or args.windowed) and not (args.desktop or args.host_only):
        parser.error("Choose --host-only or --desktop for a rendered host")
    run(args)
