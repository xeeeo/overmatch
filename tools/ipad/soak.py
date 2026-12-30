"""Run the fixed Broken Crossing LAN endurance test on a Mac and a paired test iPad."""
import argparse
import csv
import os
from pathlib import Path
import shutil
import subprocess as sp
import tempfile
import time

ROOT = Path(__file__).resolve().parents[2]
MAC = Path.home() / "Library/Application Support/Godot/app_userdata/Overmatch/soak-host.csv"
BUNDLE = "net.xeeeo.overmatch"


def pull(device, out):
    partial = out / "guest.partial"
    result = sp.run(["xcrun", "devicectl", "device", "copy", "from", "--device", device,
                     "--domain-type", "appDataContainer", "--domain-identifier", BUNDLE,
                     "--source", "Documents/soak-guest.csv", "--destination", str(partial),
                     "--timeout", "18"], stdout=sp.DEVNULL)
    if not result.returncode and partial.stat().st_size:
        partial.replace(out / "guest.csv")
        return True
    return False


def latest(path):
    if not path.exists():
        return {}
    with path.open() as f:
        return next((r for r in reversed(list(csv.DictReader(f))) if r.get("finished")), {})


def run(args):
    out = args.output.resolve()
    out.mkdir(parents=True)
    ip = sp.check_output(["ipconfig", "getifaddr", args.interface], text=True).strip()
    mode = "quick" if args.quick else "balanced"
    with tempfile.TemporaryDirectory(prefix="overmatch-") as tmp:
        invite = Path(tmp) / "invite"
        start = time.time()
        host = sp.Popen(["open", "-g", "-j", "-n", "-W", args.godot, "--env", "OVERMATCH_LAN_SOAK="+mode,
                         "--args", "--path", str(ROOT / "game"), "--resolution", "1440x900",
                         "--max-fps", "60", "--log-file", str(out / "host.log"), "--script",
                         str(ROOT / "tools/ipad/host.gd"), "--", ip, str(invite)])
        while not invite.exists():
            if host.poll() is not None or time.time()-start > 50:
                raise SystemExit("Host failed to create a lobby")
            time.sleep(.15)
        env = dict(os.environ, DEVICECTL_CHILD_OVERMATCH_LAN_INVITE=invite.read_text(),
                   DEVICECTL_CHILD_OVERMATCH_LAN_SOAK=mode)
        sp.run(["xcrun", "devicectl", "device", "process", "launch", "--device", args.device,
                "--timeout", "35", "--terminate-existing", BUNDLE], env=env, check=True)
    next_pull = 0
    while True:
        ended = host.poll() is not None
        if MAC.exists() and MAC.stat().st_mtime >= start:
            shutil.copyfile(MAC, out / "host.csv")
            mac = latest(out / "host.csv")
            if mac and (time.monotonic() >= next_pull or ended):
                ok = pull(args.device, out)
                ipad = latest(out / "guest.csv") if ok else {}
                print(time.strftime("%T"), "tick", mac["tick"], "units", mac["total_units"],
                      "holds", mac["holds"], "ms", mac["hold_ms"], "guest", ipad.get("tick"),
                      "fps", ipad.get("fps"), ipad.get("thermal"), flush=True)
                next_pull = time.monotonic() + 60
        elif time.time()-start > 105:
            raise SystemExit("No new host data. Check the lobby and host log.")
        if ended:
            break
        time.sleep(3)
    mac, ipad = [latest(out / name) for name in ("host.csv", "guest.csv")]
    if not (mac and ipad and mac["finished"] == ipad["finished"] == "True" and
            mac["tick"] == ipad["tick"] and int(mac["tick"]) >= (800 if args.quick else 48000)):
        raise SystemExit("Incomplete trial. Inspect both CSVs and host.log.")
    print("Both devices finished at tick", mac["tick"])


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("device")
    parser.add_argument("output", type=Path)
    parser.add_argument("--interface", default="en0")
    parser.add_argument("--godot", default="/Applications/Godot_mono.app")
    parser.add_argument("--quick", action="store_true")
    run(parser.parse_args())
