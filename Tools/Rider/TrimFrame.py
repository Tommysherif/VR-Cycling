"""Generate the free-ride frame from the project's original track bicycle.

Run with Python 3 from any directory. Only RoadFrame.obj is written.
The source uses metres with forward along -Z. The Unity clone lifts the
tyres by 6 mm, putting the handlebar centre at (0, 1.1045, .381).
"""
from math import sqrt
from pathlib import Path

ASSETS = Path(__file__).resolve().parents[2] / "Assets"
SOURCE = ASSETS / "black-track-bicycle-fixed-gear/source/c0b7dd41-bc9a-4d2c-8167-0aa60e68a9f3/Pbr/base.obj"
OUTPUT = ASSETS / "Resources/RideArms/RoadFrame.obj"
CUT = .062  # 2 mm inside each taped bar


def unit(v):
    length = sqrt(sum(x*x for x in v))
    return tuple(x/length for x in v)


def trim():
    # Keep independent position, UV and normal indices, including UV seams.
    attributes = {"v": [None], "vt": [None], "vn": [None]}
    positions, uvs, normals = attributes.values()
    faces = []
    for line in SOURCE.read_text(encoding="utf-8").splitlines():
        key, *values = line.split()
        if key in attributes:
            attributes[key].append(tuple(map(float, values)))
        elif key == "f":
            faces.append([tuple(map(int, x.split("/"))) for x in values])
    assert len(positions) == 19983 and len(faces) == 40000

    def outside(p):
        x, y, z = positions[p[0]]
        return abs(x) > CUT and y > .89 and z < -.33

    def append(array, value):
        array.append(value)
        return len(array)-1

    intersections = {}

    def intersect(a, b):
        if a[0] > b[0]:
            a, b = b, a
        x1, x2 = abs(positions[a[0]][0]), abs(positions[b[0]][0])
        t = (CUT-x1)/(x2-x1)
        assert 0 < t < 1

        def value(array, index):
            return tuple(u+(v-u)*t for u, v in zip(array[a[index]], array[b[index]]))

        edge = a[0], b[0]
        if edge not in intersections:
            x, y, z = value(positions, 0)
            # Round the end within the tape so the cut is concealed.
            dy, dz = unit((y-1.0985, z+.381))
            intersections[edge] = append(positions, (x, 1.0985+.014*dy, -.381+.014*dz))
        return intersections[edge], append(uvs, value(uvs, 1)), append(normals, unit(value(normals, 2)))

    result = []
    rims = {-1: [], 1: []}
    for face in faces:
        mask = [outside(p) for p in face]
        if not any(mask):
            result.append(face)
        elif not all(mask):
            polygon = []
            for j, p in enumerate(face):
                if mask[j] != mask[j-1]:
                    cut = intersect(face[j-1], p)
                    polygon.append(cut)
                    if mask[j]:
                        leaving = cut
                    else:
                        entering = cut
                if not mask[j]:
                    polygon.append(p)
            for j in range(2, len(polygon)):
                result.append([polygon[0], polygon[j-1], polygon[j]])
            rims[1 if positions[entering[0]][0] > 0 else -1].append((entering, leaving))

    for sign, edges in rims.items():
        assert len(edges) == 28
        centre = append(positions, (sign*CUT, 1.0985, -.381))
        n = append(normals, (sign, 0., 0.))
        uv = append(uvs, (.5, .5))
        for a, b in edges:
            result.append([(centre, uv, n), (a[0], a[1], n), (b[0], b[1], n)])

    lines = ["# Free ride frame derived from black-track-bicycle-fixed-gear. See Tools/Rider/TrimFrame.py.", "o model"]
    maps = []
    for i, (key, array) in enumerate(attributes.items()):
        indices = sorted({p[i] for face in result for p in face})
        maps.append({old: new for new, old in enumerate(indices, 1)})
        lines.extend(key+" "+" ".join(f"{x:.8f}" for x in array[j]) for j in indices)
    lines.append("s 1")
    for face in result:
        lines.append("f "+" ".join("/".join(str(maps[i][v]) for i, v in enumerate(p)) for p in face))
    OUTPUT.write_text("\n".join(lines)+"\n", encoding="utf-8")
    print(f"{OUTPUT.name}: {len(result)} triangles")


if __name__ == "__main__":
    trim()
