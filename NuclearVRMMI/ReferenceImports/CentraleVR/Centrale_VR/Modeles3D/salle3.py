from lib3d import *
import random; random.seed(4)
MAT.update({
 "mur":pbr("Mur",(0.48,0.5,0.49),0,0.85),
 "bureau":pbr("Bureau_Vert",(0.13,0.33,0.35),0.1,0.5),
 "tuile_off":pbr("Tuile_Eteinte",(0.78,0.76,0.68),0,0.5),
 "tuile_ambre":pbr("Tuile_Ambre",(1.0,0.7,0.2),0,0.3,[1.0,0.55,0.08]),
 "tuile_rouge":pbr("Tuile_Rouge",(1.0,0.25,0.2),0,0.3,[0.9,0.08,0.05]),
 "tuile_verte":pbr("Tuile_Verte",(0.4,1.0,0.5),0,0.3,[0.1,0.8,0.25]),
 "armoire":pbr("Armoire",(0.70,0.71,0.66),0.1,0.6),
 "sol2":pbr("Sol_Clair",(0.42,0.43,0.42),0,0.7),
 "plafond":pbr("Plafond_Dalle",(0.82,0.82,0.8),0,0.9),
 "vitre":pbr("Vitre",(0.25,0.35,0.45),0.2,0.05),
 "fenetre_lum":pbr("Fenetres_Lointaines",(1,0.85,0.5),0,0.5,[0.9,0.7,0.35]),
 "papier":pbr("Papier",(0.93,0.92,0.88),0,0.9),
 "liege":pbr("Liege",(0.6,0.45,0.3),0,0.9),
 "vapeur":pbr("Vapeur",(0.75,0.77,0.82),0,1.0,[0.04,0.045,0.06]),
 "tour_nuit":pbr("Tour_Beton",(0.55,0.54,0.52),0,0.9,[0.035,0.035,0.04]),
})
scene=trimesh.Scene(); cnt={}
def add(name,parts,M=np.eye(4)):
    cnt[name]=cnt.get(name,0)+1; nn=f"{name}_{cnt[name]:02d}"
    for i,(m,mt) in enumerate(parts):
        g=m.copy(); g.visual=TextureVisuals(material=MAT[mt])
        scene.add_geometry(g,node_name=f"{nn}/{i}",geom_name=f"{nn}_{i}",transform=M)
def obj(name,fn,M,*a): add(name,fn(*a),M)

# ---- nouveaux objets ----
def annonciateur(nx,ny,tw=0.05,th=0.032):
    random.seed(nx*7+ny)
    W_=nx*(tw+0.006)+0.02; H_=ny*(th+0.006)+0.02
    out=[P(cbox((W_,0.02,H_),0.004),"sombre",T((0,0.01,0)))]
    for i in range(nx):
        for j in range(ny):
            r=random.random(); m="tuile_off" if r<0.78 else ("tuile_ambre" if r<0.9 else ("tuile_verte" if r<0.96 else "tuile_rouge"))
            out.append(P(cbox((tw,0.008,th),0.002),m,T((-W_/2+0.013+tw/2+i*(tw+0.006),0.022,-H_/2+0.013+th/2+j*(th+0.006)))))
    return out
def plaque_module(w,d):
    out=[P(cbox((w,0.004,d),0.003),"sombre",T((0,0.002,0)))]
    for sx in(-1,1):
        for sz in(-1,1): out.append(P(cyl(0.004,0.003,10),"metal",T((sx*(w/2-0.012),0.005,sz*(d/2-0.012)))))
    return out
