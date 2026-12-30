"""Launch an isolated local capture. A failed run always retains its console log."""
import argparse, json, os, shutil, subprocess, sys
from pathlib import Path

root = Path(__file__).resolve().parents[2]
p = argparse.ArgumentParser()
p.add_argument("output", type=Path)
p.add_argument("--manifest", type=Path, default=Path(__file__).with_name("run.json"))
p.add_argument("--timeout", type=int, default=180)
p.add_argument("--speed", type=int, choices=(1, 2, 4, 8), default=1)
a = p.parse_args()
exe = shutil.which(os.getenv("GODOT_BIN", "godot-mono"))
src, out = a.manifest.resolve(strict=True), a.output.resolve()
if not exe or not src.is_file() or src.suffix != ".json" or src.stat().st_size > 65536:
    p.error("set GODOT_BIN and supply a JSON file up to 64 KiB")
if out.is_relative_to(root) or a.timeout <= 0 or out.exists():
    p.error("need positive timeout and fresh output outside checkout")
rev = subprocess.check_output(["git","rev-parse","HEAD"], cwd=root, text=True).strip()
if subprocess.check_output(["git","status","--porcelain","-uno"], cwd=root):
    rev += "-dirty"
out.mkdir(parents=True)
args = [exe,"--path",str(root/"game"),"--resolution","1920x1080","--log-file",str(out/"engine.log"),
        "--", f"--obc-run={src}", f"--obc-out={out/'result'}", f"--speed={a.speed}"]
with (out/"console.log").open("w") as log:
    try:
        code = subprocess.run(args, cwd=root, env=dict(os.environ,OBC_REVISION=rev),
                              stdout=log, stderr=subprocess.STDOUT, timeout=a.timeout).returncode
    except subprocess.TimeoutExpired:
        code = 124
    except OSError as e:
        print(e,file=log)
        code = 1
report = out/"result/run.json"
if not code and (not report.exists() or json.loads(report.read_text())["status"] not in ("pass","manual")):
    code = 1
(out/"launch.json").write_text(json.dumps(dict(args=args, revision=rev, exit=code),indent=2))
print(out, "exit", code)
sys.exit(code)
