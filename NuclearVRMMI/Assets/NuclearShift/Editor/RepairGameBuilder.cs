using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using Object=UnityEngine.Object;
namespace NuclearShift.Editor
{
    public static class RepairGameBuilder
    {
        const string Folder="Assets/NuclearShift/Repairs";
        static Transform deck,details;
        static PlantGameController plant;
        static RepairGameController game;
        static TMP_FontAsset font;
        static Material teal,dark,metal,paper,ink,amber,green,red;
        static AudioClip click;
        static Transform[] panels;
        // Désactivé : ce menu reconstruit ou enregistre NuclearPlant.unity et écraserait la scène stable. Retirer "//" ci-dessous pour le réactiver.
        // [MenuItem("Nuclear Shift/Build detailed repair mini games")]
        public static void Build()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Exit Play mode first.");
            plant=Object.FindAnyObjectByType<PlantGameController>();
            if(plant==null)throw new InvalidOperationException("Open NuclearPlant scene.");
            var scene=plant.gameObject.scene;EditorSceneManager.SaveScene(scene);
            if(!AssetDatabase.CopyAsset(scene.path,AssetDatabase.GenerateUniqueAssetPath("Assets/NuclearShift/Outdoor/NuclearPlant_BeforeRepairs.unity")))throw new IOException("Scene backup failed.");
            if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets/NuclearShift","Repairs");
            UserGlbImport.ImportAll();
            deck=plant.transform;
            var old=deck.Find("DetailedRepairStations");if(old!=null)Object.DestroyImmediate(old.gameObject);
            game=plant.GetComponent<RepairGameController>();if(game==null)game=plant.gameObject.AddComponent<RepairGameController>();plant.repairs=game;
            game.needles=new Transform[5];game.gaugeReadouts=new TMP_Text[5];game.stationLamps=new Renderer[5];game.switchHandles=new Transform[3];game.fuses=new RepairFuse[4];
            var hud=plant.GetComponent<PlantDashboard>();if(hud!=null)hud.enabled=false;
            var damage=plant.GetComponent<PlantDamageView>();if(damage!=null)damage.enabled=false;
            var console=deck.Find("IndustrialSemicircularConsole");
            panels=Enumerable.Range(0,6).Select(i=>console.Find("ControlPanel_"+i)).ToArray();
            foreach(var panel in panels)foreach(Transform child in panel.Cast<Transform>().ToArray())child.gameObject.SetActive(false);
            foreach(string n in new[]{"CentralAnnunciator","Left_ReactorMonitor","Center_DispatchMonitor","Right_ElectricalMonitor","AuxiliaryResources","InstructionsBoard","KeyboardHelp"}){var t=deck.Find(n);if(t!=null)t.gameObject.SetActive(false);}
            // Replace all legacy text surfaces so no contradictory production quotas remain visible.
            foreach(var canvas in deck.GetComponentsInChildren<Canvas>(true))if(canvas.name=="LiveCanvas")canvas.transform.parent.gameObject.SetActive(false);
            foreach(var t in deck.GetComponentsInChildren<TMP_Text>(true))t.gameObject.SetActive(false);
            details=Group("DetailedRepairStations",deck);
            font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/VRTemplateAssets/Fonts/Inter/Inter-Regular SDF.asset");
            click=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/VRTemplateAssets/Audio/Button_22_click.wav");
            teal=Mat("PetrolEnamel",new Color(.14f,.29f,.27f),.15f);
            dark=Mat("DarkEnamel",new Color(.055f,.10f,.095f),.25f);metal=Mat("BrushedSteel",new Color(.38f,.42f,.41f),.7f);
            paper=Mat("IvoryLabels",new Color(.83f,.81f,.68f));ink=Mat("BlackInk",new Color(.018f,.026f,.023f));
            amber=Mat("AmberLamp",new Color(1,.42f,.025f),.1f,true);green=Mat("GreenLamp",new Color(.10f,.65f,.22f),.1f,true);red=Mat("RedGrip",new Color(.65f,.045f,.022f),.15f);
            foreach(var r in console.GetComponentsInChildren<MeshRenderer>(true))if(r.name.StartsWith("InstrumentSurface")||r.name.StartsWith("CabinetBase"))r.sharedMaterial=teal;
            for(int i=0;i<6;i++)Trim(i);
            BuildLever();BuildProcedure();BuildStart();BuildFuses();BuildSensors();BuildValve();BuildRoomDetails();BuildDisplays();BuildAudio();Lighting();
            game.sparks=damage!=null?damage.damagedBus:null;game.leak=damage!=null?damage.leak:null;game.scorch=damage!=null?damage.damagedDiesel:null;
            game.Refresh();
            File.WriteAllText(Folder+"/RepairGuide.txt","NUCLEAR SHIFT — PANNES SUCCESSIVES\nPRÊT : six interventions, une seule à la fois, cinq minutes maximum, trois chances.\nDélais : 65, 60, 55, 50, 45, 40 secondes. Réparation validée : répit de 4 s. Délai dépassé : une chance perdue. Trois échecs : quart perdu.\nTUTORIEL : les cinq ateliers sans chronomètre. Disponible au repos ou après une partie.\n1. PUISSANCE : saisir le levier, maintenir 45 à 60 % pendant 4 s.\n2. PROCÉDURE : VANNE A, POMPE 2, POMPE 1. Une erreur remet la séquence à zéro.\n3. FUSIBLE : saisir la couleur demandée, relâcher dans le logement éclairé.\n4. CAPTEURS : deux cadrans indiquent 120 °C, le faux 185 °C ; appuyer sur le bouton correspondant.\n5. VANNE : saisir et tourner la roue ; maintenir 8 à 13 bar pendant 3 s.\n6. PUISSANCE : rappel avec délai réduit.\nMains : appui du doigt sur les boutons, pince/saisie pour levier, roue et fusibles. Manettes compatibles.\nPC : Entrée jouer, T tutoriel, 1/2 levier, Q/W/E interrupteurs A/P1/P2, A/S/D capteurs, flèches gauche/droite vanne. Souris : cliquer boutons, tirer levier/roue verticalement, cliquer fusible puis logement.\nLe local de droite reste fermé et montre les pannes.\n");
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            Preview();
            Debug.Log("REPAIRS_BUILT: 17 supplied models imported; teal semicircle, 5 physical mini games, integrated start/tutorial, sequential timed rounds saved.");
        }
        static GameObject Find(string n)=>deck.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name==n)?.gameObject;
        static Material Mat(string n,Color c,float metallic=0,bool emission=false)
        {string p=Folder+"/"+n+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(p);if(m==null){m=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(m,p);}m.SetColor("_BaseColor",c);m.SetFloat("_Metallic",metallic);m.SetFloat("_Smoothness",.35f);if(emission){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",c*.5f);}return m;}
        static Transform Group(string n,Transform p,Vector3 pos=default,Vector3 angles=default)
        {var t=new GameObject(n).transform;t.SetParent(p,false);t.localPosition=pos;t.localEulerAngles=angles;return t;}
        static GameObject Box(string n,Transform p,Vector3 pos,Vector3 size,Material m,bool solid=false)
        {var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=n;g.transform.SetParent(p,false);g.transform.localPosition=pos;g.transform.localScale=size;g.GetComponent<Renderer>().sharedMaterial=m;if(!solid)Object.DestroyImmediate(g.GetComponent<Collider>());return g;}
        static Transform Model(string n,Transform p,Vector3 pos,float scale=1,Vector3 angles=default)
        {var prefab=UserGlbImport.Prefab(n);if(prefab==null)throw new IOException("Missing converted model "+n);var t=((GameObject)PrefabUtility.InstantiatePrefab(prefab)).transform;t.SetParent(p,false);t.localPosition=pos;t.localEulerAngles=angles;t.localScale=Vector3.one*scale;PrefabUtility.UnpackPrefabInstance(t.gameObject,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);return t;}
        static Transform Station(int panel,string name)
        {var t=Group(name,details);t.position=panels[panel].position;t.rotation=panels[panel].rotation;return t;}
        static TMP_Text Text(Transform p,string s,Vector3 pos,float width,float height,float size,Color color,Vector3 angles=default)
        {var g=new GameObject("Text_"+s.Split('\n')[0],typeof(RectTransform),typeof(Canvas));var r=g.GetComponent<RectTransform>();r.SetParent(p,false);r.localPosition=pos;r.localEulerAngles=angles;r.sizeDelta=new Vector2(width*1000,height*1000);r.localScale=Vector3.one*.001f;g.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;var c=new GameObject("Print",typeof(RectTransform),typeof(TextMeshProUGUI));var cr=c.GetComponent<RectTransform>();cr.SetParent(r,false);cr.sizeDelta=r.sizeDelta;var tmp=c.GetComponent<TextMeshProUGUI>();tmp.font=font;tmp.fontSize=size;tmp.text=s;tmp.color=color;tmp.alignment=TextAlignmentOptions.Center;tmp.raycastTarget=false;tmp.textWrappingMode=TextWrappingModes.Normal;return tmp;}
        static void Label(Transform p,string s,Vector3 pos,float width=.36f,float height=.052f,float size=17)
        {Box("EngravedNameplate",p,pos,new Vector3(width,.004f,height),paper);Text(p,s,pos+Vector3.up*.003f,width-.008f,height-.005f,size,new Color(.03f,.05f,.04f),new Vector3(90,0,0));}
        static void Poke(Component owner,Collider col)
        {var button=owner.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRBaseInteractable>();button.colliders.Clear();button.colliders.Add(col);var f=button.gameObject.AddComponent<XRPokeFilter>();f.pokeCollider=col;f.pokeInteractable=button;f.pokeConfiguration=new PokeThresholdDatumProperty(new PokeThresholdData{pokeDirection=PokeAxis.NegativeY,interactionDepthOffset=.006f,pokeAngleThreshold=80});}
        static void Trim(int i)
        {var t=Station(i,"ConsoleDetails_"+i);Box("FrontLip",t,new Vector3(0,-.07f,-.36f),new Vector3(.48f,.035f,.035f),metal);for(int x=0;x<2;x++)for(int z=0;z<2;z++)Box("PanelScrew",t,new Vector3(x==0?-.22f:.22f,.001f,z==0?-.28f:.28f),new Vector3(.009f,.003f,.009f),metal);for(int v=0;v<7;v++)Box("CabinetVent",t,new Vector3(-.14f+v*.045f,-.3f,-.365f),new Vector3(.025f,.12f,.006f),dark);}
        static void Header(Transform p,int task,string title)
        {Label(p,title,new Vector3(0,.005f,.28f),.44f,.055f,17);var light=Model("Bouton_Lumineux",p,new Vector3(.205f,.007f,.205f),1.2f);game.stationLamps[task]=light.GetComponentsInChildren<Renderer>().Last();}
        static void Gauge(Transform parent,Vector3 pos,int index,string name,float scale=1.3f,bool zone=true)
        {
            var g=Model("Cadran",parent,pos,scale,new Vector3(-45,0,0));
            g.Find("Cadran_21").gameObject.SetActive(false);
            if(zone)for(int i=14;i<=20;i++)g.Find("Cadran_"+i).gameObject.SetActive(false);
            var pointer=Group("LiveNeedle_"+name,g,new Vector3(0,.020f,0));Box("Needle",pointer,new Vector3(0,0,.023f),new Vector3(.0025f,.0015f,.051f),ink);game.needles[index]=pointer;
            for(int k=0;k<=4;k++){float a=(-120+k*60)*Mathf.Deg2Rad;Text(g,(k*(index==0?25:index==4?5:50)).ToString(),new Vector3(Mathf.Sin(a)*.048f,.019f,Mathf.Cos(a)*.048f),.021f,.012f,7,new Color(.02f,.025f,.02f),new Vector3(90,0,0));}
            if(zone)for(int k=0;k<7;k++){float a=(index==4?-24+k*10:-12+k*6)*Mathf.Deg2Rad;var mark=Box("SafeGreenArc",g,new Vector3(Mathf.Sin(a)*.059f,.019f,Mathf.Cos(a)*.059f),new Vector3(.005f,.001f,.006f),green);mark.transform.localEulerAngles=new Vector3(0,a*Mathf.Rad2Deg,0);}
            game.gaugeReadouts[index]=Text(g,index==0?"15 %":index==4?"3 bar":"120 °C",new Vector3(0,.022f,-.029f),.075f,.016f,9,new Color(.015f,.035f,.025f),new Vector3(90,0,0));
            Label(parent,name,pos+new Vector3(0,.12f,.06f),.16f,.034f,12);
        }
        static void BuildLever()
        {
            var s=Station(0,"01_PowerPrecision");Header(s,0,"01 • PUISSANCE");
            var model=Model("Levier_Puissance",s,new Vector3(-.10f,.005f,-.11f),.85f);
            var hinge=Group("LeverPivot",model,new Vector3(0,.05f,-.04f));
            var moving=Group("LeverHandle",hinge);
            for(int i=3;i<6;i++)model.Find("Levier_Puissance_"+i).SetParent(moving,true);
            var grip=model.GetComponentsInChildren<MeshRenderer>().First(r=>r.name=="Levier_Puissance_5");var col=grip.gameObject.AddComponent<BoxCollider>();col.center=grip.GetComponent<MeshFilter>().sharedMesh.bounds.center;col.size=grip.GetComponent<MeshFilter>().sharedMesh.bounds.size+Vector3.one*.015f;
            var lever=hinge.gameObject.AddComponent<PlantLever>();lever.game=plant;lever.control=PlantControl.Power;lever.handle=moving;lever.colliders.Clear();lever.colliders.Add(col);
            Gauge(s,new Vector3(.12f,.015f,.085f),0,"PUISSANCE",1.45f);
            Label(s,"45–60 % / 4 s",new Vector3(.12f,.006f,-.16f),.23f,.045f,14);
        }
        static void BuildProcedure()
        {
            var s=Station(1,"02_SwitchProcedure");Header(s,1,"02 • PROCÉDURE");
            var book=Model("Classeur_Procedures",s,new Vector3(0,.035f,.11f),1,new Vector3(-25,0,0));
            book.Find("Classeur_Procedures_1").gameObject.SetActive(false);
            Box("OpenProcedurePage",book,new Vector3(.008f,.052f,0),new Vector3(.208f,.004f,.285f),paper);
            book.Find("Classeur_Procedures_4").gameObject.SetActive(false);
            game.binder=Text(book,"PROCÉDURE 02\n\n1 VANNE A\n2 POMPE 2\n3 POMPE 1",new Vector3(.008f,.056f,0),.19f,.27f,16,new Color(.035f,.045f,.035f),new Vector3(90,0,0));
            string[] names={"VANNE A","POMPE 1","POMPE 2"};
            for(int i=0;i<3;i++)
            {var sw=Model("Interrupteur",s,new Vector3((i-1)*.145f,.01f,-.18f),1.65f);var h=Group("TogglePivot",sw,new Vector3(0,.012f,0));for(int j=2;j<=3;j++)sw.Find("Interrupteur_"+j).SetParent(h,true);game.switchHandles[i]=h;
            var col=sw.gameObject.AddComponent<BoxCollider>();col.center=new Vector3(0,.028f,0);col.size=new Vector3(.045f,.045f,.065f);var b=sw.gameObject.AddComponent<RepairInputButton>();b.game=game;b.task=RepairTask.Procedure;b.index=i;b.click=click;Poke(b,col);Label(s,names[i],new Vector3((i-1)*.145f,.005f,-.29f),.135f,.045f,11);}
        }
        static void StartButton(Transform s,string label,Vector3 pos,PlantAction action,Material color)
        {var m=Model("Bouton_Lumineux",s,pos,2);var cap=m.Find("Bouton_Lumineux_2");cap.GetComponent<Renderer>().sharedMaterial=color;var col=cap.gameObject.AddComponent<BoxCollider>();col.center=cap.GetComponent<MeshFilter>().sharedMesh.bounds.center;col.size=new Vector3(.04f,.018f,.04f);var b=m.gameObject.AddComponent<PlantPushButton>();b.game=plant;b.action=action;b.cap=cap;b.travel=.004f;b.clickSound=click;Poke(b,col);Label(s,label,pos+new Vector3(0,.003f,-.075f),.19f,.045f,14);}
        static void BuildStart()
        {
            var s=Station(2,"ShiftStartIntegrated");Label(s,"PRISE DE QUART",new Vector3(0,.005f,.28f),.43f);
            StartButton(s,"PRÊT / JOUER",new Vector3(-.12f,.01f,-.19f),PlantAction.BeginShift,green);StartButton(s,"TUTORIEL",new Vector3(.12f,.01f,-.19f),PlantAction.BeginTutorial,amber);
            var crt=Model("Ecran_CRT",s,new Vector3(0,.04f,.07f),1.7f,new Vector3(-40,0,0));
            crt.Find("Ecran_CRT_2").GetComponent<Renderer>().sharedMaterial=dark;
            game.localHint=Text(crt,"Attendre la consigne.",new Vector3(0,.043f,.003f),.157f,.104f,10,new Color(.55f,1,.65f),new Vector3(90,0,0));
            var note=Model("Post_It",s,new Vector3(.20f,.006f,.21f),1.1f);Text(note,"UNE PANNE\nÀ LA FOIS",new Vector3(0,.003f,0),.075f,.065f,11,new Color(.07f,.1f,.05f),new Vector3(90,0,0));
        }
        static void BuildFuses()
        {
            var s=Station(3,"03_FuseReplacement");Header(s,2,"03 • FUSIBLES");
            var box=Model("Boite_Fusibles",s,new Vector3(.015f,.008f,.08f),.78f,new Vector3(-25,0,0));
            Label(s,"LOGEMENT À REMPLIR",new Vector3(0,.008f,-.06f),.28f,.04f,12);
            var socket=Group("IlluminatedFuseSocket",box,new Vector3(-.03f,.066f,-.02f));
            var rim=Box("SocketRim",socket,Vector3.zero,new Vector3(.04f,.006f,.072f),amber);game.socketRim=rim.GetComponent<Renderer>();
            Box("SocketOpening",socket,new Vector3(0,.004f,0),new Vector3(.024f,.004f,.055f),dark);
            var trigger=socket.gameObject.AddComponent<BoxCollider>();trigger.isTrigger=true;trigger.size=new Vector3(.11f,.11f,.11f);trigger.center=new Vector3(0,.04f,0);
            var interactor=socket.gameObject.AddComponent<RepairFuseSocket>();interactor.game=game;interactor.showInteractableHoverMeshes=false;interactor.socketSnappingRadius=.08f;
            var attach=Group("FuseSeat",socket,new Vector3(0,.028f,0));interactor.attachTransform=attach;
            // A distinct press target provides the mouse fallback without occluding the trigger for hand placement.
            var target=Box("DesktopSocketTarget",box,new Vector3(-.03f,.057f,-.02f),new Vector3(.045f,.008f,.075f),dark,true);var input=target.AddComponent<RepairInputButton>();input.game=game;input.task=RepairTask.Fuse;Poke(input,target.GetComponent<Collider>());
            Box("FuseTray",s,new Vector3(0,.005f,-.22f),new Vector3(.43f,.02f,.13f),dark,true);
            string[] names={"R","B","V","J"};
            for(int i=0;i<4;i++)
            {
                var f=Group("SpareFuse_"+i,s,new Vector3(-.15f+i*.10f,.045f,-.22f));
                var tint=Mat("Fuse_"+i,RepairGameController.FuseColors[i],.2f);
                Box("CeramicBody",f,Vector3.zero,new Vector3(.035f,.035f,.075f),tint);
                for(int e=0;e<2;e++)Box("MetalContact",f,new Vector3(0,0,e==0?-.038f:.038f),new Vector3(.038f,.038f,.014f),metal);
                var col=f.gameObject.AddComponent<BoxCollider>();col.size=new Vector3(.05f,.05f,.10f);
                var rb=f.gameObject.AddComponent<Rigidbody>();rb.mass=.1f;rb.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
                var grab=f.gameObject.AddComponent<XRGrabInteractable>();grab.movementType=XRBaseInteractable.MovementType.Kinematic;grab.throwOnDetach=false;grab.colliders.Clear();grab.colliders.Add(col);grab.useDynamicAttach=true;
                var fuse=f.gameObject.AddComponent<RepairFuse>();fuse.color=i;fuse.game=game;game.fuses[i]=fuse;
                Label(s,names[i],new Vector3(-.15f+i*.10f,.018f,-.31f),.05f,.027f,12);
            }
        }
        static void BuildSensors()
        {
            var s=Station(4,"04_SensorComparison");Header(s,3,"04 • DIAGNOSTIC");
            for(int i=0;i<3;i++)
            {float x=(i-1)*.17f;Gauge(s,new Vector3(x,.015f,.07f),i+1,i==2?"SECOURS":"T"+(i+1),1.05f,false);var m=Model("Bouton_Lumineux",s,new Vector3(x,.01f,-.14f),1.5f);var cap=m.Find("Bouton_Lumineux_2");cap.GetComponent<Renderer>().sharedMaterial=paper;var col=cap.gameObject.AddComponent<BoxCollider>();col.center=cap.GetComponent<MeshFilter>().sharedMesh.bounds.center;col.size=new Vector3(.04f,.018f,.04f);var b=m.gameObject.AddComponent<RepairInputButton>();b.game=game;b.task=RepairTask.Sensors;b.index=i;b.cap=cap;b.click=click;Poke(b,col);}
            Label(s,"APPUYER SOUS LE CADRAN FAUX",new Vector3(0,.005f,-.27f),.44f,.055f,13);
        }
        static void BuildValve()
        {
            var s=Station(5,"05_PressureValve");Header(s,4,"05 • PRESSION");
            Gauge(s,new Vector3(0,.015f,.12f),4,"8–13 bar / 3 s",1.45f);
            var m=Model("Vanne",s,new Vector3(0,.02f,-.15f),.9f,new Vector3(-20,0,0));
            var wheel=Group("RotatingWheel",m);foreach(Transform c in m.Cast<Transform>().Where(t=>t!=wheel&&t.name!="Vanne_0").ToArray())c.SetParent(wheel,true);
            var valve=m.gameObject.AddComponent<RepairValve>();valve.game=game;valve.wheel=wheel;valve.Configure();valve.colliders.Clear();
            // Segment colliders preserve the hole, so either hand can grab the actual wheel rim.
            for(int i=0;i<12;i++){float a=i*30*Mathf.Deg2Rad;var t=Group("WheelGripCollider",wheel,new Vector3(Mathf.Cos(a)*.15f,.065f,Mathf.Sin(a)*.15f));t.localEulerAngles=new Vector3(0,-i*30,0);var c=t.gameObject.AddComponent<BoxCollider>();c.size=new Vector3(.042f,.05f,.09f);valve.colliders.Add(c);}
        }
        static void BuildRoomDetails()
        {
            var phone=Model("Telephone_Direction",details,new Vector3(-1.75f,.93f,.75f),1.5f,new Vector3(0,-45,0));
            for(int y=0;y<4;y++)for(int x=0;x<3;x++){var pos=new Vector3((x-1)*.022f,.074f,-.036f+y*.018f);Box("TelephoneKey",phone,pos,new Vector3(.017f,.005f,.013f),dark);Text(phone,(y*3+x+1).ToString(),pos+Vector3.up*.003f,.013f,.010f,6,new Color(.9f,.86f,.7f),new Vector3(90,0,0));}
            for(int i=0;i<24;i++){float a=i*.9f;Box("CoiledTelephoneCord",phone,new Vector3(-.14f+Mathf.Sin(a)*.009f,.03f+Mathf.Cos(a)*.009f,-.07f+i*.005f),new Vector3(.012f,.008f,.008f),dark);}
            Model("Gyrophare",details,new Vector3(0,.98f,1.55f),.75f);
            var schema=Model("Schema_Lumineux",details,new Vector3(-2.7f,1.9f,3.24f),.65f,new Vector3(0,180,0));
            Text(schema,"CIRCUITS AUXILIAIRES",new Vector3(0,.46f,-.05f),2.4f,.14f,70,new Color(.8f,.85f,.7f),new Vector3(0,180,0));
            Model("Chaise",details,new Vector3(-2.9f,0,-1.65f),1,new Vector3(0,25,0));
            var desk=Model("Pupitre_1m80",details,new Vector3(4.2f,0,.5f),1,new Vector3(0,90,0));
            Model("Panneau_Urgence_2_Cles",desk,new Vector3(0,.88f,0),1.4f,new Vector3(-15,0,0));
            Model("Curseur",details,new Vector3(-1.33f,.94f,.13f),1.2f,new Vector3(0,-75,0));
            Model("Molette",details,new Vector3(-1.4f,.94f,.25f),1.4f);
            // Dense, regular instrument banks along the front wall echo the reference without obstructing the panoramic glass.
            for(int side=0;side<2;side++)
            {var bank=Group("WallInstrumentBank_"+side,details,new Vector3(side==0?-3.5f:1.9f,.8f,2.9f));Box("BankCabinet",bank,new Vector3(0,.25f,.08f),new Vector3(1.3f,.7f,.35f),teal);Box("BankBase",bank,new Vector3(0,-.37f,.08f),new Vector3(1.3f,.75f,.35f),dark);
            for(int row=0;row<2;row++)for(int col=0;col<7;col++){var button=Model("Bouton_Lumineux",bank,new Vector3(-.52f+col*.175f,.12f+row*.22f,-.11f),1.25f,new Vector3(-90,0,0));button.GetComponentsInChildren<Renderer>().Last().sharedMaterial=green;}
            for(int g=0;g<4;g++)Model("Cadran",bank,new Vector3(-.49f+g*.325f,.51f,-.11f),1.45f,new Vector3(-90,0,0));}
            // Give the side desk solid worktops for loose accessories; all spare fuses stay inside the playable island.
            Box("PhoneSupport",details,new Vector3(-1.75f,.87f,.75f),new Vector3(.54f,.1f,.48f),teal);
            Box("PhoneCabinet",details,new Vector3(-1.75f,.4f,.75f),new Vector3(.48f,.8f,.42f),dark);
            for(int i=0;i<10;i++)Box("PhoneCabinetVent",details,new Vector3(-1.95f+i*.043f,.3f,.53f),new Vector3(.022f,.17f,.009f),metal);
            for(int x=0;x<8;x++)Box("FloorGroutX",details,new Vector3(-4.3f+x*.95f,.003f,-.4f),new Vector3(.006f,.002f,7.7f),dark);
            for(int z=0;z<8;z++)Box("FloorGroutZ",details,new Vector3(-.8f,.003f,-4.1f+z*.95f),new Vector3(7.5f,.002f,.006f),dark);
            Box("MissionCabinet",details,new Vector3(0,.55f,2.60f),new Vector3(1.65f,1.10f,.42f),teal);
            Box("MissionMonitorStand",details,new Vector3(0,1.14f,2.58f),new Vector3(.3f,.3f,.12f),metal);
            var bay=Group("TechnicalBayLabel",details,new Vector3(2.81f,2.55f,.4f),new Vector3(0,90,0));Text(bay,"LOCAL ALIMENTATION\nACCÈS INTERDIT",Vector3.zero,1.6f,.3f,55,new Color(.9f,.76f,.3f));
        }
        static void BuildDisplays()
        {
            Box("MissionScreenHousing",details,new Vector3(0,1.49f,2.55f),new Vector3(1.65f,.69f,.10f),dark);
            game.clock=Text(details,"PRÊT POUR LE QUART",new Vector3(0,1.72f,2.49f),1.55f,.10f,55,new Color(.52f,1,.68f));
            game.objective=Text(details,"UNE PANNE À LA FOIS",new Vector3(0,1.45f,2.49f),1.48f,.40f,44,new Color(.82f,.94f,.83f));
            game.summary=Text(details,"6 INTERVENTIONS • 3 CHANCES",new Vector3(0,1.20f,2.49f),1.55f,.09f,32,new Color(.95f,.72f,.26f));
            var wall=Group("SideInstructions",details,new Vector3(-4.54f,1.9f,.65f),new Vector3(0,-90,0));Box("InstructionMonitor",wall,new Vector3(0,0,.03f),new Vector3(2.4f,1.45f,.10f),dark);
            Text(wall,"COMMENT JOUER\n\n1. Lire la panne sur l'écran central.\n2. Repérer la lampe orange.\n3. Réparer avant la fin du délai.\n\nVert : zone correcte / réparation validée.\nOrange : poste à utiliser. Rouge : délai dépassé.\n\nPRÊT pour jouer • TUTORIEL pour s'entraîner.",new Vector3(0,0,-.03f),2.20f,1.28f,37,new Color(.72f,.86f,.75f));
        }
        static AudioSource Audio(string n,string file,bool loop,float volume)
        {var t=Group(n,details);var a=t.gameObject.AddComponent<AudioSource>();a.clip=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/NuclearShift/UserAssets/Audio/"+file);a.loop=loop;a.playOnAwake=loop;a.volume=volume;a.spatialBlend=0;return a;}
        static void BuildAudio(){game.ambience=Audio("RoomAmbience","01_ambiance_salle_controle.mp3",true,.10f);game.pump=Audio("CoolingPumps","02_pompe_refroidissement.mp3",true,.02f);game.alarm=Audio("IncidentSound","14_etincelles.mp3",false,.18f);game.shutdown=Audio("ShutdownSound","17_arret_urgence.mp3",false,.25f);}
        static void Lighting()
        {
            Lightmapping.Clear();
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new Color(.32f,.39f,.42f);RenderSettings.ambientEquatorColor=new Color(.26f,.30f,.28f);RenderSettings.ambientGroundColor=new Color(.13f,.15f,.13f);RenderSettings.reflectionIntensity=.3f;
            if(RenderSettings.sun!=null){RenderSettings.sun.intensity=.8f;RenderSettings.sun.color=new Color(.82f,.90f,1);}
            foreach(var r in deck.GetComponentsInChildren<Renderer>(true)){r.lightProbeUsage=UnityEngine.Rendering.LightProbeUsage.Off;r.reflectionProbeUsage=UnityEngine.Rendering.ReflectionProbeUsage.Off;}
            var light=Group("ConsoleSoftLight",details,new Vector3(0,2.8f,0)).gameObject.AddComponent<Light>();light.type=LightType.Point;light.intensity=3.5f;light.range=6;light.color=new Color(1,.93f,.78f);light.shadows=LightShadows.None;
            var bay=Group("TechnicalBaySoftLight",details,new Vector3(4.8f,2.7f,.8f)).gameObject.AddComponent<Light>();bay.type=LightType.Point;bay.intensity=3;bay.range=5;bay.color=new Color(.8f,.9f,1);
            DynamicGI.UpdateEnvironment();
        }
        [MenuItem("Nuclear Shift/Render detailed repair previews")]
        public static void Preview()
        {
            if(!AssetDatabase.IsValidFolder(Folder))return;
            var g=Object.FindAnyObjectByType<RepairGameController>();if(g!=null)g.Refresh();
            var cam=new GameObject("RepairPreviewCamera").AddComponent<Camera>();cam.nearClipPlane=.04f;cam.farClipPlane=700;cam.aspect=16f/9;cam.fieldOfView=68;
            var rig=Object.FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();var rs=rig.GetComponentsInChildren<Renderer>(true);var flags=rs.Select(r=>r.forceRenderingOff).ToArray();foreach(var r in rs)r.forceRenderingOff=true;
            try{Shot(cam,new Vector3(-.3f,74.1f,-1.5f),new Vector3(24,6,0),"Repair_Overview.png");Shot(cam,new Vector3(0,73.65f,-.1f),new Vector3(30,0,0),"Repair_PlayerView.png");Shot(cam,new Vector3(-.1f,73.7f,-.4f),new Vector3(32,-43,0),"Repair_LeverProcedure.png");Shot(cam,new Vector3(.1f,73.7f,-.4f),new Vector3(32,43,0),"Repair_FuseSensorsValve.png");}
            finally{for(int i=0;i<rs.Length;i++)rs[i].forceRenderingOff=flags[i];Object.DestroyImmediate(cam.gameObject);}AssetDatabase.Refresh();
        }
        static void Shot(Camera camera,Vector3 pos,Vector3 angles,string name)
        {camera.transform.SetPositionAndRotation(pos,Quaternion.Euler(angles));var rt=new RenderTexture(1920,1080,24);var previous=RenderTexture.active;var tex=new Texture2D(1920,1080,TextureFormat.RGB24,false);try{camera.targetTexture=rt;Canvas.ForceUpdateCanvases();camera.Render();camera.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1920,1080),0,0);tex.Apply();File.WriteAllBytes(Folder+"/"+name,tex.EncodeToPNG());}finally{camera.targetTexture=null;RenderTexture.active=previous;Object.DestroyImmediate(tex);rt.Release();Object.DestroyImmediate(rt);}}
    }
}