def etiquette(w=0.05): return [P(box((w,0.0015,0.012)),"blanc",T((0,0.001,0)))]
def armoire(w=0.7,h=2.1,d=0.5,seed=0):
    rnd=random.Random(seed)
    out=[P(cbox((w,h,d),0.01),"armoire",T((0,h/2,0))),P(box((w*0.96,0.08,0.02)),"noir",T((0,0.04,-d/2)))]
    for k in range(2):
        x=-w/4+k*w/2
        out.append(P(box((w/2-0.02,h-0.2,0.006)),"armoire",T((x,h/2+0.05,-d/2-0.003))))
        out.append(P(box((0.012,0.12,0.02)),"metal",T((x+(0.12 if k==0 else -0.12),h/2,-d/2-0.012))))
        for v in range(6): out.append(P(box((w/2-0.12,0.008,0.004)),"sombre",T((x,0.25+v*0.03,-d/2-0.007))))
    # bandeau de voyants + 2 cadrans
    out.append(P(box((w*0.9,0.12,0.01)),"sombre",T((0,h-0.18,-d/2-0.008))))
    for i in range(10):
        out.append(P(cyl(0.008,0.006,10),rnd.choice(["v_vert","v_vert","v_vert","v_orange","v_eteint"]),T((-w*0.4+i*w*0.089,h-0.18,-d/2-0.014))@T(r=(90,0,0))))
    for i in range(2):
        for m,mt in cadran(0.05): out.append(P(m,mt,T((-w/4+i*w/2,h*0.62,-d/2-0.006))@T(r=(-90,0,0))))
    return out
def dalle_plafond_neon():
    return [P(cbox((1.2,0.04,0.6),0.006),"metal"),P(box((1.12,0.01,0.52)),"neon",T((0,-0.022,0)))]
def horloge():
    out=[P(cyl(0.17,0.04,40),"noir",T((0,0.02,0))),P(cyl(0.155,0.042,40),"blanc",T((0,0.021,0)))]
    for i in range(12):
        a=D(i*30); out.append(P(box((0.008,0.002,0.03 if i%3==0 else 0.015)),"noir",T((0.13*math.sin(a),0.043,-0.13*math.cos(a)))@T(r=(0,-i*30,0))))
    out+= [P(box((0.008,0.003,0.09)),"noir",T((0,0.045,0))@T(r=(0,-70,0))@T((0,0,-0.04))),
           P(box((0.006,0.003,0.12)),"noir",T((0,0.047,0))@T(r=(0,-200,0))@T((0,0,-0.055)))]
    return out
def extincteur():
    return [P(cyl(0.08,0.5),"rouge",T((0,0.25,0))),P(sph(0.08,2).apply_scale((1,0.6,1)),"rouge",T((0,0.5,0))),
            P(cyl(0.02,0.06),"noir",T((0,0.57,0))),P(cbox((0.12,0.03,0.04),0.008),"noir",T((0.03,0.6,0))),
            P(box((0.08,0.12,0.002)),"papier",T((0,0.3,-0.081)))]
def tableau_liege():
    out=[P(cbox((0.9,0.6,0.03),0.008),"metal",T((0,0,0))),P(box((0.86,0.56,0.01)),"liege",T((0,0,-0.016)))]
    for (x,y,w,h,r) in [(-0.25,0.1,0.21,0.29,-3),(0.02,0.05,0.21,0.29,2),(0.28,0.12,0.15,0.1,4),(0.25,-0.12,0.2,0.14,-2),(-0.3,-0.17,0.1,0.1,6)]:
        out.append(P(box((w,h,0.002)),"papier" if w>0.12 else "postit",T((x,y,-0.022))@T(r=(0,0,r))))
    return out
def chemin_cables(L):
    out=[P(box((L,0.01,0.3)),"metal",T((0,0,0)))]
    for s in(-1,1): out.append(P(box((L,0.06,0.01)),"metal",T((0,0.03,s*0.15))))
    for i in range(int(L/0.6)): out.append(P(cyl(0.006,0.6,8),"metal",T((-L/2+0.3+i*0.6,0.33,0.0))))
    for k in range(5): out.append(P(cyl(0.012,L,10),random.choice(["noir","rouge","bleu","sombre"]),T((0,0.02,-0.1+k*0.05))@T(r=(0,0,90))))
    return out
def pupitre2(w):
    out=pupitre(w)
    for sx in(-1,1): out.append(P(cbox((0.03,0.88,0.7),0.008),"bureau_fonce",T((sx*(w/2+0.015),0.44,0.0))))
    for sx in(-1,1): out.append(P(cbox((0.03,0.66,0.12),0.008),"bureau_fonce",T((sx*(w/2+0.015),1.18,0.34))@T(r=(-8,0,0))))
    return out
