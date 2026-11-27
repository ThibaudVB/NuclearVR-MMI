import numpy as np, trimesh, math, os
from trimesh.transformations import euler_matrix, translation_matrix
from trimesh.visual.material import PBRMaterial
from trimesh.visual import TextureVisuals
D=math.radians
OUT="/home/claude/m3d/out"; os.makedirs(OUT+"/props",exist_ok=True)

# ---------- materiaux ----------
def pbr(name,rgb,metal=0.0,rough=0.6,emit=None):
    return PBRMaterial(name=name,baseColorFactor=[*rgb,1.0],metallicFactor=metal,roughnessFactor=rough,
                       emissiveFactor=emit if emit is not None else [0,0,0])
MAT={
 "bureau":pbr("Bureau_Vert",(0.16,0.36,0.38),0.1,0.55),
 "bureau_fonce":pbr("Bureau_Vert_Fonce",(0.10,0.24,0.26),0.1,0.6),
 "beige":pbr("Beige",(0.84,0.79,0.66),0,0.7),
 "sombre":pbr("Gris_Sombre",(0.14,0.15,0.16),0.2,0.5),
 "noir":pbr("Noir",(0.03,0.03,0.035),0,0.5),
 "metal":pbr("Metal",(0.72,0.73,0.74),0.85,0.35),
 "blanc":pbr("Blanc_Cadran",(0.95,0.94,0.9),0,0.4),
 "rouge":pbr("Rouge",(0.78,0.1,0.08),0,0.4),
 "jaune":pbr("Jaune",(0.95,0.78,0.12),0,0.6),
 "postit":pbr("PostIt",(1.0,0.88,0.3),0,0.9),
 "mur":pbr("Mur",(0.62,0.64,0.62),0,0.85),
 "mur_bas":pbr("Mur_Bas",(0.30,0.40,0.40),0,0.8),
 "sol":pbr("Sol",(0.28,0.29,0.3),0,0.8),
 "classeur":pbr("Classeur",(0.35,0.38,0.42),0,0.7),
 "v_vert":pbr("Voyant_Vert",(0.15,0.85,0.35),0,0.3,[0.1,0.9,0.3]),
 "v_orange":pbr("Voyant_Orange",(1.0,0.55,0.1),0,0.3,[1.0,0.5,0.05]),
 "v_rouge":pbr("Voyant_Rouge",(1.0,0.12,0.1),0,0.3,[1.0,0.08,0.05]),
 "v_eteint":pbr("Voyant_Eteint",(0.25,0.08,0.07),0,0.3),
 "ecran":pbr("Ecran_Vert",(0.1,0.6,0.3),0,0.2,[0.12,0.75,0.35]),
 "neon":pbr("Neon",(1,1,0.95),0,0.3,[1,0.98,0.9]),
 "ciel":pbr("Ciel_Nuit",(0.05,0.07,0.14),0,1,[0.03,0.04,0.09]),
 "tour":pbr("Tour_Beton",(0.62,0.6,0.56),0,0.9),
 "bleu":pbr("Fusible_Bleu",(0.15,0.35,0.85),0,0.5),
 "vert":pbr("Fusible_Vert",(0.15,0.6,0.25),0,0.5),
}
# ---------- formes de base (Y = haut) ----------
def T(p=(0,0,0),r=(0,0,0)):
    return translation_matrix(p) @ euler_matrix(D(r[0]),D(r[1]),D(r[2]),'sxyz')
def box(s): return trimesh.creation.box(extents=s)
def cbox(s,b=0.004):
    hx,hy,hz=[v/2 for v in s]; b=min(b,hx*0.9,hy*0.9,hz*0.9); pts=[]
    for sx in (-1,1):
        for sy in (-1,1):
            for sz in (-1,1):
                pts+= [(sx*hx,sy*(hy-b),sz*(hz-b)),(sx*(hx-b),sy*hy,sz*(hz-b)),(sx*(hx-b),sy*(hy-b),sz*hz)]
    return trimesh.convex.convex_hull(np.array(pts))
