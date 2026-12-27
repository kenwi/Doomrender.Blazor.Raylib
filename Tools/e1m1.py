"""Build the Hangar adaptation from the supplied 1024 x 642 plan."""
import sector_map as m

SLATE, STEEL, SAND, SLIME, GRATE = 1, 2, 3, 5, 11
OLIVE, DECK, BLUE, PANEL = 14, 15, 16, 17


def point(x, y):
    # Turn plan north into the default play direction. Eight pixels per unit.
    return ((340-y)/8, (x-405)/8)


def room(loop, floor=0, roof=5, wall=STEEL, tile=SLATE, light=180, sky=False):
    m.room([point(*p) for p in loop], floor, roof, wall, tile, light, STEEL, sky)


def box(x, y, u, v, *args):
    room([(x,y),(u,y),(u,v),(x,v)], *args)


def prop(image, x, y, z=0):
    m.prop(image, *point(x,y), z)


def glass(a, b, lo=.9, hi=3.8):
    m.window(point(*a), point(*b), lo, hi)


# Start alcove and blue inset under the two strip lights.
room([(363,342),(391,321),(419,321),(446,342),(419,362),(391,362)])
box(398,362,412,369,0,2.5,PANEL,GRATE,125)
room([(335,307),(474,307),(474,342),(446,342),(419,321),(391,321),(363,342),(335,342)])
box(335,237,377,307)
box(377,244,446,300,0,6,BLUE,BLUE,205)
for y in (237,300):
    box(377,y,446,y+7,0,4.5,PANEL,STEEL,250)
    for x in (380,443):
        prop(9,x,y+3)
room([(446,237),(474,244),(474,300),(446,307)],0,5,BLUE,BLUE,190)
room([(335,237),(335,210),(363,210),(391,196),(474,196),(474,244),(446,237)])
box(474,300,481,307,-2,3,OLIVE,STEEL,145)
box(474,237,481,244,-2,3,OLIVE,STEEL,145)
for y in (244,279):
    box(474,y,481,y+21,-2,4,STEEL,STEEL)
    glass((474,y),(474,y+21))
box(474,265,481,279,-2,4,STEEL,STEEL)
glass((474,265),(474,279),1.2,2.7)
glass((474,237),(474,244),1,2.6)
room([(446,307),(474,300),(474,307)],0,5,STEEL,SLATE)
glass((474,300),(474,307),1,2.6)

# West gallery with square piers, a central flight and a raised lookout.
room([(335,244),(290,252),(290,292),(335,301)],0,3,OLIVE,STEEL,138)
room([(252,224),(280,224),(290,252),(290,292),(280,321),(252,321)],0,6,OLIVE)
for y in (224,279):
    end = 265 if y == 224 else 321
    a = 238 if y == 224 else 293
    room([(196,238 if y == 224 else 307),(210,y),(238,y),(238,end),(210,end)],0,6,OLIVE)
    box(238,y,252,a,0,6,OLIVE)
    box(238,a+14,252,end,0,6,OLIVE)
    prop(9,225,a+7)
for i in range(6):
    box(245-i*7,265,252-i*7,279,(i+1)*.375,6,STEEL,STEEL,155+i*14)
room([(210,265),(210,279),(196,307),(168,293),(168,251),(196,238)],2.25,6,OLIVE,SLATE,225)
box(109,248,168,296,2.25,6,STEEL,SLATE,195)
prop(5,134,272,2.25)
room([(15,210),(43,182),(196,182),(196,210),(161,248),(109,248),
      (109,296),(161,296),(196,334),(196,362),(43,362),(15,334)],2,10,OLIVE,SAND,235,True)
glass((109,248),(109,296),3,5.7)
glass((109,248),(161,248),3,5.7)

# Crooked passage to the north computer room.
room([(446,196),(454,119),(502,98),(502,127),(483,133),(474,196)],0,3,OLIVE,SLATE,134)
for x,u,light in [(502,516,170),(516,520,245),(520,544,145)]:
    box(x,98,u,127,0,2.8,PANEL,STEEL,light)
box(544,15,724,45,0,5,PANEL,SLATE,158)
box(544,45,570,154,0,5,PANEL)
for y,v in [(45,55),(72,125),(142,154)]:
    box(570,y,615,v,0,5,PANEL)
for y in (55,125):
    for x in (578,593,608):
        prop(8,x,y-4)
        prop(8,x,y+21)
box(615,45,641,154,0,5,PANEL)
box(641,45,690,63,0,5,PANEL)
box(641,134,690,154,0,5,PANEL)
box(641,63,690,134,.5,4,BLUE,BLUE,205)
box(690,45,724,154,0,5,PANEL)
box(544,154,724,168,0,5,PANEL)
for y in (75,98,120):
    prop(8,678,y,.5)
