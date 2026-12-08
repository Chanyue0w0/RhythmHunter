using System;
using System.IO;
using System.Reflection;
using RhythmHunter.FightDemo;
using RhythmHunter.RhythmDemo;
using UnityEditor;
using UnityEngine;

namespace RhythmHunter.FightDemoEditor
{
    [InitializeOnLoad]
    public static class FightComboMusicValidation
    {
        const string Request = "Temp/ComboMusicValidation.request", Result = "Temp/ComboMusicValidation.result";
        const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
        static int step, savedCount;
        static double deadline, at, musicAt;
        static long submitted = long.MinValue;
        static float savedIntensity;
        static bool sawHop;
        static FightCombatController fight;
        static FightScenePresenter presenter;
        static FmodBeatClock clock;
        static FightComboMusicValidation() => EditorApplication.update += Poll;
        static void Check(bool value, string message) { if (!value) throw new Exception(message); }
        static object Call(object target, string method, params object[] args) => target.GetType().GetMethod(method, Flags).Invoke(target, args);
        static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, Flags).GetValue(target);

        [MenuItem("Rhythm Hunter/Diagnostics/Validate Combo Music")]
        public static void Run() => File.WriteAllText(Request, "run");

        static void ValidateModel()
        {
            {
                var model = new FightMusicCombo();
                model.SetEligible(true);
                Check(model.Accept(0) && model.Count == 1, "First beat");
                Check(!model.Accept(0) && model.Count == 1, "Duplicate must not increment");
                Check(model.Accept(10000) && model.Count == 2, "Skipped beats must retain combo");
                model.SetEligible(false); model.Miss();
                Check(model.Count == 2 && !model.Accept(10001), "Suspension changed combo");
                model.SetEligible(true);
                Check(model.Accept(10002) && model.Count == 3, "Resume must retain combo");
                model.Miss(); Check(model.Count == 0, "Miss reset");
                model.Accept(10003); model.SetEligible(false); model.Break();
                Check(model.Count == 0, "Damage must break even while input is suspended");
                model.Reset(); Check(model.Count == 0 && model.Accept(0) == false, "Reset");
            }
        }

