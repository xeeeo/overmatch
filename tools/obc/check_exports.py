"""From a clean extraction at project root, after both release exports."""
from pathlib import Path
from zipfile import ZipFile


entries=[]
for p in Path("build/windows").rglob("Overmatch.dll"):
    entries.append((str(p),p.read_bytes()))
with ZipFile("build/macos/Overmatch.zip") as archive:
    for name in archive.namelist():
        if name.endswith("/Overmatch.dll"):
            entries.append((name,archive.read(name)))
assert any(path.startswith("build/windows") for path,_ in entries)
assert any(".app/" in path for path,_ in entries)
for path,data in entries:
    print(path,len(data))
    assert b'GameRoot' in data and b'CrossingModel' in data
    for word in ("--obc-run=","--obc-out=","--obc-check=","OBC_REVISION","BuyStartingPower","frames.ffconcat","checkpoints.jsonl"):
        for encoding in ("ascii","utf-16-le"):
            assert word.encode(encoding) not in data,word
print('PASS')
