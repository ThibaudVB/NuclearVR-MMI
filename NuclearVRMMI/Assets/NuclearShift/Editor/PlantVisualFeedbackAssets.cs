using System;
using UnityEditor;
using UnityEngine;
namespace NuclearShift.Editor
{
    public static class PlantVisualFeedbackAssets
    {
        public const string Path="Assets/NuclearShift/Resources/NuclearShiftFeedback/VisualFeedbackInk.mat";
        [MenuItem("Nuclear Shift/Feedback/Prepare visual feedback material")]
        public static void Ensure()
        {
            if(AssetDatabase.LoadAssetAtPath<Material>(Path)!=null)return;
            var shader=Shader.Find("Universal Render Pipeline/Unlit");
            if(shader==null)throw new InvalidOperationException("URP Unlit shader missing");
            var material=new Material(shader){name="VisualFeedbackInk",enableInstancing=true};
            material.SetColor("_BaseColor",Color.white);
            AssetDatabase.CreateAsset(material,Path);AssetDatabase.SaveAssets();
            Debug.Log("Feedback material prepared: shader referenced by a Resources asset for Android builds.");
        }
    }
}