def ville():
    out=[]; rnd=random.Random(2)
    for i in range(14):
        w=rnd.uniform(4,9); h=rnd.uniform(3,12); x=rnd.uniform(45,60); z=-40+i*6
        out.append(P(box((w,h,w)),"sombre",T((x,h/2-0.5,z))))
        for k in range(int(h/2)):
            if rnd.random()<0.6: out.append(P(box((0.05,0.8,1.2)),"fenetre_lum",T((x-w/2-0.03,1+k*1.8,z+rnd.uniform(-1,1)))))
    return out

def bureau_chef():
    out=[P(cbox((1.4,0.04,0.7),0.01),"armoire",T((0,0.74,0)))]
    for sx in(-1,1): out.append(P(cbox((0.42,0.72,0.66),0.01),"armoire",T((sx*0.48,0.36,0))))
    for k in range(3): out.append(P(box((0.38,0.18,0.01)),"armoire",T((0.48,0.12+k*0.22,-0.335)))); out.append(P(box((0.1,0.015,0.015)),"metal",T((0.48,0.18+k*0.22,-0.345))))
    out+= [P(cbox((0.38,0.32,0.36),0.03),"beige",T((-0.25,0.92,0.08))),P(cbox((0.3,0.22,0.01),0.02),"sombre",T((-0.25,0.94,-0.1))),
           P(box((0.26,0.18,0.004)),"ecran",T((-0.25,0.94,-0.106))),P(cbox((0.42,0.025,0.16),0.006),"beige",T((-0.22,0.77,-0.2))),
           P(cyl(0.04,0.09),"blanc",T((0.25,0.8,-0.12))),P(box((0.21,0.004,0.29)),"papier",T((0.35,0.762,0.05))@T(r=(0,12,0))),
           P(cyl(0.07,0.02),"sombre",T((0.55,0.77,0.15))),P(cyl(0.008,0.35),"metal",T((0.55,0.94,0.15))@T(r=(0,0,-15))),
           P(cone(0.03,0.09,0.12),"vert",T((0.6,1.12,0.1))@T(r=(0,0,-60))),P(cbox((0.4,0.04,0.22),0.01),"classeur",T((0.0,0.78,0.22)))]
    return out
def etagere(seed=1):
    rnd=random.Random(seed); out=[]
    for sx in(-1,1): out.append(P(box((0.03,2.0,0.4)),"metal",T((sx*0.6,1.0,0))))
    for k in range(5):
        y=0.05+k*0.46; out.append(P(box((1.2,0.02,0.4)),"metal",T((0,y,0))))
        if k<4:
            x=-0.55
            while x<0.5:
                w=rnd.uniform(0.05,0.08); h=rnd.uniform(0.28,0.34)
                out.append(P(box((w,h,0.3)),rnd.choice(["classeur","rouge","bleu","sombre","beige","jaune"]),T((x+w/2,y+0.01+h/2,0))@T(r=(0,0,rnd.choice([0,0,0,-8])))))
                x+=w+0.004
    return out
def tuyaux(L):
    out=[]
    for k,(c,r) in enumerate([("metal",0.06),("rouge",0.04),("jaune",0.035),("metal",0.05)]):
        out.append(P(cyl(r,L,16),c,T((0,0,k*0.16))@T(r=(0,0,90))))
        for i in range(int(L/1.2)): out.append(P(cyl(r*1.25,0.04,16),"sombre",T((-L/2+0.6+i*1.2,0,k*0.16))@T(r=(0,0,90))))
    return out
def panneau_danger():
    tri=hull([(-0.17,0,-0.15),(0.17,0,-0.15),(0,0,0.15),(-0.17,0.01,-0.15),(0.17,0.01,-0.15),(0,0.01,0.15)])
    return [P(tri,"jaune"),P(box((0.03,0.012,0.12)),"noir",T((0,0.008,0.0))),P(cyl(0.017,0.012,12),"noir",T((0,0.008,-0.09)))]
def poubelle(): return [P(cone(0.13,0.15,0.4,24),"sombre",T((0,0.2,0))),P(box((0.2,0.01,0.25)),"papier",T((0.02,0.38,0))@T(r=(30,20,10)))]
def vapeur():
    rnd=random.Random(9); return [P(sph(rnd.uniform(3,5),2),"vapeur",T((rnd.uniform(-2,2),rnd.uniform(0,6),rnd.uniform(-2,2)))) for _ in range(9)]
