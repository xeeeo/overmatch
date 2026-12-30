"""Capture the opening base in each regular map, with player visibility enabled."""
import argparse
import json
from pathlib import Path
import subprocess
import sys

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
MAPS = ("plain", "crossroads", "highlands", "oil_rush", "open_steppe", "twin_rivers", "twilight_frost")


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("output", type=Path)
    p.add_argument("--low", action="store_true")
    args = p.parse_args()
    out = args.output.resolve()
    if out.exists() or out.is_relative_to(ROOT):
        p.error("supply a fresh output path outside the worktree")
    out.mkdir(parents=True)
    config = json.loads((HERE / "twin.json").read_text())
    config["quality"] = "low" if args.low else "high"
    config["duration_sim_seconds"] = 12
    for key in MAPS:
        terrain = json.loads((ROOT / "game/data/maps" / (key + ".json")).read_text())
        first = terrain["spawns"][0]
        base = [first["x"], first["y"]]
        config["scenario"] = key
        config["shots"] = [dict(id="base", second=4, focus=base, camera="rts", hud=True),
                           dict(id="detail", second=10, focus=base, camera="inspection", hud=False)]
        manifest = out / (key + ".json")
        manifest.write_text(json.dumps(config, indent=2) + "\n")
        subprocess.run([sys.executable, str(HERE / "run.py"), str(out / key),
                        "--manifest", str(manifest), "--speed", "4"], check=True)
        summary = json.loads((out / key / "result/run.json").read_text())
        log = (out / key / "console.log").read_text()
        if ("ERROR:" in log or "leaked at exit" in log or summary["status"] != "pass" or summary["ais"] != (7 if key == "twilight_frost" else 1)
                or len(summary["photos"]) != 2
                or any(shot["actual"] != shot["planned"] for shot in summary["photos"])):
            raise RuntimeError(f"invalid review on {key}")


if __name__ == "__main__":
    main()
