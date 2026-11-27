import bpy, sys, math, mathutils, json
glb, outp, mode = sys.argv[-3], sys.argv[-2], sys.argv[-1]   # mode: calme | crise
MOM = "nuit" if mode in ("calme","nuit") else mode
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=glb)
sc=bpy.context.scene
def g2b(p): return mathutils.Vector((p[0],-p[2],p[1]))
# lissage + petit biseau pour accrocher la lumiere
for o in [o for o in sc.objects if o.type=='MESH']:
    for poly in o.data.polygons: poly.use_smooth=False
# materiaux : intensite d'emission + variation de surface
for m in bpy.data.materials:
    if not m.use_nodes: continue
    nt=m.node_tree; b=next((n for n in nt.nodes if n.type=='BSDF_PRINCIPLED'),None)
    if b is None: continue
    em=b.inputs.get('Emission Strength')
    lit = m.name.startswith(("Vapeur","Tour","Voyant_Vert","Voyant_Orange","Voyant_Rouge","Tuile_Ambre","Tuile_Rouge","Tuile_Verte","Ecran","Neon","Fenetres","Ciel"))
    if not lit and em is not None: em.default_value=0.0
    if lit:
        if mode=="crise" and m.name.startswith(("Voyant_Vert","Tuile_Verte","Neon")): em.default_value=0.4
        else: em.default_value=(1.2 if m.name.startswith("Ecran") else 2.2) if not m.name.startswith(("Neon","Ciel","Fenetres")) else (3.0 if m.name.startswith("Neon") else (1.0 if m.name.startswith(("Ciel","Fenetres")) else 1.0))
    if m.name.startswith(("Bureau","Mur","Sol","Armoire","Plafond")):
        tex=nt.nodes.new('ShaderNodeTexNoise'); tex.inputs['Scale'].default_value=60; tex.inputs['Detail'].default_value=8
        ramp=nt.nodes.new('ShaderNodeMapRange'); ramp.inputs['To Min'].default_value=0.45; ramp.inputs['To Max'].default_value=0.8
        nt.links.new(tex.outputs['Fac'],ramp.inputs['Value']); nt.links.new(ramp.outputs['Result'],b.inputs['Roughness'])
        mix=nt.nodes.new('ShaderNodeMix'); mix.data_type='RGBA'; mix.blend_type='MULTIPLY'; mix.inputs['Factor'].default_value=0.12
        base=tuple(b.inputs['Base Color'].default_value)
        mix.inputs[6].default_value=base; nt.links.new(tex.outputs['Color'],mix.inputs[7]); nt.links.new(mix.outputs[2],b.inputs['Base Color'])
    if m.name.startswith("Vitre"):
        b.inputs['Alpha'].default_value=0.05
        if 'Specular IOR Level' in b.inputs: b.inputs['Specular IOR Level'].default_value=0.15
    if m.name.startswith("Vapeur") and mode=="crise":
        b.inputs['Emission Color'].default_value=(1.0,0.35,0.1,1); em.default_value=0.6
# ---- usure des aretes (peinture qui part sur les bords) ----
for m in bpy.data.materials:
    if not m.use_nodes or not m.name.startswith(("Bureau","Armoire","Mur_Bas")): continue
    nt=m.node_tree; bs=next((n for n in nt.nodes if n.type=='BSDF_PRINCIPLED'),None)
    if bs is None: continue
    src=bs.inputs['Base Color'].links[0].from_socket if bs.inputs['Base Color'].is_linked else None
    base=tuple(bs.inputs['Base Color'].default_value)
    ao=nt.nodes.new('ShaderNodeAmbientOcclusion'); ao.inside=True; ao.inputs['Distance'].default_value=0.006; ao.samples=8
    inv=nt.nodes.new('ShaderNodeMath'); inv.operation='SUBTRACT'; inv.inputs[0].default_value=1.0; nt.links.new(ao.outputs['AO'],inv.inputs[1])
    nz=nt.nodes.new('ShaderNodeTexNoise'); nz.inputs['Scale'].default_value=180; nz.inputs['Detail'].default_value=6
    mul=nt.nodes.new('ShaderNodeMath'); mul.operation='MULTIPLY'; nt.links.new(inv.outputs[0],mul.inputs[0]); nt.links.new(nz.outputs['Fac'],mul.inputs[1])
    cr=nt.nodes.new('ShaderNodeMapRange'); cr.inputs['From Min'].default_value=0.22; cr.inputs['From Max'].default_value=0.42; nt.links.new(mul.outputs[0],cr.inputs['Value'])
    mx=nt.nodes.new('ShaderNodeMix'); mx.data_type='RGBA'
    if src is not None: nt.links.new(src,mx.inputs[6])
    else: mx.inputs[6].default_value=base
    mx.inputs[7].default_value=tuple(min(1,c*1.7+0.05) for c in base[:3])+(1,); nt.links.new(cr.outputs['Result'],mx.inputs['Factor']); nt.links.new(mx.outputs[2],bs.inputs['Base Color'])
    rm=nt.nodes.new('ShaderNodeMix'); rm.data_type='FLOAT'; rm.inputs[2].default_value=0.55; rm.inputs[3].default_value=0.3
    nt.links.new(cr.outputs['Result'],rm.inputs['Factor'])
    if not bs.inputs['Roughness'].is_linked: nt.links.new(rm.outputs[0],bs.inputs['Roughness'])
    bs.inputs['Metallic'].default_value=0.15