def cyl(r,h,sec=28):
    m=trimesh.creation.cylinder(radius=r,height=h,sections=sec); m.apply_transform(T(r=(-90,0,0))); return m
def cone(r1,r2,h,sec=28):
    a=np.linspace(0,2*np.pi,sec,endpoint=False)
    pts=[(r1*np.cos(t),-h/2,r1*np.sin(t)) for t in a]+[(r2*np.cos(t),h/2,r2*np.sin(t)) for t in a]
    return trimesh.convex.convex_hull(np.array(pts))
def sph(r,sub=2): return trimesh.creation.icosphere(subdivisions=sub,radius=r)
def tore(R,r,maj=36,mi=12):
    m=trimesh.creation.torus(major_radius=R,minor_radius=r,major_sections=maj,minor_sections=mi); m.apply_transform(T(r=(-90,0,0))); return m
def hull(pts): return trimesh.convex.convex_hull(np.array(pts))
def P(mesh,mat,M=None):
    m=mesh.copy()
    if M is not None: m.apply_transform(M)
    return (m,mat)

# ---------- objets (origine = base, haut = +Y, face avant = -Z) ----------
def interrupteur(lampe="v_vert"):
    return [P(cbox((0.04,0.006,0.056),0.0015),"sombre",T((0,0.003,0))),
            P(cyl(0.009,0.008),"metal",T((0,0.009,0))),
            P(cone(0.0035,0.005,0.032,12),"metal",T((0,0.013,0))@T(r=(25,0,0))@T((0,0.016,0))),
            P(sph(0.0055,1),"metal",T((0,0.013,0))@T(r=(25,0,0))@T((0,0.033,0))),
            P(box((0.028,0.0012,0.009)),"blanc",T((0,0.0065,-0.022))),
            P(cyl(0.0045,0.004,12),"sombre",T((0,0.008,0.02))),
            P(sph(0.0042,1),lampe,T((0,0.011,0.02)))]
def bouton(c="v_vert"):
    return [P(cyl(0.022,0.008),"metal",T((0,0.004,0))),
            P(cyl(0.017,0.01),c,T((0,0.011,0))),
            P(sph(0.017,2).apply_scale((1,0.25,1)),c,T((0,0.016,0)))]
def molette():
    out=[P(cyl(0.03,0.004),"metal",T((0,0.002,0))),P(cyl(0.024,0.018,20),"noir",T((0,0.013,0))),
         P(cone(0.024,0.02,0.006,20),"noir",T((0,0.025,0))),P(box((0.004,0.003,0.02)),"blanc",T((0,0.0285,-0.008)))]
    for i in range(7):
        a=D(-135+i*45); out.append(P(box((0.003,0.001,0.008)),"blanc",T((0.038*math.sin(a),0.0006,-0.038*math.cos(a)))@T(r=(0,-math.degrees(a),0))))
    return out
def curseur():
    out=[P(cbox((0.03,0.004,0.17),0.0015),"sombre",T((0,0.002,0))),P(box((0.006,0.002,0.15)),"noir",T((0,0.0045,0))),
         P(cbox((0.034,0.02,0.02),0.003),"metal",T((0,0.014,-0.03))),P(box((0.035,0.002,0.003)),"rouge",T((0,0.0245,-0.03)))]
    for i in range(9): out.append(P(box((0.008 if i%2==0 else 0.005,0.001,0.0015)),"blanc",T((0.012,0.0045,-0.07+i*0.0175))))
    return out
def levier():
    return [P(cbox((0.13,0.05,0.24),0.008),"sombre",T((0,0.025,0))),
            P(box((0.02,0.002,0.17)),"noir",T((0,0.051,0))),
            P(cyl(0.022,0.03),"metal",T((0,0.05,0.04))@T(r=(0,0,90))),
            P(cyl(0.012,0.26),"metal",T((0,0.05,0.04))@T(r=(-25,0,0))@T((0,0.13,0))),
            P(cyl(0.016,0.05),"noir",T((0,0.05,0.04))@T(r=(-25,0,0))@T((0,0.22,0))),
            P(sph(0.036,2),"rouge",T((0,0.05,0.04))@T(r=(-25,0,0))@T((0,0.27,0)))]
