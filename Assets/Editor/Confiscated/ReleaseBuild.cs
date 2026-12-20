using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Confiscated.EditorTools
{
    /// <summary>The performance-test package generates these even for ordinary player builds.</summary>
    public sealed class ReleaseHousekeeping : IPreprocessBuildWithReport
    {
        public int callbackOrder=>int.MaxValue;
        public void OnPreprocessBuild(BuildReport report)
        {
            if((report.summary.options&BuildOptions.IncludeTestAssemblies)!=0)return;
            foreach(string name in new[]{"PerformanceTestRunInfo.json","PerformanceTestRunSettings.json"})
            {
                string path="Assets/Resources/"+name;
                if(File.Exists(path))AssetDatabase.DeleteAsset(path);
            }
        }
    }

    /// <summary>Portable store candidate. Reports and debug symbols stay outside the upload folder.</summary>
    public static class ReleaseBuild
    {
        public const string ResultFile="../Builds/last_release_build.txt";
        [MenuItem("Confiscated/Build/Windows Store Candidate")]
        public static void Build()=>Build(false);
        /// <summary>The itch.io zip: the same game with Steamworks compiled out (DISABLESTEAMWORKS). The Steam build relaunches through
        /// Steam as app 5521710, which quits the game for anyone with Steam installed who doesn't own it, so never upload it to itch.</summary>
        [MenuItem("Confiscated/Build/Windows itch.io Candidate")]
        public static void BuildItch()=>Build(Kind.Itch);
        /// <summary>The Steam demo: the same scenes with CONFISCATED_DEMO defined (see DemoBuild). Upload it to the demo app's depot.</summary>
        [MenuItem("Confiscated/Build/Windows Demo Candidate")]
        public static void BuildDemo()=>Build(Kind.Demo);
        /// <summary>Plays the demo in the editor: adds or removes CONFISCATED_DEMO for Standalone (recompiles). Remove it before a full build.</summary>
        [MenuItem("Confiscated/Build/Toggle Demo Mode In Editor")]
        static void ToggleDemo()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Stop Play before switching demo mode.");
            var target=NamedBuildTarget.Standalone;
            var defines=PlayerSettings.GetScriptingDefineSymbols(target).Split(';').Where(d=>d.Length>0).ToList();
            bool on=!defines.Remove("CONFISCATED_DEMO");if(on)defines.Add("CONFISCATED_DEMO");
            PlayerSettings.SetScriptingDefineSymbols(target,string.Join(";",defines));
            Debug.Log("[ReleaseBuild] Demo mode in editor: "+(on?"ON":"OFF"));
        }
        [MenuItem("Confiscated/Build/Toggle Demo Mode In Editor",true)]
        static bool ToggleDemoCheck(){Menu.SetChecked("Confiscated/Build/Toggle Demo Mode In Editor",DemoBuild.On);return true;}
        enum Kind{Steam,Itch,Demo}
        static void Build(bool itch)=>Build(itch?Kind.Itch:Kind.Steam);
        static void Build(Kind kind)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Stop Play before building.");
            for(int i=0;i<SceneManager.sceneCount;i++)
                if(SceneManager.GetSceneAt(i).isDirty)throw new InvalidOperationException("Save the edited scene before building.");
            var scenes=EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray();
            var expected=new[]{"Assets/Scenes/StudioSplash.unity","Assets/Scenes/SchoolLayout.unity"};
            if(kind!=Kind.Demo&&DemoBuild.On)throw new InvalidOperationException("Demo mode is on in the editor (Confiscated/Build/Toggle Demo Mode In Editor). Turn it off before a full build.");
            if(!scenes.SequenceEqual(expected))throw new InvalidOperationException("Store build must launch StudioSplash then SchoolLayout. Check enabled scenes.");
            string root=Path.GetFullPath("../Builds/"+(kind==Kind.Itch?"Itch_":kind==Kind.Demo?"Demo_":"Release_")+DateTime.Now.ToString("yyyy-MM-dd_HHmmss"));
            string player=Path.Combine(root,"Windows");
            Directory.CreateDirectory(player);
            Directory.CreateDirectory(Path.GetDirectoryName(ResultFile));
            File.WriteAllText(ResultFile,"Building\n"+root+"\n");
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
                scenes=scenes,locationPathName=Path.Combine(player,"Confiscated.exe"),
                target=BuildTarget.StandaloneWindows64,extraScriptingDefines=kind==Kind.Itch?new[]{"DISABLESTEAMWORKS"}:kind==Kind.Demo?new[]{"CONFISCATED_DEMO"}:null,
                options=BuildOptions.CompressWithLz4HC|BuildOptions.DetailedBuildReport});
            var s=report.summary;
            string result=$"{s.result}\n{root}\nKind: {kind}\nSteam: {(kind==Kind.Itch?"compiled out (itch.io)":"on")}\nUTC: {DateTime.UtcNow:O}\nUnity: {Application.unityVersion}\nVersion: {PlayerSettings.bundleVersion}\nScenes: {string.Join(", ",scenes)}\nCompression: LZ4HC (lossless)\nBuild data: {s.totalSize/1048576f:F1} MiB\nTime: {s.totalTime}\nErrors: {s.totalErrors}; warnings: {s.totalWarnings}\n";
            File.WriteAllText(ResultFile,result);
            File.WriteAllText(Path.Combine(root,"BuildReport.txt"),result);
            File.WriteAllLines(Path.Combine(root,"BuildWarnings.txt"),report.steps.SelectMany(step=>step.messages)
                .Where(m=>m.type==LogType.Warning||m.type==LogType.Error||m.type==LogType.Exception)
                .Select(m=>m.type+": "+m.content).Distinct());
            if(s.result!=BuildResult.Succeeded)throw new InvalidOperationException("Store build failed; see "+ResultFile);
            // Burst writes *_DoNotShip; Unity 6.6 also writes *_BackUpThisFolder_ButDontShipItWithYourGame for Mono builds.
            foreach(string dir in Directory.GetDirectories(player,"*DoNotShip*").Concat(Directory.GetDirectories(player,"*DontShip*")))
                Directory.Move(dir,Path.Combine(root,Path.GetFileName(dir)));
            if(File.Exists(Path.Combine(player,"steam_appid.txt")))throw new InvalidOperationException("Do not ship steam_appid.txt in a store depot.");
            File.WriteAllText(Path.Combine(player,"README.txt"),
                (kind==Kind.Demo?"CONFISCATED! DEMO":"CONFISCATED!")+"\r\nWindows 64-bit\r\n\r\nExtract the entire ZIP, then run Confiscated.exe. Keep the executable,\r\nConfiscated_Data and all accompanying files together.\r\n\r\nKeyboard and mouse. Controls are shown in game. Escape opens the pause\r\nmenu for settings and Quit. Twitch audience features are optional.\r\nAn internet connection and Steam are not required for local play.\r\n\r\nFeedback and updates: https://drowth.itch.io/confiscated\r\n");
            var assets=report.packedAssets.SelectMany(p=>p.contents).GroupBy(a=>a.sourceAssetPath)
                .Select(g=>new{path=g.Key,size=g.Sum(a=>(long)a.packedSize)}).OrderByDescending(a=>a.size);
            File.WriteAllLines(Path.Combine(root,"PackedAssets.tsv"),new[]{"Bytes\tSource asset"}.Concat(assets.Select(a=>a.size+"\t"+a.path)));
            long bytes=Directory.GetFiles(player,"*",SearchOption.AllDirectories).Sum(p=>new FileInfo(p).Length);
            File.AppendAllText(ResultFile,$"Upload folder: {player}\nInstalled bytes: {bytes}\n");
            if(kind!=Kind.Itch)PointSteamUploadAt(kind,root,player);
            // Started by its exe, a Steam build hands over to Steam (SteamLeaderboard.RelaunchThroughSteam), which starts the
            // INSTALLED copy: the build "tested" is the old one (2026-12-20: new voice lines "missing" from a fresh build).
            // With SteamAppId set, Steam treats the exe as already launched by it, so THIS build runs. The launcher sits
            // beside the upload folder, not in it, so it never ships.
            string launcher=Path.Combine(root,"Play This Build.bat");
            if(kind!=Kind.Itch)
            {
                uint id=kind==Kind.Demo?DemoBuild.AppId:SteamLeaderboard.AppId;
                File.WriteAllText(launcher,"@echo off\r\nrem Runs THIS build. Started by its exe, a store build hands over to Steam, which starts the installed copy instead.\r\nset SteamAppId="+id+"\r\nset SteamGameId="+id+"\r\nstart \"\" \"%~dp0Windows\\Confiscated.exe\"\r\n");
                File.AppendAllText(ResultFile,"To test this build: "+launcher+" (the exe alone starts the copy Steam has installed)\n");
            }
            Debug.Log("[ReleaseBuild] Ready for testing: "+(kind==Kind.Itch?player:launcher+"  (do not start the exe directly: Steam would run the installed copy instead)"));
        }
        /// <summary>
        /// Rewrites ContentRoot and Desc in Tools/steam/app_build_&lt;app id&gt;.vdf so the steamcmd upload sends THIS build.
        /// Left to hand it was missed (2026-12-18: an upload re-sent the 8 November build, "0 files changed").
        /// </summary>
        static void PointSteamUploadAt(Kind kind,string root,string player)
        {
            string vdf=Path.GetFullPath("Tools/steam/app_build_"+(kind==Kind.Demo?DemoBuild.AppId:SteamLeaderboard.AppId)+".vdf");
            if(!File.Exists(vdf)){Debug.LogWarning("[ReleaseBuild] No Steam upload file at "+vdf+"; set ContentRoot by hand.");return;}
            var lines=File.ReadAllLines(vdf);
            for(int i=0;i<lines.Length;i++)
            {
                string t=lines[i].TrimStart();
                if(t.StartsWith("\"ContentRoot\""))lines[i]="\t\"ContentRoot\" \""+player.TrimEnd('\\','/')+"\\\"";
                else if(t.StartsWith("\"Desc\""))lines[i]="\t\"Desc\" \""+Path.GetFileName(root)+", "+PlaytestBuild.Commit()+"\"";
            }
            File.WriteAllText(vdf,string.Join("\n",lines)+"\n");
            File.AppendAllText(ResultFile,"Steam upload file: "+vdf+" (now points at this build)\n");
        }
    }
}
