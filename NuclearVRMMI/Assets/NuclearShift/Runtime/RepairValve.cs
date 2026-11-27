using System.Collections.Generic;
using Unity.VRTemplate;
using UnityEngine;
namespace NuclearShift
{
    /// <summary>
    /// Vanne de réparation. La rotation à la main est gérée par le composant Unity
    /// <see cref="XRKnob"/> (VR Template) ; ce script relie sa valeur à la partie en cours.
    /// Le XRKnob tourne la roue de 0° (vanne fermée) à -degreesPerRange (vanne ouverte),
    /// donc valeur du knob = 1 - ouverture de la vanne.
    /// </summary>
    [RequireComponent(typeof(XRKnob))]
    public sealed class RepairValve : MonoBehaviour
    {
        public RepairGameController game;
        public Transform wheel;
        public Vector3 gripCenter;
        public float degreesPerRange=240f;
        XRKnob m_Knob;
        public XRKnob Knob=>m_Knob!=null?m_Knob:m_Knob=GetComponent<XRKnob>();
        public List<Collider> colliders=>Knob.colliders;
        public float Value=>game==null?.15f:game.Round.ValveValue;

        /// <summary>Applique au XRKnob la roue et la plage d'angle de cette vanne.</summary>
        public void Configure(){var k=Knob;if(k==null)return;k.handle=wheel;k.clampedMotion=true;k.maxAngle=0;k.minAngle=-degreesPerRange;k.positionTrackedRadius=.05f;}
        void Awake(){Configure();}
        void OnEnable(){if(Knob!=null)Knob.onValueChange.AddListener(OnKnobChanged);}
        void OnDisable(){if(m_Knob!=null)m_Knob.onValueChange.RemoveListener(OnKnobChanged);}
        // Seule la main fait tourner la vanne ; quand le knob est relâché c'est le jeu qui fait foi.
        void OnKnobChanged(float knobValue){if(Knob.isSelected)SetValue(1-knobValue);}
        public void SetValue(float value){if(game!=null)game.Round.SetValve(value);}
        void Update(){if(!Knob.isSelected&&!Mathf.Approximately(Knob.value,1-Value))Knob.value=1-Value;}
    }
}