        static void Poll()
        {
            if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            try
            {
                if (!EditorApplication.isPlaying)
                {
                    if (deadline != 0) { Finish("FAIL: Play mode ended early"); return; }
                    if (!EditorApplication.isPlayingOrWillChangePlaymode)
                    { ValidateModel(); EditorApplication.isPlaying = true; }
                    return;
                }
                Application.runInBackground = true;
                if (deadline == 0) deadline = EditorApplication.timeSinceStartup + 100;
                Check(EditorApplication.timeSinceStartup < deadline, "Timeout step " + step);
                if (!fight)
                {
                    fight = UnityEngine.Object.FindFirstObjectByType<FightCombatController>();
                    if (!fight) return;
                    presenter = fight.GetComponent<FightScenePresenter>(); clock = fight.BeatClock;
                    fight.MusicVersion = File.ReadAllText(Request).Trim()=="layers" ? BattleMusicVersion.LayeredV2 : BattleMusicVersion.Filtered;
                    typeof(FightCombatController).GetField("endBattleOnZeroHp", Flags).SetValue(fight, false);
                    fight.SetFrontHeroHealthSystemEnabled(false); // Isolate intentional damage checks from enemy attacks.
                }
                if (fight.BattleEntranceRunning) return;
                if (fight.AwaitingBattleStart) { fight.TryBeginBattle(); return; }
                Check(!fight.BattleEnded, "Unexpected battle end");
                if (!fight.TryGetMusicBeatPosition(out double now)) return;
                var hud = Field<RectTransform>(presenter, "comboHud");
                if (hud && hud.localScale.x > 1.01f) sawHop = true;
                if (step == 0)
                {
                    Check(fight.MusicComboCount == 0 && hud && !hud.gameObject.activeSelf, "Zero HUD must be hidden");
                    Check(fight.MusicVersion==BattleMusicVersion.LayeredV2 ? clock.LayeredMusicAvailable : clock.MusicProgressionFilterAttached, "Music version not ready");
                    step = 1;
                }
                if (step == 1)
                {
                    // Exercise the real input/judge/combat path without killing the test enemy.
                    foreach (var enemy in fight.FeverEnemies) if (enemy) enemy.RestoreFullHealth();
                    var judge = fight.GetComponent<FmodRhythmJudge>();
                    if (!clock.TryGetTimelinePositionMs(out int ms) || !clock.TryGetNearestBeat(ms + judge.JudgementOffsetMs, out var beat)) return;
                    if (Math.Abs(beat.DeltaMs) < 35 && beat.GlobalBeat > submitted)
                    {
                        submitted = beat.GlobalBeat;
                        int before = fight.MusicComboCount;
                        fight.SubmitHeroCommand(FightInputRouter.HeroCommand.Middle);
                        Check(fight.MusicComboCount == before + 1, "Actual input did not increment once: " + before);
                        if (fight.MusicComboCount % 4 == 0)
                            Check(Math.Abs((float)Call(fight,"NormalComboMusicTarget")-fight.MusicComboCount/16f)<.001,"4/8/12/16 thresholds");
                    }
                    if (fight.MusicComboCount >= 16) { musicAt=now; step=7; }
                }
                else if (step==7 && now-musicAt>3)
                    {
                        Check(fight.ComboMusicIntensity > .99f && sawHop && hud.gameObject.activeSelf, "Full music / HUD hop missing");
                        ScreenCapture.CaptureScreenshot("Temp/ComboMusic-full.png");
                        savedCount = fight.MusicComboCount; savedIntensity = fight.ComboMusicIntensity;
                        clock.SetPaused(true); at = EditorApplication.timeSinceStartup; step = 2;
                }
                else if (step == 2 && EditorApplication.timeSinceStartup - at > .6)
                {
                    Check(fight.MusicComboCount == savedCount && fight.ComboMusicIntensity == savedIntensity, "Pause changed combo/music");
                    clock.SetPaused(false); Call(fight, "SetFeverSuspended", true);
                    musicAt = now; step = 3;
                }
                else if (step == 3 && now - musicAt > 3)
                {
                    Check(fight.MusicComboCount == savedCount, "Fever wait lost combo");
                    Call(fight, "SetFeverSuspended", false); musicAt = now; step = 4;
                }
                else if (step == 4 && now - musicAt > 7)
                {
                    Check(fight.MusicComboCount == savedCount && hud.gameObject.activeSelf && fight.ComboMusicIntensity>.99f, "Omission lost combo/music");
                    Check(fight.ApplyPartyDamage(1,(long)now)==0 && fight.MusicComboCount==savedCount,"Disabled damage broke combo");
                    fight.SetFrontHeroHealthSystemEnabled(true);
                    Check(fight.ApplyPartyDamage(0,(long)now)==0 && fight.MusicComboCount==savedCount,"Zero damage broke combo");
                    typeof(FightCombatController).GetField("partyArmor",Flags).SetValue(fight,10f);
                    float hp=fight.PartyHp;
                    Check(fight.ApplyPartyDamage(1,(long)now)>0 && fight.MusicComboCount==0 && fight.PartyHp==hp,"Armor damage must break combo");
                    fight.SetFrontHeroHealthSystemEnabled(false); musicAt=now; step=8;
                }
                else if (step==8 && now-musicAt>6)
                {
                    Check(fight.ComboMusicIntensity<.01f && !hud.gameObject.activeSelf,"Damage must fade music and hide HUD");
                    Call(fight, "SetFeverSuspended", true); Call(fight, "BeginFeverPerformance");
                    musicAt = now; step = 5;
                }
                else if (step == 5 && now - musicAt > 4)
                {
                    Check(fight.ComboMusicIntensity > .99f, "Fever did not reach full intensity");
                    Call(fight, "EndFeverPerformance"); Call(fight, "SetFeverSuspended", false);
                    musicAt=now; step=9;
                }
                else if (step>=9 && step<=11 && now-musicAt>1)
                {
                    var judge=fight.GetComponent<FmodRhythmJudge>();
                    if (!clock.TryGetTimelinePositionMs(out int ms) || !clock.TryGetNearestBeat(ms+judge.JudgementOffsetMs,out var beat)) return;
                    if (Math.Abs(beat.DeltaMs)>=35 || beat.GlobalBeat<=submitted) return;
                    submitted=beat.GlobalBeat;
                    fight.SubmitHeroCommand(FightInputRouter.HeroCommand.Middle);
                    Check(fight.MusicComboCount==1,"Rebuild combo after break");
                    if (step==9)
                    {
                        fight.SetFrontHeroHealthSystemEnabled(true);
                        typeof(FightCombatController).GetField("partyArmor",Flags).SetValue(fight,0f);
                        typeof(FightCombatController).GetField("partyHp",Flags).SetValue(fight,100f);
                        Check(fight.ApplyPartyDamage(1,beat.GlobalBeat)>0 && fight.MusicComboCount==0 && fight.PartyHp<100,"HP damage must break combo");
                        fight.SetFrontHeroHealthSystemEnabled(false); step=10;
                    }
                    else if (step==10)
                    {
                        fight.SubmitHeroCommand(FightInputRouter.HeroCommand.Middle);
                        Check(fight.MusicComboCount==0,"Duplicate Miss must break combo"); step=11;
                    }
                    else step=12;
                }
                else if (step==12)
                {
                    var judge=fight.GetComponent<FmodRhythmJudge>();
                    if (!clock.TryGetTimelinePositionMs(out int ms) || !clock.TryGetNearestBeat(ms+judge.JudgementOffsetMs,out var beat) ||
                        Math.Abs(beat.DeltaMs)<judge.PerfectWindowMs+25) return;
                    fight.SubmitHeroCommand(FightInputRouter.HeroCommand.Middle);
                    Check(fight.MusicComboCount==0,"Off-beat Miss must break combo");
                    clock.RestartMusic(); Call(fight,"ResetMusicCombo"); at=EditorApplication.timeSinceStartup; step=6;
                }
                else if (step == 6 && EditorApplication.timeSinceStartup - at > 1)
                {
                    Check(fight.MusicComboCount == 0 && !hud.gameObject.activeSelf &&
                        (fight.MusicVersion==BattleMusicVersion.LayeredV2 ? clock.LayeredMusicAvailable : clock.MusicProgressionFilterAttached), "Restart failed");
                    clock.StopMusic(); Check(!clock.MusicProgressionFilterAttached, "DSP leaked after stop");
                    Finish("PASS: real 16 Perfect inputs; 4/8/12/16 thresholds and two-beat full fade; silence retains combo/music; pause/Fever preserve; zero/disabled damage preserves; armor and HP damage break; duplicate and off-beat Miss break; HUD hide/hop; four-beat fall; restart/DSP cleanup.");
                }
            }
            catch (Exception e) { Finish("FAIL step " + step + ": " + e); }
        }
        static void Finish(string message)
        {
            File.WriteAllText(Result, message); File.Delete(Request);
            if (clock && clock.IsPaused) clock.SetPaused(false);
            EditorApplication.isPlaying = false;
            deadline = 0; step = 0; submitted = long.MinValue; fight = null; presenter = null; clock = null; sawHop = false;
        }
    }
}
