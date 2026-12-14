using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using RhythmHunter.FightDemo;
using RhythmHunter.RhythmDemo;

namespace RhythmHunter.FightDemoEditor
{
    [InitializeOnLoad]
    public static class FightLayerMusicValidation
    {
        const string Request = "Temp/LayerMusicValidation.request", Result = "Temp/LayerMusicValidation.result";
        const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
        static int step, stage, position;
        static double deadline, at;
        static IntPtr handle;
        static float frozen;
        static FightCombatController fight;
        static FmodBeatClock clock;
        static FightPauseController pause;
        static FMOD.Studio.EventInstance Instance => (FMOD.Studio.EventInstance)typeof(FmodBeatClock).GetField("musicInstance",Flags).GetValue(clock);
        static void Check(bool valid,string message) { if (!valid) throw new Exception(message); }
        static void Call(string name, params object[] args) => typeof(FightCombatController).GetMethod(name, Flags).Invoke(fight,args);
        static void Next(int next) { step=next; at=EditorApplication.timeSinceStartup; }
        static FMOD.Studio.EventInstance Layers => (FMOD.Studio.EventInstance)typeof(FmodBeatClock).GetField("layersInstance",Flags).GetValue(clock);
        static float OriginalVolume { get { Instance.getVolume(out float v); return v; } }
        static float LayerVolume { get { Layers.getVolume(out float v); return v; } }
        static float Parameter(string name) { Check(Layers.getParameterByName(name,out float v,out _) == FMOD.RESULT.OK, "Missing " + name); return v; }
        static void Click(string name)
        {
            foreach (var button in UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None))
                if (button.name==name) { button.onClick.Invoke(); return; }
            throw new Exception("Missing active button " + name);
        }
        static FightLayerMusicValidation() => EditorApplication.update += Poll;
        [MenuItem("Rhythm Hunter/Diagnostics/Validate Layer Music")]
        public static void Run() => File.WriteAllText(Request,"run");
        static void Poll()
        {
            if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            try
            {
                if (!EditorApplication.isPlaying)
                {
                    if (deadline != 0) { Finish("FAIL: Play mode ended early"); return; }
                    if (!EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.isPlaying=true;
                    return;
                }
                Application.runInBackground=true;
                if (deadline==0) deadline=EditorApplication.timeSinceStartup+110;
                Check(EditorApplication.timeSinceStartup<deadline,"Timeout");
                if (!fight)
                {
                    fight=UnityEngine.Object.FindFirstObjectByType<FightCombatController>(); if (!fight) return;
                    clock=fight.BeatClock; pause=fight.GetComponent<FightPauseController>();
                    typeof(FightCombatController).GetField("endBattleOnZeroHp",Flags).SetValue(fight,false);
                }
                if (fight.BattleEntranceRunning) return;
                if (fight.AwaitingBattleStart) { fight.TryBeginBattle(); return; }
                if (!clock.HasTimingAnchor) return;
                foreach (var enemy in fight.FeverEnemies) if (enemy) enemy.RestoreFullHealth();
                double elapsed=EditorApplication.timeSinceStartup-at;
                if (clock.TryGetLayerTimelinePositionMs(out int layerMs) && clock.TryGetRawTimelinePositionMs(out int rawMs))
                {
                    int drift=Math.Abs(layerMs-rawMs);
                    if (clock.OvertimeMusicEnabled) drift=Math.Min(drift,Math.Abs(drift-15868));
                    Check(drift<55,"Original/V2 drift: "+rawMs+" / "+layerMs);
                }
                if (step==0)
                {
                    Check(clock.LayeredMusicAvailable,"Layer bank failed to load");
                    if (File.ReadAllText(Request).Trim()=="reload")
                    {
                        pause.SetPaused(true); pause.RestartBattle();
                        fight=null; clock=null; pause=null; Next(20); return;
                    }
                    handle=Instance.handle;
                    if (File.ReadAllText(Request).Trim()=="original")
                        Check(fight.MusicVersion==BattleMusicVersion.Original,"Scene did not start in original mode");
                    fight.MusicVersion=BattleMusicVersion.Original; Next(1);
                }
                else if (step==1 && elapsed>.6)
                {
                    Check(!clock.MusicProgressionFilterAttached && OriginalVolume>0 && LayerVolume==0,"Original routing");
                    Check(LayerVolume==0,"Original must mute stems");
                    Instance.getDescription(out var originalDescription); originalDescription.getID(out var originalId);
                    Check(originalId==FMOD.GUID.Parse("{6eee4bf1-1dfb-4dbe-a009-827539738fb6}"),"Original must use authored event");
                    if (File.ReadAllText(Request).Trim()=="original")
                    {
                        Call("SetFeverSuspended",true); Call("BeginFeverPerformance"); Next(30); return;
                    }
                    fight.MusicVersion=BattleMusicVersion.Filtered; Next(2);
                }
                else if (step==30 && elapsed>1.5)
                {
                    Check(Instance.handle==handle && OriginalVolume>0 && LayerVolume==0 && !clock.MusicProgressionFilterAttached,"Fever changed original routing");
                    Call("EndFeverPerformance"); Call("SetFeverSuspended",false);
                    fight.ResetMusicTestSettings(); Next(31);
                }
                else if (step==31 && elapsed>2.8)
                {
                    Check(fight.MusicVersion==BattleMusicVersion.Original && OriginalVolume>0 && LayerVolume==0 && !clock.MusicProgressionFilterAttached,"Original routing changed after Fever/reset");
                    Finish("PASS: original event active at startup, during Fever and after reset; muted stems, no filter.");
                }
                else if (step==2 && elapsed>.6)
                {
                    Check(clock.MusicProgressionFilterAttached,"Filtered routing");
                    fight.MusicVersion=BattleMusicVersion.LayeredV2;
                    fight.MusicTesting=FightCombatController.MusicTestMode.ManualStage;
                    fight.ManualMusicStage=1; stage=1; Next(3);
                }
                else if (step==3 && elapsed>1.8)
                {
                    Check(!clock.MusicProgressionFilterAttached && Parameter("OriginalGainDb") < -79,"Layer routing");
                    Check(Math.Abs(fight.ComboMusicIntensity-(stage-1)/4f)<.01,"Manual stage " + stage);
                    Check(Instance.handle==handle && OriginalVolume==0 && LayerVolume>0,"Version switch recreated event or leaked original");
                    if (++stage<=5) { fight.ManualMusicStage=stage; Next(3); }
                    else { fight.ManualMusicStage=1; Next(4); }
                }
                else if (step==4 && elapsed>2.8)
                {
                    Check(fight.ComboMusicIntensity<.01,"Four-beat fall");
                    pause.SetPaused(true); pause.ShowMusicPage(true);
                    Click("升階 ＋ 0.5 拍"); Check(fight.MusicRiseBeats==2.5f,"Rise button"); Click("升階 − 0.5 拍");
                    Click("降階 ＋ 0.5 拍"); Check(fight.MusicFallBeats==4.5f,"Fall button"); Click("降階 − 0.5 拍");
                    clock.TryGetTimelinePositionMs(out position); frozen=fight.ComboMusicIntensity;
                    var buttons=UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None);
                    bool clicked=false;
                    foreach (var button in buttons) if (button.name=="Fever 高潮試聽") { button.onClick.Invoke(); clicked=true; }
                    Check(clicked,"ESC music test button missing");
                    fight.BattleMusicVolume=.3f;
                    ScreenCapture.CaptureScreenshot("Temp/LayerMusic-menu.png"); Next(5);
                }
                else if (step==5 && elapsed<.3)
                {
                    // Studio applies pause on its audio update; measure stability after that boundary.
                    clock.TryGetTimelinePositionMs(out position);
                }
                else if (step==5 && elapsed>.8)
                {
                    clock.TryGetTimelinePositionMs(out int now);
                    Check(clock.IsPaused && Math.Abs(now-position)<3 && fight.ComboMusicIntensity==frozen,
                        $"Pause advanced timeline/fade: {position} -> {now}, {frozen} -> {fight.ComboMusicIntensity}");
                    Check(Math.Abs(clock.MusicVolume-.3f)<.001,"Volume while paused");
                    pause.SetPaused(false); Next(6);
                }
                else if (step==6 && elapsed>1.8)
                {
                    Check(fight.ComboMusicIntensity>.99,"Fever preview resume");
                    Check(Math.Abs(Parameter("GuitarGainDb"))<.02,"Full stem level");
                    fight.MusicTesting=FightCombatController.MusicTestMode.Automatic;
                    Call("SetFeverSuspended",true); Call("BeginFeverPerformance"); Next(7);
                }
                else if (step==7 && elapsed>1.8)
                {
                    Check(fight.ComboMusicIntensity>.99,"Battle Fever must be full");
                    Call("EndFeverPerformance"); Call("SetFeverSuspended",false); Next(8);
                }
                else if (step==8 && elapsed>2.8)
                {
                    Check(fight.ComboMusicIntensity<.01,"Fever return to Combo");
                    pause.SetPaused(true); pause.ShowMusicPage(true);
                    int combo=fight.MusicComboCount;
                    Click("恢復音樂預設");
                    Check(fight.MusicVersion==BattleMusicVersion.Original && fight.MusicTesting==FightCombatController.MusicTestMode.Automatic &&
                        Mathf.Abs(fight.BattleMusicVolume-.673f)<.001 && fight.MusicComboCount==combo,"Reset settings changed gameplay or failed");
                    fight.MusicVersion=BattleMusicVersion.Filtered; pause.SetPaused(false); Next(10);
                }
                else if (step==10 && elapsed>.5)
                {
                    Check(Instance.handle==handle && clock.MusicProgressionFilterAttached && OriginalVolume>0 && LayerVolume==0,"V2 -> Filtered");
                    fight.MusicVersion=BattleMusicVersion.Original; Next(11);
                }
                else if (step==11 && elapsed>.5)
                {
                    Check(Instance.handle==handle && !clock.MusicProgressionFilterAttached,"Filtered -> Original");
                    fight.MusicVersion=BattleMusicVersion.LayeredV2; Next(12);
                }
                else if (step==12 && elapsed>.5)
                {
                    Check(Instance.handle==handle && Parameter("OriginalGainDb")<-79,"Original -> V2");
                    fight.BattleMusicVolume=0; Next(13);
                }
                else if (step==13 && elapsed>.3)
                {
                    Instance.getVolume(out float volume); Check(volume==0,"Mute failed");
                    clock.RestartMusic(); Next(9);
                }
                else if (step==9 && elapsed>1)
                {
                    Check(clock.LayeredMusicAvailable && clock.IsPlaying,"Bank restart");
                    clock.StopMusic(); Check(!clock.LayeredMusicAvailable,"Bank cleanup");
                    Finish("PASS: authored original event retained; synchronized V2; three versions switch in both directions; five manual stages; four-beat fall; ESC Fever/rise/fall/reset buttons; volume/mute; pause freezes timeline/fade; resume to Fever; battle Fever/full and return; bank restart/cleanup.");
                }
                else if (step==20)
                {
                    Check(clock.LayeredMusicAvailable && !clock.IsPaused && Time.timeScale==1,"Scene restart failed to restore bank/time");
                    Check(fight.MusicVersion==BattleMusicVersion.Original,"Scene restart did not restore original music");
                    fight.MusicVersion=BattleMusicVersion.LayeredV2; Next(21);
                }
                else if (step==21 && elapsed>.6)
                {
                    Check(clock.IsPlaying && Parameter("OriginalGainDb")<-79 && Mathf.Abs(Parameter("DrumsGainDb")-20*Mathf.Log10(.7f))<.01f,"V2 unavailable after scene restart");
                    Finish("PASS: actual RestartBattle scene reload from pause; time restored; isolated bank reloaded; default version restored; V2 switch and playback after reload.");
                }
            }
            catch(Exception ex) { Finish("FAIL step " + step + ": " + ex); }
        }
        static void Finish(string message)
        {
            File.WriteAllText(Result,message); File.Delete(Request);
            if (pause) pause.SetPaused(false);
            EditorApplication.isPlaying=false; deadline=0; step=0; fight=null; clock=null; pause=null;
        }
    }
}
