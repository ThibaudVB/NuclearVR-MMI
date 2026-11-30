using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using Object=UnityEngine.Object;
namespace NuclearShift.Editor
{
    public static partial class ControlRoomMapBuilder
    {
        static Transform root,model;
        static PlantGameController plant;
        static RepairGameController repairs;
        static RepairMapSystems systems;
        static Dictionary<string,MeshRenderer> parts;
        static TMP_FontAsset font;
        static AudioClip click;
        static Material dark,ivory,ink,lamp,green,amber;
        // Désactivé : ce menu reconstruit ou enregistre NuclearPlant.unity et écraserait la scène stable. Retirer "//" ci-dessous pour le réactiver.
        // [MenuItem("Nuclear Shift/Replace environment with control room map")]
        public static void Replace()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Exit Play first.");
            var scene=EditorSceneManager.GetActiveScene();
            if(!scene.path.EndsWith("/NuclearPlant.unity"))throw new InvalidOperationException("Open the NuclearPlant scene first.");
            EditorSceneManager.SaveScene(scene);
            string backup=AssetDatabase.GenerateUniqueAssetPath("Assets/NuclearShift/Outdoor/NuclearPlant_BeforeControlRoomMap.unity");
            if(!AssetDatabase.CopyAsset(scene.path,backup))throw new IOException("Backup failed.");
            var previous=GameObject.Find("SalleDeControle");if(previous!=null)Object.DestroyImmediate(previous);
            var rig=Object.FindAnyObjectByType<XROrigin>();if(rig==null)throw new InvalidOperationException("Tracked hands rig missing.");
            foreach(var obj in scene.GetRootGameObjects())
                if(obj!=rig.gameObject&&obj.GetComponent<UnityEngine.XR.Interaction.Toolkit.XRInteractionManager>()==null&&obj.GetComponent<UnityEngine.EventSystems.EventSystem>()==null)obj.SetActive(false);
            root=new GameObject("SalleDeControle").transform;
            plant=root.gameObject.AddComponent<PlantGameController>();repairs=root.gameObject.AddComponent<RepairGameController>();systems=root.gameObject.AddComponent<RepairMapSystems>();plant.repairs=repairs;systems.game=repairs;
            repairs.backupProcedure=true;repairs.segmentPowerGauge=true;repairs.Configure();
            repairs.needles=new Transform[5];repairs.gaugeReadouts=new TMP_Text[5];repairs.stationLamps=new Renderer[5];repairs.switchHandles=new Transform[3];repairs.fuses=new RepairFuse[4];
            systems.keys=new Transform[2];systems.pumpLamps=new Renderer[3];
            font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/VRTemplateAssets/Fonts/Inter/Inter-Regular SDF.asset");click=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/VRTemplateAssets/Audio/Button_22_click.wav");
            EnsureFolder(Folder+"/Materials");
            dark=Material("MapDark",new Color(.025f,.045f,.042f));ivory=Material("MapIvory",new Color(.80f,.79f,.66f));ink=Material("MapInk",new Color(.015f,.025f,.02f));lamp=Material("TaskLamp",new Color(.05f,.18f,.1f),true);green=Material("StartGreen",new Color(.08f,.65f,.22f),true);amber=Material("TutorialAmber",new Color(.85f,.38f,.015f),true);
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Source);if(prefab==null)throw new IOException("Missing supplied FBX.");
            model=((GameObject)PrefabUtility.InstantiatePrefab(prefab)).transform;model.SetParent(root,false);model.name="Supplied_SalleDemiCercle";PrefabUtility.UnpackPrefabInstance(model.gameObject,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
            parts=model.GetComponentsInChildren<MeshRenderer>(true).ToDictionary(r=>r.name);
            ConvertMaterials();
            RepairCurvedGeometry();
            foreach(var r in parts.Values){r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;r.shadowCastingMode=ShadowCastingMode.On;r.receiveShadows=true;if(r.name=="Voile_Air")r.gameObject.SetActive(false);}
            PrepareSurface();WireLever();WirePumps();WireFuses();WireValve();WireSensors();WireAuxiliaries();WireScreens();BuildLaunchPanel();BuildMissionDisplay();PhysicsBoundaries();Audio();Lights();FinishSurface();EnhanceEnvironment();
            rig.transform.SetPositionAndRotation(new Vector3(0,0,-.12f),Quaternion.identity);rig.CameraYOffset=1.65f;
            if(rig.CameraFloorOffsetObject!=null&&rig.CurrentTrackingOriginMode!=UnityEngine.XR.TrackingOriginModeFlags.Floor){var p=rig.CameraFloorOffsetObject.transform.localPosition;p.y=1.65f;rig.CameraFloorOffsetObject.transform.localPosition=p;}
            if(rig.Camera!=null){rig.Camera.transform.localRotation=Quaternion.identity;rig.Camera.farClipPlane=180;var pointer=root.gameObject.AddComponent<PlantDesktopPointer>();pointer.playerCamera=rig.Camera;rig.Camera.clearFlags=CameraClearFlags.SolidColor;rig.Camera.backgroundColor=new Color(.008f,.015f,.04f);}
            var status=root.gameObject.AddComponent<PlantHandStatus>();status.Refresh();
            repairs.Refresh();systems.Refresh();Validate();
            Lightmapping.Clear();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            File.WriteAllText(Folder+"/Integration.txt","SOURCE: Centrale_VR.zip / Modeles3D/fbx/salle_demi_cercle.fbx\nOriginal files preserved in ReferenceImports/CentraleVR.\nBackup: "+backup+"\nNative FBX geometry retained, control submeshes regrouped around physical pivots. Five screen values and bars update live.\nSequential repair game: lever precision, backup before P1, colored fuse socket, faulty sensor, pressure valve.\nAdditional controls: coolant flow slider, alarm acknowledgement, two emergency keys, grabbable phone receiver.\nStart/tutorial panel integrated at the inner rim. Quest Link hands/controller rig reused.\n");
            Render();Debug.Log("CONTROLROOM_MAP_COMPLETE: supplied semicircle replaced old environment; 5 games, all auxiliary controls, live screens, tutorial and tracked hands wired. "+backup);
        }
        static void EnsureFolder(string path){if(AssetDatabase.IsValidFolder(path))return;var parent=path.Substring(0,path.LastIndexOf('/'));EnsureFolder(parent);AssetDatabase.CreateFolder(parent,path.Substring(path.LastIndexOf('/')+1));}
        static Transform G(string name,Transform parent,Vector3 pos=default,Quaternion rotation=default){var t=new GameObject(name).transform;t.SetParent(parent,false);t.localPosition=pos;t.localRotation=rotation==default?Quaternion.identity:rotation;return t;}
        static MeshRenderer P(string group,int n=0)=>parts[group+"/"+n];
        // FBX mesh space is centimetres and Z-up; this frame exposes metre-based Y-up attachment coordinates.
        static Transform Frame(string key)
        {var source=P(key).transform;var t=G("Control_"+key,root);t.SetPositionAndRotation(source.position,source.rotation*Quaternion.Euler(90,0,0));t.localScale=source.lossyScale*.01f;foreach(var p in parts.Where(p=>p.Key.StartsWith(key+"/",StringComparison.Ordinal)).Select(p=>p.Value.transform))p.SetParent(t,true);LiftControl(t,key);return t;}
        static GameObject Box(string name,Transform parent,Vector3 pos,Vector3 size,Material mat,bool solid=false)
        {var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=name;g.transform.SetParent(parent,false);g.transform.localPosition=pos;g.transform.localScale=size;g.GetComponent<Renderer>().sharedMaterial=mat;if(!solid)Object.DestroyImmediate(g.GetComponent<Collider>());return g;}
        static BoxCollider MeshBox(MeshRenderer r,float padding=.006f)
        {var c=r.gameObject.AddComponent<BoxCollider>();var b=r.GetComponent<MeshFilter>().sharedMesh.bounds;c.center=b.center;var s=r.transform.lossyScale;c.size=b.size+new Vector3(padding/Mathf.Abs(s.x),padding/Mathf.Abs(s.y),padding/Mathf.Abs(s.z));return c;}
        static void Poke(Component owner,Collider collider,float depth=.004f)
        {var interactable=owner.GetComponent<XRBaseInteractable>();interactable.colliders.Clear();interactable.colliders.Add(collider);var f=interactable.gameObject.AddComponent<XRPokeFilter>();f.pokeInteractable=interactable;f.pokeCollider=collider;f.pokeConfiguration=new PokeThresholdDatumProperty(new PokeThresholdData{pokeDirection=PokeAxis.NegativeY,interactionDepthOffset=depth,pokeAngleThreshold=80});}
        static Material Material(string name,Color color,bool emissive=false,float metal=0,float smooth=.35f)
        {string path=Folder+"/Materials/"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);if(m==null){m=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(m,path);}m.SetColor("_BaseColor",color);m.SetFloat("_Metallic",metal);m.SetFloat("_Smoothness",smooth);m.enableInstancing=true;if(emissive){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",color*.7f);}else{m.DisableKeyword("_EMISSION");m.SetColor("_EmissionColor",Color.black);}EditorUtility.SetDirty(m);return m;}
        static void ConvertMaterials()
        {
            var palette=new Dictionary<string,Color>{
                {"Bureau_Vert",new Color(.16f,.36f,.38f)},{"Bureau_Vert_Fonce",new Color(.10f,.24f,.26f)},{"Mur",new Color(.42f,.46f,.45f)},{"Mur_Bas",new Color(.25f,.35f,.35f)},{"Armoire",new Color(.20f,.29f,.28f)},{"Sol",new Color(.21f,.24f,.25f)},{"Sol_Clair",new Color(.32f,.34f,.34f)},{"Plafond_Dalle",new Color(.44f,.46f,.43f)},
                {"Beige",new Color(.74f,.69f,.55f)},{"Gris_Sombre",new Color(.10f,.12f,.12f)},{"Noir",new Color(.015f,.022f,.025f)},{"Metal",new Color(.45f,.48f,.49f)},{"Blanc_Cadran",new Color(.86f,.84f,.74f)},{"Papier",new Color(.85f,.82f,.69f)},{"Rouge",new Color(.65f,.045f,.03f)},{"Jaune",new Color(.9f,.68f,.04f)},
                {"PostIt",new Color(.9f,.75f,.2f)},{"Classeur",new Color(.22f,.26f,.28f)},{"Liege",new Color(.25f,.17f,.10f)},{"Fusible_Bleu",RepairGameController.FuseColors[1]},{"Fusible_Vert",RepairGameController.FuseColors[2]},
                {"Voyant_Vert",new Color(.1f,.7f,.23f)},{"Voyant_Orange",new Color(.9f,.38f,.03f)},{"Voyant_Rouge",new Color(.85f,.04f,.02f)},{"Voyant_Eteint",new Color(.10f,.025f,.02f)},
                {"Tuile_Eteinte",new Color(.25f,.28f,.24f)},{"Tuile_Verte",new Color(.15f,.60f,.22f)},{"Tuile_Ambre",new Color(.75f,.4f,.04f)},{"Tuile_Rouge",new Color(.65f,.04f,.03f)},
                {"Ecran_Fond",new Color(.012f,.06f,.045f)},{"Ecran_Off",new Color(.045f,.075f,.055f)},{"Inscription",new Color(.8f,.87f,.72f)},{"Neon",new Color(.65f,.72f,.72f)},{"Ciel_Nuit",new Color(.008f,.014f,.035f)},{"Tour_Beton",new Color(.38f,.40f,.42f)},{"Fenetres_Lointaines",new Color(.7f,.52f,.19f)}};
            var converted=new Dictionary<string,Material>();
            foreach(var r in parts.Values)
            {r.sharedMaterials=r.sharedMaterials.Select(old=>{string name=old.name;if(converted.TryGetValue(name,out var mat))return mat;Color color=palette.TryGetValue(name,out var chosen)?chosen:old.color;bool emit=name.StartsWith("Voyant_")&&name!="Voyant_Eteint"||name.StartsWith("Tuile_")&&name!="Tuile_Eteinte"||name=="Neon"||name=="Inscription"||name=="Fenetres_Lointaines"||name=="Ciel_Nuit";mat=Material(name,color,emit,name=="Metal"?.65f:name.StartsWith("Bureau")?.12f:0,name.StartsWith("Bureau")?.33f:.3f);if(name=="Vitre"){mat.SetColor("_BaseColor",new Color(.25f,.35f,.45f,.025f));mat.SetFloat("_Surface",1);mat.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);mat.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);mat.SetFloat("_ZWrite",0);mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");mat.SetOverrideTag("RenderType","Transparent");mat.renderQueue=3000;}converted[name]=mat;return mat;}).ToArray();}
        }
        static TMP_Text Text(Transform parent,string name,string content,Vector3 pos,Vector2 metres,float size,Color color,Quaternion rotation=default)
        {var go=new GameObject(name,typeof(RectTransform),typeof(Canvas));var rect=go.GetComponent<RectTransform>();rect.SetParent(parent,false);rect.localPosition=pos;rect.localRotation=rotation==default?Quaternion.identity:rotation;rect.sizeDelta=metres*1000;rect.localScale=Vector3.one*.001f;go.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;var child=new GameObject("LiveText",typeof(RectTransform),typeof(TextMeshProUGUI));var cr=child.GetComponent<RectTransform>();cr.SetParent(rect,false);cr.sizeDelta=rect.sizeDelta;var text=child.GetComponent<TextMeshProUGUI>();text.font=font;text.fontSize=size;text.text=content;text.color=color;text.alignment=TextAlignmentOptions.Center;text.raycastTarget=false;text.textWrappingMode=TextWrappingModes.Normal;return text;}
        static void Marker(Transform frame,int task,Vector3 local)
        {var go=GameObject.CreatePrimitive(PrimitiveType.Cylinder);go.name="ActiveTaskLamp_"+(RepairTask)task;go.transform.SetParent(frame,false);go.transform.localPosition=local;go.transform.localScale=new Vector3(.026f,.004f,.026f);Object.DestroyImmediate(go.GetComponent<Collider>());go.GetComponent<Renderer>().sharedMaterial=lamp;repairs.stationLamps[task]=go.GetComponent<Renderer>();}
        static void WireLever()
        {
            var frame=Frame("Levier_Puissance_01");var pivot=G("PhysicalPowerLever",frame);pivot.position=P("Levier_Puissance_01",2).bounds.center;var handle=G("MovingLever",pivot);for(int i=3;i<=5;i++)P("Levier_Puissance_01",i).transform.SetParent(handle,true);
            var lever=pivot.gameObject.AddComponent<PlantLever>();lever.game=plant;lever.control=PlantControl.Power;lever.handle=handle;lever.colliders.Clear();lever.colliders.Add(MeshBox(P("Levier_Puissance_01",5),.012f));Marker(frame,0,new Vector3(.085f,.01f,0));
            systems.powerSegments=Enumerable.Range(1,12).Select(i=>P("Jauge_Puissance_01",i)).ToArray();
        }
        static void WirePumps()
        {
            for(int i=0;i<3;i++)
            {string name="Interrupteur_0"+(i+1);var frame=Frame(name);var pivot=G("PumpTogglePivot_"+i,frame);pivot.position=P(name,1).bounds.center;for(int part=2;part<=3;part++)P(name,part).transform.SetParent(pivot,true);repairs.switchHandles[i]=pivot;systems.pumpLamps[i]=P(name,6);
            var label = Text(frame, $"PumpLabel_P{i + 1}", $"P{i + 1}", new Vector3(0, .008f, -.041f), new Vector2(.04f, .016f), 13.333333f, new Color(1f, .9f, .53f), Quaternion.Euler(90, 0, 0));
            label.fontStyle = FontStyles.Bold;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            var col=frame.gameObject.AddComponent<BoxCollider>();col.center=frame.InverseTransformPoint(P(name,3).bounds.center);col.size=new Vector3(.045f,.04f,.05f);var button=frame.gameObject.AddComponent<RepairInputButton>();button.game=repairs;button.task=RepairTask.Procedure;button.index=i;button.click=click;Poke(button,col);if(i==0)Marker(frame,1,new Vector3(.035f,.01f,0));}
            var backup=Frame("Bouton_Lumineux_01");ButtonPlate(backup,"SECOURS POMPES");var backupInput=backup.gameObject.AddComponent<RepairInputButton>();backupInput.game=repairs;backupInput.task=RepairTask.Procedure;backupInput.index=3;backupInput.click=click;Poke(backupInput,MeshBox(P("Bouton_Lumineux_01",2)));
        }
        static void WireFuses()
        {
            var tray=Frame("Bac_Rechanges_01");var trayCol=P("Bac_Rechanges_01",0).gameObject.AddComponent<MeshCollider>();trayCol.sharedMesh=P("Bac_Rechanges_01",0).GetComponent<MeshFilter>().sharedMesh;
            for(int order=0;order<4;order++)
            {int first=1+order*3,color=order==2?3:order==3?2:order;var body=P("Bac_Rechanges_01",first);var f=G("GrabbableFuse_"+color,root);f.SetPositionAndRotation(body.bounds.center,tray.rotation);for(int k=0;k<3;k++)P("Bac_Rechanges_01",first+k).transform.SetParent(f,true);
            var col=f.gameObject.AddComponent<BoxCollider>();col.size=new Vector3(.042f,.037f,.065f);var rb=f.gameObject.AddComponent<Rigidbody>();rb.mass=.08f;rb.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;var grab=f.gameObject.AddComponent<XRGrabInteractable>();grab.movementType=XRBaseInteractable.MovementType.Kinematic;grab.throwOnDetach=false;grab.useDynamicAttach=true;grab.colliders.Clear();grab.colliders.Add(col);var fuse=f.gameObject.AddComponent<RepairFuse>();fuse.game=repairs;fuse.color=color;repairs.fuses[color]=fuse;}
            var box=Frame("Boite_Fusibles_01");var target=P("Boite_Fusibles_01",12);var socket=G("ColorCodedFuseSocket",root);socket.SetPositionAndRotation(target.bounds.center+box.up*.012f,box.rotation);
            var rim=Box("IlluminatedSocketRim",socket,Vector3.zero,new Vector3(.045f,.006f,.075f),lamp);repairs.socketRim=rim.GetComponent<Renderer>();Box("DarkSocketOpening",socket,Vector3.up*.004f,new Vector3(.026f,.004f,.055f),dark);
            var trigger=socket.gameObject.AddComponent<BoxCollider>();trigger.isTrigger=true;trigger.size=new Vector3(.12f,.12f,.12f);trigger.center=Vector3.up*.035f;var xr=socket.gameObject.AddComponent<RepairFuseSocket>();xr.game=repairs;xr.showInteractableHoverMeshes=false;xr.socketSnappingRadius=.075f;xr.attachTransform=G("FuseSeatedPose",socket,Vector3.up*.025f);
            var mouseTarget=G("SocketMouseAndPokeTarget",socket,-Vector3.up*.009f);var colTarget=mouseTarget.gameObject.AddComponent<BoxCollider>();colTarget.size=new Vector3(.04f,.008f,.07f);var button=mouseTarget.gameObject.AddComponent<RepairInputButton>();button.game=repairs;button.task=RepairTask.Fuse;Poke(button,colTarget);Marker(box,2,new Vector3(.16f,.07f,-.10f));
        }
        static void WireValve()
        {
            var frame=Frame("Vanne_01");var wheel=G("RotatingValveWheel",frame);foreach(int i in Enumerable.Range(1,6))P("Vanne_01",i).transform.SetParent(wheel,true);
            var valve=frame.gameObject.AddComponent<RepairValve>();valve.game=repairs;valve.wheel=wheel;valve.Configure();valve.colliders.Clear();
            // Use the supplied ring's actual orientation; segmented boxes leave its centre open.
            var center=frame.InverseTransformPoint(P("Vanne_01",1).bounds.center);valve.gripCenter=center;
            for(int i=0;i<12;i++){float a=i*30*Mathf.Deg2Rad;var t=G("RimGrip_"+i,wheel,center+new Vector3(Mathf.Cos(a)*.15f,0,Mathf.Sin(a)*.15f),Quaternion.Euler(0,-i*30,0));var col=t.gameObject.AddComponent<BoxCollider>();col.size=new Vector3(.065f,.07f,.10f);valve.colliders.Add(col);}
            systems.pressureSegments=Enumerable.Range(1,12).Select(i=>P("Jauge_Pression_01",i)).ToArray();Marker(frame,4,new Vector3(.19f,.02f,0));
        }
        static void WireSensors()
        {
            for(int i=0;i<3;i++)
            {string name="Cadran_0"+(i+1);var frame=Frame(name);
            var pose = sensorPoses[i];
            frame.SetLocalPositionAndRotation(pose.position, pose.rotation);
            P(name,21).gameObject.SetActive(false);var pivot=G("LiveSensorNeedle_"+i,frame,new Vector3(0,.021f,0));Box("Needle",pivot,new Vector3(0,0,.017f),new Vector3(.0018f,.0012f,.039f),ink);repairs.needles[i+1]=pivot;
            repairs.gaugeReadouts[i+1]=Text(frame,"SensorValue_"+i,((char)('A'+i)).ToString(),new Vector3(0,.014f,-.073f),new Vector2(.082f,.020f),20,new Color(1f,.9f,.53f),Quaternion.Euler(90,0,0));
            repairs.gaugeReadouts[i+1].fontStyle = TMPro.FontStyles.Bold;
            repairs.gaugeReadouts[i+1].textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            var col=frame.gameObject.AddComponent<BoxCollider>();col.center=new Vector3(0,.023f,0);col.size=new Vector3(.104f,.015f,.104f);var button=frame.gameObject.AddComponent<RepairInputButton>();button.game=repairs;button.task=RepairTask.Sensors;button.index=i;button.click=click;Poke(button,col);if(i==1)Marker(frame,3,new Vector3(.07f,.012f,0));}
        }
        static void WireAuxiliaries()
        {
            var alarm=Frame("Bouton_Lumineux_02");ButtonPlate(alarm,"ACQUIT. ALARME");var ack=alarm.gameObject.AddComponent<RepairAuxButton>();ack.systems=systems;ack.action=RepairAuxAction.Acknowledge;Poke(ack,MeshBox(P("Bouton_Lumineux_02",2)));
            var sliderFrame=Frame("Curseur_01");var sliderGrip=G("MovingFlowSlider",sliderFrame);sliderGrip.position=P("Curseur_01",2).bounds.center;P("Curseur_01",2).transform.SetParent(sliderGrip,true);P("Curseur_01",3).transform.SetParent(sliderGrip,true);var slider=sliderFrame.gameObject.AddComponent<RepairFlowSlider>();slider.systems=systems;slider.grip=sliderGrip;slider.colliders.Clear();slider.colliders.Add(MeshBox(P("Curseur_01",2),.012f));
            var emergency=Frame("Panneau_Urgence_2_Cles_01");
            for(int i=0;i<2;i++){int stem=i==0?30:35,head=stem+1;var anchor=G("EmergencyKey_"+i,emergency);anchor.position=P("Panneau_Urgence_2_Cles_01",stem).bounds.center;var moving=G("KeyTurn_"+i,anchor);P("Panneau_Urgence_2_Cles_01",stem).transform.SetParent(moving,true);P("Panneau_Urgence_2_Cles_01",head).transform.SetParent(moving,true);systems.keys[i]=moving;var key=anchor.gameObject.AddComponent<RepairAuxButton>();key.systems=systems;key.action=i==0?RepairAuxAction.KeyOne:RepairAuxAction.KeyTwo;Poke(key,MeshBox(P("Panneau_Urgence_2_Cles_01",head),.018f));}
            var phone=Frame("Telephone_Direction_01");var receiver=G("DirectionPhoneReceiver",root);receiver.SetPositionAndRotation(P("Telephone_Direction_01",3).bounds.center,phone.rotation);for(int i=3;i<=5;i++)P("Telephone_Direction_01",i).transform.SetParent(receiver,true);var phoneCollider=receiver.gameObject.AddComponent<BoxCollider>();phoneCollider.size=new Vector3(.27f,.055f,.07f);var rb=receiver.gameObject.AddComponent<Rigidbody>();rb.useGravity=false;rb.isKinematic=true;var grab=receiver.gameObject.AddComponent<XRGrabInteractable>();grab.movementType=XRBaseInteractable.MovementType.Kinematic;grab.throwOnDetach=false;grab.useDynamicAttach=true;grab.colliders.Clear();grab.colliders.Add(phoneCollider);receiver.gameObject.AddComponent<RepairPhoneReceiver>().systems=systems;systems.phoneLamp=P("Telephone_Direction_01",7);
            var binder=Frame("Classeur_Procedures_01");P("Classeur_Procedures_01",1).gameObject.SetActive(false);P("Classeur_Procedures_01",4).gameObject.SetActive(false);foreach(var p in parts.Where(p=>p.Key.StartsWith("Procedure_01/")))p.Value.gameObject.SetActive(false);
            Box("OpenProcedureSheet",binder,new Vector3(0,.052f,0),new Vector3(.21f,.005f,.29f),ivory);repairs.binder=Text(binder,"LiveProcedure","PROCÉDURE POMPES",new Vector3(.005f,.056f,0),new Vector2(.19f,.27f),16,new Color(.02f,.035f,.025f),Quaternion.Euler(90,0,0));WireNotebook(binder);
        }
        static void WireScreens()
        {
            string[] fixedValues={"Inscription_400 kV","Inscription_155 bar","Inscription_52 %","Inscription_284 °C","Inscription_18 m³/s"};
            systems.screenSegments=new Renderer[50];
            for(int i=0;i<5;i++)
            {string key="Ecran_Valeur_0"+(i+1);var frame=Frame(key);if(parts.TryGetValue(fixedValues[i],out var old))old.gameObject.SetActive(false);
            var text=Text(frame,"LiveMetric_"+i,"--",new Vector3(0,.039f,0),new Vector2(.31f,.07f),32,new Color(.70f,1,.76f),Quaternion.Euler(90,0,0));
            if(i==0)systems.tension=text;if(i==1)repairs.gaugeReadouts[4]=text;if(i==2)repairs.gaugeReadouts[0]=text;if(i==3)systems.temperature=text;if(i==4)systems.flow=text;
            for(int j=0;j<10;j++)systems.screenSegments[i*10+j]=P("Barre_Ecran_0"+(i+1),j);}
        }
        static void BuildLaunchPanel()
        {
            var panel=G("IntegratedReadyAndTutorialPanel",root,new Vector3(0,.766f,.64f),Quaternion.Euler(-12.5f,0,0));Box("RecessedStartPlate",panel,Vector3.zero,new Vector3(.34f,.012f,.17f),dark);
            for(int i=0;i<2;i++){var prefab=UserGlbImport.Prefab("Bouton_Lumineux");var t=Object.Instantiate(prefab,panel).transform;t.name=i==0?"ReadyButton":"TutorialButton";t.localPosition=new Vector3(i==0?-.085f:.085f,.008f,.01f);t.localRotation=Quaternion.identity;t.localScale=Vector3.one*1.65f;var cap=t.GetComponentsInChildren<MeshRenderer>().Single(r=>r.name=="Bouton_Lumineux_2");cap.sharedMaterial=i==0?green:amber;var button=t.gameObject.AddComponent<PlantPushButton>();button.game=plant;button.action=i==0?PlantAction.BeginShift:PlantAction.BeginTutorial;button.cap=cap.transform;button.travel=.004f;button.clickSound=click;Poke(button,MeshBox(cap,.008f));Text(panel,"StartLabel_"+i,i==0?"PRÊT":"TUTORIEL",new Vector3(i==0?-.085f:.085f,.01f,-.055f),new Vector2(.15f,.032f),16,new Color(.86f,.9f,.75f),Quaternion.Euler(90,0,0));}
        }
        static void BuildMissionDisplay()
        {
            var panel=G("IntegratedMissionMonitor",root,new Vector3(0,1.68f,1.3f));Box("MonitorFrame",panel,Vector3.zero,new Vector3(1.06f,.44f,.045f),dark);var grip=Box("MonitorGrip",panel,new Vector3(0,-.235f,0),new Vector3(.30f,.035f,.055f),ink,true);var rb=panel.gameObject.AddComponent<Rigidbody>();rb.isKinematic=true;rb.useGravity=false;var grab=panel.gameObject.AddComponent<XRGrabInteractable>();grab.trackRotation=true;grab.matchAttachRotation=true;grab.attachEaseInTime=0;grab.throwOnDetach=false;grab.useDynamicAttach=true;grab.movementType=XRBaseInteractable.MovementType.Kinematic;grab.colliders.Clear();grab.colliders.Add(grip.GetComponent<Collider>());panel.gameObject.AddComponent<RepairMovableMonitor>();
            repairs.clock=Text(panel,"ShiftAndFaultTimer","PRÊT POUR LE QUART",new Vector3(0,.15f,-.025f),new Vector2(1,.07f),30,new Color(.5f,1,.6f));repairs.objective=Text(panel,"CurrentInstruction","UNE PANNE À LA FOIS",new Vector3(0,0,-.025f),new Vector2(1,.24f),25,new Color(.8f,.95f,.8f));repairs.summary=Text(panel,"LivesAndProgress","3 CHANCES",new Vector3(0,-.16f,-.025f),new Vector2(1,.06f),19,new Color(1,.65f,.19f));

        }
        static void PhysicsBoundaries()
        {
            var floor=G("PlayableFloor",root,new Vector3(0,-.055f,0));floor.gameObject.AddComponent<BoxCollider>().size=new Vector3(5,.1f,4.4f);
            foreach(var r in parts.Values.Where(r=>r.name.StartsWith("Pupitre_Demi_Cercle_01/")))r.gameObject.AddComponent<MeshCollider>().sharedMesh=r.GetComponent<MeshFilter>().sharedMesh;
            foreach(var p in new[]{new Vector3(-2.5f,1.45f,0),new Vector3(2.5f,1.45f,0),new Vector3(0,1.45f,-2.2f),new Vector3(0,1.45f,2.2f)}){var wall=G("RoomBoundary",root,p);wall.gameObject.AddComponent<BoxCollider>().size=Mathf.Abs(p.x)>1?new Vector3(.1f,2.9f,4.4f):new Vector3(5,2.9f,.1f);}
        }
        static AudioSource Sound(string name,string file,bool loop,float volume)
        {var t=G(name,root);var a=t.gameObject.AddComponent<AudioSource>();if(file!=null)a.clip=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/NuclearShift/UserAssets/Audio/"+file);a.loop=loop;a.playOnAwake=loop&&file!=null;a.volume=volume;return a;}
        static void Audio(){repairs.ambience=Sound("RoomAmbience","01_ambiance_salle_controle.mp3",true,.10f);repairs.pump=Sound("CoolingPump","02_pompe_refroidissement.mp3",true,.06f);repairs.alarm=Sound("IncidentAlarm","14_etincelles.mp3",false,.18f);repairs.shutdown=Sound("SafeShutdown","17_arret_urgence.mp3",false,.25f);systems.phoneRing=Sound("TelephoneRing",null,true,.3f);}
        static void Lights()
        {
            RenderSettings.skybox=null;RenderSettings.fog=true;RenderSettings.fogColor=new Color(.015f,.025f,.06f);RenderSettings.fogMode=FogMode.Linear;RenderSettings.fogStartDistance=80;RenderSettings.fogEndDistance=200;RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.16f,.20f,.27f);RenderSettings.reflectionIntensity=.22f;
            var moon=G("NightMoon",root,Vector3.up*10,Quaternion.Euler(55,-20,0)).gameObject.AddComponent<Light>();moon.type=LightType.Directional;moon.intensity=.35f;moon.color=new Color(.5f,.65f,1);RenderSettings.sun=moon;systems.dayNightSun=moon;systems.skyPanel=P("Ciel_01");
            var lights=new List<Light>();foreach(var p in new[]{new Vector3(0,2.55f,.7f),new Vector3(-1.4f,2.6f,-.6f),new Vector3(1.4f,2.6f,-.6f)}){var l=G("CeilingWorkLight",root,p).gameObject.AddComponent<Light>();l.type=LightType.Point;l.intensity=2.5f;l.range=4;l.color=new Color(.85f,.94f,1);lights.Add(l);}systems.roomLights=lights.ToArray();
            var task=G("WarmConsoleLight",root,new Vector3(0,1.9f,.2f)).gameObject.AddComponent<Light>();task.type=LightType.Point;task.intensity=.7f;task.range=2.5f;task.color=new Color(1,.85f,.6f);
            systems.alarmLights=new Light[2];for(int i=0;i<2;i++){var l=G("RedCrisisLight_"+i,root,new Vector3(i==0?-1.6f:1.6f,2.35f,.7f)).gameObject.AddComponent<Light>();l.type=LightType.Point;l.color=new Color(1,.025f,.01f);l.range=4;l.enabled=false;systems.alarmLights[i]=l;}
            systems.towerLamps=parts.Values.Where(r=>r.name.StartsWith("Tour_Refroidissement")&&r.sharedMaterials.Any(m=>m.name=="Voyant_Rouge")).Cast<Renderer>().ToArray();
            systems.towerFloodlights=new Light[2];for(int i=1;i<=2;i++){var tower=P("Tour_Refroidissement_0"+i);var pos=tower.bounds.center;var l=G("TowerFloodlight_"+i,root,new Vector3(pos.x,9,pos.z-13)).gameObject.AddComponent<Light>();l.type=LightType.Point;l.range=35;l.intensity=75;l.color=new Color(.8f,.88f,1);systems.towerFloodlights[i-1]=l;}
        }
        public static void Validate()
        {
            var game=Object.FindAnyObjectByType<RepairGameController>();if(game==null)throw new InvalidOperationException("No active game.");
            if(game.stationLamps.Any(x=>x==null)||game.fuses.Any(x=>x==null)||game.switchHandles.Any(x=>x==null)||game.clock==null||game.objective==null)throw new InvalidOperationException("Missing game references.");
            if(game.GetComponentsInChildren<PlantLever>().Length!=1||game.GetComponentsInChildren<RepairValve>().Length!=1||game.GetComponentsInChildren<RepairFlowSlider>().Length!=1||game.GetComponentsInChildren<RepairFuseSocket>().Length!=1)throw new InvalidOperationException("Missing physical controls.");
            foreach(var input in game.GetComponentsInChildren<XRBaseInteractable>())if(input.colliders.Count==0)throw new InvalidOperationException("Missing collider: "+input.name);
            Physics.SyncTransforms();if(!Physics.Raycast(new Vector3(0,.2f,-.12f),Vector3.down,out var hit,.5f)||hit.collider.name!="PlayableFloor")throw new InvalidOperationException("Spawn floor missing.");
            File.WriteAllText(Folder+"/Validation.txt",RepairRoundChecks.Run()+"\nPASS: active map, five stations, start/tutorial, one power lever, one valve, one flow slider, four fuses, one socket, all XR colliders, spawn floor.\n");
        }
        [MenuItem("Nuclear Shift/Render supplied control room map")]
        public static void Render()
        {
            var rig=Object.FindAnyObjectByType<XROrigin>();var rs=rig.GetComponentsInChildren<Renderer>(true);var old=rs.Select(r=>r.forceRenderingOff).ToArray();foreach(var r in rs)r.forceRenderingOff=true;
            File.WriteAllText(Folder+"/RigPose.txt","Origin: "+rig.transform.position+" Camera: "+rig.Camera.transform.position+" Camera local: "+rig.Camera.transform.localPosition+" Floor offset: "+rig.CameraFloorOffsetObject.transform.localPosition+" Origin mode: "+rig.CurrentTrackingOriginMode);
            var cam=new GameObject("MapPreviewCamera").AddComponent<Camera>();cam.nearClipPlane=.025f;cam.farClipPlane=160;cam.aspect=16f/9;cam.fieldOfView=80;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.008f,.015f,.04f);
            try{Capture(cam,new Vector3(0,1.65f,-.12f),new Vector3(16,0,0),"Capture_PlayerView.png");Capture(cam,new Vector3(0,2.15f,-1.6f),new Vector3(24,0,0),"Capture_Overview.png");Capture(cam,new Vector3(0,1.65f,-.12f),new Vector3(-8,0,0),"Capture_Exterior.png");Capture(cam,new Vector3(.02f,1.6f,-.18f),new Vector3(27,-50,0),"Capture_LeftControls.png");Capture(cam,new Vector3(-.02f,1.6f,-.18f),new Vector3(27,50,0),"Capture_RightControls.png");}
            finally{for(int i=0;i<rs.Length;i++)rs[i].forceRenderingOff=old[i];Object.DestroyImmediate(cam.gameObject);}AssetDatabase.Refresh();
        }
        static void Capture(Camera cam,Vector3 pos,Vector3 angles,string name)
        {cam.transform.SetPositionAndRotation(pos,Quaternion.Euler(angles));var rt=new RenderTexture(1920,1080,24);var prior=RenderTexture.active;var tex=new Texture2D(1920,1080,TextureFormat.RGB24,false);try{cam.targetTexture=rt;Canvas.ForceUpdateCanvases();cam.Render();cam.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1920,1080),0,0);tex.Apply();File.WriteAllBytes(Folder+"/"+name,tex.EncodeToPNG());}finally{cam.targetTexture=null;RenderTexture.active=prior;Object.DestroyImmediate(tex);rt.Release();Object.DestroyImmediate(rt);}}
    }
}





