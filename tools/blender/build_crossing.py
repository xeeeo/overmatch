"""Original river-town kit. Blender --background --factory-startup --python-exit-code 1 --python tools/blender/build_crossing.py -- STAGING"""
import sys, random, json, hashlib
from pathlib import Path
import bpy
sys.dont_write_bytecode = True
here = Path(__file__).resolve().parent
sys.path[:0] = [str(here),str(here.parent/'art')]
import build_bulwark as tank
import omlib as om
from audit_models import inspect

stage = Path(sys.argv[sys.argv.index('--')+1]).resolve()
stage.mkdir(parents=True, exist_ok=True)


def kit(name, damage=0):
    om.reset_scene()
    rng = random.Random(2030)
    stone = om.material("Limestone",(.46,.395,.29))
    roof = om.material("Slate",(.07,.094,.115),.38,.2)
    beam = om.material("Frame",(.105,.079,.062))
    steel = om.material("Zinc",(.24,.28,.315),.36,.55)
    brick = om.material("OldBrick",(.29,.126,.072))
    dark = om.material("Soot",(.028,.029,.036))
    lamp = om.material("Lamp",(.9,.46,.11))
    bsdf = lamp.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Emission Color"].default_value = (1,.43,.083,1)
    bsdf.inputs["Emission Strength"].default_value = 2.5

    def box(mat,x,y,z,w,d,h,angle=0):
        om.box(mat.name,(w,d,h),(x,y,z),mat,bevel=0,rot=(angle,0,0))

    if name.startswith("depot"):
        box(dark,0,0,.06,3.92,3.92,.12)
        for i in range(6):
            x = -1.55+i*.54
            broken = damage==2 or damage==1 and i<3
            height = rng.uniform(.3,1.1) if broken else 1.6
            for side in [-1,1]:
                box(brick if not broken else dark,x,side*1.31,height/2,.54,.16,height)
                box(steel,x-.24,side*1.4,height/2,.055,.08,height)
                if not broken:
                    box(lamp if i%3 else dark,x,side*1.41,1.18,.32,.04,.28)
                    box(roof,x,side*.71,1.75,.54,1.56,.09,-side*15)
                    box(steel,x-.25,side*.71,1.81,.028,1.54,.03,-side*15)
                else:
                    box(roof,x,side*.56,.29,.48,1.34,.09,rng.randrange(-28,28))
            if not broken:
                box(om.team(),x,0,2,.53,.32,.11)
        for x in [-1.82,1.43]:
            if damage and x<0 or damage==2: continue
            box(brick,x,0,.83,.09,2.72,1.61)
            box(steel,x-.06,0,.71,.06,1.82,1.3)
            for k in range(7): box(roof,x-.1,0,.21+k*.15,.04,1.82,.024)
            box(om.team(),x-.09,0,1.49,.06,2.4,.2)
        if damage<2:
            for z in [.32,1.13,2]:
                om.cylinder("Band",.256,.09,(1.69,1.53,z),steel,bevel=0)
            om.cylinder("Stack",.229,2.61,(1.69,1.53,1.32),brick,bevel=0)
        if damage:
            for i in range(38):
                box(rng.choice([brick,dark,steel]),rng.uniform(-1.65,-.45 if damage==1 else 1.65),
                    rng.uniform(-1.63,1.63),rng.uniform(.14,.39),.31,.22,.21,rng.randint(-55,55))
    else:
        large = name=="block"
        floors = 3 if large else 2
        w = 3.32 if large else 2.34
        h = floors*.77
        box(stone,0,0,h/2,w,1.92,h)
        for side in [-1,1]:
            box(roof,0,.55*side,h+.33,w+.28,1.32,.11,-side*32)
            for i in range(6):
                box(steel,0,(.12+i*.18)*side,h+.66-i*.113,w+.29,.042,.03)
            for j in range(floors):
                box(beam,0,side*.98,.12+j*.77,w,.065,.091)
                for i in range(floors+1):
                    x = (i-floors/2)*.79
                    z = .47+j*.77
                    box(beam,x,side*.98,z,.42,.09,.53)
                    box(lamp if (i+j)%3 else roof,x,side*1.031,z,.29,.015,.39)
                    box(beam,x,side*1.045,z,.025,.018,.4)
                    box(stone,x,side*1.04,z-.24,.5,.14,.061)
            for k in range(8):
                box(stone,side*(w/2-.07),0,h+.04+k*.074,.14,1.9-k*.232,.08)
            for j in range(floors):
                box(beam,side*w/2,0,j*.77+.48,.05,.42,.55)
                box(lamp,side*(w/2+.031),0,j*.77+.48,.02,.29,.4)
        box(brick,w*.31,.26,h+.47,.29,.34,1.15)
        box(roof,w*.31,.26,h+1.02,.36,.41,.12)
        box(beam,0,-1.04,.38,.44,.1,.76)
        box(roof,0,-1.18,.88,.69,.43,.065,14)
    tank.join_at_origin("Shell",om.parts_since(set()),(0,0,0))
    om.export_glb(str(stage/(name+'.glb')))


tank.build(str(stage/'bulwark.glb'),crossing=True)
assert all(bpy.data.objects.get(n) for n in ['Turret','Recoil','Tracks'])
for i,name in enumerate(['depot','depot_hit','depot_ruin']): kit(name,i)
for name in ['house','block']: kit(name)
models = {p.name:inspect(p) for p in stage.glob('*.glb')}
assert "TeamColour" in models['bulwark.glb']['materials']
assert 'Turret' in models['bulwark.glb']['articulation']
assert models['bulwark.glb']['bounds_max'][0]>1.5
assets = here.parents[1]/'game/assets/models'
assert any(n.startswith('Rotor') for n in inspect(assets/'coalition/kestrel.glb')['articulation'])
sources = {n:hashlib.sha256((here/n).read_bytes()).hexdigest() for n in ['build_crossing.py','build_bulwark.py','omlib.py']}
(stage/'audit.json').write_text(json.dumps(dict(models=models,sources=sources),indent=2))
