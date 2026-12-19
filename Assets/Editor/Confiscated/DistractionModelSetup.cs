using System;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Confiscated.EditorTools
{
    /// <summary>
    /// Turns the Tripo models of the bouncy ball and the RC car into the prefabs the game looks for
    /// (Resources/Distractions/P_Ball and P_RCCar), drawn unlit from their colour maps like the other pickups.
    /// Touches no scene: until a model has been installed the game draws a stand-in made of primitives.
    /// </summary>
    public static class DistractionModelSetup
    {
        const string Folder="Assets/Resources/Distractions/";
        // Degrees to turn the car's FBX so its nose points along +Z. If it drives sideways or backwards, change this and run again.
        const float CarYaw=270;

        [MenuItem("Confiscated/Items/Install Distraction Models")]
        public static void Install()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Leave Play before installing models.");
            if(!AssetDatabase.IsValidFolder("Assets/Resources/Distractions"))AssetDatabase.CreateFolder("Assets/Resources","Distractions");
            bool ball=Make("BouncyBall","P_Ball",Distractions.BallSize,0),car=Make("RCCar","P_RCCar",Distractions.CarLength,CarYaw);
            AssetDatabase.SaveAssets();
            Debug.Log("[Distractions] Ball model "+(ball?"installed":"not found (BouncyBall.fbx)")+", RC car model "+(car?"installed":"not found (RCCar.fbx)")+
                ". They go in Assets/Art/Models/SchoolProps/Pickups/.");
        }
        static bool Make(string model,string prefab,float longest,float yaw)
        {
            if(!PickupModelSetup.Has(model))return false;
            var root=new GameObject(prefab);
            try
            {
                if(!PickupModelSetup.Place(root.transform,model,longest,0,yaw)){Debug.LogWarning("[Distractions] "+model+".fbx has no embedded colour map.");return false;}
                PrefabUtility.SaveAsPrefabAsset(root,Folder+prefab+".prefab");
                return true;
            }
            finally{Object.DestroyImmediate(root);}
        }
    }
}