def lumieres_site():
    rnd=random.Random(5); out=[]
    for i in range(30): out.append(P(box((rnd.uniform(0.6,2),0.5,0.1)),"fenetre_lum",T((rnd.uniform(-40,40),rnd.uniform(0.5,4),rnd.uniform(-1,1)))))
    return out
# ---- piece ----
W,DEP,H=5.0,4.4,2.9
tiles=[]
for i in range(int(W/0.6)+1):
    for j in range(int(DEP/0.6)+1):
        tiles.append(P(box((0.58,0.02,0.58)),"sol" if (i+j)%2 else "sol2",T((-W/2+0.3+i*0.6,-0.01,-DEP/2+0.3+j*0.6))))
add("Sol",tiles)
add("Plafond",[P(box((W,0.06,DEP)),"plafond",T((0,H+0.03,0)))]+[P(box((0.02,0.03,DEP)),"metal",T((-W/2+i*0.6,H-0.01,0))) for i in range(int(W/0.6)+1)]+[P(box((W,0.03,0.02)),"metal",T((0,H-0.01,-DEP/2+j*0.6))) for j in range(int(DEP/0.6)+1)])
for (x,z) in [(-1.0,0.2),(1.0,0.2),(0,-1.4)]: obj("Neon",dalle_plafond_neon,T((x,H-0.05,z)))
def murs():
    Z=DEP/2
    out=[P(box((W,H,0.1)),"mur",T((0,H/2,-Z))),P(box((0.1,H,DEP)),"mur",T((-W/2,H/2,0))),P(box((0.1,H,DEP)),"mur",T((W/2,H/2,0)))]
    out+=[P(box((W,1.0,0.12)),"mur_bas",T((0,0.5,-Z+0.01))),P(box((0.12,1.0,DEP)),"mur_bas",T((-W/2+0.01,0.5,0))),P(box((0.12,1.0,DEP)),"mur_bas",T((W/2-0.01,0.5,0)))]
    out+=[P(box((W,0.03,0.13)),"metal",T((0,1.0,-Z+0.01))),P(box((0.13,0.03,DEP)),"metal",T((-W/2+0.01,1.0,0))),P(box((0.13,0.03,DEP)),"metal",T((W/2-0.01,1.0,0)))]
    # mur avant : grande baie vitree juste derriere le pupitre
    gw=W-0.6; y0=1.15; y1=H-0.12; gh=y1-y0
    out+=[P(box((W,y0,0.1)),"mur_bas",T((0,y0/2,Z))),P(box((W,H-y1,0.1)),"mur",T((0,(H+y1)/2,Z))),
          P(box((0.3,gh,0.1)),"mur",T((-W/2+0.15,(y0+y1)/2,Z))),P(box((0.3,gh,0.1)),"mur",T((W/2-0.15,(y0+y1)/2,Z))),
          P(box((gw,gh,0.02)),"vitre",T((0,(y0+y1)/2,Z)))]
    for x in np.linspace(-gw/2,gw/2,4): out.append(P(box((0.06,gh+0.04,0.16)),"sombre",T((x,(y0+y1)/2,Z))))
    for y in (y0,y1): out.append(P(box((gw+0.1,0.06,0.18)),"sombre",T((0,y,Z))))
    out.append(P(box((gw+0.2,0.05,0.35)),"metal",T((0,y0-0.01,Z-0.15))))
    for i in range(1,6): out.append(P(box((0.01,H-1.0,0.12)),"sombre",T((-W/2+0.01,1.0+(H-1.0)/2,-Z+i*0.8))))
    return out
add("Murs",murs())
add("Ciel",[P(box((200,80,0.2)),"ciel",T((0,25,90)))]); add("Sol_Exterieur",[P(box((200,0.2,90)),"sol",T((0,-0.6,48)))])
def tour_n():
    return [(m,"tour_nuit") for m,_ in tour()]+[P(sph(0.25,1),"v_rouge",T((x,22.2,0))) for x in (-6.8,6.8)]
