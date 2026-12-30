"""Summarize a balanced soak using end-of-window simulation ticks to align the peers."""
import argparse
import csv
from pathlib import Path
from statistics import mean, median


def samples(path):
    with path.open() as stream:
        rows = list(csv.DictReader(stream))
    result = []
    for row in rows:
        if row.get('finished') not in ('True', 'False'):
            continue
        for k, v in row.items():
            if k not in ('thermal', 'finished'):
                row[k] = float(v) if '.' in v else int(v)
        result.append(row)
    if not result:
        raise ValueError(f"No complete samples in {path}")
    return result


def fps(rows):
    return sum(r['frames'] for r in rows)*1000/sum(r['elapsed_ms'] for r in rows)


def summarize(path):
    host, guest = (samples(path / name) for name in ('host.csv', 'guest.csv'))
    h, g = host[-1], guest[-1]
    print(f"Mac tick {h['tick']} / iPad tick {g['tick']} | finished {h['finished']} / {g['finished']}")
    print(f"iPad {g['width']}x{g['height']} scale {g['scale']} MSAA index {g['msaa']}")
    print('min    units avg/peak  iPad fps  p95* ms  worst ms  >50ms  Mac fps  waits   wait ms  thermal')
    holds, wait = 0, 0
    for i in range(8):
        def stage(data):
            return [r for r in data if min(7, max(0, (r['tick']-1)//6000)) == i]
        a, b = stage(host), stage(guest)
        if not a or not b:
            continue
        units = [r['total_units'] for r in a]
        t = ','.join(dict.fromkeys(r['thermal'] for r in b))
        print(f"{5*i:02}–{5*i+5:02}  {mean(units):7.1f}/{max(units):3}   {fps(b):7.2f}   "
              f"{median(r['p95_ms'] for r in b):6.2f}   {max(r['worst_ms'] for r in b):7.2f}  "
              f"{sum(r['over50'] for r in b):5}  {fps(a):7.2f}  {a[-1]['holds']-holds:5}   "
              f"{a[-1]['hold_ms']-wait:7.2f}  {t}")
        holds, wait = a[-1]['holds'], a[-1]['hold_ms']
    print('* Median of five-second p95s. Unit counts are live snapshots on the host.')
    for name, rows in [('Mac', host), ('iPad', guest)]:
        elapsed = sum(r['elapsed_ms'] for r in rows)/1000
        print(f"{name} {elapsed:.1f}s / {rows[-1]['tick']/elapsed:.3f} ticks/s / {fps(rows):.2f} fps / "
              f"{sum(r['over33'] for r in rows)} over 33.33 ms / {sum(r['over50'] for r in rows)} over 50 ms "
              f"of {sum(r['frames'] for r in rows)} frames")
    print(f"{h['holds']} host waits totaling {h['hold_ms']} ms, {h['orders']} guest orders received")
    state = None
    for r in guest:
        if state != r['thermal']:
            state = r['thermal']
            print(f"{r['tick']/1200:.2f} min    {state}")


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    summarize(parser.parse_args().directory)
