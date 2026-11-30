using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
namespace NuclearShift.Editor
{
    public static partial class ControlRoomMapBuilder
    {
        static void WireNotebook(Transform frame)
        {
            var rb=frame.gameObject.AddComponent<Rigidbody>();rb.isKinematic=true;rb.useGravity=false;
            var grip=frame.gameObject.AddComponent<BoxCollider>();grip.center=new Vector3(0,.025f,0);grip.size=new Vector3(.25f,.06f,.33f);
            var grab=frame.gameObject.AddComponent<XRGrabInteractable>();grab.movementType=XRBaseInteractable.MovementType.Kinematic;grab.useDynamicAttach=true;grab.throwOnDetach=false;grab.colliders.Clear();grab.colliders.Add(grip);
            var book=frame.gameObject.AddComponent<RepairNotebook>();book.game=repairs;book.page=repairs.binder;repairs.binder=null;
            book.page.rectTransform.sizeDelta=new Vector2(185,225);book.page.transform.parent.localPosition=new Vector3(0,.058f,.015f);
            book.counter=Text(frame,"PageNumber","1 / 6",new Vector3(0,.06f,-.12f),new Vector2(.07f,.025f),12,new Color(.02f,.035f,.025f),Quaternion.Euler(90,0,0));
            for(int i=0;i<2;i++)
            {
                var t=G(i==0?"PreviousPage":"NextPage",frame,new Vector3(i==0?-.083f:.083f,.061f,-.12f));
                Box("PageTab",t,Vector3.zero,new Vector3(.042f,.008f,.035f),dark);
                var col=t.gameObject.AddComponent<BoxCollider>();col.size=new Vector3(.045f,.016f,.04f);
                var tab=t.gameObject.AddComponent<RepairNotebookTab>();tab.book=book;tab.direction=i==0?-1:1;Poke(tab,col,.002f);
                Text(t,"Arrow",i==0?"<":">",Vector3.up*.009f,new Vector2(.04f,.03f),22,new Color(.85f,.85f,.7f),Quaternion.Euler(90,0,0));
            }
            AddDrawnPages(frame,book);
            book.Refresh();
            // La tablette remplace le classeur dès que son modèle est dans le projet.
            if(TabletInstaller.Available)TabletInstaller.Convert(frame,repairs);
        }
        // Pages dessinées sans valeurs (ControlRoomMap/Journal/Journal_page1..6.png) : RepairNotebook y écrit
        // la consigne du quart et l'avancement en direct.
        static void AddDrawnPages(Transform frame,RepairNotebook book)
        {
            var images=new System.Collections.Generic.List<Texture2D>();
            for(int i=1;i<=RepairNotebook.PageCount;i++)
            {
                string path=Folder+"/Journal/Journal_page"+i+".png";
                if(AssetImporter.GetAtPath(path) is TextureImporter imp&&(imp.maxTextureSize!=1024||!imp.mipmapEnabled||imp.anisoLevel<4))
                {imp.textureType=TextureImporterType.Default;imp.mipmapEnabled=true;imp.maxTextureSize=1024;imp.anisoLevel=4;imp.sRGBTexture=true;imp.SaveAndReimport();}
                var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(path);if(tex==null)return;images.Add(tex);
            }
            book.images=images.ToArray();
            book.SetPageMaterial(AssetDatabase.LoadAssetAtPath<Material>(Folder+"/Materials/JournalPage.mat"));
        }
    }
}
