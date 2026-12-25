"""Build the free-ride road cockpit from the original XR Hands grip.
Run python Tools/Rider/ReposeDrops.py with NumPy and SciPy. Coordinates are
metres in the rider's frame. The two halves share one Unity mesh and material.
"""
import gzip
from pathlib import Path

import numpy as np
from scipy.interpolate import CubicSpline, CubicHermiteSpline
from scipy.spatial.transform import Rotation
import RoadLevers


HERE = Path(__file__).resolve().parent
OUTPUT = HERE.parents[1] / "Assets/Resources/RideArms/DropGrip.obj"
ROLL = -38.5
TUBE = .0165


def unit(a):
    return a / np.maximum(np.linalg.norm(a,axis=-1,keepdims=True),1e-12)


def basis(tangent):
    k = -unit(np.array(tangent))
    i = unit(np.cross([0.,1.,0.], k))
    return np.stack((i,np.cross(k,i),k),axis=-1)


def rings(mask, verts, uv):
    keys = np.unique(uv[mask, 1])
    centres = [verts[mask & (uv[:, 1] == q)][:-1].mean(axis=0) for q in keys]
    return CubicSpline(keys, centres)


def road_bar():
    # The first 2 mm of tape overlap the retained centre tube. The lower
    # section flares gently outward to clear the wrists under the bar tops.
    knots = np.array([
        [60,1104.5,381], [95,1104.5,381], [132,1104.5,381], [151,1104.5,381],
        [171,1104,385], [187,1103,396], [196,1102,412], [199,1100,433],
        [199,1096,455], [200,1085,473], [200,1069,483], [201,1050,486],
        [202,1031,481], [205,1010,466], [207,996,446], [210,985,423],
        [212,978,393], [214,975,357], [215,973,318]],float)*.001
    def arc(points):
        return np.r_[0,np.cumsum(np.linalg.norm(np.diff(points,axis=0),axis=1))]
    chord = arc(knots)
    dense = CubicSpline(chord, knots)(np.linspace(0,chord[-1],2001))
    distance = arc(dense)
    grip = distance[np.argmin(abs(dense[:,2]-.445) + abs(dense[:,1]-.996))]
    return CubicSpline(distance,dense),distance[-1],grip


def tape(v, uv, normal, mask, bar, length):
    # Parallel-transport the tube section so the spiral seam follows the bend.
    a = np.array([0.,1.,0.])
    prev = np.array([1.,0.,0.])
    for key in np.unique(uv[mask,1]):
        ring = mask & (uv[:,1]==key)
        p = bar(key*length)
        tangent = unit(bar(key*length,1))
        axis = np.cross(prev,tangent)
        a = Rotation.from_rotvec(unit(axis)*np.arctan2(np.linalg.norm(axis),prev@tangent)).apply(a)
        b = np.cross(tangent,a)
        angle = np.linspace(0,2*np.pi,ring.sum())[:,None]
        direction = np.cos(angle)*a+np.sin(angle)*b
        radius = np.interp(key, [0,.002,.006,.979,.987,.990,.995,.997,.9981,.99857,.99873],
                           [.0105,.014,TUBE,TUBE,.0162,.017,.017,.015,.012,.00055,.00003])
        v[ring] = p+radius*direction
        tilt = np.interp(key, [0,.006,.995,.997,.9981,.9987],[-1.,0,0,.54,1.44,1.57])
        normal[ring] = direction*np.cos(tilt)+tangent*np.sin(tilt)
        prev = tangent