SC=np.diag([1.6,1.6,1.6,1.0])
obj("Tour_Refroidissement",tour_n,T((-13,-0.5,70))@SC); obj("Tour_Refroidissement",tour_n,T((15,-0.5,78))@SC)
add("Lumieres_Site",lumieres_site(),T((0,0,32)))
add("Batiments",[P(box((10,3.5,5)),"sombre",T((0.5,1.2,30))),P(box((5,5,5)),"sombre",T((-16,2,24))),P(box((5,4,5)),"sombre",T((18,1.5,26)))])
obj("Porte_Sortie",porte,T((-1.85,0,-DEP/2+0.06)))
for k,x in enumerate([-0.9,-0.15,0.6,1.35]): obj("Armoire",armoire,T((x,0,-DEP/2+0.3))@T(r=(0,180,0)),0.72,2.1,0.5,k)
obj("Horloge",horloge,T((0.2,2.45,-DEP/2+0.06))@T(r=(90,0,0)))
obj("Extincteur",extincteur,T((W/2-0.25,0,DEP/2-0.35)))
obj("Chemin_Cables",chemin_cables,T((0,H-0.35,-1.0)),W-0.6)
obj("Gyrophare",gyrophare,T((0,H-0.22,0.0)))
# grand schema lumineux + annonciateur au-dessus
obj("Schema_Lumineux",synoptique,T((-W/2+0.08,1.8,0.3))@T(r=(0,-90,0)))
obj("Annonciateur",annonciateur,T((-W/2+0.08,2.6,0.3))@T(r=(0,-90,0))@T(r=(-90,0,0)),40,3)
obj("Chaise",chaise,T((0,0,0.05))@T(r=(0,180,0)))
obj("Etagere",etagere,T((W/2-0.25,0,-1.4))@T(r=(0,-90,0)),3)
obj("Tuyaux",tuyaux,T((0,H-0.18,-DEP/2+0.2)),W-0.2)
obj("Tuyaux",tuyaux,T((-W/2+0.2,H-0.18,0))@T(r=(0,90,0)),DEP-0.4)
obj("Panneau_Danger",panneau_danger,T((W/2-0.06,1.95,0.0))@T(r=(0,0,90)))
obj("Panneau_Danger",panneau_danger,T((-1.6,1.9,-DEP/2+0.06))@T(r=(90,0,0)))
obj("Poubelle",poubelle,T((1.95,0,-1.95)))
obj("Poubelle",poubelle,T((-2.15,0,1.85)))
obj("Tableau_Liege",tableau_liege,T((W/2-0.07,1.55,1.1))@T(r=(0,90,0)))

def bargraphe():   # jauge de puissance verticale avec zone verte (mini-jeu levier)
    out=[P(cbox((0.07,0.012,0.26),0.004),"sombre",T((0,0.006,0)))]
    for i in range(12):
        c="v_vert" if 5<=i<=7 else ("v_orange" if 8<=i<=9 else ("v_rouge" if i>=10 else "tuile_off"))
        out.append(P(box((0.045,0.006,0.014)),c if i<=6 else ("tuile_off" if c=="v_vert" and i>6 else c),T((0,0.014,-0.115+i*0.021))))
    out.append(P(box((0.06,0.004,0.004)),"blanc",T((0,0.016,-0.115+5*0.021-0.011)))); out.append(P(box((0.06,0.004,0.004)),"blanc",T((0,0.016,-0.115+7*0.021+0.011))))
    return out
def rechanges():   # bac de fusibles de rechange (mini-jeu fusibles)
    out=[P(cbox((0.26,0.03,0.12),0.006),"sombre",T((0,0.015,0)))]
    for i,c in enumerate(["rouge","bleu","jaune","vert"]):
        for m,mt in fusible(c): out.append(P(m,mt,T((-0.09+i*0.06,0.034,0))@T(r=(0,0,90))@T((0,-0.0225,0))))
    return out
def check():   # coche de procedure
    return [P(cbox((0.16,0.004,0.2),0.004),"papier",T((0,0.002,0)))]+[P(box((0.012,0.003,0.012)),"noir",T((-0.06,0.005,0.06-k*0.045))) for k in range(4)]+[P(box((0.08,0.003,0.006)),"sombre",T((0.01,0.005,0.06-k*0.045))) for k in range(4)]

