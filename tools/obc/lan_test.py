"""Run two editor instances with private loopback invitations. Use a fresh directory."""
import os
from pathlib import Path
import subprocess
import sys


root = Path(__file__).resolve().parents[2]
out = Path(sys.argv[1]).resolve()
out.mkdir(mode=0o700)
engine = os.getenv("GODOT_BIN","godot-mono")
processes = {}
try:
    for role in ("host","guest"):
        cmd = [engine,"--path",str(root/"game"),"--resolution","1440x900","--max-fps","60",
               "--position","30,50" if role=="host" else "120,120","--","--lan-test="+str(out)]
        if "--headless" in sys.argv:
            cmd[1:1] = ["--headless"]
        if "--targets" in sys.argv:
            cmd.append("--lan-targets")
        if "--visibility" in sys.argv:
            cmd.append("--lan-visibility")
        if "--stall" in sys.argv:
            cmd.append("--lan-stall")
        if "--alternate" in sys.argv:
            cmd.append("--lan-alt")
        if "--interface" in sys.argv:
            cmd.append("--lan-interface")
        if role=="guest":
            cmd.append("--guest")
            if "--tablet" in sys.argv:
                cmd[cmd.index("1440x900")] = "1366x1024"
                cmd[1:1] = ["--rendering-method", "mobile"]
                cmd.append("--tablet")
        with (out/(role+".log")).open("wb") as log:
            processes[role] = subprocess.Popen(cmd, stdout=log, stderr=subprocess.STDOUT)
    for role,proc in processes.items():
        code = proc.wait(timeout=100)
        log = (out/(role+".log")).read_text()
        print(role,code,log.count("PASS"))
        if code or "LAN PASS "+role not in log or "ERROR:" in log:
            raise SystemExit("Check "+str(out))
finally:
    for proc in processes.values():
        if proc.poll() is None:
            proc.terminate()
            proc.wait(timeout=10)
    for name in ("invite","invite.new"):
        (out/name).unlink(missing_ok=True)
