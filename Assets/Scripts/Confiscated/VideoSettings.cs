using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Confiscated
{
    /// <summary>
    /// Graphics options for the full game: VSync, frame cap, render scale and shadow detail, kept in PlayerPrefs and applied before the
    /// first scene. VSync defaults to on, because both quality levels ship with vSyncCount 0 and no cap, which left the title and menus
    /// running flat out. The demo (DemoBuild.On) never applies any of this and keeps the project defaults. Resolution and full screen are
    /// set from the pause menu and remembered by Unity itself.
    /// </summary>
    public static class VideoSettings
    {
        const string VSyncKey="Confiscated.Video.VSync",CapKey="Confiscated.Video.FrameCap",ScaleKey="Confiscated.Video.RenderScale",ShadowKey="Confiscated.Video.LowShadows";
        public const float MinScale=.5f;
        /// <summary>Frames per second; 0 is no cap. Only used while VSync is off.</summary>
        public static readonly int[] Caps={0,30,60,90,120,144,165,240};
        public static bool Active=>!DemoBuild.On;
        static UniversalRenderPipelineAsset asset;
        static bool captured;static float baseScale;static int baseMain,baseExtra,baseVSync,baseRate;

        public static bool VSync{get=>PlayerPrefs.GetInt(VSyncKey,1)!=0;set{PlayerPrefs.SetInt(VSyncKey,value?1:0);Apply();}}
        public static int FrameCap{get=>Mathf.Max(0,PlayerPrefs.GetInt(CapKey,0));set{PlayerPrefs.SetInt(CapKey,Mathf.Max(0,value));Apply();}}
        public static float RenderScale{get=>Mathf.Clamp(PlayerPrefs.GetFloat(ScaleKey,1),MinScale,1);set{PlayerPrefs.SetFloat(ScaleKey,Mathf.Clamp(value,MinScale,1));Apply();}}
        /// <summary>Low halves the shadow maps and the number of ceiling lights that cast (see ShadowLightBudget).</summary>
        public static bool LowShadows{get=>Active&&PlayerPrefs.GetInt(ShadowKey,0)!=0;set{PlayerPrefs.SetInt(ShadowKey,value?1:0);Apply();}}
        public static void NextFrameCap(){int i=System.Array.IndexOf(Caps,FrameCap);FrameCap=Caps[(i+1)%Caps.Length];}

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset(){captured=false;asset=null;}
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void Apply()
        {
            if(!Active)return;
            Capture();
            bool sync=VSync;int cap=FrameCap;
            QualitySettings.vSyncCount=sync?1:0;
            Application.targetFrameRate=sync||cap==0?-1:cap;
            if(asset==null)return;
            bool low=LowShadows;
            asset.renderScale=baseScale*RenderScale;
            asset.mainLightShadowmapResolution=low?Mathf.Min(baseMain,1024):baseMain;
            asset.additionalLightsShadowmapResolution=low?Mathf.Min(baseExtra,2048):baseExtra;
        }
        static void Capture()
        {
            if(captured)return;captured=true;
            baseVSync=QualitySettings.vSyncCount;baseRate=Application.targetFrameRate;
            asset=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if(asset!=null){baseScale=asset.renderScale;baseMain=asset.mainLightShadowmapResolution;baseExtra=asset.additionalLightsShadowmapResolution;}
            #if UNITY_EDITOR
            // In the editor these writes land on the real project settings and the pipeline asset, so put them back when Play ends.
            UnityEditor.EditorApplication.playModeStateChanged-=Restore;UnityEditor.EditorApplication.playModeStateChanged+=Restore;
            #endif
        }
        #if UNITY_EDITOR
        static void Restore(UnityEditor.PlayModeStateChange change)
        {
            if(change!=UnityEditor.PlayModeStateChange.ExitingPlayMode||!captured)return;
            captured=false;QualitySettings.vSyncCount=baseVSync;Application.targetFrameRate=baseRate;
            if(asset!=null){asset.renderScale=baseScale;asset.mainLightShadowmapResolution=baseMain;asset.additionalLightsShadowmapResolution=baseExtra;}
        }
        #endif
    }
}