# ---- inscriptions sur le pupitre ----
import json
L=json.load(open('/home/claude/m3d/out/labels_dc.json'))
C=mathutils.Matrix(((1,0,0,0),(0,0,-1,0),(0,1,0,0),(0,0,0,1)))
mt=bpy.data.materials.new("Inscription"); mt.use_nodes=True
bb=mt.node_tree.nodes['Principled BSDF']; bb.inputs['Base Color'].default_value=(0.92,0.92,0.88,1); bb.inputs['Roughness'].default_value=0.6
for i,l in enumerate(L["labels"]):
    cu=bpy.data.curves.new(f"Txt{i}",'FONT'); cu.body=l["t"]; cu.size=l["s"]; cu.align_x='CENTER'; cu.align_y='CENTER'; cu.extrude=0.0004
    ob=bpy.data.objects.new(f"Inscription_{l['t']}",cu); sc.collection.objects.link(ob); ob.data.materials.append(mt)
    M=mathutils.Matrix(l["m"]); X=-M.col[0].xyz; Y=M.col[2].xyz; Z=M.col[1].xyz; P=M.col[3].xyz
    B=mathutils.Matrix((( X.x,Y.x,Z.x,P.x),(X.y,Y.y,Z.y,P.y),(X.z,Y.z,Z.z,P.z),(0,0,0,1)))
    ob.matrix_world=C@B
# ---- biseaux (accroche la lumiere) ----
for o in [o for o in sc.objects if o.type=='MESH' and len(o.data.polygons)<4000 and max(o.dimensions)>0.02 and not o.name.startswith(("Tour","Sol","Ciel","Murs","Plafond","Ville","Batiments","Lumieres"))]:
    md=o.modifiers.new("Biseau",'BEVEL'); md.width=0.0025; md.segments=2; md.limit_method='ANGLE'; md.angle_limit=math.radians(35); md.harden_normals=False
    for p in o.data.polygons: p.use_smooth=True
    try: o.data.set_sharp_from_angle(angle=math.radians(35))
    except Exception: pass
