"""Launch a Mac host and prefill the invitation on a connected development iPad."""
import argparse
import os
from pathlib import Path
import subprocess
import tempfile
import time


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("device", help="Paired iPad name or device identifier")
    parser.add_argument("--interface", default="en0", help="Mac LAN adapter")
    parser.add_argument("--console", action="store_true", help="Stream iPad logs while testing")
    parser.add_argument("--metrics", action="store_true", help="Save local per-device frame measurements")
    args = parser.parse_args()
    if args.metrics:
        os.environ["OVERMATCH_LAN_METRICS"] = "1"
        os.environ["DEVICECTL_CHILD_OVERMATCH_LAN_METRICS"] = "1"
    ip = subprocess.check_output(["ipconfig", "getifaddr", args.interface], text=True).strip()
    root = Path(__file__).resolve().parents[2]
    with tempfile.TemporaryDirectory(prefix="overmatch-") as tmp:
        invite = Path(tmp) / "invite"
        host = subprocess.Popen([os.getenv("GODOT_BIN", "godot-mono"), "--path", str(root / "game"),
                                 "--resolution", "1440x900", "--max-fps", "60", "--script",
                                 str(root / "tools/ipad/host.gd"), "--", ip, str(invite)])
        deadline = time.monotonic() + 45
        while not invite.exists():
            if host.poll() is not None or time.monotonic() > deadline:
                raise SystemExit("Host setup failed. Check the selected interface and desktop build.")
            time.sleep(.1)
        env = dict(os.environ, DEVICECTL_CHILD_OVERMATCH_LAN_INVITE=invite.read_text())
    cmd = ["xcrun", "devicectl", "device", "process", "launch", "--device", args.device]
    if args.console:
        cmd.append("--console")
    result = subprocess.run(cmd + ["net.xeeeo.overmatch"], env=env)
    if result.returncode:
        print("Mac lobby remains open. Launch Overmatch manually and paste the invitation.")
    host.wait()


if __name__ == "__main__":
    main()
