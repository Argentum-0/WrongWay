"""Verify the paired Farm Lane collision runs produced by BuildCrash12.cs."""
from pathlib import Path
import math
import re

def read(mode, role):
    path = Path(f"Logs/Crash12-{mode}-{role}.log")
    text = path.read_text(encoding="utf-8", errors="replace")
    assert "Exception" not in text, path
    def fields(tag):
        lines = [line for line in text.splitlines() if line.startswith(tag + " ")]
        assert len(lines) == 1, (path, tag)
        return dict(re.findall(r"(\w+)=([^ ]+)", lines[0].replace(",", ".")))
    crash, recovery, reset = map(fields, ("CRASH", "RECOVER", "RESET"))
    assert crash["map"] == "True" and recovery["map"] == "False"
    assert crash["id"] == recovery["id"] == "1" and crash["penalty"] == "3"
    assert crash["damage"] == recovery["damage"]
    damage = int(crash["damage"])
    assert 8 <= damage <= 32 and int(recovery["stars"]) == (damage+24)//25
    assert math.isclose(float(crash["cap"]), 60*(1-.002*damage), abs_tol=.001)
    assert math.isclose(float(crash["torque"]), 560*(1-.003*damage), abs_tol=.001)
    assert reset == dict(id="0", damage="0", map="False", cap="60", torque="560", penalty="0")
    return damage, float(recovery["peak"])

fast, slow = [[read(mode, role) for role in ("driver", "navigator")] for mode in ("fast", "slow")]
for pair in (fast, slow):
    assert pair[0][0] == pair[1][0]
    assert pair[0][1] > pair[1][1] > 0
for a, b in zip(fast, slow):
    assert a[0] > b[0] and a[1] > b[1]
print("PASS: damage, vehicle limits, impulse response, glass, map, penalty, restart")
