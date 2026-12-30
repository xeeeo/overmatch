"""40-second Mac-only LAN replay. Use a fresh directory and run one pair at a time."""
import argparse
import csv
import os
from pathlib import Path
import shutil
import subprocess as sp
import tempfile
import time

ROOT = Path(__file__).resolve().parents[2]
DATA = Path.home() / "Library/Application Support/Godot/app_userdata/Overmatch"


def run(args):
    out = args.output.resolve()
    out.mkdir(mode=0o700)
    started = time.time()
    env = dict(os.environ, OVERMATCH_LAN_SOAK="quick")
    common = ["--path", str(ROOT / "game"), "--max-fps", "60"]
    with tempfile.TemporaryDirectory() as private, (out / "host.log").open("w") as log:
        invite = Path(private) / "invite"
        host_args = [os.getenv("GODOT_BIN", "godot-mono")]
        host_args += ["--resolution", "1600x1000"] if args.desktop or args.host_only else ["--headless"]
        host = sp.Popen([*host_args, *common, "--script", str(ROOT / "tools/ipad/host.gd"),
                         "--", "127.0.0.1", str(invite)], env=env, stdout=log, stderr=sp.STDOUT)
        try:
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
    run(parser.parse_args())
