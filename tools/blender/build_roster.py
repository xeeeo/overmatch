"""Regenerate the field models into a staging directory with Blender.

blender -b --factory-startup --python-exit-code 1 -P tools/blender/build_roster.py -- /tmp/stage [warden ...]
The articulated Bulwark uses build_crossing.py.
"""
from pathlib import Path
import sys

sys.path.insert(0, str(Path(__file__).resolve().parent))
import coalition_art
import coalition_units
import directorate_design
import build_network

args = sys.argv[sys.argv.index('--') + 1:]
stage = Path(args[0]).resolve()
coalition_art.OUT = str(stage / 'coalition')
directorate_design.OUT = str(stage / 'directorate')
build_network.OUT = str(stage / 'network')
(stage / 'network').mkdir(parents=True, exist_ok=True)
builders = {**coalition_units.MODELS, **directorate_design.UNITS,
            **{key: lambda name=key: build_network.build(name) for key in build_network.UNITS}}
for name in args[1:] or builders:
    builders[name]()
