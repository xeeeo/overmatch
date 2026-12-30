# Credits

## Original work

All original code is © the Overmatch contributors, GPL v3.
All original art, audio and game data is © the Overmatch contributors, CC BY 4.0.

## Third-party assets

| Asset | Author | Licence | Used for |
|---|---|---|---|
| Barlow Regular, Barlow Condensed SemiBold | Jeremy Tribby ([google/fonts](https://github.com/google/fonts/tree/main/ofl/barlow)) | SIL Open Font License 1.1 (texts in `game/ui/command/assets/fonts/`) | Interface typography |

## Tools used to generate assets

- Blender (models), espeak-ng (voice lines; GPL-3.0 program, output unencumbered), and the Python scripts under `tools/`.

## Inspiration

Overmatch is inspired by Command & Conquer: Generals – Zero Hour (EA Pacific / EA Los Angeles, 2003). EA released the Generals source code under GPL v3 in 2025 (https://github.com/electronicarts/CnC_Generals_Zero_Hour); it is consulted as a reference for game logic. No EA assets are used.

### Operation Broken Crossing

Original art by Overmatch contributors, CC BY 4.0. The river town, depot states and Bulwark variant come from `tools/blender/build_crossing.py`, `build_bulwark.py` and `omlib.py`. Scenery, terrain and plume shaders are in `game/art` and `game/assets/shaders`. The two crossing weapon effects are original synthesis from `tools/audio/build_sfx.py` and `dsp.py`. Layout and review timings adapt the supplied Broken Crossing design brief. No reference image pixels, recordings or third-party asset downloads are included. Generator and driver code use the repository GPLv3 licence.

The second pass adds original procedural branches and leaf meshes in `game/art/Crossing.cs`, and original combustion, fog, lantern and weathering shaders in `game/assets/shaders`. The volume samples a seeded noise texture created in memory by `game/scripts/Combustion.cs`. The same project licences apply.
