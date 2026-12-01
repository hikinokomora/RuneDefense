"""Original low-poly tabletop miniatures. Blender 5.2; one palette material per model."""
import bpy, bmesh, math, json
from pathlib import Path
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'Assets/_Project/Art/Models/Miniatures'
PREVIEW = ROOT / 'docs/art'
OUT.mkdir(parents=True, exist_ok=True)
PREVIEW.mkdir(parents=True, exist_ok=True)
print('BLENDER', bpy.app.version_string)
bpy.ops.object.select_all(action='SELECT')
bpy.ops.object.delete(use_global=False)

# Shared palette: dark outline, stone, ivory, gold, leather, wood, foliage, skin,
# cyan rune, ice, orange flame, red, violet robe, lilac, iron, midnight cloth.
HEX = ['17252D','52626B','E5D6B0','C89A45','71452F','382D29','367450','91AD63',
       '69E7E4','B7EEF3','FFAC42','B85138','62547F','B6A3D6','A3AFAD','273F4D']
def rgba(h):
    return tuple(int(h[i:i+2],16)/255 for i in (0,2,4))+(1,)
atlas=bpy.data.images.new('RunePalette',width=128,height=8,alpha=True)
pixels=[]
for y in range(8):
    for x in range(128): pixels.extend(rgba(HEX[x//8]))
atlas.pixels=pixels
atlas.filepath_raw=str(OUT/'RunePalette.png'); atlas.file_format='PNG'; atlas.save()
mat=bpy.data.materials.new('RunePalette'); mat.use_nodes=True
bsdf=next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
bsdf.inputs['Roughness'].default_value=.78
tex=mat.node_tree.nodes.new('ShaderNodeTexImage'); tex.image=atlas; tex.interpolation='Closest'
mat.node_tree.links.new(tex.outputs['Color'],bsdf.inputs['Base Color'])
parts=[]

def finish(o,name,pal):
    o.name=name
    bpy.context.view_layer.objects.active=o
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    uv=o.data.uv_layers.new(name='UVMap') if not o.data.uv_layers else o.data.uv_layers.active
    for loop in uv.data: loop.uv=((pal+.5)/16,.5)
    o.data.materials.clear(); o.data.materials.append(mat)
    for f in o.data.polygons: f.use_smooth=False
    parts.append(o)
    return o

def box(name,pos,size,pal,rot=(0,0,0),bevel=.06):
    bpy.ops.mesh.primitive_cube_add(size=1,location=pos,rotation=rot)
    o=bpy.context.object; o.scale=size
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    if bevel:
        bm=bmesh.new(); bm.from_mesh(o.data)
        bmesh.ops.bevel(bm,geom=list(bm.edges),offset=min(size)*bevel,segments=1,affect='EDGES')
        bm.to_mesh(o.data); bm.free()
    return finish(o,name,pal)

def ico(name,pos,size,pal,sub=1):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=sub,radius=1,location=pos)
    o=bpy.context.object; o.scale=size
    return finish(o,name,pal)

def rod(name,a,b,r,pal,r2=None,n=6):
    a,b=Vector(a),Vector(b); d=b-a
    bpy.ops.mesh.primitive_cone_add(vertices=n,radius1=r,radius2=r if r2 is None else r2,depth=d.length,location=(a+b)/2)
    o=bpy.context.object; o.rotation_euler=d.to_track_quat('Z','Y').to_euler()
    return finish(o,name,pal)

def rings(name,sections,pal,n=8,phase=math.pi/8):
    vs=[]
    for z,rx,ry,cx,cy in sections:
        vs.extend((cx+rx*math.cos(phase+i*math.tau/n),cy+ry*math.sin(phase+i*math.tau/n),z) for i in range(n))
    faces=[tuple(reversed(range(n)))]
    for j in range(len(sections)-1):
        for i in range(n): faces.append((j*n+i,j*n+(i+1)%n,(j+1)*n+(i+1)%n,(j+1)*n+i))
    faces.append(tuple((len(sections)-1)*n+i for i in range(n)))
    mesh=bpy.data.meshes.new(name); mesh.from_pydata(vs,[],faces); mesh.update()
    o=bpy.data.objects.new(name,mesh); bpy.context.collection.objects.link(o)
    return finish(o,name,pal)

def base(pal=1):
    rod('Hexagonal_plinth',(0,0,.015),(0,0,.055),.30,0,n=8)
    rod('Plinth_rim',(0,0,.055),(0,0,.075),.28,pal,n=8)

def eyes(z,width=.11,depth=-.16,pal=2):
    for s in (-1,1): box('Eye',(s*width,depth,z),(.065,.024,.035),pal,bevel=0)

def boots(width=.13):
    for s in (-1,1):
        box('Boot',(s*width,-.025,.15),(.16,.25,.16),5)
        box('Shin',(s*width,0,.29),(.12,.14,.22),4)

def archer():
    base(6); boots(.10)
    rings('Tunic',[(.28,.20,.14,0,0),(.51,.15,.12,0,0),(.63,.22,.15,0,0)],6)
    rings('Cloak',[(.25,.25,.10,0,.12),(.63,.22,.08,0,.09)],15,n=6)
    box('Belt',(0,-.01,.40),(.36,.27,.055),4)
    box('Buckle',(0,-.154,.40),(.07,.035,.06),3)
    ico('Hood',(0,0,.78),(.22,.18,.24),6)
    box('Face_shadow',(0,-.152,.78),(.25,.04,.20),0)
    box('Face',(0,-.177,.76),(.17,.04,.14),2)
    eyes(.795,.055,-.204,0)
    rod('Hood_peak',(0,.03,.89),(.06,.08,1.04),.13,6,r2=0)
    rod('Left_sleeve',(-.18,0,.58),(-.28,-.16,.58),.09,6)
    rod('Right_sleeve',(.18,0,.58),(.27,-.16,.62),.09,6)
    ico('Hand',(-.28,-.18,.58),(.065,.06,.065),2)
    ico('Hand',(.28,-.18,.62),(.065,.06,.065),2)
    bow=[(-.31,-.19,.28),(-.39,-.20,.40),(-.43,-.20,.60),(-.38,-.20,.80),(-.28,-.19,.92)]
    for i in range(len(bow)-1): rod('Recurve_bow',bow[i],bow[i+1],.025,3)
    rod('Bowstring',bow[0],bow[-1],.007,2,n=4)
    rod('Arrow',(-.40,-.23,.60),(.33,-.23,.60),.009,2,n=4)
    rod('Quiver',(.10,.15,.39),(.17,.19,.77),.07,4)
    for x in (.12,.17,.22): rod('Spare_arrow',(x,.19,.70),(x,.19,.94),.009,3,n=4)

def frost():
    base(9)
    rings('Floating_robe',[(.20,.17,.14,0,0),(.40,.10,.10,0,0),(.59,.19,.13,0,0)],15,n=6)
    for s in (-1,1):
        rod('Arm',(s*.16,0,.56),(s*.31,-.05,.66),.075,9,r2=.03)
        rod('Ice_shard',(s*.22,.04,.15),(s*.32,.05,.44),.08,9,r2=0,n=4)
    ico('Spirit_heart',(0,-.04,.58),(.09,.08,.11),8)
    rings('Crown_hood',[(.67,.17,.13,0,0),(.88,.20,.14,0,0),(.98,.03,.025,0,.035)],9,n=6)
    box('Hood_void',(0,-.131,.79),(.23,.02,.17),15)
    eyes(.80,.06,-.15,8)
    for s in (-1,0,1): rod('Crown_crystal',(s*.14,0,.88),(s*.19,.015,1.16-abs(s)*.10),.055,8,r2=0,n=4)
    rod('Staff',(.30,-.05,.13),(.30,-.05,.90),.018,14)
    ico('Staff_crystal',(.30,-.05,.98),(.075,.065,.13),8)

def fire():
    base(3)
    rings('Carved_totem',[(.07,.19,.17,0,0),(.28,.17,.15,0,0),(.56,.14,.13,0,0),(.65,.20,.17,0,0)],4,n=6)
    for z in (.18,.48): rod('Iron_band',(0,0,z),(0,0,z+.045),.19,3,n=6)
    box('Carved_mask',(0,-.15,.37),(.26,.07,.25),5)
    eyes(.41,.075,-.196,10)
    box('Mouth',(0,-.195,.31),(.12,.025,.055),10,bevel=0)
    rings('Brazier',[(.62,.12,.12,0,0),(.70,.28,.28,0,0),(.74,.29,.29,0,0)],3,n=8)
    rod('Coal',(0,0,.74),(0,0,.76),.24,11,n=8)
    rings('Flame',[(.76,.14,.13,0,0),(.89,.17,.10,.025,0),(1.02,.075,.06,-.015,0),(1.20,0,0,.065,0)],10,n=5)
    for s in (-1,1): rod('Licking_flame',(s*.14,0,.75),(s*.22,.015,1.01),.09,11,r2=0,n=5)
    ico('Flame_core',(0,-.07,.89),(.08,.06,.16),2)

def golem():
    base(1)
    for s in (-1,1):
        box('Foot',(s*.15,-.035,.16),(.24,.31,.17),1,bevel=.14)
        box('Leg',(s*.14,0,.32),(.19,.21,.22),14,bevel=.12)
    box('Torso',(0,0,.57),(.48,.30,.36),1,bevel=.16)
    box('Chest_plate',(0,-.17,.59),(.30,.06,.24),14,bevel=.12)
    ico('Heart_rune',(0,-.211,.61),(.065,.025,.09),8)
    box('Head',(0,-.01,.86),(.29,.25,.23),1,bevel=.14)
    box('Brow',(0,-.15,.90),(.32,.06,.065),14)
    eyes(.86,.08,-.151,8)
    for s in (-1,1):
        box('Shoulder',(s*.31,0,.70),(.23,.29,.22),14,rot=(0,s*.15,0),bevel=.16)
        box('Arm',(s*.35,-.015,.48),(.17,.20,.25),1,rot=(0,-s*.13,0),bevel=.1)
        box('Fist',(s*.36,-.07,.29),(.25,.30,.24),14,bevel=.13)
        box('Arm_rune',(s*.36,-.227,.31),(.025,.012,.11),8,bevel=0)

def goblin():
    base(7); boots(.105)
    rings('Leather_vest',[(.29,.17,.13,0,0),(.51,.22,.15,0,0),(.59,.16,.12,0,0)],4,n=6)
    ico('Head',(0,-.01,.76),(.24,.17,.21),7)
    for s in (-1,1):
        rod('Pointed_ear',(s*.17,0,.78),(s*.40,.04,.87),.09,7,r2=0,n=4)
        rod('Arm',(s*.19,0,.53),(s*.29,-.11,.35),.065,7)
        ico('Hand',(s*.29,-.11,.34),(.065,.06,.075),7)
    ico('Long_nose',(0,-.21,.75),(.07,.11,.06),7)
    eyes(.81,.105,-.16,2)
    eyes(.81,.105,-.176,0)
    box('Mouth',(0,-.16,.67),(.15,.025,.035),0,bevel=0)
    for x in (-.05,.05): rod('Tooth',(x,-.18,.65),(x,-.18,.70),.02,2,r2=0,n=3)
    rod('Dagger_handle',(.29,-.12,.27),(.29,-.12,.43),.028,5)
    rod('Dagger_blade',(.29,-.12,.43),(.34,-.12,.72),.045,14,r2=0,n=4)
    box('Belt',(0,-.01,.36),(.34,.25,.045),5)

def orc():
    base(11); boots(.14)
    box('Armoured_body',(0,0,.51),(.46,.30,.38),1,bevel=.10)
    box('Red_sash',(0,-.168,.51),(.12,.035,.36),11,rot=(0,.2,0))
    ico('Head',(0,-.015,.80),(.22,.18,.20),7)
    box('Jaw',(0,-.11,.70),(.28,.18,.13),7,bevel=.1)
    eyes(.83,.09,-.18,0)
    for s in (-1,1):
        rod('Tusk',(s*.12,-.20,.69),(s*.13,-.23,.81),.035,2,r2=0,n=5)
        ico('Shoulder',(s*.28,0,.65),(.17,.19,.13),14)
        rod('Arm',(s*.27,0,.59),(s*.34,-.07,.33),.09,7)
    box('Shield',(-.34,-.18,.40),(.24,.06,.37),5,bevel=.15)
    box('Shield_iron',(-.34,-.218,.40),(.05,.02,.32),14)
    ico('Boss',(-.34,-.25,.40),(.06,.04,.06),3)
    rod('Axe_shaft',(.36,-.08,.15),(.36,-.08,.98),.025,4)
    box('Axe_head',(.46,-.08,.86),(.25,.08,.20),14,rot=(0,.2,0),bevel=.14)
    box('Axe_edge',(.59,-.08,.86),(.045,.09,.23),2,rot=(0,.2,0))

def wraith():
    base(12)
    rings('Ragged_cloak',[(.10,.23,.16,0,0),(.34,.16,.12,0,0),(.59,.13,.11,0,0),(.70,.23,.15,0,0)],12,n=7)
    for s in (-1,1):
        rod('Sleeve',(s*.18,0,.66),(s*.34,-.09,.51),.10,12,r2=.055)
        for j in range(3): rod('Spectral_finger',(s*.34,-.09,.51),(s*(.35+j*.025),-.19,.40+j*.02),.012,9,r2=.005,n=4)
    ico('Hood',(0,0,.85),(.22,.18,.25),12)
    box('Empty_face',(0,-.165,.85),(.26,.024,.22),0)
    eyes(.88,.065,-.184,8)
    rod('Hood_peak',(0,.04,1.00),(.07,.09,1.17),.13,12,r2=0,n=5)
    ico('Soul',(0,-.12,.55),(.06,.04,.09),8)
    for s in (-1,0,1): rod('Torn_hem',(s*.14,.01,.28),(s*.19,-.02,.08),.055,13,r2=.015,n=4)

def troll():
    base(4)
    for s in (-1,1):
        box('Foot',(s*.17,-.04,.14),(.24,.32,.16),4,bevel=.15)
        rod('Leg',(s*.16,0,.18),(s*.14,0,.39),.12,4)
    ico('Hunched_body',(0,.03,.58),(.34,.23,.32),4)
    ico('Back_rock',(0,.15,.78),(.32,.20,.22),1)
    ico('Head',(0,-.13,.85),(.23,.21,.22),4)
    box('Heavy_jaw',(0,-.25,.74),(.30,.19,.14),4,bevel=.12)
    box('Brow',(0,-.32,.91),(.35,.07,.07),1)
    eyes(.86,.09,-.33,10)
    for s in (-1,1):
        rod('Tusk',(s*.14,-.32,.73),(s*.16,-.37,.88),.05,2,r2=0,n=5)
        rod('Huge_arm',(s*.29,0,.66),(s*.43,-.10,.34),.14,4)
        ico('Knuckle',(s*.43,-.10,.31),(.15,.13,.14),1)
        rod('Horn',(s*.16,0,.96),(s*.30,.06,1.15),.08,2,r2=0,n=5)
    rod('Club_handle',(.43,-.10,.25),(.50,-.10,.90),.045,5)
    box('Stone_club',(.51,-.10,.90),(.23,.22,.30),1,rot=(0,-.12,0),bevel=.18)
    for z in (.80,.98): box('Club_band',(.51,-.10,z),(.25,.24,.04),3)

def crystal():
    base(3)
    rings('Pedestal',[(.07,.22,.22,0,0),(.20,.18,.18,0,0),(.25,.24,.24,0,0)],1,n=8)
    for s in (-1,1):
        rod('Gold_prong',(s*.18,0,.18),(s*.17,0,.42),.035,3,r2=.012,n=5)
    rings('Heart_crystal',[(.25,.02,.02,0,0),(.43,.17,.14,0,0),(.86,.14,.12,0,0),(1.12,0,0,.035,0)],8,n=6)
    for s in (-1,1): rings('Shard',[(.16,.035,.035,s*.21,.06),(.40,.07,.06,s*.22,.06),(.62,0,0,s*.27,.06)],9,n=5)

def portal():
    box('Threshold',(0,0,.06),(.83,.30,.12),1,bevel=.12)
    for s in (-1,1):
        for z in (.22,.43,.64): box('Pillar',(s*.30,0,z),(.20,.23,.19),1,rot=(0,s*.02,0),bevel=.12)
        box('Capital',(s*.28,0,.78),(.24,.26,.17),14,rot=(0,s*.28,0),bevel=.12)
        ico('Rune',(s*.30,-.125,.45),(.045,.012,.08),13)
    box('Keystone',(0,0,.88),(.37,.26,.22),1,bevel=.12)
    ico('Portal_rune',(0,-.15,.89),(.06,.018,.085),13)
    box('Magic',(0,.04,.43),(.40,.018,.65),12,bevel=0)
    for z in (.23,.39,.55,.70): box('Magic_cut',(0,.025,z),(.31,.005,.016),13,rot=(0,.3,0),bevel=0)

def spearman():
    base(11); boots(.11)
    rings('Red_tunic',[(.27,.19,.14,0,0),(.50,.16,.12,0,0),(.62,.21,.15,0,0)],11)
    box('Chest_plate',(0,-.10,.52),(.30,.10,.22),14,bevel=.12)
    box('Belt',(0,-.01,.38),(.35,.27,.05),4)
    ico('Head',(0,-.01,.76),(.17,.15,.17),7)
    rings('Helmet',[(.78,.19,.17,0,0),(.90,.17,.15,0,0),(.98,.04,.04,0,0)],14,n=8)
    box('Nose_guard',(0,-.18,.78),(.035,.03,.13),14,bevel=0)
    eyes(.79,.065,-.15,0)
    rod('Plume',(0,.0,.97),(0,.06,1.08),.03,11,r2=.01,n=4)
    for s in (-1,1): rod('Arm',(s*.18,0,.56),(s*.27,-.12,.44),.075,11)
    ico('Hand',(.27,-.13,.44),(.06,.055,.06),7)
    bpy.ops.mesh.primitive_cylinder_add(vertices=8,radius=.21,depth=.05,location=(-.30,-.13,.47),rotation=(math.pi/2,0,0))
    finish(bpy.context.object,'Round_shield',5)
    ico('Shield_boss',(-.30,-.17,.47),(.06,.03,.06),3)
    rod('Spear_shaft',(.28,-.13,.12),(.30,-.22,1.10),.022,5)
    rod('Spear_head',(.30,-.22,1.10),(.305,-.235,1.24),.05,14,r2=0,n=4)

def crossbowman():
    base(15); boots(.11)
    rings('Gambeson',[(.27,.20,.15,0,0),(.52,.17,.13,0,0),(.63,.22,.16,0,0)],15)
    box('Leather_vest',(0,-.03,.50),(.34,.24,.24),4,bevel=.12)
    box('Belt',(0,-.01,.38),(.36,.27,.05),4)
    ico('Head',(0,-.01,.76),(.17,.15,.17),7)
    eyes(.78,.065,-.15,0)
    bpy.ops.mesh.primitive_cylinder_add(vertices=8,radius=.27,depth=.03,location=(0,0,.86))
    finish(bpy.context.object,'Hat_brim',14)
    rings('Kettle_hat',[(.86,.17,.16,0,0),(.98,.15,.14,0,0),(1.03,.06,.06,0,0)],14,n=8)
    for s in (-1,1): rod('Arm',(s*.18,0,.56),(s*.10,-.24,.55),.075,15)
    rod('Stock',(0,-.06,.55),(0,-.44,.57),.04,5,n=6)
    rod('Prod_left',(0,-.42,.57),(-.27,-.37,.58),.025,14,n=5)
    rod('Prod_right',(0,-.42,.57),(.27,-.37,.58),.025,14,n=5)
    rod('String',(-.27,-.37,.58),(.27,-.37,.58),.007,2,n=4)
    rod('Bolt',(0,-.22,.60),(0,-.50,.60),.012,3,n=4)
    rod('Bolt_case',(.16,.16,.36),(.18,.18,.62),.07,4)

def catapult():
    for s in (-1,1):
        box('Side_beam',(s*.24,0,.20),(.08,.82,.08),5,bevel=.15)
        rod('Upright',(s*.24,.05,.20),(s*.24,.05,.62),.045,5,n=6)
        for y in (-.30,.30):
            bpy.ops.mesh.primitive_cylinder_add(vertices=8,radius=.13,depth=.06,location=(s*.32,y,.13),rotation=(0,math.pi/2,0))
            finish(bpy.context.object,'Wheel',4)
            ico('Hub',(s*.36,y,.13),(.04,.04,.04),14)
    box('Cross_beam',(0,-.33,.22),(.56,.08,.07),5)
    box('Back_beam',(0,.33,.22),(.56,.08,.07),5)
    rod('Axle',(-.26,.05,.55),(.26,.05,.55),.04,14,n=6)
    rod('Throwing_arm',(0,.30,.30),(0,-.38,.92),.045,4,n=6)
    rings('Bucket',[(.88,.07,.07,0,-.40),(.97,.13,.13,0,-.42),(1.00,.13,.13,0,-.42)],5,n=8)
    ico('Stone_ball',(0,-.42,1.06),(.11,.11,.11),1)
    box('Counterweight',(0,.33,.36),(.24,.16,.18),14,bevel=.14)
    box('Rune_plate',(0,-.38,.22),(.12,.02,.06),8,bevel=0)

def mage():
    base(12)
    rings('Robe',[(.08,.24,.20,0,0),(.40,.17,.14,0,0),(.62,.20,.16,0,0)],12,n=8)
    rings('Robe_trim',[(.08,.245,.205,0,0),(.13,.245,.205,0,0)],3,n=8)
    box('Belt',(0,-.01,.42),(.34,.26,.05),3)
    ico('Head',(0,-.01,.74),(.15,.14,.15),7)
    eyes(.77,.06,-.14,0)
    rings('Beard',[(.72,.11,.06,0,-.10),(.60,.08,.05,0,-.13),(.48,0,0,0,-.12)],2,n=6)
    bpy.ops.mesh.primitive_cylinder_add(vertices=8,radius=.27,depth=.03,location=(0,0,.86))
    finish(bpy.context.object,'Hat_brim',12)
    rings('Wizard_hat',[(.86,.17,.17,0,0),(1.02,.11,.11,0,.03),(1.18,.05,.05,.04,.06),(1.30,0,0,.09,.08)],12,n=6)
    ico('Hat_star',(0,-.16,.94),(.04,.015,.04),3)
    for s in (-1,1): rod('Sleeve',(s*.17,0,.60),(s*.28,-.10,.48),.085,12,r2=.06)
    ico('Hand',(.28,-.12,.47),(.055,.05,.055),7)
    rod('Staff',(.30,-.12,.10),(.31,-.13,1.02),.02,5)
    rod('Staff_claw',(.31,-.13,1.00),(.31,-.13,1.08),.05,3,r2=.07,n=5)
    ico('Fire_orb',(.31,-.13,1.12),(.075,.075,.075),10,sub=2)
    ico('Spell_glow',(-.28,-.12,.50),(.05,.05,.05),10)

def bat():
    # Flying enemy: body hangs at the origin height; wings spread to the sides, head toward -Y.
    ico('Body',(0,0,.50),(.13,.15,.14),15)
    ico('Head',(0,-.15,.58),(.10,.09,.09),15)
    for s in (-1,1):
        rod('Ear',(s*.05,-.15,.64),(s*.08,-.13,.76),.035,15,r2=0,n=4)
        ico('Eye',(s*.04,-.23,.60),(.025,.015,.02),11)
        rod('Fang',(s*.02,-.22,.52),(s*.02,-.23,.47),.012,2,r2=0,n=4)
        rod('Wing_arm',(s*.10,0,.55),(s*.55,.02,.62),.025,15)
        verts=[(s*.10,0,.55),(s*.55,.02,.62),(s*.62,.14,.45),(s*.42,.18,.40),(s*.25,.15,.44),(s*.12,.10,.48)]
        faces=[(0,i,i+1) for i in range(1,len(verts)-1)]
        faces+=[tuple(reversed(f)) for f in faces]
        mesh=bpy.data.meshes.new('Wing'); mesh.from_pydata(verts,[],faces); mesh.update()
        o=bpy.data.objects.new('Wing',mesh); bpy.context.collection.objects.link(o); finish(o,'Wing',12)
        rod('Foot',(s*.04,.06,.40),(s*.05,.08,.32),.02,0,r2=.01,n=4)

def shieldbearer():
    base(1); boots(.12)
    rings('Mail',[(.27,.21,.16,0,0),(.52,.18,.14,0,0),(.64,.23,.17,0,0)],14)
    ico('Head',(0,-.01,.77),(.16,.15,.16),7)
    rings('Great_helm',[(.70,.18,.17,0,0),(.86,.18,.17,0,0),(.98,.12,.11,0,0)],14,n=8)
    box('Visor',(0,-.17,.80),(.20,.03,.04),0,bevel=0)
    for s in (-1,1): rod('Arm',(s*.18,0,.56),(s*.20,-.18,.48),.08,14)
    # Tower shield in front: wooden boards with an iron rim and a painted rune.
    box('Tower_shield',(0,-.30,.52),(.50,.06,.78),5,bevel=.08)
    box('Shield_rim',(0,-.335,.52),(.54,.02,.82),14,bevel=0)
    box('Shield_face',(0,-.345,.52),(.44,.012,.72),11,bevel=0)
    ico('Shield_rune',(0,-.355,.56),(.07,.015,.10),3)
    rod('Mace',(.24,-.10,.40),(.30,.02,.86),.03,5)
    ico('Mace_head',(.30,.02,.88),(.08,.08,.08),14)

def dragon():
    # Body lies along Y, head toward -Y (the models' front); wings are a separate model (DragonWing).
    ico('Body',(0,0,.36),(.22,.42,.2),11)
    ico('Belly',(0,-.03,.27),(.16,.34,.12),3)
    ico('Chest',(0,-.32,.42),(.18,.2,.18),11)
    rod('Neck',(0,-.40,.46),(0,-.62,.66),.09,11,r2=.07)
    ico('Head',(0,-.72,.70),(.11,.16,.10),11)
    box('Snout',(0,-.88,.68),(.13,.16,.08),11,bevel=.2)
    box('Jaw',(0,-.86,.61),(.11,.14,.04),0)
    for s in (-1,1):
        rod('Horn',(s*.06,-.66,.78),(s*.12,-.52,.93),.03,2,r2=0,n=5)
        ico('Eye',(s*.075,-.82,.735),(.026,.02,.02),10)
        rod('Front_leg',(s*.15,-.26,.30),(s*.17,-.36,.13),.05,11)
        rod('Back_leg',(s*.16,.20,.28),(s*.20,.28,.11),.06,11)
        ico('Claw',(s*.17,-.38,.11),(.05,.06,.03),2)
        ico('Claw',(s*.20,.30,.09),(.05,.06,.03),2)
    rod('Tail_1',(0,.38,.35),(0,.66,.30),.12,11,r2=.08)
    rod('Tail_2',(0,.66,.30),(0,.93,.32),.08,11,r2=.045)
    rod('Tail_3',(0,.93,.32),(0,1.16,.40),.045,11,r2=.015)
    box('Tail_blade',(0,1.19,.42),(.02,.12,.09),3,rot=(.5,0,0),bevel=0)
    for y in (-.28,-.08,.12,.32,.52): rod('Spike',(0,y,.52),(0,y+.07,.65),.04,3,r2=0,n=4)

def dragon_wing():
    # Right wing, shoulder at the origin, spread along +X; membrane drawn on both sides.
    elbow=(.45,-.05,.12)
    tips=[(.86,.05,.18),(.76,.36,.08),(.55,.52,.02),(.28,.46,0)]
    rod('Arm_bone',(0,0,0),elbow,.035,11)
    ico('Wing_claw',(.45,-.07,.13),(.03,.03,.03),2)
    for t in tips: rod('Finger',elbow,t,.014,11,r2=.006)
    outline=[(0,0,0),elbow]+tips+[(.04,.24,0)]
    faces=[(0,i,i+1) for i in range(1,len(outline)-1)]
    faces+= [tuple(reversed(f)) for f in faces]
    mesh=bpy.data.meshes.new('Membrane'); mesh.from_pydata(outline,[],faces); mesh.update()
    o=bpy.data.objects.new('Membrane',mesh); bpy.context.collection.objects.link(o)
    finish(o,'Membrane',4)

BUILDERS=[('Archer',archer,.067),('FrostSpirit',frost,.073),('FireTotem',fire,.075),('StoneGolem',golem,.078),
          ('Goblin',goblin,.052),('Orc',orc,.067),('Wraith',wraith,.069),('Troll',troll,.095),('Crystal',crystal,.095),('Portal',portal,.10),
          ('Spearman',spearman,.072),('Crossbowman',crossbowman,.068),('Catapult',catapult,.066),('Mage',mage,.08),
          ('Dragon',dragon,.05),('DragonWing',dragon_wing,.12,'span'),
          ('Bat',bat,.03),('ShieldBearer',shieldbearer,.07)]
models=[]; report=[]
for entry in BUILDERS:
    name,builder,height=entry[:3]; mode=entry[3] if len(entry)>3 else 'height'
    parts=[]; builder()
    bpy.ops.object.select_all(action='DESELECT')
    for p in parts: p.select_set(True)
    bpy.context.view_layer.objects.active=parts[0]
    bpy.ops.object.join(); obj=bpy.context.object; obj.name=name
    bpy.context.scene.cursor.location=(0,0,0)
    bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
    if mode=='span':
        # Wing: keep the shoulder pivot, size by the spread along X.
        low=min((obj.matrix_world @ Vector(v)).x for v in obj.bound_box)
        high=max((obj.matrix_world @ Vector(v)).x for v in obj.bound_box)
    else:
        low=min((obj.matrix_world @ Vector(v)).z for v in obj.bound_box)
        high=max((obj.matrix_world @ Vector(v)).z for v in obj.bound_box)
        for v in obj.data.vertices: v.co.z-=low
    factor=height/(high-low); obj.scale=(factor,)*3
    bpy.ops.object.transform_apply(location=False,rotation=True,scale=True)
    bm=bmesh.new(); bm.from_mesh(obj.data)
    bmesh.ops.triangulate(bm,faces=list(bm.faces)); bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bm.to_mesh(obj.data); bm.free()
    bpy.ops.export_scene.fbx(filepath=str(OUT/(name+'.fbx')),use_selection=True,object_types={'MESH'},
        global_scale=1.0,apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',
        use_mesh_modifiers=True,bake_anim=False,mesh_smooth_type='FACE',path_mode='AUTO')
    report.append(dict(name=name,triangles=len(obj.data.polygons),vertices=len(obj.data.vertices),
        height_m=height,materials=len(obj.data.materials),source='Original procedural Blender authoring',
        rig=False,license='Project-owned original geometry',status='Pending Unity validation'))
    models.append(obj)

# Contact sheet: five figures in each row, front faces aimed toward the camera.
for i,obj in enumerate(models): obj.location=((i%5-2)*.095,(i//5)*.14,0)
bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.002))
floor=bpy.context.object
floor_mat=bpy.data.materials.new('Studio'); floor_mat.diffuse_color=(.035,.055,.067,1)
floor.data.materials.append(floor_mat)
sc=bpy.context.scene; sc.render.engine='BLENDER_EEVEE'
sc.world.color=(.25,.25,.25)
bpy.ops.object.camera_add(location=(.21,-.55,.48)); cam=bpy.context.object
target=Vector((0,.14,.035)); cam.rotation_euler=(target-cam.location).to_track_quat('-Z','Y').to_euler()
cam.data.type='ORTHO'; cam.data.ortho_scale=.78; sc.camera=cam
for pos,power,size in [((-.2,-.25,.5),18,.3),((.3,.2,.4),24,.25)]:
    bpy.ops.object.light_add(type='AREA',location=pos); light=bpy.context.object
    light.data.energy=power; light.data.shape='DISK'; light.data.size=size
    light.rotation_euler=(target-light.location).to_track_quat('-Z','Y').to_euler()
sc.render.resolution_x=1600; sc.render.resolution_y=1000; sc.render.resolution_percentage=100
sc.render.image_settings.file_format='PNG'; sc.render.filepath=str(PREVIEW/'miniatures-v2.png')
bpy.ops.wm.save_as_mainfile(filepath=str(PREVIEW/'miniatures-v2.blend'))
bpy.ops.render.render(write_still=True)
(OUT/'manifest.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
print('ASSETS_COMPLETE',json.dumps(report))
