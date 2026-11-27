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
obj("Chaise",chaise,T((0,0,-0.25))@T(r=(0,180,0)))
obj("Etagere",etagere,T((W/2-0.25,0,-1.4))@T(r=(0,-90,0)),3)
obj("Tuyaux",tuyaux,T((0,H-0.18,-DEP/2+0.2)),W-0.2)
obj("Tuyaux",tuyaux,T((-W/2+0.2,H-0.18,0))@T(r=(0,90,0)),DEP-0.4)
obj("Panneau_Danger",panneau_danger,T((W/2-0.06,1.95,0.0))@T(r=(0,0,90)))
obj("Panneau_Danger",panneau_danger,T((-1.6,1.9,-DEP/2+0.06))@T(r=(90,0,0)))
obj("Poubelle",poubelle,T((1.95,0,-1.95)))
obj("Poubelle",poubelle,T((-2.15,0,1.85)))
obj("Tableau_Liege",tableau_liege,T((W/2-0.07,1.55,1.1))@T(r=(0,90,0)))

def pup(name,pos,yaw,w):
    M=T(pos,(0,yaw,0)); obj(name,lambda:pupitre2(w),M); return M@SURF(),M@FACE()
Sc,Fc=pup("Pupitre_Centre",(0,0,0.85),0,1.9)
Sg,Fg=pup("Pupitre_Gauche",(-1.36,0,0.3),-58,1.3)
Sd,Fd=pup("Pupitre_Droite",(1.36,0,0.3),58,1.3)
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
# ===== Commandes reduites : chacune a une vraie fonction =====
S15=np.diag([1.5,1.5,1.5,1.0]); S17=np.diag([1.7,1.7,1.7,1.0])
# --- CENTRE : puissance et refroidissement ---
obj("Annonciateur",annonciateur,Fc@T((0,0,0.22)),8,2,0.07,0.04)
for i,r in enumerate([0.085,0.085,0.085]): obj("Cadran",cadran,Fc@T((-0.55+i*0.55,0,0.04)),r)   # puissance / temperature / pression
obj("Ecran_CRT",ecran,Fc@T((0,0,-0.18)))
obj("Plaque",plaque_module,Sc@T((-0.55,0,0.04)),0.5,0.28)
obj("Curseur",curseur,Sc@T((-0.73,0,0.04))@S15)                       # debit d'eau
for i in range(3): obj("Interrupteur",interrupteur,Sc@T((-0.56+i*0.1,0,0.06))@S15,"v_vert")   # pompes P1 P2 P3
for i in range(3): obj("Etiquette",etiquette,Sc@T((-0.56+i*0.1,0,-0.05)),0.07)
obj("Levier_Puissance",levier,Sc@T((0,0,0.02))@np.diag([1.2,1.2,1.2,1.0]))   # puissance du reacteur
obj("Jauge_Puissance",bargraphe,Sc@T((0.13,0,0.03)))
obj("Plaque",plaque_module,Sc@T((0.52,0,0.04)),0.42,0.28)
obj("Bouton_Lumineux",bouton,Sc@T((0.43,0,0.06))@S17,"v_vert")        # pompe de secours
obj("Bouton_Lumineux",bouton,Sc@T((0.61,0,0.06))@S17,"v_orange")      # acquitter l'alarme
for x in (0.43,0.61): obj("Etiquette",etiquette,Sc@T((x,0,-0.05)),0.08)
obj("Post_It",postit,Sc@T((0.82,0,-0.17),(0,12,0)))
# --- GAUCHE : direction et electricite ---
obj("Telephone_Direction",telephone,Sg@T((-0.25,0,0.03),(0,15,0)))
obj("Boite_Fusibles",boite_fusibles,Fg@T((-0.05,0,-0.02)))
for i,r in enumerate([0.055,0.055,0.055]): obj("Cadran",cadran,Fg@T((0.3+i*0.14,0,0.1)),r)   # T1 T2 SECOURS (jauge qui ment)
obj("Bac_Rechanges",rechanges,Sg@T((0.25,0,0.02)))
obj("Post_It",postit,Sg@T((0.42,0,-0.15),(0,-10,0)))
# --- DROITE : fuite et arret d'urgence ---
obj("Panneau_Urgence_2_Cles",panneau_urgence,Sd@T((-0.18,0,0.02))@np.diag([1.2,1.2,1.2,1.0]))
obj("Classeur_Procedures",classeur,Sd@T((0.33,0,-0.03),(0,-15,0)))
obj("Procedure",check,Sd@T((0.34,0.056,-0.03),(0,-15,0)))
obj("Vanne",vanne,Fd@T((0.2,0,-0.02)))
obj("Cadran",cadran,Fd@T((-0.32,0,0.06)),0.08)
obj("Jauge_Pression",bargraphe,Fd@T((0.2,0,0.2))@T(r=(0,90,0)))
import json
LAB=[]
def lab(txt,M,size=0.022): LAB.append({"t":txt,"m":M.tolist(),"s":size*1.6})
lab("DÉBIT",Sc@T((-0.73,0.006,-0.11)),0.018)
for i in range(3): lab(f"P{i+1}",Sc@T((-0.56+i*0.1,0.006,-0.05)),0.02)
lab("POMPES",Sc@T((-0.46,0.006,-0.11)),0.018)
lab("PUISSANCE",Sc@T((0,0.006,-0.14)),0.02)
lab("SECOURS",Sc@T((0.43,0.006,-0.05)),0.016); lab("ALARME",Sc@T((0.61,0.006,-0.05)),0.016)
for i,t in enumerate(["PUISSANCE","TEMPÉRATURE","PRESSION"]): lab(t,Fc@T((-0.55+i*0.55,0.004,-0.075)),0.018)
lab("TRANCHE 2 · SALLE DE CONTRÔLE",Fc@T((0,0.004,0.29)),0.022)
lab("DIRECTION",Sg@T((-0.25,0.004,-0.11)),0.018); lab("FUSIBLES",Fg@T((-0.05,0.004,0.2)),0.022); lab("RECHANGES",Sg@T((0.25,0.004,-0.06)),0.014)
for i,t in enumerate(["T1","T2","SECOURS"]): lab(t,Fg@T((0.3+i*0.14,0.004,0.02)),0.013)
lab("ARRÊT D'URGENCE",Sd@T((-0.18,0.006,-0.2)),0.02); lab("VANNE",Fd@T((0.2,0.004,-0.21)),0.02); lab("PRESSION",Fd@T((-0.32,0.004,-0.05)),0.016)
json.dump({"labels":LAB,"tours":[[-13,70],[15,78]]},open("/home/claude/m3d/out/labels.json","w"))
scene.export("/home/claude/m3d/out/salle_v2.glb")
print("noeuds",len(scene.graph.nodes_geometry),"triangles",sum(len(g.faces) for g in scene.geometry.values()))