def vanne():
    out=[P(cyl(0.025,0.06),"metal",T((0,0.03,0))),P(tore(0.15,0.014),"rouge",T((0,0.065,0))),
         P(cyl(0.032,0.03),"rouge",T((0,0.065,0)))]
    for i in range(4): out.append(P(cyl(0.008,0.3,12),"rouge",T((0,0.065,0))@T(r=(90,i*45,0))))
    return out
def cadran(r=0.065):
    out=[P(cyl(r*1.15,0.014,36),"sombre",T((0,0.007,0))),P(tore(r*1.08,r*0.07,36,10),"metal",T((0,0.014,0))),
         P(cyl(r,0.016,36),"blanc",T((0,0.008,0)))]
    for i in range(11):
        a=D(-120+i*24); col="noir"
        out.append(P(box((0.002,0.001,r*0.14 if i%2==0 else r*0.08)),col,T((r*0.82*math.sin(a),0.0165,-r*0.82*math.cos(a)))@T(r=(0,-math.degrees(a),0))))
    for i,cz in enumerate(["v_vert"]*3+["v_orange"]*2+["v_rouge"]*2):
        a=D(-120+i*36); out.append(P(box((r*0.28,0.0008,r*0.06)),cz,T((r*0.68*math.sin(a),0.0165,-r*0.68*math.cos(a)))@T(r=(0,-math.degrees(a)+90,0))))
    out.append(P(box((0.003,0.002,r*0.8)),"rouge",T((0,0.018,0))@T(r=(0,-30,0))@T((0,0,-r*0.35))))
    out.append(P(cyl(r*0.1,0.004),"noir",T((0,0.019,0))))
    return out
def ecran():
    return [P(cbox((0.22,0.035,0.17),0.012),"beige",T((0,0.0175,0))),
            P(cbox((0.19,0.006,0.14),0.01),"sombre",T((0,0.036,0))),
            P(sph(0.1,3).apply_scale((0.82,0.06,0.6)),"ecran",T((0,0.036,0))),
            P(cyl(0.007,0.008,12),"noir",T((0.095,0.036,0.072))),P(cyl(0.007,0.008,12),"noir",T((0.07,0.036,0.072))),
            P(box((0.05,0.002,0.008)),"sombre",T((-0.07,0.036,0.074)))]
def fusible(c):
    return [P(cyl(0.011,0.045,16),c,T((0,0.0225,0))),P(cyl(0.012,0.008,16),"metal",T((0,0.004,0))),P(cyl(0.012,0.008,16),"metal",T((0,0.041,0)))]
def boite_fusibles():
    out=[P(cbox((0.42,0.05,0.32),0.006),"metal",T((0,0.025,0))),P(box((0.38,0.002,0.28)),"sombre",T((0,0.051,0))),
         P(box((0.42,0.012,0.32)),"metal",T((-0.21,0.03,0))@T(r=(0,0,-75))@T((-0.21,0,0))),
         P(box((0.09,0.001,0.06)),"jaune",T((0,0.0525,-0.12)))]
    cols=["rouge","bleu","jaune","vert","rouge","bleu"]
    for i,c in enumerate(cols):
        x=-0.15+i*0.06
        out.append(P(box((0.03,0.004,0.06)),"noir",T((x,0.053,0.02))))
        if i!=2:
            for m,mt in fusible(c): out.append(P(m,mt,T((x,0.055,0.02))@T(r=(90,0,0))@T((0,-0.0225,0))))
    return out
