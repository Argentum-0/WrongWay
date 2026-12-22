"""Read paired QA player logs from RunBalance.ps1. Run from the Unity root."""
import csv
import re
import sys
from pathlib import Path
from CheckLandmarks import curves

label = sys.argv[1] if len(sys.argv)>1 else 'Balance11'
rows = []
for log in sorted(Path('Logs').glob(f'{label}-*-*-driver.log')):
    mode, stage = log.stem.split('-')[-3:-1]
    text = log.read_text(encoding="utf-8", errors="replace")
    guest = log.with_name(log.name.replace("driver","navigator")).read_text(encoding="utf-8", errors="replace")
    def result(data):
        return next((line.split() for line in data.splitlines() if line.startswith("RESULT ")), None)
    a, b = result(text), result(guest)
    if not a or not b:
        print("Incomplete", log)
        continue
    name = list(curves)[int(stage)]
    assert a[1] == stage and a[1:7] == b[1:7] and a[8] == b[8], (a,b)
    assert a[13:]==b[13:], (a,b)
    assert (int(a[8])>0) == (a[3]=="Won")
    assert (int(a[11])>0) == (mode!="blind")
    trace = [list(map(float,line.split()[1:6])) for line in text.splitlines() if line.startswith('TRACE ')]
    clean, reached = 0, 0
    for start, end in curves[name]:
        if max(x[1] for x in trace) < end:
            continue
        reached += 1
        segment = [x for x in trace if start-2 <= x[1] <= end+2]
        if segment and max(x[3] for x in segment)<=4.5 and segment[0][4]==segment[-1][4]:
            clean += 1
    def radio(data):
        m=re.search(r"RADIO sent=(\d+) received=(\d+) samples=(\d+)",data)
        assert m and int(m[1]) and int(m[3]), "No voice frames"
        return int(m[2])
    assert int(a[12]) and int(b[12]) and a[13] == 'True'
    assert radio(text) and radio(guest)
    assert a[3] in ("Won", "Lost")
    assert not re.search(r"Exception:|NullReferenceException|^Error", text+guest, re.M)
    hits = [f"{x[1]:.0f}" for prev,x in zip(trace,trace[1:]) if x[4]>prev[4]]
    slow = sum(x[0]-prev[0] for prev,x in zip(trace,trace[1:]) if x[2]<3 and x[0]>2)
    braking = sum(x[0]-prev[0] for prev,x in zip(trace,trace[1:]) if x[2]<35)
    row = dict(stage=name, mode=mode, car=['Farm','Sport','Rally'][int(a[2])],
        result=a[3], elapsed=a[4], penalty=a[5], remaining=a[6], distance=a[7],
        payout=a[8], peak_kmh=a[9], max_offset=a[10], cues=a[11], map_driver=a[12],
        map_nav=b[12], rx_driver=radio(text), rx_nav=radio(guest),
        clean=clean, passed=reached, turns=len(curves[name]), first_hits_m=" / ".join(hits[:5]), stopped_s=round(slow,1), below35_s=round(braking,1), reason=" ".join(a[15:]))
    print(*row.values())
    rows.append(row)
if "--full" in sys.argv:
    expected={(name,mode) for name in curves for mode in ("guided","blind")}
    assert {(r["stage"],r["mode"]) for r in rows} == expected, "Missing runs"
if rows:
    with Path(f'Builds/{label}.csv').open('w',newline='',encoding='utf-8-sig') as f:
        writer=csv.DictWriter(f,fieldnames=rows[0].keys())
        writer.writeheader()
        writer.writerows(rows)
