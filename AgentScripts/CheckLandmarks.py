"""Run from the project root with Python and NumPy. Mirror TrackPath.EnsureSamples."""
from pathlib import Path
import re
import numpy as np

src = Path("Assets/WrongWay/Scripts")
stages = (src / "RallyStage.cs").read_text().split('new("')[1:]
original = (src / "TrackPath.cs").read_text().split("};")[0]
assert len(stages) == 6
curves = {}

for stage in stages:
    name = stage.split('"')[0]
    sketch = original if "TrackPath.Original" in stage else stage
    vertices = np.array(re.findall(r"new\((-?\d+),(-?\d+)\)", sketch), float)
    points = [vertices[0]]
    entries = []
    for a, corner, c in zip(vertices, vertices[1:], vertices[2:]):
        x, y = a - corner, c - corner
        u, v = np.linalg.norm(x), np.linalg.norm(y)
        trim = min(29, .49 * min(u, v))
        angle = np.degrees(np.arccos(np.clip(-x @ y / u / v, -1, 1)))
        if angle >= 40:
            entries.append(len(points))
        for t in np.arange(13) / 12:
            points.append(corner + trim * ((1-t)**2 * x/u + t*t * y/v))
    points.append(vertices[-1])
    d = np.r_[0, np.cumsum(np.linalg.norm(np.diff(points, axis=0), axis=1))]
    line = (np.array(points) - points[0]) * 600 / d[-1]
    d *= 600 / d[-1]

    curves[name] = [(d[i], d[i+12]) for i in entries]
    stops = list(map(int, re.findall(r"new float\[\]\{([\d,]+)\}", stage)[1].split(",")))
    works = [int(k) for k in re.findall(r"\((\d+),-?1\)", stage.split("new (float,int)[]")[1])]
    assert stops == sorted(stops)
    if name == "FARM LANE":
        assert not entries and len(stops) == 6
        print(name, "6 training landmarks")
    else:
        assert len(entries) == len(stops), name
        lead = d[entries] - stops
        assert np.all((50 <= lead) & (lead <= 80)), (name, lead)
        print(f"{name} {len(entries)} turns, lead {min(lead):.2f} to {max(lead):.2f} m")

    # Project actual 1 m samples onto the paper map. Both marker radii are 22 px.
    route = np.array([np.interp(np.arange(601), d, axis) for axis in line.T]).T
    scale = min(880 / np.ptp(route[:, 0]), 496 / np.ptp(route[:, 1]))
    for i, stop in enumerate(stops):
        for other in stops[:i] + works:
            gap = np.linalg.norm(route[stop] - route[other]) * scale
            assert gap >= 46, (name, stop, other, gap)
