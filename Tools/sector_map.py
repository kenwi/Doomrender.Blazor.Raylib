from collections import defaultdict
import json
from pathlib import Path

rooms, sprites, openings, pins = [], [], [], set()
doors = []
ox = oy = 0


def origin(x, y):
    global ox, oy
    ox, oy = x, y


def world(p):
    return (p[0] + ox, p[1] + oy)


def room(points, floor=0, roof=6, wall=4, tile=1, light=192, lid=2, sky=False):
    rooms.append(([world(p) for p in points], dict(
        Floor=floor, Ceiling=roof, WallMaterial=wall, FloorMaterial=tile,
        CeilingMaterial=lid, Light=light, Sky=sky)))


def box(x, y, u, v, *args):
    room([(x,y),(u,y),(u,v),(x,v)], *args)


def prop(image, x, y, z=0):
    sprites.append(dict(Position=dict(X=x+ox, Y=y+oy), Image=image, Elevation=z))


def window(a, b, low=1, high=3.5):
    openings.append((world(a),world(b),low,high))
    pins.update((world(a),world(b)))


def door(a, b, depth=.5):
    doors.append((world(a),world(b),depth))
    pins.update((world(a),world(b)))


def octagon(r, s):
    return [(-r,s),(-r,-s),(-s,-r),(s,-r),(r,-s),(r,s),(s,r),(-s,r)]


def band(inner, outer, i, *args):
    j = (i+1) % 8
    room([outer[i],outer[j],inner[j],inner[i]], *args)


def save(name):
    # Insert every collinear endpoint into both owners, including the closing segment.
    points = sorted({p for loop,_ in rooms for p in loop} | pins)
    ids = {p:i for i,p in enumerate(points)}
    owners = defaultdict(list)
    sectors = []
    for loop, properties in rooms:
        path = []
        for (x,y),(u,v) in zip(loop,loop[1:]+loop[:1]):
            dx,dy = u-x,v-y
            along = sorted(((a-x)*dx+(b-y)*dy,ids[a,b]) for a,b in points
                           if (a-x)*dy == (b-y)*dx and 0 <= (a-x)*dx+(b-y)*dy < dx*dx+dy*dy)
            path.extend(i for _,i in along)
        for a,b in zip(path,path[1:]+path[:1]):
            owners[tuple(sorted((a,b)))].append(len(sectors))
        sectors.append(dict(Loop=path,**properties))
    windows = []
    for p,q,lo,hi in openings:
        a,b = sorted((ids[p],ids[q]))
        assert len(owners[a,b]) == 2, (p,q)
        windows.append(dict(A=a,B=b,Sill=lo,Lintel=hi))

    level = dict(Version=1,Vertices=[dict(X=x,Y=y) for x,y in points],
                 Sectors=sectors,Windows=windows,Sprites=sprites)
    if doors:
        level["Doors"] = []
        for p,q,depth in doors:
            a,b = sorted((ids[p],ids[q]))
            assert len(owners[a,b]) == 2, (p,q)
            level["Doors"].append(dict(A=a,B=b,Depth=depth))
    with Path(f"Assets/Maps/{name}.json").open("w") as output:
        output.write('{\n  "Version": 1')
        for key in list(level)[1:]:
            output.write(',\n  "'+key+'": [\n    '+',\n    '.join(map(json.dumps,level[key]))+'\n  ]')
        output.write('\n}\n')
    print(len(points), "vertices,",len(rooms),"sectors,",len(windows),"windows,",len(sprites),"sprites")
