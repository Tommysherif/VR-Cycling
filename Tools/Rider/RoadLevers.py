"""Compact hydraulic-style road controls for the Free Ride drop bars.

The profiles are dimensioned in millimetres. geometry() returns both sides
in the local metre space of DropGrip, with zero-based triangle indices.
"""
import numpy as np


def _loft(profile, sides, material, axes, exponent):
    """Sweep rounded rectangular sections in a right-handed frame.

    Each station specifies distance, lateral centre, half-width, low and high
    edges. axes maps lateral, height and sweep directions to bicycle space.
    """
    station, centre, width, low, high = np.array(profile, dtype=float).T
    assert np.all(np.diff(station) > 0)
    phi = np.arange(sides) * (2 * np.pi / sides)
    def rounded(v):
        return np.sign(v) * np.abs(v) ** exponent
    x = centre[:, None] + np.outer(width, rounded(np.cos(phi)))
    y = ((low + high)[:, None] + np.outer(high - low, rounded(np.sin(phi)))) * .5
    z = np.broadcast_to(station[:, None], x.shape)
    rings = np.stack([x, y, z], axis=-1) @ axes
    u = material + np.arange(sides + 1) * (.98 / sides) + .01
    v = (station - station[0]) / (station[-1] - station[0])
    uv = np.stack(np.meshgrid(u, v), axis=-1)
    # Split the UV seam but keep the same surface normal on both sides.
    advance = np.gradient(rings, station, axis=0)
    around = np.roll(rings, -1, axis=1) - np.roll(rings, 1, axis=1)
    normals = np.cross(around, advance)
    normals /= np.linalg.norm(normals, axis=-1, keepdims=True)
    def seam(r):
        return np.concatenate([r, r[:, :1]], axis=1).reshape(-1, 3)
    vertices, normals = seam(rings), seam(normals)
    coords = uv.reshape(-1, 2)
    indices = np.arange(len(vertices)).reshape(len(station), sides + 1)
    a = indices[:-1, :-1].ravel()
    b = a + sides + 1
    faces = [np.column_stack([a, a+1, b+1]), np.column_stack([a, b+1, b])]
    # Flat closures have separate normals to preserve a machined edge.
    for row, sign in [(0, -1), (-1, 1)]:
        edge = rings[row]
        pole = len(vertices)
        i = np.arange(sides)
        f = np.column_stack([np.full(sides, pole), pole + 1 + i, pole + 1 + (i+1) % sides])
        faces.append(f[:, ::sign])
        vertices = np.vstack([vertices, edge.mean(axis=0), edge])
        normals = np.vstack([normals, np.tile(sign * np.array(axes[2]), (sides + 1, 1))])
        coords = np.vstack([coords, [material + .5, v[row]], uv[row, :-1]])
    return vertices, coords, normals, np.vstack(faces)


def geometry():
    """Return vertices, UVs, normals and triangles for one shared draw call."""
    # Palm shelf follows the bar tape into a narrow, slightly in-turned horn.
    # V increases towards the nose, U=.255 runs along the top of the hood.
    hood = _loft([
        (441, 200, 13, 1084, 1108),
        (446, 200, 17, 1076, 1112),
        (452, 200, 19, 1068, 1113),
        (464, 200, 20, 1059, 1112),
        (478, 200, 20, 1054, 1111),
        (492, 199, 19, 1055, 1111),
        (508, 198, 17, 1061, 1114),
        (519, 197, 17, 1061, 1120),
        (527, 196, 17, 1057, 1133),
        (534, 195, 18, 1052, 1147),
        (541, 194, 18, 1050, 1153),
        (549, 194, 18, 1050, 1154),
        (558, 193, 17, 1051, 1151),
        (565, 193, 15, 1056, 1146),
        (570, 193, 12, 1064, 1137),
        (573, 193,  8, 1076, 1126),
        (574, 193,  5, 1089, 1114),
    ], 16, 5, np.eye(3), .78)

    # From the pivot downwards, a broad shoulder narrows into a blade.
    # The trailing edge curves back to the fingers at the lower bend.
    down = [(1, 0, 0), (0, 0, 1), (0, -1, 0)]
    blade = _loft([
        (-1083, 194, 13, 536, 563),
        (-1066, 194, 14, 537, 568),
        (-1052, 195, 13, 539, 568),
        (-1044, 196, 11, 541, 566),
        (-1037, 197, 10, 542, 562),
        (-1028, 198,  9, 543, 558),
        (-1016, 200,  8, 539, 552),
        (-1002, 202,  8, 532, 544),
        ( -991, 204,  8, 525, 537),
        ( -984, 205,  9, 521, 534),
        ( -980, 205,  8, 522, 533),
        ( -978, 205,  5, 524, 531),
        ( -977, 205,  2, 526, 529),
    ], 12, 6, down, .72)
    # A separate, shorter shift paddle sits on the inboard face of the blade.
    shift = _loft([
        (-1060, 188, 6, 536, 551),
        (-1047, 187, 6, 534, 550),
        (-1038, 187, 5, 531, 548),
        (-1028, 187, 5, 526, 543),
        (-1017, 189, 5, 521, 538),
        (-1011, 190, 5, 520, 536),
        (-1008, 191, 4, 522, 533),
        (-1007, 191, 2, 525, 530),
    ], 10, 6, down, .73)
    pin = _loft([
        (175.0, 1083, 3.5, 545.5, 552.5),
        (175.6, 1083, 4.4, 544.6, 553.4),
        (177.0, 1083, 4.4, 544.6, 553.4),
        (211.0, 1083, 4.4, 544.6, 553.4),
        (212.4, 1083, 4.4, 544.6, 553.4),
        (213.0, 1083, 3.5, 545.5, 552.5),
    ], 12, 7, [(0, 1, 0), (0, 0, 1), (1, 0, 0)], 1.)

    parts = (hood, blade, shift, pin)
    v, uv, n = (np.vstack([p[k] for p in parts]) for k in range(3))
    offsets = np.cumsum([0] + [len(p[0]) for p in parts[:-1]])
    f = np.vstack([part[3] + start for start, part in zip(offsets, parts)])
    reflection = [-1., 1., 1.]
    return (np.vstack([v, v * reflection]) * .001, np.vstack([uv, uv]),
            np.vstack([n, n * reflection]), np.vstack([f, f[:, ::-1] + len(v)]))
