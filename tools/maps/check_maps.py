import build_maps as maps
from pathlib import Path
import tempfile

original = Path(maps.OUT)
for _ in range(2):
    with tempfile.TemporaryDirectory() as maps.OUT:
        maps.main()
        for path in Path(maps.OUT).glob("*.json"):
            assert path.read_bytes() == (original / path.name).read_bytes(), path.name
