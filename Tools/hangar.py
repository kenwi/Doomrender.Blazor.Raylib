"""Generate the editable Hangar Nine map from the project root."""
from sector_map import band, box, door, octagon, prop, room, save, window


# Arrivals: a low service lock opening into a skylit turbine hall.
room([(-34,-3),(-32,-5),(-24,-5),(-24,5),(-32,5),(-34,3)],0,3.5,8,2,155)
for s in (-1,1):
    prop(8,-32,3*s)
    prop(0,-25,4*s)
    box(-24,3*s,-16,5*s,0,3,10,11,130)
    prop(9,-19,4*s)
for i in range(4):
    x = -24 + 2*i
    box(x,-3,x+2,3,0,3.5+i*.5,2,10 if i in (0,3) else 1,130+30*i)

# Open centre around a solid octagonal motor. Two recessed coolant channels
# are crossed by the east and west maintenance decks.
for i in range(8):
    deck = i in (0,4)
    band(octagon(3,1),octagon(5,2),i,.5,10,8,10,210)
    band(octagon(5,2),octagon(9,4),i,0 if deck else -.5,10,2,
         11 if deck else 5,220 if deck else 165)
    band(octagon(9,4),octagon(16,8),i,0,6 if i%2 else 9,4 if i%2 else 2,
         1 if i%2 else 2,145 if i%2 else 205,11)
    x,y = octagon(4,1.5)[i]
    prop(6,x,y,.5)
for s in (-1,1):
    for t in (-1,1):
        prop(7,10*s,10*t)
        prop(9,8*s,6*t)
        prop(4,13*s,8*t)
    prop(8,12*s,0)

# North mezzanine. Stairs at both ends wrap around a bank of windows.
box(-4,-23,4,-16,2,6,8,11,185)
window((-4,-16),(4,-16),2.75,5.5)
for s in (-1,1):
    for i in range(4):
        y = -16-i
        box(4*s,y,8*s,y-1,.5*(i+1),6,2,2,135+25*i)
    box(4*s,-23,8*s,-20,2,6,8,1,190)
    prop(8,2*s,-17,2)
    prop(9,7*s,-22,2)
room([(-6,-23),(-6,-28),(-2,-32),(8,-32),(12,-28),(12,-23)],2,7,2,1,210)
for x in (-3,0,3,6):
    prop(8,x,-29,2)
for i in range(5):
    x = 12+2*i
    box(x,-28,x+2,-24,2-.5*i,6,10,11,210-18*i)
box(22,-28,27,-13,0,4,8,2,135)
prop(0,26,-26)

# Repeating inset roof ribs frame a runway leading out onto the apron.
for i in range(7):
    x = 16+3*i
    box(x,-4,x+3,4,0,5 if i%2 else 8,10,10 if i in (0,6) else 2,
        160 if i%2 else 230,11)
    for s in (-1,1):
        box(x,4*s,x+3,9*s,0,4 if i%2 else 6,2,11,130 if i%2 else 185)
        prop(9 if i%2 else 4,x+1.5,7*s)
box(20,-13,34,-9,0,4,8,1,155)
window((28,-9),(31,-9),1,3.5)
prop(8,32,-12)
room([(37,-9),(42,-14),(55,-14),(62,-7),(62,10),(55,17),(37,17)],
     0,10,6,1,245,2,True)
for s in (-1,1):
    for x in (40,45,50,55,60):
        prop(1,x,5*s)
    prop(4,50,11*s)
    prop(0,52,11*s)
box(62,-4,65,4,0,3,10,11,115)
room([(65,-4),(69,-8),(75,-8),(78,-5),(78,5),(75,8),(69,8),(65,4)],
     .5,5,8,2,200)
for y in (-4,-2,0,2,4):
    prop(8,76,y,.5)

# A second route from the apron through a sunken fuel depot to arrivals.
box(32,12,37,17,0,3.5,10,11,165)
for i in range(4):
    x = 32-2*i
    box(x-2,12,x,17,-.5*(i+1),3,4,2,155-15*i)
room([(8,16),(12,12),(24,12),(24,22),(20,26),(8,26)],-2,5,4,1,125)
for x in (12,16,20):
    for y in (15,22):
        prop(6,x,y,-2)
        prop(0,x+1,y+1,-2)
for i in range(4):
    x = 8-2*i
    box(x-2,18,x,23,-1.5+.5*i,4,10,11,120+25*i)
box(-8,16,0,25,0,5,8,2,195)
window((-7,16),(-3,16),1,4)
prop(8,-5,17)
room([(-8,18),(-17,18),(-23,12),(-23,5),(-29,5),(-29,14),(-20,23),(-8,23)],
     0,3.5,4,11,135)
for x,y in [(-13,22),(-20,18),(-27,12),(-24,7)]:
    prop(9,x,y)

door((22,-28),(22,-24))
door((22,-13),(27,-13))
door((37,12),(37,17),.75)
door((-8,18),(-8,23))
save("HangarNine")
