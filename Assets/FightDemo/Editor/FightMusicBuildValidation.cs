using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;

namespace RhythmHunter.FightDemoEditor
{
    [InitializeOnLoad]
    public static class FightMusicBuildValidation
    {
        static FightMusicBuildValidation() => EditorApplication.update += Poll;
        static void Poll()
        {
            if(EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if(File.Exists("Temp/MusicRuntimeValidation.request")) {EditorApplication.isPlaying=true;return;}
            bool pulse = File.Exists("Temp/PulseBuild.request");
            string request = pulse ? "Temp/PulseBuild.request" : "Temp/MusicBuild.request";
            if(!File.Exists(request)) return;
            File.Delete(request);
            string result = pulse ? "Temp/PulseBuild.result" : "Temp/MusicBuild.result";
            try
            {
                string path=Path.GetFullPath(pulse ? "Builds/PulseQA/RhythmHunter.exe" : "Builds/CombatMusicV3/RhythmHunter.exe");
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                    scenes = pulse ? new[] { "Assets/FightDemo/Scenes/BarScene.unity", "Assets/FightDemo/Scenes/Art2_FightScene.unity" }
                        : new[] { "Assets/FightDemo/Scenes/Art2_FightScene.unity" },
                    locationPathName=path,
                    target=BuildTarget.StandaloneWindows64, options=BuildOptions.Development });
                File.WriteAllText(result,report.summary.result+"; errors="+report.summary.totalErrors+"; "+path);
                if(report.summary.result!=BuildResult.Succeeded) UnityEngine.Debug.LogError("Music playtest build failed");
            }
            catch(Exception e) {File.WriteAllText(result,"FAIL: "+e);}
        }
    }
}
