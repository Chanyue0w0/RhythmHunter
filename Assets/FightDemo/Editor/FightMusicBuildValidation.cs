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
            if(!File.Exists("Temp/MusicBuild.request")) return;
            File.Delete("Temp/MusicBuild.request");
            try
            {
                string path=Path.GetFullPath("Builds/CombatMusicV3/RhythmHunter.exe");
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                    scenes=new[]{"Assets/FightDemo/Scenes/Art2_FightScene.unity"}, locationPathName=path,
                    target=BuildTarget.StandaloneWindows64, options=BuildOptions.Development });
                File.WriteAllText("Temp/MusicBuild.result",report.summary.result+"; errors="+report.summary.totalErrors+"; "+path);
                if(report.summary.result!=BuildResult.Succeeded) UnityEngine.Debug.LogError("Music playtest build failed");
            }
            catch(Exception e) {File.WriteAllText("Temp/MusicBuild.result","FAIL: "+e);}
        }
    }
}
