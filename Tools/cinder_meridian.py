"""Build the editable Cinder Meridian map. Run with Python 3 from the project root."""
from collections import defaultdict
import json
from pathlib import Path

rooms, sprites, openings, pins = [], [], [], set()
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


def octagon(r, s):
    return [(-r,s),(-r,-s),(-s,-r),(s,-r),(r,-s),(r,s),(s,r),(-s,r)]


def band(inner, outer, i, *args):
    j = (i+1) % 8
    room([outer[i],outer[j],inner[j],inner[i]], *args)


# The meridian: four arched axial approaches, brass terraces and a stepped crystal shrine.
for radius, span, inner, narrow, z in [(16,9,8,5,0),(8,5,6,4,.5),(6,4,4,2,1)]:
    for i in range(8):
        diagonal = i % 2
        band(octagon(inner,narrow),octagon(radius,span),i,z,12 if diagonal else 9,
             6 if diagonal else 9,9 if radius == 8 else 1,170 if diagonal else 224,4)
        if radius == 16 and diagonal:
            x,y = [(0,0),(-10,-10),(0,0),(10,-10),(0,0),(10,10),(0,0),(-10,10)][i]
            prop(7,x,y)
            prop(3,x*.8,y*.8)
for i in range(8):
    band(octagon(1.5,1),octagon(4,2),i,1.5,15,9,4,245,9,True)
room(octagon(1.5,1),2,15,9,8,255,9,True)
prop(5,0,0,2)
for s in [-1,1]:
    prop(3,0,3*s,1.5)
    prop(3,2*s,2.6,1.5)
    prop(3,2*s,-2.6,1.5)
    for t in [-1,1]:
        prop(9,s*14,t*4)
        prop(9,s*4,t*14)
        prop(7,s*6,t*4,.5)

# Transfer hall: staggered cargo bays, side offices overlooking the main aisle.
origin(-44,0)
box(-16,-4,16,4,0,7,10,11,193)
for s in [-1,1]:
    for i,(a,b) in enumerate([(-16,-6),(-6,6),(6,16)]):
        z = .5 if i != 1 else 0
        box(a,4*s,b,16*s,z,4 if i != 1 else 7,4 if i != 1 else 10,2,142+i*28)
        if i != 1:
            window((a+1,4*s),(b-1,4*s),1.5,3)
            for k in range(3):
                prop(4,a+1.5+k*2, s*(13-k%2*2),z)
            prop(8,b-2,s*6,z)
            prop(0,a+2,s*8,z)
        else:
            prop(9,-4,9*s)
            prop(9,4,9*s)
    for x in [-12,-5,5,12]:
        prop(0,x,3*s)
box(-22,-3,-16,3,.5,3.5,10,2,110)
box(-28,-6,-22,6,1,5,4,11,172)
for y in [-4,0,4]:
    prop(8,-26,y,1)

# Cold storage: a broken-edged ice grotto with glacial shelves and angled alcoves.
origin(-44,-44)
ice = [(-17,5),(-15,-7),(-7,-16),(6,-17),(16,-6),(16,6),(6,16),(-6,16)]
lake = [(-9,3),(-7,-5),(-3,-8),(4,-10),(9,-4),(7,3),(3,8),(-4,7)]
for i in range(8):
    band(lake,ice,i,0,6+i%4,12,12,132+i*11,1)
    x,y = ice[i]
    prop(5,x*.84,y*.84)
    prop(5,x*.76+1,y*.75)
room(lake,-.5,12,12,1,238,12,True)
for x,y in [(-5,2),(3,-5),(1,4),(-2,-3)]:
    prop(5,x,y,-.5)

# North: the white research block. Inset observation galleries around two specimen chambers.
origin(0,-44)
box(-16,-3,16,3,0,5,8,13,230,13)
for s in [-1,1]:
    box(-3,3*s,3,16*s,0,6,13,11,216,8)
    for t in [-1,1]:
        box(3*t,3*s,12*t,12*s,.5,5,8,13,156,8)
        box(12*t,3*s,16*t,12*s,0,4,13,1,175,13)
        box(3*t,12*s,16*t,16*s,0,4,13,1,180,13)
        window((3*t,3*s),(12*t,3*s),1.3,4)
        window((3*t,3*s),(3*t,12*s),1.3,4)
        for a,b in [(5,5),(10,5),(5,10),(10,10)]:
            prop(6 if s*t==1 else 5,a*t,b*s,.5)
        prop(8,7*t,7*s,.5)
        prop(8,14*t,10*s)
        prop(1,2*t,14*s)
        prop(1,11*t,2*s)

