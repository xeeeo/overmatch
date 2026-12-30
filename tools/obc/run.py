"""Launch an isolated local capture. A failed run always retains its console log."""
import argparse, json, os, shutil, subprocess, sys
from pathlib import Path

root = Path(__file__).resolve().parents[2]
p = argparse.ArgumentParser()
p.add_argument("output", type=Path)
p.add_argument("--manifest", type=Path, default=Path(__file__).with_name("run.json"))
p.add_argument("--timeout", type=int, default=180)
p.add_argument("--speed", type=int, choices=(1, 2, 4, 8), default=1)
p.add_argument("--check", choices=("cycles","early","mid","late","orders","film"))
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
if a.check in ("cycles", "early", "mid", "late"):
    args[1:1] = ["--fixed-fps", "10"]
if a.check in ("orders","film") and not shutil.which("ffmpeg"):
    p.error("install ffmpeg for footage encoding")
if a.check:
    args.append(f"--obc-check={a.check}")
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
if not code and a.check == "cycles":
    runs = list(report.parent.glob("cycle-*/run.json"))
    if len(runs) != 9 or any(json.loads(r.read_text())["status"] != "pass" for r in runs):
        code = 1
if not code and a.check in ("early","mid","late","orders") and not (report.parent/"control.log").exists():
    code = 1
if code and not report.exists():
    report.parent.mkdir(exist_ok=True)
    report.write_text(json.dumps(dict(status="fail", error="timeout" if code==124 else "see console.log")))
encode = None
if not code and a.check in ("orders","film"):
    movie = out/"result/movie"
    encode = ["ffmpeg","-v","error","-f","concat","-i","frames.ffconcat","-i","game.wav",
              "-r","30","-c:v","libx264","-preset","veryfast","-crf","17","-pix_fmt","yuv420p",
              "-c:a","aac","-b:a","192k","-movflags","+faststart",str(out/"gameplay.mp4")]
    code = subprocess.run(encode,cwd=movie).returncode
(out/"launch.json").write_text(json.dumps(dict(args=args, encoding=encode, revision=rev, exit=code),indent=2))
print(out, "exit", code)
sys.exit(code)