def panneau_urgence():
    out=[P(cbox((0.34,0.012,0.26),0.003),"noir",T((0,0.006,0)))]
    for i in range(12):
        out.append(P(box((0.018,0.002,0.03)),"jaune",T((-0.155+i*0.028,0.0125,0.112))@T(r=(0,30,0))))
        out.append(P(box((0.018,0.002,0.03)),"jaune",T((-0.155+i*0.028,0.0125,-0.112))@T(r=(0,30,0))))
    out+= [P(cbox((0.26,0.003,0.17),0.002),"sombre",T((0,0.013,0))),
           P(cbox((0.14,0.03,0.045),0.004),"noir",T((0,0.028,0.05))),P(box((0.12,0.002,0.03)),"v_rouge",T((0,0.044,0.05)))]
    for x in (-0.07,0.07):
        out+= [P(cyl(0.025,0.012),"metal",T((x,0.02,-0.03))),P(cyl(0.012,0.006),"noir",T((x,0.028,-0.03))),
               P(box((0.004,0.03,0.008)),"metal",T((x,0.045,-0.03))),P(cbox((0.022,0.018,0.006),0.002),"rouge",T((x,0.068,-0.03))),
               P(cyl(0.006,0.004,12),"v_vert",T((x,0.016,-0.075)))]
    return out
def telephone():
    base=hull([(x,0,z) for x in(-0.1,0.1) for z in(-0.09,0.09)]+[(x,0.04,-0.08) for x in(-0.09,0.09)]+[(x,0.07,0.07) for x in(-0.09,0.09)])
    out=[P(base,"beige"),P(tore(0.045,0.006,28,8),"sombre",T((0,0.058,-0.005))@T(r=(-11,0,0))),
         P(cyl(0.035,0.004),"blanc",T((0,0.055,-0.005))@T(r=(-11,0,0))),
         P(cbox((0.23,0.03,0.05),0.012),"beige",T((0,0.088,0.06))),
         P(cbox((0.06,0.035,0.06),0.012),"beige",T((-0.1,0.085,0.06))),P(cbox((0.06,0.035,0.06),0.012),"beige",T((0.1,0.085,0.06))),
         P(cyl(0.01,0.008,12),"sombre",T((0.075,0.035,-0.08))@T(r=(-11,0,0))),P(sph(0.008,1),"v_rouge",T((0.075,0.042,-0.08)))]
    return out
def classeur():
    out=[P(cbox((0.24,0.008,0.32),0.002),"classeur",T((0,0.004,0))),P(cbox((0.24,0.008,0.32),0.002),"classeur",T((0,0.05,0))),
         P(box((0.012,0.05,0.32)),"classeur",T((-0.12,0.027,0))),P(box((0.22,0.038,0.3)),"blanc",T((0.004,0.027,0))),
         P(box((0.06,0.001,0.04)),"blanc",T((0.0,0.0545,-0.05)))]
    for z in (-0.08,0.08): out.append(P(tore(0.018,0.003,20,6),"metal",T((-0.105,0.027,z))@T(r=(90,0,0))))
    return out
def postit():
    return [P(hull([(x,0,z) for x in(-0.035,0.035) for z in(-0.035,0.035)]+[(x,0.002,z) for x in(-0.035,0.035) for z in(-0.035,0.02)]+[(x,0.005,0.035) for x in(-0.035,0.035)]),"postit")]
def chaise():
    out=[P(cbox((0.5,0.08,0.48),0.03),"sombre",T((0,0.48,0))),P(cbox((0.48,0.6,0.06),0.03),"sombre",T((0,0.86,0.25))@T(r=(-8,0,0))),
         P(cyl(0.03,0.36),"metal",T((0,0.27,0))),P(cyl(0.05,0.06),"noir",T((0,0.42,0)))]
    for i in range(5):
        a=i*72; out.append(P(cbox((0.3,0.03,0.04),0.008),"noir",T((0,0.07,0))@T(r=(0,a,0))@T((0.15,0,0))))
        out.append(P(sph(0.03,1),"noir",T((0,0.03,0))@T(r=(0,a,0))@T((0.28,0,0))))
    for s in (-1,1): out.append(P(cbox((0.04,0.03,0.3),0.01),"noir",T((s*0.26,0.66,0.02))))
    return out
