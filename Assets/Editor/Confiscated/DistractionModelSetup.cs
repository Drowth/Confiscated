using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace Confiscated.EditorTools
{
    /// <summary>
    /// Turns the models of the bouncy ball and the RC car into the prefabs the game looks for
    /// (Resources/Distractions/P_Ball and P_RCCar), drawn unlit from their embedded colour map like the other pickups.
    /// Touches no scene: until a model has been installed the game draws a stand-in made of primitives.
    /// </summary>
    public static class DistractionModelSetup
    {
        const string Models="Assets/Art/Models/SchoolProps/Pickups/",Materials="Assets/Art/Materials/",Folder="Assets/Resources/Distractions/";

        [MenuItem("Confiscated/Items/Install Distraction Models")]
        public static void Install()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Leave Play before installing models.");
            AssetDatabase.Refresh();
            if(!AssetDatabase.IsValidFolder("Assets/Resources/Distractions"))AssetDatabase.CreateFolder("Assets/Resources","Distractions");
            bool ball=Make("BouncyBall","P_Ball",Distractions.BallSize,false),car=Make("RCCar","P_RCCar",Distractions.CarLength,true);
            AssetDatabase.SaveAssets();
            Debug.Log("[Distractions] Ball model "+(ball?"installed":"not found (BouncyBall.fbx)")+", RC car model "+(car?"installed":"not found (RCCar.fbx)")+
                ". They go in "+Models+".");
        }
        static bool Make(string model,string prefab,float longest,bool car)
        {
            string fbx=Models+model+".fbx";
            var importer=AssetImporter.GetAtPath(fbx) as ModelImporter;if(importer==null)return false;
            // Readable so the car's nose can be found from its shape below.
            if(!importer.isReadable){importer.isReadable=true;importer.SaveAndReimport();}
            var material=Paint(model,importer);
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(fbx);if(asset==null)return false;
            var root=new GameObject(prefab);
            try
            {
                // The holder carries yaw, scale and offset; the model beneath keeps the importer's own axis correction.
                var holder=new GameObject("Pickup model").transform;holder.SetParent(root.transform,false);
                var instance=(GameObject)PrefabUtility.InstantiatePrefab(asset,holder);
                foreach(var r in instance.GetComponentsInChildren<Renderer>())
                {
                    if(material!=null)r.sharedMaterial=material;
                    r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
                }
                foreach(var c in instance.GetComponentsInChildren<Collider>())Object.DestroyImmediate(c);
                var renderers=holder.GetComponentsInChildren<Renderer>();if(renderers.Length==0)return false;
                if(car)holder.localRotation=Quaternion.Euler(0,NoseYaw(holder),0);
                var size=Measure(renderers).size;holder.localScale=Vector3.one*(longest/Mathf.Max(size.x,size.y,size.z));
                var bounds=Measure(renderers);holder.position+=new Vector3(-bounds.center.x,-bounds.min.y,-bounds.center.z);
                PrefabUtility.SaveAsPrefabAsset(root,Folder+prefab+".prefab");
                if(material==null)Debug.LogWarning("[Distractions] "+model+".fbx has no embedded colour map; it keeps its own material.");
                return true;
            }
            finally{Object.DestroyImmediate(root);}
        }
        static Bounds Measure(Renderer[] renderers)
        {
            var bounds=renderers[0].bounds;foreach(var r in renderers)bounds.Encapsulate(r.bounds);return bounds;
        }
        /// <summary>
        /// Degrees to turn the car so its nose points along +Z, whichever way the file was exported. The car is longer than
        /// it is wide, and its tall parts (the roll bar and the aerial) are at the back.
        /// </summary>
        static float NoseYaw(Transform holder)
        {
            var points=new List<Vector3>();
            foreach(var f in holder.GetComponentsInChildren<MeshFilter>())
                if(f.sharedMesh!=null)foreach(var v in f.sharedMesh.vertices)points.Add(f.transform.TransformPoint(v));
            if(points.Count==0)return 0;
            var b=new Bounds(points[0],Vector3.zero);foreach(var p in points)b.Encapsulate(p);
            bool alongX=b.size.x>b.size.z;float top=b.max.y-b.size.y*.2f;double lean=0;int tall=0;
            foreach(var p in points)if(p.y>=top){lean+=alongX?p.x-b.center.x:p.z-b.center.z;tall++;}
            bool rearIsPositive=tall>0&&lean>0;
            return alongX?(rearIsPositive?90:270):(rearIsPositive?180:0);
        }
        /// <summary>An unlit material from the model's embedded colour texture, extracted beside the other pickups' maps.</summary>
        static Material Paint(string model,ModelImporter importer)
        {
            string folder=Models+"Textures/"+model;
            if(!Directory.Exists(folder)||Images(folder).Length==0)
            {
                Directory.CreateDirectory(folder);AssetDatabase.Refresh();
                if(!importer.ExtractTextures(folder))return null;
                AssetDatabase.Refresh();
            }
            string colour=Images(folder).FirstOrDefault();if(colour==null)return null;
            var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(colour);if(texture==null)return null;
            string path=Materials+"M_Pickup_"+model+".mat";var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            var unlit=Shader.Find("Universal Render Pipeline/Unlit");
            if(material==null){material=new Material(unlit);AssetDatabase.CreateAsset(material,path);}
            material.shader=unlit;material.SetTexture("_BaseMap",texture);material.SetColor("_BaseColor",Color.white);
            EditorUtility.SetDirty(material);return material;
        }
        static string[] Images(string folder)=>Directory.GetFiles(folder)
            .Where(f=>(f.EndsWith(".png",StringComparison.OrdinalIgnoreCase)||f.EndsWith(".jpg",StringComparison.OrdinalIgnoreCase))&&
                Path.GetFileName(f).IndexOf("normal",StringComparison.OrdinalIgnoreCase)<0)
            .Select(f=>f.Replace('\\','/')).ToArray();
    }
}
