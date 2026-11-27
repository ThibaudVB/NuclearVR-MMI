using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
namespace NuclearShift.Editor
{
    public static partial class ControlRoomMapBuilder
    {
        static void WireNotebook(Transform frame)
        {
            var rb=frame.gameObject.AddComponent<Rigidbody>();rb.isKinematic=true;rb.useGravity=false;
            var grip=frame.gameObject.AddComponent<BoxCollider>();grip.center=new Vector3(0,.025f,0);grip.size=new Vector3(.23f,.04f,.31f);
            var grab=frame.gameObject.AddComponent<XRGrabInteractable>();grab.movementType=XRBaseInteractable.MovementType.Kinematic;grab.useDynamicAttach=true;grab.throwOnDetach=false;grab.colliders.Clear();grab.colliders.Add(grip);
            var book=frame.gameObject.AddComponent<RepairNotebook>();book.game=repairs;book.page=repairs.binder;repairs.binder=null;
            book.page.rectTransform.sizeDelta=new Vector2(185,225);book.page.transform.parent.localPosition=new Vector3(0,.058f,.015f);
            book.counter=Text(frame,"PageNumber","1 / 5",new Vector3(0,.06f,-.12f),new Vector2(.07f,.025f),12,new Color(.02f,.035f,.025f),Quaternion.Euler(90,0,0));
            for(int i=0;i<2;i++)
            {
                var t=G(i==0?"PreviousPage":"NextPage",frame,new Vector3(i==0?-.083f:.083f,.061f,-.12f));
                Box("PageTab",t,Vector3.zero,new Vector3(.042f,.008f,.035f),dark);
                var col=t.gameObject.AddComponent<BoxCollider>();col.size=new Vector3(.045f,.016f,.04f);
                var tab=t.gameObject.AddComponent<RepairNotebookTab>();tab.book=book;tab.direction=i==0?-1:1;Poke(tab,col,.002f);
                Text(t,"Arrow",i==0?"<":">",Vector3.up*.009f,new Vector2(.04f,.03f),22,new Color(.85f,.85f,.7f),Quaternion.Euler(90,0,0));
            }
            book.Refresh();
        }
        static void ButtonPlate(Transform frame,string label)
        {
            Box("ButtonLegendPlate",frame,new Vector3(0,.008f,-.062f),new Vector3(.115f,.004f,.045f),ivory);
            Text(frame,"ButtonLegend",label.Replace(" ","\n"),new Vector3(0,.011f,-.062f),new Vector2(.11f,.044f),11,new Color(.025f,.035f,.03f),Quaternion.Euler(90,0,0));
        }
    }
}