def pupitre(w):
    # corps : profil incline (avant bas -z, arriere haut +z)
    prof=[(-0.24,0.0),(0.3,0.0),(0.3,0.86),(-0.33,0.72),(-0.33,0.66),(-0.24,0.62)]
    pts=[(x,y,z) for x in(-w/2,w/2) for (z,y) in prof]
    out=[P(hull(pts),"bureau"),P(box((w-0.02,0.08,0.02)),"noir",T((0,0.04,-0.235))),
         P(cbox((w,0.035,0.68),0.01),"bureau_fonce",T((0,0.79,-0.015))@T(r=(-12.5,0,0))),
         P(cbox((w,0.62,0.07),0.012),"bureau",T((0,1.16,0.33))@T(r=(-8,0,0))),
         P(cbox((w,0.03,0.12),0.01),"bureau_fonce",T((0,1.48,0.34))),
         P(box((w*0.96,0.004,0.02)),"metal",T((0,0.7,-0.34)))]
    return out
SURF=lambda: T((0,0.81,-0.015))@T(r=(-12.5,0,0))          # plateau, haut = normale
FACE=lambda: T((0,1.16,0.295))@T(r=(-8,0,0))@T(r=(-90,0,0))  # face verticale vers le joueur (z local = hauteur)
def synoptique():
    out=[P(cbox((3.2,1.2,0.06),0.02),"sombre"),P(box((3.1,1.1,0.004)),"bureau_fonce",T((0,0,-0.031)))]
    F=T((0,0,-0.034))
    def ligne(a,b,c="v_vert"):
        mid=((a[0]+b[0])/2,(a[1]+b[1])/2); out.append(P(box((max(abs(b[0]-a[0]),0.025),max(abs(b[1]-a[1]),0.025),0.006)),c,F@T((mid[0],mid[1],0))))
    out.append(P(cyl(0.22,0.01,32),"metal",F@T((-1.05,0.05,0))@T(r=(90,0,0))))
    out.append(P(cyl(0.12,0.012,32),"v_orange",F@T((-1.05,0.05,-0.004))@T(r=(90,0,0))))
    for i in range(3): out.append(P(cyl(0.09,0.01,24),"metal",F@T((-0.1+i*0.45,-0.3,0))@T(r=(90,0,0))))
    out.append(P(cbox((0.4,0.28,0.01),0.02),"metal",F@T((1.2,0.2,0))))
    ligne((-0.83,0.05),(-0.1,0.05)); ligne((-0.1,0.05),(-0.1,-0.21)); ligne((-0.1,-0.3),(0.8,-0.3)); ligne((0.8,-0.3),(0.8,0.2),"v_rouge"); ligne((0.8,0.2),(1.0,0.2))
    ligne((-1.05,-0.17),(-1.05,-0.42)); ligne((-1.05,-0.42),(1.2,-0.42)); ligne((1.2,-0.42),(1.2,0.06))
    for i in range(12): out.append(P(sph(0.022,1),"v_orange" if i in (3,8) else "v_vert",F@T((-1.45+i*0.26,0.47,0))))
    return out
def gyrophare():
    return [P(cyl(0.08,0.04),"sombre",T((0,0.02,0))),P(cone(0.07,0.05,0.12,24),"v_rouge",T((0,0.1,0))),P(sph(0.05,2).apply_scale((1,0.6,1)),"v_rouge",T((0,0.16,0)))]
def neon():
    return [P(cbox((1.3,0.06,0.22),0.01),"metal"),P(box((1.2,0.02,0.14)),"neon",T((0,-0.03,0)))]
def porte():
    return [P(box((1.06,2.16,0.06)),"sombre",T((0,1.08,0))),P(box((0.96,2.08,0.05)),"metal",T((0,1.05,-0.01))),
            P(cyl(0.015,0.14,12),"noir",T((0.38,1.0,-0.05))@T(r=(0,0,90))),P(box((0.5,0.16,0.04)),"v_vert",T((0,2.35,-0.01)))]
