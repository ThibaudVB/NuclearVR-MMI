using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.UI;
using Object=UnityEngine.Object;

namespace NuclearShift.Editor
{
    public static class PlantMenusInstaller
    {
        const string ScenePath="Assets/NuclearShift/Outdoor/NuclearPlant.unity";
        static readonly Color Back=new Color(.045f,.065f,.095f,1),Panel=new Color(.12f,.17f,.23f),Ink=new Color(.94f,.95f,.93f),Accent=new Color(.48f,.66f,.80f);
        static TMP_FontAsset font;
        [MenuItem("Nuclear Shift/Menus/Install welcome and settings")]
        public static void Menu(){if(EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())Apply();}
        public static void Apply()
        {
            var scene=EditorSceneManager.OpenScene(ScenePath);
            var game=Object.FindObjectsByType<RepairGameController>(FindObjectsSortMode.None).First(g=>g.isActiveAndEnabled);
            if(game.GetComponentInChildren<PlantMenuController>(true)!=null){Debug.Log("Welcome and settings menus already installed.");return;}
            var rig=Object.FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();string before=EditorJsonUtility.ToJson(rig);
            var poses=rig.GetComponentsInChildren<Transform>(true).Select(t=>(t,t.localPosition,t.localRotation,t.localScale)).ToArray();
            if(!AssetDatabase.CopyAsset(ScenePath,AssetDatabase.GenerateUniqueAssetPath("Assets/NuclearShift/Outdoor/NuclearPlant_BeforeMenus.unity")))throw new InvalidOperationException("Scene backup failed");
            font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/VRTemplateAssets/Fonts/Inter/Inter-Regular SDF.asset");
            if(font==null)throw new InvalidOperationException("Existing Inter font missing");
            var mixer=PlantMenuAudioAssets.Ensure();
            var root=new GameObject("PlayerMenus").transform;root.SetParent(game.transform,false);
            var settings=root.gameObject.AddComponent<PlantPlayerSettings>();settings.game=game;settings.systems=game.GetComponent<RepairMapSystems>();settings.radio=game.GetComponentInChildren<RadioPlayer>();settings.xrRoot=rig.transform;settings.mixer=mixer;
            settings.machinesGroup=mixer.FindMatchingGroups("Machines").Single();settings.alertsGroup=mixer.FindMatchingGroups("Alerts").Single();settings.effectsGroup=mixer.FindMatchingGroups("Effects").Single();
            var flow=root.gameObject.AddComponent<PlantMenuController>();flow.settings=settings;flow.game=game;flow.plant=game.GetComponent<PlantGameController>();flow.playerCamera=rig.Camera;flow.xrRoot=rig.transform;
            if(flow.plant==null)throw new InvalidOperationException("Game start controller missing");
            var window=Canvas("WelcomeAndSettings",root,new Vector2(1080,900),rig.Camera);flow.window=window;
            window.position=new Vector3(0,1.53f,.70f);
            var backing=Image("Backing",window,Vector3.zero,new Vector2(1080,900),Back);Surface(backing.rectTransform,flow,new Vector2(1080,900));
            Image("Accent",window,new Vector3(0,448,-2),new Vector2(1080,4),Accent);
            flow.subtitle=Text("PageTitle",window,"NUCLEAR SHIFT",new Vector3(0,350,-12),new Vector2(940,75),44,Ink);
            var home=Rect("Home",window,Vector3.zero,new Vector2(1080,900));flow.homePage=home.gameObject;
            var play=Button(home,flow,"Play","JOUER",new Vector2(0,172),new Vector2(660,90),PlantMenuCommand.Play,true);flow.playLabel=play.label;
            flow.tutorialButton=Button(home,flow,"Tutorial","TUTORIEL",new Vector2(0,55),new Vector2(660,84),PlantMenuCommand.Tutorial).gameObject;
            Button(home,flow,"Settings","PARAMÈTRES",new Vector2(0,-62),new Vector2(660,84),PlantMenuCommand.Settings);
            Button(home,flow,"Quit","QUITTER",new Vector2(0,-179),new Vector2(660,84),PlantMenuCommand.Quit);
            Button(home,flow,"Close","FERMER",new Vector2(0,-330),new Vector2(240,56),PlantMenuCommand.Close);
            var options=Rect("Settings",window,Vector3.zero,new Vector2(1080,900));flow.settingsPage=options.gameObject;
            flow.percentages=new TMP_Text[6];flow.fills=new RectTransform[6];
            string[] labels={"VOLUME","RADIO","MACHINES","ALERTES","COMMANDES","VIBRATIONS"};
            for(int i=0;i<6;i++)
            {
                float y=220-i*78;var row=Rect(labels[i],options,new Vector3(0,y,0),new Vector2(980,70));
                Text("Label",row,labels[i],new Vector3(-315,0,-12),new Vector2(350,65),24,Ink,TextAlignmentOptions.MidlineLeft);
                var bar=Image("LevelTrack",row,new Vector3(-10,0,-12),new Vector2(200,9),new Color(.20f,.26f,.33f));
                var fill=Image("LevelFill",bar.rectTransform,Vector3.zero,new Vector2(200,9),Accent).rectTransform;
                fill.anchorMin=Vector2.zero;fill.anchorMax=Vector2.one;fill.offsetMin=fill.offsetMax=Vector2.zero;flow.fills[i]=fill;
                flow.percentages[i]=Text("Percent",row,"100 %",new Vector3(150,0,-12),new Vector2(100,60),28,Ink);
                var minus=Button(row,flow,"Decrease","-",new Vector2(280,0),new Vector2(76,62),PlantMenuCommand.Decrease);minus.option=(PlantOption)i;
                var plus=Button(row,flow,"Increase","+",new Vector2(410,0),new Vector2(76,62),PlantMenuCommand.Increase);plus.option=(PlantOption)i;
                Image("RowDivider",row,new Vector3(0,-39,-2),new Vector2(980,1),new Color(.38f,.47f,.57f,.22f));
            }
            Button(options,flow,"Back","RETOUR",new Vector2(-245,-295),new Vector2(300,66),PlantMenuCommand.Back,true);
            Button(options,flow,"Defaults","RÉINITIALISER",new Vector2(190,-295),new Vector2(350,66),PlantMenuCommand.Reset);
            var quit=Rect("QuitConfirmation",window,Vector3.zero,new Vector2(1080,900));flow.quitPage=quit.gameObject;
            Button(quit,flow,"ConfirmQuit","QUITTER",new Vector2(-200,-110),new Vector2(340,80),PlantMenuCommand.ConfirmQuit,true);
            Button(quit,flow,"CancelQuit","ANNULER",new Vector2(200,-110),new Vector2(340,80),PlantMenuCommand.CancelQuit);
            options.gameObject.SetActive(false);quit.gameObject.SetActive(false);window.gameObject.SetActive(false);
            var dock=Canvas("MenuAccess",root,new Vector2(210,72),rig.Camera);dock.position=new Vector3(-.54f,1.16f,.60f);dock.rotation=Quaternion.Euler(40,0,0);
            flow.accessDock=dock.gameObject;
            Button(dock,flow,"OpenMenu","MENU",Vector2.zero,new Vector2(210,72),PlantMenuCommand.Home);
            if(EditorJsonUtility.ToJson(rig)!=before||poses.Any(p=>p.t.localPosition!=p.localPosition||p.t.localRotation!=p.localRotation||p.t.localScale!=p.localScale))throw new InvalidOperationException("XR rig changed");
            ApplyAppearance(flow);
            EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            Debug.Log("MENU_INSTALL_PASS: welcome/settings/quit confirmation, 6 saved options, dedicated mixer, world-space ray/poke buttons and workstation access; existing game start actions and XR rig preserved.");
        }
        [MenuItem("Nuclear Shift/Menus/Refresh appearance")]
        public static void RefreshAppearanceMenu(){if(EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())RefreshAppearance();}
        public static void RefreshAppearance()
        {
            var scene=EditorSceneManager.OpenScene(ScenePath);
            var flow=Object.FindAnyObjectByType<PlantMenuController>();
            if(flow==null)throw new InvalidOperationException("Install menus first");
            ApplyAppearance(flow);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("MENU_STYLE_PASS: steel blue and off-white, one page title, essential labels only.");
        }
        static void ApplyAppearance(PlantMenuController flow)
        {
            var window=flow.window;
            window.Find("Backing").GetComponent<Image>().color=Back;
            window.Find("Accent").GetComponent<Image>().color=Accent;
            foreach(var text in flow.GetComponentsInChildren<TMP_Text>(true))text.color=Ink;
            foreach(var control in flow.GetComponentsInChildren<PlantMenuControl>(true))
            {
                if(control.face==null)continue;
                bool primary=control.command==PlantMenuCommand.Play||control.command==PlantMenuCommand.Back||control.command==PlantMenuCommand.ConfirmQuit;
                control.face.color=primary?Accent:Panel;
                if(control.label!=null)control.label.color=primary?Back:Ink;
            }
            foreach(var image in flow.settingsPage.GetComponentsInChildren<Image>(true))
            {
                if(image.name=="LevelFill")image.color=Accent;
                else if(image.name=="LevelTrack")image.color=new Color(.20f,.26f,.33f);
                else if(image.name=="RowDivider")image.color=new Color(.38f,.47f,.57f,.22f);
            }
            var oldTitle=window.Find("Title");if(oldTitle!=null){oldTitle.GetComponent<TMP_Text>().text="";oldTitle.gameObject.SetActive(false);}
            flow.subtitle.text="NUCLEAR SHIFT";flow.subtitle.fontSize=44;flow.subtitle.characterSpacing=0;
            flow.subtitle.rectTransform.localPosition=new Vector3(0,350,-12);flow.subtitle.rectTransform.sizeDelta=new Vector2(940,75);
            if(flow.settingsFootnote!=null){flow.settingsFootnote.text="";flow.settingsFootnote.gameObject.SetActive(false);}
            foreach(string name in new[]{"Question","Note"}){var t=flow.quitPage.transform.Find(name);if(t!=null){t.GetComponent<TMP_Text>().text="";t.gameObject.SetActive(false);}}
            foreach(var text in flow.settingsPage.GetComponentsInChildren<TMP_Text>(true))
            {
                if(text.text=="VOLUME GÉNÉRAL")text.text="VOLUME";
                if(text.text=="SONS DES COMMANDES")text.text="COMMANDES";
            }
        }
        static RectTransform Canvas(string name,Transform parent,Vector2 size,Camera camera)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(Canvas));var rect=go.GetComponent<RectTransform>();rect.SetParent(parent,false);rect.sizeDelta=size;rect.localScale=Vector3.one*.001f;
            var canvas=go.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;canvas.worldCamera=camera;canvas.sortingOrder=40;
            var raycaster=go.AddComponent<TrackedDeviceGraphicRaycaster>();raycaster.checkFor2DOcclusion=false;raycaster.checkFor3DOcclusion=false;return rect;
        }
        static RectTransform Rect(string name,Transform parent,Vector3 position,Vector2 size)
        {var go=new GameObject(name,typeof(RectTransform));var rect=go.GetComponent<RectTransform>();rect.SetParent(parent,false);rect.localPosition=position;rect.sizeDelta=size;return rect;}
        static Image Image(string name,Transform parent,Vector3 position,Vector2 size,Color color)
        {var rect=Rect(name,parent,position,size);var image=rect.gameObject.AddComponent<Image>();image.color=color;image.raycastTarget=false;return image;}
        static TMP_Text Text(string name,Transform parent,string content,Vector3 position,Vector2 size,float fontSize,Color color,TextAlignmentOptions alignment=TextAlignmentOptions.Center)
        {
            var rect=Rect(name,parent,position,size);var text=rect.gameObject.AddComponent<TextMeshProUGUI>();text.font=font;text.text=content;text.fontSize=fontSize;text.color=color;text.alignment=alignment;text.raycastTarget=false;text.textWrappingMode=TextWrappingModes.NoWrap;return text;
        }
        static PlantMenuControl Button(Transform parent,PlantMenuController flow,string name,string content,Vector2 position,Vector2 size,PlantMenuCommand command,bool primary=false)
        {
            var rect=Rect(name,parent,new Vector3(position.x,position.y,-8),size);
            var face=Image("Face",rect,new Vector3(0,0,-6),size,primary?Accent:Panel);
            face.raycastTarget=true;
            var text=Text("Label",face.rectTransform,content,new Vector3(0,0,-2),size,content.Length>12?25:30,primary?Back:Ink);
            var collider=rect.gameObject.AddComponent<BoxCollider>();collider.size=new Vector3(size.x,size.y,14);collider.isTrigger=true;
            var interactable=rect.gameObject.AddComponent<XRSimpleInteractable>();interactable.colliders.Clear();interactable.colliders.Add(collider);
            var stroke=rect.gameObject.AddComponent<PlantButtonStroke>();stroke.cap=face.rectTransform;stroke.localDirection=Vector3.forward;stroke.travel=4;stroke.surfacePoint=new Vector3(0,0,-8);
            var control=rect.gameObject.AddComponent<PlantMenuControl>();control.menu=flow;control.command=command;control.face=face;control.label=text;return control;
        }
        static void Surface(RectTransform rect,PlantMenuController flow,Vector2 size)
        {
            rect.GetComponent<Image>().raycastTarget=true;
            var collider=rect.gameObject.AddComponent<BoxCollider>();collider.size=new Vector3(size.x,size.y,6);collider.center=Vector3.forward*4;collider.isTrigger=true;
            var interactable=rect.gameObject.AddComponent<XRSimpleInteractable>();interactable.colliders.Clear();interactable.colliders.Add(collider);
            var stroke=rect.gameObject.AddComponent<PlantButtonStroke>();stroke.cap=rect;stroke.localDirection=Vector3.forward;stroke.travel=.001f;stroke.surfacePoint=Vector3.zero;
            var control=rect.gameObject.AddComponent<PlantMenuControl>();control.menu=flow;control.command=PlantMenuCommand.None;
        }
    }
}
