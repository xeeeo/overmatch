"""Summarise one uninstrumented-by-video benchmark run, after warm-up."""
import csv, math, sys, json
with open(sys.argv[1],encoding="utf-8-sig",newline="") as f:
    rows=list(csv.DictReader(f))
ms=[float(r["frame_ms"]) for r in rows]
if not ms or any(not math.isfinite(x) or x<=0 for x in ms): raise SystemExit("Invalid frame data")
units=[int(r["active_units"]) for r in rows]
if min(units)<0: raise SystemExit("Invalid unit count")
ms.sort()
def pct(n):return ms[math.ceil(n*len(ms)/100)-1]
print(json.dumps(dict(frames=len(ms),seconds=sum(ms)/1000,mean_fps=len(ms)*1000/sum(ms),
    p50_ms=pct(50),p95_ms=pct(95),p99_ms=pct(99),worst_ms=max(ms),
    above_50ms=sum(x>50 for x in ms),min_active_units=min(units),
    eligible_200_unit_window=sum(ms)>=60000 and min(units)>=200),indent=2))
