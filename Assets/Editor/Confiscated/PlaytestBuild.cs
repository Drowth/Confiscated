using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Confiscated.EditorTools
{
    /// <summary>Windows playtest build of the enabled build scenes into ../Builds/Playtest_yyyy-MM-dd_HHmm, with a result file.</summary>
    public static class PlaytestBuild
    {
        public const string ResultFile="../Builds/last_playtest_build.txt";

        [MenuItem("Confiscated/Build/Windows Playtest Build")]
        public static void Build()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play before building.");
            var scenes=EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray();
            if(scenes.Length==0)throw new InvalidOperationException("No scenes are enabled in Build Settings.");
            // A playtest build is always the full game. Demo mode left ticked (Toggle Demo Mode In Editor) would quietly build
            // the demo instead: no torch sway, head bob, objective slip or Dark Mode story. Untick it here.
            bool wasDemo=ClearDemoDefine();
            string folder=Path.GetFullPath("../Builds/Playtest_"+DateTime.Now.ToString("yyyy-MM-dd_HHmm"));
            // Stamped into the build (BuildStamp, bottom-left for the first seconds and in the pause menu), so the build on
            // screen can be matched to the commit it was made from. Removed again afterwards: store builds carry no stamp.
            Directory.CreateDirectory("Assets/Resources");
            File.WriteAllText(StampAsset,"Playtest "+DateTime.Now.ToString("yyyy-MM-dd HH:mm")+"  "+Commit());AssetDatabase.ImportAsset(StampAsset);
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
                scenes=scenes,locationPathName=Path.Combine(folder,"Confiscated.exe"),
                target=BuildTarget.StandaloneWindows64,options=BuildOptions.CompressWithLz4HC});
            AssetDatabase.DeleteAsset(StampAsset);
            // Without steam_appid.txt beside the exe, SteamLeaderboard.RelaunchThroughSteam quits and Steam starts the INSTALLED
            // copy instead, so the "playtest" on screen is the old Steam build. Playtest folders are never uploaded (the store
            // build refuses this file), so it is safe here.
            if(report.summary.result==BuildResult.Succeeded)File.WriteAllText(Path.Combine(folder,"steam_appid.txt"),SteamLeaderboard.AppId.ToString());
            var s=report.summary;
            File.WriteAllText(ResultFile,$"{s.result}\n{folder}\nscenes: {string.Join(", ",scenes)}\nsize: {s.totalSize/1048576f:F0} MB\ntime: {s.totalTime}\nerrors: {s.totalErrors} warnings: {s.totalWarnings}\ngame: full{(wasDemo?" (demo mode was ticked in the editor; it has been unticked)":"")}\n");
            Debug.Log("[PlaytestBuild] "+s.result+" -> "+folder);
        }
        const string StampAsset="Assets/Resources/BuildStamp.txt";
        /// <summary>Short hash of the checked-out commit, read from .git (no git process needed); "no commit" if it can't be read.</summary>
        internal static string Commit()
        {
            try
            {
                string head=File.ReadAllText(".git/HEAD").Trim();
                if(!head.StartsWith("ref: "))return head.Substring(0,7);
                string name=head.Substring(5),loose=Path.Combine(".git",name);
                if(File.Exists(loose))return name.Substring(name.LastIndexOf('/')+1)+" "+File.ReadAllText(loose).Trim().Substring(0,7);
                foreach(var row in File.ReadAllLines(".git/packed-refs"))if(row.EndsWith(" "+name))return name.Substring(name.LastIndexOf('/')+1)+" "+row.Substring(0,7);
            }
            catch(Exception){}
            return "no commit";
        }
        /// <summary>Removes CONFISCATED_DEMO from the Standalone defines. True if it was there.</summary>
        static bool ClearDemoDefine()
        {
            var target=UnityEditor.Build.NamedBuildTarget.Standalone;
            var defines=PlayerSettings.GetScriptingDefineSymbols(target).Split(';').Where(d=>d.Length>0).ToList();
            if(!defines.Remove("CONFISCATED_DEMO"))return false;
            PlayerSettings.SetScriptingDefineSymbols(target,string.Join(";",defines));
            Debug.LogWarning("[PlaytestBuild] Demo mode was ticked. Unticked it: playtest builds are the full game.");
            return true;
        }
    }
    /// <summary>Says so, loudly, whenever Play starts with demo mode ticked: the demo hides every full-game-only change.</summary>
    [InitializeOnLoad]
    static class DemoModeReminder
    {
        static DemoModeReminder(){EditorApplication.playModeStateChanged+=change=>
        {
            if(change==PlayModeStateChange.EnteredPlayMode&&DemoBuild.On)
                Debug.LogWarning("[Confiscated] DEMO MODE is ticked: this Play session is the demo, so the run stops at two belongings and the library, Dark Mode and the secret ending are off. Untick Confiscated > Build > Toggle Demo Mode In Editor to play the full game.");
        };}
    }
}