# ================= PUPITRE EN DEMI-CERCLE =================
R0=0.95; SPAN=(-95,95)
def arc_band(prof,a0,a1,n=48):
    # prof : liste de (z_local, y) ; rayon = R0 + z_local ; balaye l'angle de a0 a a1 (degres)
    angs=np.radians(np.linspace(a0,a1,n)); V=[]; F=[]; m=len(prof)
    for t in angs:
        for (z,y) in prof: r=R0+z; V.append((r*math.sin(t),y,r*math.cos(t)))
    for i in range(n-1):
        for j in range(m):
            p=i*m+j; q=i*m+(j+1)%m; F+=[[p,q,p+m],[q,q+m,p+m]]
    c0=len(V); V.append((0,0,0)); 
    mesh=trimesh.Trimesh(np.array(V),np.array(F),process=True)
    # bouchons aux extremites
    caps=[]
    for k in (0,n-1):
        pts=[V[k*m+j] for j in range(m)]
        caps.append(trimesh.convex.convex_hull(np.array(pts+[(pts[0][0]*1.0001,pts[0][1],pts[0][2]*1.0001)])))
    mesh=trimesh.util.concatenate([mesh]+caps); mesh.fix_normals(); return mesh
prof_corps=[(-0.24,0.0),(0.3,0.0),(0.3,0.86),(-0.33,0.72),(-0.33,0.66),(-0.24,0.62)]
prof_dessus=[(-0.345,0.712),(0.31,0.857),(0.31,0.89),(-0.345,0.745)]
prof_panneau=[(0.30,0.85),(0.37,0.85),(0.457,1.48),(0.387,1.48)]
prof_chapeau=[(0.37,1.47),(0.47,1.47),(0.47,1.51),(0.37,1.51)]
prof_plinthe=[(-0.245,0.0),(-0.23,0.0),(-0.23,0.08),(-0.245,0.08)]
add("Pupitre_Demi_Cercle",[(arc_band(prof_corps,*SPAN),"bureau"),(arc_band(prof_dessus,*SPAN),"bureau_fonce"),
    (arc_band(prof_panneau,*SPAN),"bureau"),(arc_band(prof_chapeau,*SPAN),"bureau_fonce"),(arc_band(prof_plinthe,*SPAN),"noir")])
def D(th): return T(r=(0,th,0))
def S(th): return D(th)@T((0,0,R0))@SURF()
def F(th): return D(th)@T((0,0,R0))@FACE()
def ecran_large(w=0.34,h=0.21):
    return [P(cbox((w+0.04,0.03,h+0.04),0.01),"sombre",T((0,0.015,0))),P(cbox((w,0.006,h),0.008),"ecran_fond",T((0,0.032,0)))]
def barre_ecran(n=10,frac=0.5,w=0.26):
    out=[]
    for i in range(n):
        c="v_vert" if i<n*0.6 else ("v_orange" if i<n*0.8 else "v_rouge")
        out.append(P(box((w/n*0.8,0.002,0.018)),c if i/n<frac else "ecran_off",T((-w/2+w/n*(i+0.5),0.037,-0.06))))
    return out
MAT.update({"ecran_fond":pbr("Ecran_Fond",(0.02,0.05,0.04),0,0.25,[0.0,0.03,0.02]),"ecran_off":pbr("Ecran_Off",(0.05,0.08,0.06),0,0.4)})
EC=[]
def ecran_val(th,titre,valeur,unite,coul,frac):
    M=F(th)@T((0,0,0.07))
    add("Ecran_Valeur",ecran_large(),M); add("Barre_Ecran",barre_ecran(10,frac),M)
    EC.append((titre,M@T((0,0.037,0.075)),0.022,coul)); EC.append((valeur+" "+unite,M@T((0,0.037,0.012)),0.05,coul))