# ---- sol plus brillant ----
for m in bpy.data.materials:
    if m.name.startswith(("Sol","Sol_Clair")) and m.use_nodes:
        bs=next((n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED'),None)
        if bs and not bs.inputs['Roughness'].is_linked: bs.inputs['Roughness'].default_value=0.28
# ---- vapeur volumetrique au-dessus des tours ----
import random
vm=bpy.data.materials.new("Vapeur_Volume"); vm.use_nodes=True; vn=vm.node_tree.nodes; vn.remove(vn['Principled BSDF'])
pv=vn.new('ShaderNodeVolumePrincipled'); pv.inputs['Density'].default_value=0.035
pv.inputs['Color'].default_value=(0.85,0.87,0.9,1) if mode=="calme" else (1.0,0.55,0.35,1)
noise=vn.new('ShaderNodeTexNoise'); noise.inputs['Scale'].default_value=0.25; noise.inputs['Detail'].default_value=4
mr=vn.new('ShaderNodeMapRange'); mr.inputs['From Min'].default_value=0.35; mr.inputs['From Max'].default_value=0.65; mr.inputs['To Max'].default_value=0.5
vm.node_tree.links.new(noise.outputs['Fac'],mr.inputs['Value']); vm.node_tree.links.new(mr.outputs['Result'],pv.inputs['Density'])
vm.node_tree.links.new(pv.outputs['Volume'],vn['Material Output'].inputs['Volume'])
random.seed(3)
for (tx,tz) in L["tours"]:
    for k in range(5):
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=3,radius=random.uniform(9,13),location=g2b((tx+random.uniform(-4,4),32+k*6.0,tz+random.uniform(-4,4))))
        o=bpy.context.object; o.name="Vapeur_Vol"; o.data.materials.append(vm); o.scale=(1.2,1.2,0.8)
# monde
w=bpy.data.worlds.new("Nuit"); sc.world=w; w.use_nodes=True
wn=w.node_tree.nodes; wl=w.node_tree.links; bg=wn['Background']; bg.inputs[1].default_value=1.0
tc=wn.new('ShaderNodeTexCoord'); sep=wn.new('ShaderNodeSeparateXYZ'); wl.new(tc.outputs['Generated'],sep.inputs[0])
ramp=wn.new('ShaderNodeValToRGB'); SKY={'nuit':((0.035,0.05,0.11,1),(0.004,0.006,0.02,1)),'crise':((0.06,0.03,0.05,1),(0.006,0.004,0.015,1)),
     'aube':((1.6,0.6,0.25,1),(0.06,0.1,0.28,1)),'jour':((0.9,1.05,1.3,1),(0.18,0.38,0.85,1))}[MOM]
ramp.color_ramp.elements[0].color=SKY[0]; ramp.color_ramp.elements[1].color=SKY[1]; ramp.color_ramp.elements[0].position=0.48; ramp.color_ramp.elements[1].position=0.62
wl.new(sep.outputs['Z'],ramp.inputs['Fac'])
vor=wn.new('ShaderNodeTexVoronoi'); vor.inputs['Scale'].default_value=420
st=wn.new('ShaderNodeMapRange'); st.inputs['From Min'].default_value=0.0; st.inputs['From Max'].default_value=0.03; st.inputs['To Min'].default_value=3.0 if MOM in ('nuit','crise') else 0.0; st.inputs['To Max'].default_value=0.0; st.clamp=True
wl.new(vor.outputs['Distance'],st.inputs['Value'])
add=wn.new('ShaderNodeMix'); add.data_type='RGBA'; add.blend_type='ADD'; add.inputs['Factor'].default_value=1.0
fogv=wn.new('ShaderNodeVolumePrincipled'); fogv.inputs['Density'].default_value=0.0035 if MOM!='jour' else 0.0025
fogv.inputs['Color'].default_value=(0.75,0.8,0.9,1) if MOM in ('nuit','jour') else ((1,0.7,0.5,1) if MOM=='aube' else (1,0.5,0.45,1))
wn.remove(fogv)
bpy.ops.mesh.primitive_cube_add(size=1,location=g2b((0,20,40))); dom=bpy.context.object; dom.name="Voile_Air"; dom.scale=(70,90,45)
fm=bpy.data.materials.new("Voile"); fm.use_nodes=True; fn=fm.node_tree.nodes; fn.remove(fn['Principled BSDF'])
fv=fn.new('ShaderNodeVolumePrincipled'); fv.inputs['Density'].default_value=0.0016 if MOM!='jour' else 0.0012
fv.inputs['Color'].default_value=(0.75,0.8,0.9,1) if MOM in ('nuit','jour') else ((1,0.7,0.5,1) if MOM=='aube' else (1,0.5,0.45,1))
fm.node_tree.links.new(fv.outputs['Volume'],fn['Material Output'].inputs['Volume']); dom.data.materials.append(fm)
wl.new(ramp.outputs['Color'],add.inputs[6]); wl.new(st.outputs['Result'],add.inputs[7]); wl.new(add.outputs[2],bg.inputs[0])
def light(name,typ,loc,energy,color,size=1.0,rot=(0,0,0)):
    d=bpy.data.lights.new(name,typ); d.energy=energy; d.color=color
    if typ=='AREA': d.size=size
    if typ in('POINT','SPOT'): d.shadow_soft_size=size
    o=bpy.data.objects.new(name,d); sc.collection.objects.link(o); o.location=g2b(loc); o.rotation_euler=rot; return d
H=2.9
calme = mode!="crise"
for (x,z) in [(-1.0,0.5),(1.0,0.5),(0,-1.2)]:
    light("Neon",'AREA',(x,H-0.1,z),{'nuit':45,'aube':30,'jour':18,'crise':8}[MOM],(0.93,0.97,1.0),0.9)
# projecteurs sur les tours (ce que le joueur provoque se voit dehors)
for (tx,tz) in json.load(open('/home/claude/m3d/out/labels_dc.json'))['tours']:
    for dx in (-7,7):
        sp=light("Projecteur_Tour",'SPOT',(tx+dx,0.5,tz-18),{'nuit':45000,'aube':6000,'jour':0.001,'crise':90000}[MOM],(0.85,0.9,1.0) if calme else (1.0,0.25,0.08),0.5)
        o=bpy.data.objects[sp.name]; d=g2b((tx,17,tz))-o.location; o.rotation_euler=d.to_track_quat('-Z','Y').to_euler(); sp.spot_size=math.radians(55)
light("Lune_Ext",'SUN',(0,30,60),0.3,(0.5,0.6,1.0))
light("Lune",'SUN',(10,10,0),0.15,(0.55,0.65,1.0)).angle=0.05
lune=bpy.data.objects["Lune"]
if MOM=="aube": lune.data.energy=3.0; lune.data.color=(1.0,0.62,0.35); lune.rotation_euler=(math.radians(82),0,math.radians(190))
elif MOM=="jour": lune.data.energy=4.5; lune.data.color=(1.0,0.96,0.9); lune.rotation_euler=(math.radians(40),0,math.radians(200))
else: lune.rotation_euler=(math.radians(60),0,math.radians(100))
light("Ambiance_Pupitre",'POINT',(0,1.8,0.3),18 if calme else 6,(1.0,0.82,0.6),0.4)
if not calme:
    for (x,z,a) in [(0,2.4,0),(-2,1.0,90),(2,1.0,-90)]:
        s=light("Alarme",'SPOT',(x,H-0.25,z),900,(1.0,0.08,0.05),0.2); 
        bpy.data.objects[s.name].rotation_euler=(math.radians(70),0,math.radians(a))
        s.spot_size=math.radians(110)
    light("Alarme_Fill",'POINT',(0,2.2,0.5),120,(1,0.12,0.08),1.0)
for o in sc.objects:
    if o.name.startswith('Ciel'): o.hide_render=True
# rendu
sc.render.engine='CYCLES'; sc.cycles.device='CPU'; sc.cycles.samples=30; sc.cycles.use_denoising=True
sc.cycles.max_bounces=3; sc.cycles.volume_bounces=0; sc.cycles.volume_step_rate=6.0; sc.cycles.volume_max_steps=96; sc.render.resolution_x=int(sys.argv[-5]); sc.render.resolution_y=int(sys.argv[-5])*9//16; sc.cycles.use_adaptive_sampling=True
sc.view_settings.view_transform='AgX'
try: sc.view_settings.look='AgX - Punchy'
except Exception: pass
try: sc.view_settings.exposure={'nuit':0.0,'aube':0.0,'jour':-0.4,'crise':0.3}[MOM]
except: pass
cam=bpy.data.cameras.new("Cam"); cam.lens=16; co=bpy.data.objects.new("Cam",cam); sc.collection.objects.link(co); sc.camera=co
views={"pov":((0,1.25,-0.05),(0,1.2,1.5)),"dessus":((0,2.45,-1.55),(0,0.85,0.7)),"cote":((-0.25,1.22,-0.05),(-1.3,1.05,0.6)),"vitre":((0.0,1.55,-0.5),(0,2.35,3.0)),"coinA":((2.2,2.3,-1.95),(-0.5,1.2,2.0)),"coinB":((-2.1,2.2,-1.9),(0.8,1.1,1.8)),"gauche":((-0.1,1.2,-0.15),(-1.6,0.9,0.7)),"droite":((0.1,1.2,-0.15),(1.6,0.9,0.7)),
       "detail":((0.12,1.1,0.2),(0.2,0.84,0.85)),"ensemble":((2.9,2.4,-2.7),(-0.2,0.9,1.1))}
only=sys.argv[-4].split(",")
sel={k:v for k,v in views.items() if k in only}
for k,(eye,tg) in sel.items():
    co.location=g2b(eye); d=g2b(tg)-g2b(eye); co.rotation_euler=d.to_track_quat('-Z','Y').to_euler()
    cam.lens=12 if k=="ensemble" else (22 if k in ("detail","vitre") else (13 if k=="pov" else 16))
    sc.render.filepath=f"{outp}_{MOM}_{k}.png"; bpy.ops.render.render(write_still=True)
if len(sys.argv)>6 and sys.argv[-6]=="export":
    for o in list(sc.objects):
        if o.name.startswith("Vapeur_Vol") or o.type in ('LIGHT','CAMERA'): bpy.data.objects.remove(o)
    for o in [o for o in sc.objects if o.type=='FONT']:
        bpy.context.view_layer.objects.active=o; o.select_set(True)
    bpy.ops.object.convert(target='MESH')
    bpy.ops.export_scene.gltf(filepath='/home/claude/m3d/out/salle_finale.glb',export_apply=True)
    bpy.ops.export_scene.fbx(filepath='/home/claude/m3d/out/fbx/salle_finale.fbx',use_mesh_modifiers=True,axis_forward='-Z',axis_up='Y')
print("FINI")
