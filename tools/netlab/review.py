"""Generate a standalone two-perspective debrief from NetLab's received frames."""
import base64
import json
from pathlib import Path
import sys

directory = Path(sys.argv[1])
root = Path(__file__).resolve().parents[2]
terrain = json.loads((root/'game/data/maps/broken_crossing.json').read_text())
runs = []
for name in ('local','late'):
    report = json.loads((directory/f'{name}.json').read_text())
    views = json.loads((directory/f'{name}-views.json').read_text())
    assert report['hello']['Map'] == terrain['id'] and len(views) == 2
    for seat, frames in enumerate(views):
        assert len(frames) == 121
        first = None
        for i, frame in enumerate(frames):
            assert frame['Slot']==seat and frame['Tick']==2*i
            fog = base64.b64decode(frame['Fog'], validate=True)
            cells = b''.join(bytes([v])*n for n,v in zip(fog[::2],fog[1::2]))
            assert len(cells) == terrain['width']*terrain['height']
            for c in frame['Contacts']:
                if c['Owner'] != seat:
                    assert cells[int(c['Y'])*terrain['width']+int(c['X'])]==2
                    if c['Owner']>=0 and first is None:
                        first = frame['Tick']
        assert first == report['pilots'][seat]['FirstContact']
    runs.append(dict(report=report, views=views))
template = Path(__file__).with_name('review.html').read_text()
data = json.dumps(dict(terrain=terrain,runs=runs),separators=(',',':')).replace('<',r'\u003c')
(directory/'review.html').write_text(template.replace('/*CAPTURE*/',data))
print('Verified 484 received perspectives and wrote review.html')
