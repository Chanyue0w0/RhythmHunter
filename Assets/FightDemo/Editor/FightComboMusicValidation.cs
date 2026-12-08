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
            foreach (double bpm in new[] { 60d, 120, 150 })
            foreach (double offset in new[] { -90d, 0, 90 })
            {
                var model = new FightMusicCombo();
                model.SetEligible(true, 0);
                Check(model.Accept(0) && model.Count == 1, "First beat");
                Check(!model.Accept(0) && model.Count == 1, "Duplicate must not increment");
                double late = (120 - offset + 12) / (60000 / bpm);
                model.Advance(1 + late - .001, late);
                Check(model.Count == 1, "Late window closed early");
                model.Advance(1 + late + .001, late);
                Check(model.Count == 0, "Omitted beat must reset");
                model.Accept(2); model.SetEligible(false, 2);
                model.Advance(20, late); model.Miss();
                Check(model.Count == 1 && !model.Accept(20), "Suspension changed combo");
                model.SetEligible(true, 20.3); model.Advance(20.8, late);
                Check(model.Accept(21) && model.Count == 2, "Resume must retain combo");
                model.Miss(); Check(model.Count == 0, "Miss reset");
                model.Accept(22); model.Accept(24); Check(model.Count == 1, "Skipped beat must break streak");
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
                    typeof(FightCombatController).GetField("endBattleOnZeroHp", Flags).SetValue(fight, false);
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
                    Check(clock.MusicProgressionFilterAttached, "DSP not attached");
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
                        fight.SubmitHeroCommand(FightInputRouter.HeroCommand.Middle);
                        Check(fight.MusicComboCount == before + 1, "Duplicate changed combo");
                    }
                    if (fight.MusicComboCount >= 52)
                    {
                        Check(fight.ComboMusicIntensity > .99f && sawHop && hud.gameObject.activeSelf, "Full music / HUD hop missing");
                        ScreenCapture.CaptureScreenshot("Temp/ComboMusic-full.png");
                        savedCount = fight.MusicComboCount; savedIntensity = fight.ComboMusicIntensity;
                        clock.SetPaused(true); at = EditorApplication.timeSinceStartup; step = 2;
                    }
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
                    Check(fight.MusicComboCount == 0 && !hud.gameObject.activeSelf, "Omission must hide HUD");
                    Check(fight.ComboMusicIntensity < .01f, "Music did not fade down");
                    Call(fight, "SetFeverSuspended", true); Call(fight, "BeginFeverPerformance");
                    musicAt = now; step = 5;
                }
                else if (step == 5 && now - musicAt > 4)
                {
                    Check(fight.ComboMusicIntensity > .99f, "Fever did not reach full intensity");
                    Call(fight, "EndFeverPerformance"); Call(fight, "SetFeverSuspended", false);
                    clock.RestartMusic(); Call(fight, "ResetMusicCombo"); at = EditorApplication.timeSinceStartup; step = 6;
                }
                else if (step == 6 && EditorApplication.timeSinceStartup - at > 1)
                {
                    Check(fight.MusicComboCount == 0 && !hud.gameObject.activeSelf && clock.MusicProgressionFilterAttached, "Restart failed");
                    clock.StopMusic(); Check(!clock.MusicProgressionFilterAttached, "DSP leaked after stop");
                    Finish("PASS: model (60/120/150 BPM; -90/0/+90 ms), actual 52 inputs and duplicates, hidden zero HUD, beat hop, five-stage rise/full, pause, Fever hold/full, omission and four-beat fall, music restart and DSP cleanup.");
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