ecran_val(-60,"TENSION","400","kV","vert",0.5)
ecran_val(-30,"PRESSION","155","bar","vert",0.55)
ecran_val(0,"PUISSANCE","52","%","ambre",0.52)
ecran_val(30,"TEMPÉRATURE","284","°C","vert",0.6)
ecran_val(60,"DÉBIT D'EAU","18","m³/s","vert",0.45)
# petits annonciateurs entre les ecrans
for th in (-45,-15,15,45): obj("Annonciateur",annonciateur,F(th)@T((0,0,0.19)),4,2,0.05,0.03)
# ---- commandes (memes que la version simplifiee) ----
S15=np.diag([1.5,1.5,1.5,1.0])
obj("Levier_Puissance",levier,S(0)@T((0,0,0.02))@np.diag([1.2,1.2,1.2,1.0])); obj("Jauge_Puissance",bargraphe,S(0)@T((0.13,0,0.03)))
for i in range(3): obj("Interrupteur",interrupteur,S(-24)@T((-0.08+i*0.09,0,0.06))@S15,"v_vert")
obj("Curseur",curseur,S(-24)@T((0.16,0,0.04))@S15)
obj("Bouton_Lumineux",bouton,S(24)@T((-0.08,0,0.06))@np.diag([1.7,1.7,1.7,1.0]),"v_vert")
obj("Bouton_Lumineux",bouton,S(24)@T((0.09,0,0.06))@np.diag([1.7,1.7,1.7,1.0]),"v_orange")
obj("Panneau_Urgence_2_Cles",panneau_urgence,S(52)@T((0,0,0.02))@np.diag([1.1,1.1,1.1,1.0]))
obj("Telephone_Direction",telephone,S(-52)@T((0.04,0,0.03),(0,10,0)))
obj("Bac_Rechanges",rechanges,S(-78)@T((0,0,0.03)))
obj("Classeur_Procedures",classeur,S(78)@T((0,0,-0.02),(0,-10,0))); obj("Procedure",check,S(78)@T((0.01,0.056,-0.02),(0,-10,0)))
obj("Boite_Fusibles",boite_fusibles,F(-82)@T((0,0,0.0))@np.diag([0.85,0.85,0.85,1.0]))
obj("Vanne",vanne,F(82)@T((0,0,-0.03)))
obj("Jauge_Pression",bargraphe,F(82)@T((0,0,0.24))@T(r=(0,90,0)))
for i in range(3): obj("Cadran",cadran,F(-60)@T((-0.12+i*0.12,0,-0.2)),0.045)
obj("Post_It",postit,S(10)@T((0.18,0,-0.2),(0,12,0)))
Sc=S(0);Fc=F(0);Sg=S(-24);Fg=F(-60);Sd=S(24);Fd=F(82)
import json
LAB=[]
def lab(txt,M,size=0.022): LAB.append({"t":txt,"m":M.tolist(),"s":size*1.6})
for (t,M,sz,c) in EC: LAB.append({"t":t,"m":M.tolist(),"s":sz,"e":c})
lab("PUISSANCE",S(0)@T((0,0.006,-0.14)),0.02)
for i in range(3): lab(f"P{i+1}",S(-24)@T((-0.08+i*0.09,0.006,-0.05)),0.018)
lab("POMPES",S(-24)@T((0.0,0.006,-0.12)),0.016); lab("DÉBIT",S(-24)@T((0.16,0.006,-0.12)),0.014)
lab("SECOURS",S(24)@T((-0.08,0.006,-0.06)),0.015); lab("ALARME",S(24)@T((0.09,0.006,-0.06)),0.015)
lab("ARRÊT D'URGENCE",S(52)@T((0,0.006,-0.19)),0.016); lab("DIRECTION",S(-52)@T((0.04,0.006,-0.13)),0.015)
lab("RECHANGES",S(-78)@T((0,0.006,-0.07)),0.014); lab("FUSIBLES",F(-82)@T((0,0.004,0.2)),0.018); lab("VANNE",F(82)@T((0,0.004,-0.24)),0.018)
for i,t in enumerate(["T1","T2","SECOURS"]): lab(t,F(-60)@T((-0.12+i*0.12,0.004,-0.26)),0.011)
json.dump({"labels":LAB,"tours":[[-13,70],[15,78]]},open("/home/claude/m3d/out/labels_dc.json","w"))
scene.export("/home/claude/m3d/out/salle_demi_cercle.glb")
print("noeuds",len(scene.graph.nodes_geometry),"triangles",sum(len(g.faces) for g in scene.geometry.values()))