# Filtration plant: toxic basins sunk between elevated catwalks. Narrow service ramps.
origin(44,-44)
box(-16,-2,16,2,0,8,4,11,220)
for s in [-1,1]:
    box(-2,2*s,2,16*s,0,7,10,11,215)
    for t in [-1,1]:
        box(2*t,2*s,11*t,12*s,-1,10,4,5,238,11)
        box(11*t,2*s,12*t,12*s,-.5,8,10,11,194)
        box(12*t,2*s,16*t,12*s,0,5,4,2,138)
        box(2*t,12*s,16*t,16*s,0,5,4,2,154)
        for x,y in [(4,4),(10,4),(4,10),(10,10)]:
            prop(6,x*t,y*s,-1)
        prop(9,14*t,14*s)
        prop(8,14*t,5*s)
        prop(0,3*t,14*s)

# Eastern forge: ramp over a channel of molten rock, with raised black buttresses.
origin(44,0)
cuts = [-16,-13,-10,-7,7,10,13,16]
for i,(a,b) in enumerate(zip(cuts,cuts[1:])):
    z = min(i,6-i)*.5
    box(a,-2,b,2,z,11,9,11 if i==3 else 4,236)
    for s in [-1,1]:
        if i in (1,5):
            box(a,2*s,b,6*s,4,11,6,6,95)
            box(a,6*s,b,12*s,-.5,11,6,7,255)
            prop(3,(a+b)/2,3*s,4)
        elif i==3:
            for j,(c,d) in enumerate([(2,4),(4,6),(6,9),(9,12)]):
                box(-2,c*s,2,d*s,max(0,1.5-j*.5),10,4,11,226)
            for t in [-1,1]:
                box(2*t,2*s,7*t,12*s,-.5,12,6,7,255)
                prop(3,5*t,7*s,-.5)
        else:
            box(a,2*s,b,12*s,-.5,12,6,7,255)
for s in [-1,1]:
    box(-16,12*s,16,16*s,0,6,6,1,139)
    for x in [-14,-8,8,14]:
        prop(3,x,14*s)
        prop(7,x+1,15*s)

# Ash cathedral: nave, transept, side chapels and a stepped apse.
origin(44,44)
box(-5,-16,5,10,0,13,6,1,163,9)
for t in [-1,1]:
    for j,(a,b) in enumerate([(-16,-10),(-10,-4),(-4,4),(4,10)]):
        box(5*t,a,11*t,b,0,7,6,4,105+j*14,6)
        box(11*t,a,16*t,b,0,5,9,6,175,6)
        if j!=2:
            window((11*t,a),(11*t,b),.8,4)
            prop(3,14*t,(a+b)/2)
        prop(7,5*t,a+.6)
        prop(3,4*t,a+1)
    prop(7,5*t,9)
for i in range(3):
    box(-5,10+2*i,5,12+2*i,(i+1)*.5,10,9,9,180+i*26,6)
    prop(3,-4,11+2*i,(i+1)*.5)
    prop(3,4,11+2*i,(i+1)*.5)
room([(-5,16),(5,16),(8,20),(5,24),(-5,24),(-8,20)],2,15,9,6,255,9,True)
prop(5,0,20,2)
for x in [-5,5]:
    prop(7,x,20,2)
    prop(3,x,22,2)

# Southern pine court: a roofless cloister with an octagonal reflecting pool.
origin(0,44)
for i in range(8):
    band(octagon(11,6),octagon(16,10),i,0,6,0,1,154,4)
    band(octagon(6,3),octagon(11,6),i,0,9,0,3,255,4,True)
    band(octagon(4,2),octagon(6,3),i,.5,9,9,9,235,4,True)
    for r,img in [(10,2),(13,7)]:
        x,y = octagon(r,r*.55)[i]
        prop(img,x,y)
    x,y = octagon(8,5)[i]
    prop(2,x,y)
room(octagon(4,2),0,10,12,12,255,4,True)
prop(5,0,0)

# Southwest: rusted generator pits, a raised inspection bridge and service alcoves.
origin(-44,44)
box(-16,-3,16,3,0,5,4,11,170)
for s in [-1,1]:
    box(-3,3*s,3,16*s,0,7,4,2,196)
    for t in [-1,1]:
        for j,(a,b) in enumerate([(3,5),(5,7),(7,14)]):
            z = -.5*(j+1)
            box(a*t,3*s,b*t,14*s,z,8,4,2 if j!=2 else 11,169-24*j)
        for x in [9,12]:
            for y in [5,9,12]:
                prop(6,x*t,y*s,-1.5)
        prop(8,2*t,12*s)
        prop(9,4*t,4*s,-.5)
        window((7*t,3*s),(14*t,3*s),.8,4)

