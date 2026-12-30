"""Run from a built and imported worktree. Record unscaled native screenshots."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import subprocess

MAPS = "plain twin_rivers crossroads highlands oil_rush open_steppe twilight_frost broken_crossing".split()
GALLERIES = [(side, group) for side in ("coalition", "directorate", "network", "neutral")
             for group in ("units", "buildings") if (side, group) != ("neutral", "units")]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("out", type=Path)
    parser.add_argument("targets", nargs="*", help="map IDs or faction-kind, e.g. coalition-units")
    for flag in ("turned", "overview", "rts", "fog"):
        parser.add_argument("--" + flag, action="store_true")
    args = parser.parse_args()
    out = args.out.resolve()
    if out.is_relative_to(Path.cwd()):
        parser.error("supply a directory outside the checkout")
    unknown = set(args.targets) - set(MAPS) - {f"{s}-{g}" for s, g in GALLERIES}
    if unknown:
        parser.error(f"unknown targets {sorted(unknown)}")
    out.mkdir(exist_ok=True, parents=True)
    exe = os.getenv("GODOT_BIN", "godot-mono")
    revision = subprocess.check_output(["git", "rev-parse", "HEAD"], text=True).strip()
    dirty = bool(subprocess.check_output(["git", "status", "--porcelain"]))

    def render(name, scene, resolution, flags):
        if args.targets and name not in args.targets:
            return
        print(name, flush=True)
        file = out / (name + ".png")
        if file.exists():
            raise ValueError("use a fresh output")
        log = file.with_suffix(".log")
        cmd = [exe, "--path", "game", "--scene", f"res://art_review/{scene}.tscn",
               "--resolution", resolution, "--log-file", str(log), "--", *flags]
        with file.with_suffix(".txt").open("w") as stream:
            subprocess.run(cmd, stdout=stream, stderr=subprocess.STDOUT, timeout=90, check=True)
        raw = file.read_bytes()
        actual = [int.from_bytes(raw[i:i+4], "big") for i in (16, 20)]
        if actual != list(map(int, resolution.split("x"))) or "ERROR:" in log.read_text():
            raise RuntimeError(f"failed capture, inspect {log}")
        record = dict(argv=cmd, revision=revision, dirty=dirty, sha256=hashlib.sha256(raw).hexdigest())
        file.with_suffix(".json").write_text(json.dumps(record, indent=2) + "\n")

    for side, group in GALLERIES:
        name = f"{side}-{group}"
        flags = [f"--gallery-faction={side}", f"--gallery-kind={group}", f"--gallery-capture={out}/{name}.png"]
        if args.turned:
            flags += ["--gallery-turned", "--gallery-team=2"]
        if args.rts:
            flags.append("--gallery-rts")
        render(name, "art_gallery", "1920x1200", flags)
    for name in MAPS:
        flags = [f"--terrain-map={name}", f"--terrain-capture={out}/{name}.png"]
        if args.overview:
            flags.append("--terrain-overview")
        if args.fog:
            flags.append("--terrain-fog")
        render(name, "terrain_review", "1600x1000", flags)


if __name__ == "__main__":
    main()