def tour():
    a=np.linspace(0,2*np.pi,40,endpoint=False); rings=[(0,9),(10,6.5),(16,6),(22,7)]
    verts=[]; faces=[]
    for k,(y,r) in enumerate(rings):
        for t in a: verts.append((r*np.cos(t),y,r*np.sin(t)))
    n=len(a)
    for k in range(len(rings)-1):
        for i in range(n):
            a0=k*n+i; a1=k*n+(i+1)%n; b0=a0+n; b1=a1+n; faces+=[[a0,b0,a1],[a1,b0,b1],[a0,a1,b0],[a1,b1,b0]]
    return [P(trimesh.Trimesh(np.array(verts),np.array(faces)),"tour")]

PROPS={"Interrupteur":interrupteur,"Bouton_Lumineux":bouton,"Molette":molette,"Curseur":curseur,"Levier_Puissance":levier,
       "Vanne":vanne,"Cadran":cadran,"Ecran_CRT":ecran,"Boite_Fusibles":boite_fusibles,"Panneau_Urgence_2_Cles":panneau_urgence,
       "Telephone_Direction":telephone,"Classeur_Procedures":classeur,"Post_It":postit,"Chaise":chaise,"Pupitre_1m80":lambda:pupitre(1.8),
       "Schema_Lumineux":synoptique,"Gyrophare":gyrophare}

# ---------- assemblage ----------
scene=trimesh.Scene(); cnt={}
def add(name,parts,M=np.eye(4)):
    cnt[name]=cnt.get(name,0)+1; nn=f"{name}_{cnt[name]:02d}"
    for i,(m,mt) in enumerate(parts):
        g=m.copy(); g.visual=TextureVisuals(material=MAT[mt])
        scene.add_geometry(g,node_name=f"{nn}/{i}",geom_name=f"{nn}_{i}",transform=M)
def obj(name,fn,M,*a): add(name,fn(*a),M)

# piece
W,DEP,H=7.0,6.0,3.2
obj("Sol",lambda:[P(box((W,0.1,DEP)),"sol",T((0,-0.05,0)))],np.eye(4))
obj("Plafond",lambda:[P(box((W,0.1,DEP)),"mur",T((0,H+0.05,0)))],np.eye(4))
def mur(p,s,bas=True):
    parts=[P(box(s),"mur",T(p))]
    return parts
obj("Mur_Fond",lambda:[P(box((W,H,0.1)),"mur",T((0,H/2,DEP/2))),P(box((W,0.9,0.12)),"mur_bas",T((0,0.45,DEP/2-0.01)))],np.eye(4))
obj("Mur_Arriere",lambda:[P(box((W,H,0.1)),"mur",T((0,H/2,-DEP/2))),P(box((W,0.9,0.12)),"mur_bas",T((0,0.45,-DEP/2+0.01)))],np.eye(4))
obj("Mur_Gauche",lambda:[P(box((0.1,H,DEP)),"mur",T((-W/2,H/2,0))),P(box((0.12,0.9,DEP)),"mur_bas",T((-W/2+0.01,0.45,0)))],np.eye(4))
obj("Mur_Droit",lambda:[P(box((0.1,1.1,DEP)),"mur",T((W/2,0.55,0))),P(box((0.1,0.7,DEP)),"mur",T((W/2,2.85,0))),
    P(box((0.1,1.4,1.4)),"mur",T((W/2,1.8,2.3))),P(box((0.1,1.4,2.4)),"mur",T((W/2,1.8,-1.8))),
    P(box((0.12,0.06,2.2)),"metal",T((W/2,1.1,0.5))),P(box((0.12,0.06,2.2)),"metal",T((W/2,2.5,0.5))),P(box((0.12,1.4,0.05)),"metal",T((W/2,1.8,0.5)))],np.eye(4))
# exterieur
obj("Ciel",lambda:[P(box((0.2,40,120)),"ciel",T((70,15,0)))],np.eye(4))
obj("Sol_Exterieur",lambda:[P(box((70,0.2,120)),"sol",T((37,-0.6,0)))],np.eye(4))
obj("Tour_Refroidissement",tour,T((30,-0.5,8))); obj("Tour_Refroidissement",tour,T((38,-0.5,-8)))
obj("Porte_Sortie",porte,T((-2.2,0,-DEP/2+0.06)))
for x in (-1.2,1.2): obj("Neon",neon,T((x,H-0.04,0.5)))
obj("Gyrophare",gyrophare,T((0,H-0.17,1.9)))
obj("Schema_Lumineux",synoptique,T((0,2.15,DEP/2-0.06)))
obj("Chaise",chaise,T((0,0,-0.25))@T(r=(0,180,0)))

