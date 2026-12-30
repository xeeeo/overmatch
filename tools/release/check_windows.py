"""Static checks of the extracted Windows x64 package on a cross-build host."""
import json
from pathlib import Path
import struct
import sys

root = Path(sys.argv[1])
data = root / "data_Overmatch_windows_x86_64"
for path in (root / "Overmatch.exe", data / "coreclr.dll", data / "hostfxr.dll"):
    with path.open("rb") as stream:
        assert stream.read(2) == b"MZ", path
        stream.seek(0x3c)
        stream.seek(struct.unpack("<I", stream.read(4))[0])
        assert stream.read(6) == b"PE\0\0\x64\x86", path
with (root / "Overmatch.pck").open("rb") as stream:
    assert stream.read(4) == b"GDPC"
for lib in ("Overmatch.dll", "Overmatch.Sim.dll", "GodotSharp.dll", "System.Private.CoreLib.dll"):
    assert (data / lib).stat().st_size > 0, lib
deps = json.loads((data / "Overmatch.deps.json").read_text())
assert deps["runtimeTarget"]["name"].endswith("/win-x64")
assert not list(root.rglob("*.pdb"))
print("Verified Windows x64 executable, pack, .NET runtime and assemblies")