# Twelve links form four navigable loops. Each has a distinct silhouette and lighting rhythm.
origin(0,0)
def link(x,y,vertical,theme,delta):
    def p(u,v):
        return (x+v,y+u) if vertical else (x+u,y+v)
    cuts = [(-6,2,0),(-4,2,0),(-2,3,delta),(2,3,delta),(4,2,0),(6,2,0)]
    for i,((a,w,k),(b,r,l)) in enumerate(zip(cuts,cuts[1:])):
        z = [.0,.5,1,.5,0][i] if theme in (6,9) else 0
        room([p(a,k-w),p(b,l-r),p(b,l+r),p(a,k+w)],z,
             [3.8,5,7,5,3.8][i],theme,11 if i==2 else 1,
             [152,114,225,114,152][i],theme,i==2 and theme in (0,12))
        if i==2:
            for s in [-1,1]:
                prop(3 if theme in (6,9) else 9,*p(0,delta+s*2.35),z)

for y,a,b in [(-44,12,8),(0,10,9),(44,0,6)]:
    link(-22,y,False,a,1)
    link(22,y,False,b,-1)
for x,a,b in [(-44,12,4),(0,8,0),(44,10,6)]:
    link(x,-22,True,a,-1)
    link(x,22,True,b,1)

# The breach: a twisting, open-air basalt gorge from the furnace to the cathedral.
# Paired banks form an irregular floor, a narrow lava channel and two crossing stones.
banks = [
    ((60,-2),(60,2)), ((64,-3),(64,3)), ((71,-7),(70,4)),
    ((79,-5),(74,7)), ((86,1),(76,10)), ((87,8),(76,14)),
    ((84,16),(72,18)), ((79,21),(70,21)), ((78,26),(70,25)),
    ((82,31),(72,31)), ((83,39),(73,35)), ((78,47),(70,39)),
    ((70,50),(67,41)), ((63,47),(63,42)), ((60,46),(60,42))]
def seam(pair):
    (x,y),(u,v) = pair
    return [(x,y),((5*x+3*u)/8,(5*y+3*v)/8),((3*x+5*u)/8,(3*y+5*v)/8),(u,v)]

for i,(start,end) in enumerate(zip(banks,banks[1:])):
    a,b = seam(start),seam(end)
    z = [0,0,-.5,-1,-1.5,-2,-2,-2,-2,-1.5,-1,-.5,0,0][i]
    if i in (0,1,6,10,12,13):
        room([*a,*reversed(b)],z,4 if i in (0,13) else 10,4,11,179,4,i not in (0,13))
    else:
        for k in range(3):
            pit = k == 1
            room([a[k],a[k+1],b[k+1],b[k]],z-.5 if pit else z,9+i%5,6,
                 7 if pit else 6,255 if pit else 160+i%3*22,6,True)
    if i not in (0,13):
        for k in (0,3):
            x,y = a[k]
            u,v = b[k]
            x2,y2 = a[3-k]
            prop(3 if (i+k)%3 else 7,(x+u)/2+(x2-x)*.09,(y+v)/2+(y2-y)*.09,z)

# Radio observatory: broken stair ascent behind the lab, asymmetric balcony and a
# switchback service descent through a narrow row of lit cells to the tanks.
for i in range(6):
    box(-2,-60-i*2,2,-62-i*2,.5*i,6+i*.6,8,2,130+20*i)
room([(-2,-72),(-8,-74),(-10,-80),(-6,-86),(2,-89),(11,-86),(14,-79),
      (11,-74),(2,-72)],3,14,12,13,226,8,True)
for x,y in [(-6,-79),(-4,-83),(0,-85),(5,-84),(9,-80),(5,-76)]:
    prop(8,x,y,3)
prop(5,1,-80,3)
room([(11,-86),(14,-79),(18,-78),(24,-78),(24,-85),(18,-85)],3,8,8,11,173)
for i in range(6):
    x = 24+i*3
    z = 3-.5*i
    box(x,-82,x+3,-78,z,7,4,2,194-i*16)
    box(x,-87,x+3,-82,z,6,8,13,238)
    window((x,-82),(x+3,-82),z+.75,z+2.75)
    prop(5 if i%2 else 6,x+1.5,-84,z)
box(42,-82,47,-70,0,5,8,11,158)
room([(42,-70),(47,-70),(46,-60),(42,-60),(38,-65)],0,6,10,1,193)
prop(8,40,-65)
prop(9,46,-80)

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
with Path("Assets/Maps/CinderMeridian.json").open("w") as output:
    output.write('{\n  "Version": 1')
    for key in ["Vertices","Sectors","Windows","Sprites"]:
        output.write(',\n  "'+key+'": [\n    '+',\n    '.join(map(json.dumps,level[key]))+'\n  ]')
    output.write('\n}\n')
print(len(points), "vertices,",len(rooms),"sectors,",len(windows),"windows,",len(sprites),"sprites")
