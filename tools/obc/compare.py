"""Check a complete capture or benchmark run against an earlier comparable run."""
import argparse
import csv
import json
from pathlib import Path

parser = argparse.ArgumentParser()
parser.add_argument("reference", type=Path)
parser.add_argument("candidates", type=Path, nargs="+")
args = parser.parse_args()


def verify(path):
    root = path / "result"
    if not root.exists():
        root = path
    report = json.loads((root / "run.json").read_text())
    cfg = report["config"]
    if report["status"] != "pass":
        raise ValueError(f"{root} was not completed under scripted control")
    rows = [json.loads(line) for line in (root / "checkpoints.jsonl").read_text().splitlines()]
    ticks = [s["Tick"] for s in cfg["Shots"]]
    if not ticks or ticks != [r["tick"] for r in rows]:
        raise ValueError(f"{root} missing or unexpected checkpoint")
    if cfg["Mode"] == "showcase":
        if [p["actual"] for p in report["photos"]] != ticks:
            raise ValueError(f"{root} incomplete photos")
        for p in report["photos"]:
            if p["planned"] != p["actual"] or [p["width"], p["height"]] != cfg["Resolution"]:
                raise ValueError(f"{root} shot timing or size")
            if not (root / "shots" / (p["Id"] + ".png")).is_file():
                raise ValueError(f"{root} missing shot")
    else:
        if report["Speed"] != 1 or report["photos"] or report["vsync"] != "Disabled":
            raise ValueError(f"{root} benchmark settings")
        with (root / "frames.csv").open() as stream:
            frames = list(csv.DictReader(stream))
        if not frames or any(int(b["frame"]) != int(a["frame"]) + 1 or int(b["tick"]) < int(a["tick"])
                             for a,b in zip(frames,frames[1:])):
            raise ValueError(f"{root} discontinuous frames")
        if cfg["Load"] == "army":
            if min(int(x["active_units"]) for x in frames) < 200 or sum(float(x["frame_ms"]) for x in frames) < 60000:
                raise ValueError(f"{root} insufficient population or duration")
    return rows, (root / "commands.jsonl").read_bytes()


expected, commands = verify(args.reference)
for candidate in args.candidates:
    rows, orders = verify(candidate)
    if orders != commands:
        raise SystemExit(f"{candidate} order stream differs")
    for a,b in zip(expected, rows, strict=True):
        if a != b:
            raise SystemExit(f"{candidate} first divergence at reference tick {a['tick']}")
    print(f"{candidate.name} matches {len(rows)} checkpoints and order stream")
