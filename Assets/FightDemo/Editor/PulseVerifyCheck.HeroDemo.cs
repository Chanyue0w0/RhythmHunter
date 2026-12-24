using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Media;
using UnityEngine;
using RhythmHunter.FightDemo;
using Command = RhythmHunter.FightDemo.FightInputRouter.HeroCommand;

namespace RhythmHunter.FightDemoEditor
{
    static partial class PulseVerifyCheck
    {
        const string HeroRequest = "Temp/HeroDemo.request", HeroDone = "Temp/HeroDone.txt",
            HeroEpoch = "Temp/HeroEpoch.txt", HeroMovie = "Temp/HeroClean.mp4",
            HeroResult = Session + ".demoResult", HeroKey = Session + ".hero";
        const int DemoRate = 30, DemoFrames = DemoRate * 10;
        static MediaEncoder demoEncoder;
        static int demoFrame;
        static long demoStart;
        static string demoError;

        static bool ReadHeroDemo()
        {
            string id = File.ReadAllText(HeroRequest).Trim();
            File.Delete(HeroRequest);
            File.Delete(HeroDone);
            if (id != "06")
            {
                File.WriteAllText(HeroDone, "FAIL Unsupported hero " + id);
                return false;
            }
            File.Delete(HeroEpoch);
            File.Delete(HeroMovie);
            SessionState.SetString(HeroKey, id);
            SessionState.SetString(HeroResult, "FAIL Interrupted hero demo " + id);
            return true;
        }

        static void CompleteHeroDemo()
        {
            string result = SessionState.GetString(HeroResult, "FAIL No result");
            SessionState.EraseString(HeroResult);
            SessionState.EraseString(HeroKey);
            File.WriteAllText(HeroDone, result);
        }

        static string EndHeroDemo(string result)
        {
            try { CloseDemoMovie(); }
            catch (Exception ex) { result = "FAIL " + ex; }
            SessionState.SetString(HeroResult, result);
            return result;
        }

        static void CloseDemoMovie()
        {
            var writer = demoEncoder;
            demoEncoder = null;
            writer?.Dispose();
        }

        static IEnumerator RecordHeroDemo()
        {
            int w = Screen.width, h = Screen.height;
            var frame = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var end = new WaitForEndOfFrame();
            double epoch = Time.realtimeSinceStartupAsDouble;
            File.WriteAllText(HeroEpoch, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString());
            try
            {
                while (demoEncoder != null)
                {
                    yield return end;
                    if (demoEncoder == null) break;
                    try
                    {
                        int goal = Math.Min(DemoFrames, (int)((Time.realtimeSinceStartupAsDouble - epoch) * DemoRate) + 1);
                        if (goal <= demoFrame) continue;
                        if (Screen.width != w || Screen.height != h) throw new Exception("Game view resized");
                        frame.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                        frame.Apply(false);
                        while (demoFrame < goal)
                        {
                            if (!demoEncoder.AddFrame(frame)) throw new Exception("Video encode failed");
                            demoFrame++;
                        }
                        if (demoFrame == DemoFrames) CloseDemoMovie();
                    }
                    catch (Exception ex) { demoError = ex.ToString(); break; }
                }
            }
            finally { UnityEngine.Object.Destroy(frame); }
        }

        static void VerifyHeroDemo()
        {
            var f = UnityEngine.Object.FindFirstObjectByType<FightCombatController>();
            if (!f) return;
            if (step == 0)
            {
                var catalog = Resources.Load<BarHubCatalog>("BarHubCatalog");
                var party = new BarParty(catalog);
                string[] ids = { "Minotaur", "Dwarf", "Alchemist" };
                for (int i = 0; i < ids.Length; i++)
                    party.Set(i, catalog.heroes.First(h => h.prefab && h.prefab.CharacterId == ids[i]));
                Require(party.Confirm(), "Formation failed");
                var pause = f.GetComponent<FightPauseController>();
                pause.SetPaused(true);
                if (!pause.TryLoadStage(chapter, 0, out string error)) throw new Exception(error);
                step++;
                return;
            }
            if (f.GetComponent<FightLevelPlanner>().ActiveStage != chapter.Stages[0]) return;
            if (f.AwaitingBattleStart) { f.TryBeginBattle(); return; }
            if (f.BattleEntranceRunning || f.WaveTransitionActive || !f.BeatClock.HasTimingAnchor ||
                f.NormalBattleBeatCount < 1 || !f.TryGetMusicBeatPosition(out _)) return;
            if (step == 1)
            {
                Require(f.Pulse == BattlePulse.Astral && f.ForgeStacks == 0 && f.InnerPower == 0, "Initial state");
                Require(f.FrontHero.UnitSlot.CharacterDefinition.CharacterId == "Minotaur" &&
                    f.SecondHero.UnitSlot.CharacterDefinition.CharacterId == "Dwarf" &&
                    f.ThirdHero.UnitSlot.CharacterDefinition.CharacterId == "Alchemist", "Wrong team");
                enemy = f.RosterManager.ActiveEnemies.First(e => e && e.IsEndlessDummy);
                damageBefore = enemy.PracticeDamage;
                demoError = null;
                demoFrame = 0;
                var video = new VideoTrackAttributes { width = (uint)Screen.width, height = (uint)Screen.height,
                    frameRate = new MediaRational(DemoRate), includeAlpha = false };
                demoEncoder = new MediaEncoder(Path.GetFullPath(HeroMovie), video);
                f.StartCoroutine(RecordHeroDemo());
                demoStart = f.NormalBattleBeatCount;
                step++;
                return;
            }
            if (demoError != null) throw new Exception(demoError);
            long t = f.NormalBattleBeatCount - demoStart - 1;
            if (t < step - 2) return;
            Require(t == step - 2, $"Missed beat {step-2} at {t}");
            step++;
            VerifyMonk(f, (int)t);
        }

        static void VerifyMonk(FightCombatController f, int t)
        {
            // Inspect the previous hit before issuing the next primary command.
            int expected = t < 12 ? t % 4 : t <= 13 ? 3 : t < 16 ? 0 : (t - 16) % 4;
            int stacks = (t >= 4 && t < 8 || t >= 16 && t % 8 >= 4) ? t % 4 : 0;
            double damage = enemy.PracticeDamage - damageBefore;
            Require(f.InnerPower == expected && f.ForgeStacks == stacks,
                $"Beat {t}: power {f.InnerPower}/{expected}, forge {f.ForgeStacks}/{stacks}");
            if (t == 4 || t == 8 || t == 16 || t == 32 || t == 64)
            {
                Log($"Monk {t} beats damage={damage} power={f.InnerPower} forge={f.ForgeStacks}");
                Require(damage == (t <= 8 ? t * 4 : (t - 4) * 4), "Monk cumulative damage " + damage);
            }
            if (t == 64)
            {
                Require(demoFrame == DemoFrames && File.Exists(HeroEpoch) && new FileInfo(HeroMovie).Length > 1024, "Incomplete clip");
                Finish($"PASS HeroDemo 06, 64 beats, damage={damage}, frames={demoFrame}");
                return;
            }
            // Hold full power through an empty beat and a support call, then alternate
            // four solo calls with three forges and a single empowered strike.
            if (t == 11 || t == 14 || t == 15) return;
            if (t == 12) Call(f, Command.Back);
            else if (t >= 4 && t <= 6 || t >= 16 && t % 8 >= 4 && t % 8 <= 6) Call(f, Command.Middle);
            else Call(f, Command.Front);
        }
    }
}