def pose():
    with gzip.open(HERE / "TopGrip.obj.gz", "rt", encoding="utf8") as src:
        lines = src.read().splitlines()
    v, uv, normal = [np.array([list(map(float, line.split()[1:]))
                              for line in lines if line.startswith(head)])
                     for head in ("v ", "vt ", "vn ")]
    faces = np.array([[int(i.split('/')[0])-1 for i in s.split()[1:]]
                      for s in lines if s.startswith("f ")])
    side = len(v)//2
    assert np.allclose(v[:side]*[-1,1,1],v[side:])
    tile = np.floor(uv[:,0]).astype(int)
    right = v[:,0]>0
    bar,length,grip = road_bar()
    centre = bar(grip)
    tape(v,uv,normal,right & (tile==4),bar,length)
    base = np.array([.140,1.1045,.381])

    def grip_frame(axis):
        # x crosses the knuckles, from index to little finger. y is the
        # back of the hand, z points from the wrist towards the fingertips.
        x = unit(axis)
        lateral = np.array([1.,0.,0.])
        z = unit(np.cross(x,lateral))
        y = np.cross(z,x)
        return np.stack((x,y,z),axis=-1) @ Rotation.from_euler('x',ROLL,degrees=True).as_matrix()

    # The four curled fingers and the opposing thumb follow the actual arc.
    # The rear of the hand transitions into the axis of the forearm.
    frame = grip_frame(bar(grip,1))
    rear = Rotation.from_euler('x',-30,degrees=True).as_matrix() @ frame
    def hand(points):
        local = points-base
        distance = np.linalg.norm(local[:,1:],axis=1)
        s = grip+local[:,0]
        contact = bar(s)+np.einsum('nij,nj->ni',grip_frame(bar(s,1))[:,:,1:],local[:,1:])
        flat = centre+local@frame.T
        # Gradual taper keeps the concave side of the bent palm from folding.
        w = np.clip((distance-.017)/.031,0,1)
        w = (w*w*(3-2*w))[:,None]
        wrapped = contact*(1-w)+flat*w
        w = np.clip((distance-.032)/.048,0,1)
        w = (w*w*(3-2*w))[:,None]
        return wrapped*(1-w)+(centre+local@rear.T)*w

    fingers = right & (tile==0)
    old = v[fingers]
    v[fingers] = hand(old)
    # The index pad and thumb touch in the original pose. Cut the end of
    # the thumb by *surface* distance and refit just that part of the glove
    # around the open web of the hand. Keep its attachment to the palm.
    from scipy.sparse import csr_matrix
    from scipy.sparse.csgraph import dijkstra
    from scipy.spatial import cKDTree
    def edges(mesh):
        return np.vstack((mesh[:,[0,1]],mesh[:,[1,2]],mesh[:,[2,0]]))
    f = faces[faces.max(1)<len(old)]
    e = edges(f)
    costs = np.linalg.norm(old[e[:,0]]-old[e[:,1]],axis=1)
    graph = csr_matrix((costs,e.T),shape=(len(old),len(old)))
    # Distal thumb vertex in the archived XR Hands grip.
    distance = dijkstra(graph,directed=False,indices=1325)
    inside = distance<.084
    kept = f[~inside[f].any(axis=1)]
    boundary = set(map(tuple,edges(kept)))
    links = {b:a for a,b in boundary if distance[a]<.14 and (b,a) not in boundary}
    rim = [min(links)]
    while links[rim[-1]]!=rim[0]:
        rim.append(links[rim[-1]])
    count = len(rim)
    assert count==len(links)==18
    glove = v[fingers].copy()
    # The pad nests against the inside of the hook, pointing forward.
    # A round knuckle blends into a flatter pad near the thumb tip.
    path = np.array([[199,1040,455,14.6],[191,1039,460,14.5],
                     [183,1038,467,13.6],[177,1036,474,12.9],
                     [174,1034,482,12.1],[173,1032,490,11.3],
                     [173,1030,498,11.5],[174,1028,504,10.9],
                     [175,1026,509,9.2],[176,1024,512.4,6.1],
                     [176.4,1023,514,3.1],[176.6,1022.6,514.6,0.]])*.001
    centreline = path[:,:3]
    direction = unit(np.gradient(centreline,axis=0))
    lateral = unit(np.cross([0,1,0],direction))
    vertical = np.cross(direction,lateral)
    angles = np.arange(count)*(2*np.pi/count)
    offsets = glove[rim]-centreline[0]
    align = (offsets@lateral[0]+1j*(offsets@vertical[0]))*np.exp(-1j*angles)
    angles += np.angle(align.sum())
    current = np.array(rim)
    spare = np.flatnonzero(inside)
    patch = [kept]
    for i in range(len(path)-1):
        loop = np.array(rim) if i==0 else spare[(i-1)*count:i*count]
        radial = np.cos(angles)[:,None]*lateral[i]+np.sin(angles)[:,None]*vertical[i]
        glove[loop] = centreline[i]+path[i,3]*radial
        if i:
            uv[loop,0] = .78+.09*np.cos(angles)
            uv[loop,1] = .39+.025*i
            patch.extend([np.stack((current,np.roll(current,-1),loop),axis=1),
                          np.stack((loop,np.roll(current,-1),np.roll(loop,-1)),axis=1)])
        current = loop
    apex = spare[(len(path)-2)*count]
    glove[apex] = centreline[-1]
    uv[apex] = [.78,.66]
    patch.append(np.stack((current,np.roll(current,-1),np.full(count,apex)),axis=1))
    f = np.vstack(patch)
    rest = faces[(faces[:,0]%side)>=len(old)]
    faces = np.vstack((rest,f,f[:,::-1]+side))

    # Smooth the web into the palm without letting the padding sink into the tape.
    tape_points = bar(np.linspace(0,length,1801))
    surface = cKDTree(tape_points)
    e = edges(f)
    adj = csr_matrix((np.ones(len(e)),e.T),shape=graph.shape)
    adj = adj.multiply(1/np.maximum(1,adj.sum(axis=1))).tocsr()
    soft = np.where(inside,.02,np.where(distance<.115,.43,.024))[:,None]
    for _ in range(11):
        glove += soft*(adj@glove-glove)
        axis = tape_points[surface.query(glove)[1]]
        gap = np.linalg.norm(glove-axis,axis=1,keepdims=True)
        glove += unit(glove-axis)*np.maximum(.0164-gap,0)
    v[fingers] = glove
    uv[side:] = uv[:side]
    cross = np.cross(glove[f[:,1]]-glove[f[:,0]],glove[f[:,2]]-glove[f[:,0]])
    normals = np.zeros_like(glove)
    for j in range(3):
        np.add.at(normals,f[:,j],unit(cross))
    normal[fingers] = unit(normals)
    assert (np.sum(unit(cross)*unit(normals[f].sum(1)),axis=1)>0).all()
    assert np.min(surface.query(glove)[0])>=TUBE-.0002
    assert np.count_nonzero(surface.query(glove)[0]<TUBE+.0008)>100
    ref = rings(right & (tile==3),v,uv)
    start = centre + rear @ (ref(0)-base)
    direct = unit(rear @ ref(0,1))
    # The elbows are tucked behind the drops, just outside the shoulders.
    # Keep the arm below the shoulder and extend it beyond the desktop view.
    knots = np.array([0,.056,.155,.300,.370,.550,.720])
    spine = CubicHermiteSpline(knots, [
        start,start+[.002,.019,-.053],
        [.216,1.082,.223],[.222,1.127,.079],[.221,1.157,.014],
        [.205,1.265,-.148],[.187,1.379,-.30]], [
        [.03,.35,-.96],[.026,.32,-.96],[.045,.245,-1.01],[.026,.382,-.99],
        [-.051,.583,-.86],[-.137,.64,-.92],[-.12,.65,-.91]])
    wrist_frame = rear @ basis(ref(0,1))
    twist = Rotation.from_matrix(basis(direct).T @ wrist_frame).as_rotvec()[2]
    for part in (1,2,3):
        mask = right & (tile==part)
        levels = uv[mask,1]
        original = rings(mask,v,uv)
        d = .72*levels
        roll = twist*(1-np.clip((d-.04)/.45,0,1))
        if part==2:
            roll[:] = 0
        turn = Rotation.from_euler('z',roll).as_matrix()
        lateral = basis(spine(d,1)) @ turn
        mapped = lateral @ basis(original(levels,1)).transpose(0,2,1)
        ring = v[mask]-original(levels)
        if part==1:
            ring *= (1-.18*np.clip((d-.051)/.015,0,1))[:,None]
        if part==2:
            ring *= (1-.35*np.clip((.0595-d)/.0005,0,1))[:,None]
        v[mask] = spine(d)+np.einsum('nij,nj->ni',mapped,ring)
        normal[mask] = unit(np.einsum('nij,nj->ni',mapped,normal[mask]))
    assert abs(start[0]-centre[0])<.01 and abs(spine(.30)[0]-centre[0])<.025
    assert np.min(surface.query(v[right & (tile>=1) & (tile<=3)])[0])>TUBE+.01
    v[side:] = v[:side]*[-1,1,1]
    normal[side:] = normal[:side]*[-1,1,1]
    lv,lu,ln,lf = RoadLevers.geometry()
    faces = np.vstack((faces,lf+len(v)))
    v,uv,normal = np.vstack((v,lv)),np.vstack((uv,lu)),np.vstack((normal,ln))
    assert len(faces)<22000 and np.isfinite(v).all() and np.isfinite(normal).all()
    used,indices = np.unique(faces.ravel(),return_inverse=True)
    faces=indices.reshape(faces.shape)
    v,uv,normal=v[used],uv[used],normal[used]
    out = ["# Free Ride | compact road drops, local metres. See Tools/Rider/ReposeDrops.py.",
           lines[1],lines[2],lines[3],"# UV 5 hood, 6 blades, 7 pivot.","o DropGrip","s 1"]
    for fmt,vertices in (("v %.6f %.6f %.6f",v),("vt %.7f %.7f",uv),("vn %.5f %.5f %.5f",normal)):
        out.extend(fmt%tuple(p) for p in vertices)
    out.extend("f "+" ".join(f"{i}/{i}/{i}" for i in f) for f in faces+1)
    OUTPUT.write_text("\n".join(out)+"\n",encoding="utf8")
    print("Bar centre",centre,"wrist",start,"forearm",spine(.16))
    print("Tangent",frame[:,0],"wrist axis",direct,"twist",twist)
    print("Tape contact",grip/length)
    print(len(faces),"triangles")


if __name__ == "__main__":
    pose()