def pup(name,pos,yaw,w):
    M=T(pos,(0,yaw,0)); obj(name,lambda:pupitre(w),M); return M@SURF(),M@FACE()
Sc,Fc=pup("Pupitre_Centre",(0,0,0.85),0,1.8)
Sg,Fg=pup("Pupitre_Gauche",(-1.3,0,0.32),-58,1.2)
Sd,Fd=pup("Pupitre_Droite",(1.3,0,0.32),58,1.2)
# centre
obj("Levier_Puissance",levier,Sc@T((0,0,0.02)))
for i in range(8):
    obj("Interrupteur",interrupteur,Sc@T((-0.82+i*0.07,0,0.14)),"v_vert" if i%3 else "v_orange")
    obj("Interrupteur",interrupteur,Sc@T((-0.82+i*0.07,0,0.0)),"v_vert")
for i in range(3): obj("Curseur",curseur,Sc@T((-0.24+i*0.06,0,0.04)))
cs=["v_vert","v_orange","v_rouge","v_vert","v_eteint"]
for r in range(3):
    for c in range(5): obj("Bouton_Lumineux",bouton,Sc@T((0.2+c*0.07,0,0.16-r*0.075)),cs[(r*2+c)%5])
for i in range(7): obj("Molette",molette,Sc@T((-0.6+i*0.2,0,-0.22)))
obj("Post_It",postit,Sc@T((0.78,0,-0.2),(0,12,0)))
for i in range(6): obj("Cadran",cadran,Fc@T((-0.75+i*0.3,0,0.14)))
for i in range(4): obj("Ecran_CRT",ecran,Fc@T((-0.6+i*0.4,0,-0.12)))
obj("Post_It",postit,Fc@T((0.84,0.005,0.2),(0,-6,0)))
# gauche
obj("Telephone_Direction",telephone,Sg@T((-0.38,0,0.05),(0,15,0)))
for i in range(6): obj("Interrupteur",interrupteur,Sg@T((-0.05+i*0.07,0,0.12)),"v_vert")
for i in range(4): obj("Molette",molette,Sg@T((0.0+i*0.12,0,-0.13)))
obj("Post_It",postit,Sg@T((-0.15,0,-0.2),(0,-10,0)))
obj("Boite_Fusibles",boite_fusibles,Fg@T((-0.25,0,0)))
for i in range(2): obj("Cadran",cadran,Fg@T((0.2+i*0.2,0,0.12)))
obj("Ecran_CRT",ecran,Fg@T((0.3,0,-0.14)))
# droite
obj("Panneau_Urgence_2_Cles",panneau_urgence,Sd@T((-0.22,0,0.02)))
obj("Classeur_Procedures",classeur,Sd@T((0.3,0,-0.03),(0,-15,0)))
for i in range(5): obj("Bouton_Lumineux",bouton,Sd@T((-0.42+i*0.07,0,-0.22)),"v_rouge" if i==4 else "v_vert")
obj("Vanne",vanne,Fd@T((0.25,0,0)))
obj("Cadran",cadran,Fd@T((-0.25,0,0.12)),0.075)
obj("Ecran_CRT",ecran,Fd@T((-0.25,0,-0.14)))

scene.export(OUT+"/salle_de_controle.glb")
# props individuels
for n,fn in PROPS.items():
    s=trimesh.Scene()
    for i,(m,mt) in enumerate(fn()):
        g=m.copy(); g.visual=TextureVisuals(material=MAT[mt]); s.add_geometry(g,node_name=f"{n}/{i}",geom_name=f"{n}_{i}")
    s.export(f"{OUT}/props/{n}.glb")
print("noeuds",len(scene.graph.nodes_geometry),"triangles",sum(len(g.faces) for g in scene.geometry.values()))