box(544,168,654,182,-2,4,STEEL,STEEL)
glass((544,168),(654,168))
room([(724,127),(780,127),(753,176),(730,154),(724,154)],0,4,PANEL,SLATE,165)
room([(780,127),(825,148),(780,176),(753,176)],0,3,STEEL,SLATE,145)
room([(825,148),(844,196),(780,233),(780,203),(808,203),(808,196),(780,176)],0,3,OLIVE,DECK,135)

# Open yard wrapped around a shallow, irregular pool.
pool = [(512,259),(544,244),(594,244),(625,252),(645,281),(630,310),(570,319),(518,306)]
room(pool,-2.5,10,OLIVE,SLIME,220,True)
rim = [(481,210),(502,196),(544,196),(586,196),(600,204),(669,204),(676,224),
       (711,246),(780,246),(780,362),(720,385),(670,391),(662,370),(620,370),
       (613,391),(544,385),(481,362)]
room(rim[:9]+[(780,281)]+pool[4::-1]+[(481,259)],-2,10,OLIVE,SAND,235,True)
room([(481,259)]+pool[:1]+pool[:3:-1]+[(780,281)]+rim[9:],-2,10,OLIVE,SAND,235,True)
room([(544,182),(654,182),(654,204),(600,204),(586,196),(544,196)],-2,10,STEEL,SAND,225,True)
prop(5,580,282,-2.5)
box(627,370,655,391,-2,5,STEEL,STEEL,155)
for i in range(4):
    box(627,391+7*i,655,398+7*i,-1.5+i*.5,4,STEEL,STEEL,140-i*10)
room([(627,419),(655,419),(669,433),(669,460),(641,447)],0,3,STEEL,SLATE,110)
box(669,433,697,460,0,3,PANEL,SLATE,145)
room([(697,433),(752,394),(766,422),(697,460)],0,3,STEEL,SLATE,115)
room([(752,394),(766,391),(821,391),(821,419),(773,419),(766,422)],0,3,OLIVE,STEEL,145)

# Brown causeway separates two lowered pools. The narrow back route and
# yard shortcut stay open because this editor has no moving doors.
room([(780,233),(844,196),(844,210),(903,231),(864,238),(830,265),
      (895,291),(857,343),(890,355),(849,362),(821,339),(858,300),
      (793,272),(828,238)],0,7,OLIVE,DECK,160,True)
room([(780,233),(828,238),(793,272),(858,300),(821,339),(780,350)],-.5,7,OLIVE,SLIME,145,True)
room([(903,231),(922,254),(936,316),(931,334),(910,345),(890,355),
      (857,343),(895,291),(830,265),(864,238)],-.5,7,OLIVE,SLIME,155,True)
room([(780,350),(821,339),(849,362),(821,362)],0,7,OLIVE,DECK,165,True)
for y,v in [(246,281),(281,350)]:
    glass((780,y),(780,v),.8,4)
for x,y in [(809,227),(844,221),(832,354),(847,354)]:
    prop(9,x,y)
room([(903,231),(912,196),(960,196),(1009,280),(982,313),(982,345),
      (996,398),(982,419),(947,419),(947,350),(931,334),(936,316),
      (954,307),(975,279),(942,229),(933,229),(922,254)],0,3,STEEL,SLATE,115)
room([(910,345),(931,334),(947,350),(947,419),(905,433),(905,384),(912,362)],0,4,OLIVE,SLATE,140)
box(877,384,905,433,.5,4,PANEL,STEEL,195)
prop(5,890,405,.5)

# Exit antechamber with a raised central pad, side aisles and a lit recess.
box(821,362,849,440,0,3,OLIVE,DECK,120)
box(821,440,849,447,0,2.5,PANEL,STEEL,245)
room([(821,447),(849,447),(857,474),(814,474)],0,3,OLIVE,DECK,150)
room([(766,466),(794,466),(802,474),(802,523),(868,523),(868,474),
      (877,466),(905,466),(905,558),(766,558)],0,5,OLIVE,DECK,135)
box(802,474,868,516,.5,4,OLIVE,SAND,215)
box(802,516,868,523,0,4,STEEL,STEEL,155)
for x in (790,880):
    prop(0,x,490)
    prop(9,x,536)
box(821,558,850,572,0,3,PANEL,STEEL,180)
box(828,572,843,585,0,2.5,STEEL,GRATE,240)
box(814,585,857,627,0,3,PANEL,SAND,190)
prop(8,835,622)

# Computer room, yard return, side passage, antechamber and exit lock.
for a,b in [((516,98),(516,127)), ((669,433),(669,460)),
            ((821,391),(821,419)), ((821,440),(849,440)), ((828,572),(843,572))]:
    m.door(point(*a),point(*b))

m.save("E1M1Hangar")
