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
        static string demoId;
        static string[] demoTeam;
        static int demoFollowUps, beforeExpiryFollowUps, beforeExpiryEncores;
        static int demoBlocks;
        static float demoStartHp;
        static long freeCounterBeat;
        static double freeCounterOffset;

        static string[] HeroDemoTeam(string id) => id switch
        {
            "06" => new[] { "Minotaur", "Dwarf", "Alchemist" },
            "07" => new[] { "LongswordWarrior", "SkeletonGunner", "Bard" },
            "08" => new[] { "Windblade", "SkeletonGunner", "Bard" },
            "09" => new[] { "Windblade", "Dancer", "Bard" },
            "10" => new[] { "Lancer", "Windblade", "Alchemist" },
            "11" => new[] { "Lancer", "Windblade", "Drummer" },
            "12" => new[] { "Duelist", "Windblade", "Alchemist" },
            "14" => new[] { "Echo", "Duelist", "Cleric" },
            "15" => new[] { "Dragoon", "Windblade", "Cleric" },
            "16" => new[] { "Meteor", "Dragoon", "Cleric" },
            "30" => new[] { "Chrono", "Meteor", "Dragoon" },
            "34" => new[] { "Cleric", "Windblade", "Alchemist" },
            _ => null
        };

        static bool ReadHeroDemo()
        {
            string id = File.ReadAllText(HeroRequest).Trim();
            File.Delete(HeroRequest);
            File.Delete(HeroDone);
            if (HeroDemoTeam(id) == null)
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
                demoId = SessionState.GetString(HeroKey, "");
                if (demoId == "11")
                {
                    chapter = AssetDatabase.LoadAssetAtPath<FightChapterDefinition>(Root + "Chapter02.asset");
                    Require(chapter && chapter.Stages[0].name == "Chapter02_Stage01", "Missing Chapter 2 Stage 1");
                }
                demoTeam = HeroDemoTeam(demoId);
                for (int i = 0; i < demoTeam.Length; i++)
                    party.Set(i, catalog.heroes.First(h => h.prefab && h.prefab.CharacterId == demoTeam[i]));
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
                var expectedPulse = demoId == "11" ? BattlePulse.Standard : BattlePulse.Astral;
                Require(f.Pulse == expectedPulse && f.ForgeStacks == 0 && f.InnerPower == 0, "Initial state");
                Require(f.FrontHero.UnitSlot.CharacterDefinition.CharacterId == demoTeam[0] &&
                    f.SecondHero.UnitSlot.CharacterDefinition.CharacterId == demoTeam[1] &&
                    f.ThirdHero.UnitSlot.CharacterDefinition.CharacterId == demoTeam[2], "Wrong team");
                if (demoId == "07")
                {
                    Require(!f.TailwindActive && f.TrioHits == 0 && f.EncoreHits == 0, "Bard effects leaked");
                    demoFollowUps = 0;
                    f.AimedFollowUpHit += (actor, target, frame) => demoFollowUps++;
                }
                if (demoId == "08" || demoId == "10" || demoId == "34")
                {
                    Require(f.WindCounters == 0 && !f.TailwindActive, "Windblade effects leaked");
                    demoBlocks = f.BlockedAttackCount;
                    demoStartHp = f.PartyHp;
                    freeCounterBeat = -1;
                    freeCounterOffset = -1;
                }
                if (demoId == "11")
                {
                    enemy = f.RosterManager.ActiveEnemies.First(e => e && e.HasCharacter && e.CurrentHp > 0);
                    Require(enemy.CharacterDefinition.CharacterId == "Goblin_Normal" && enemy.CurrentHp == 80 &&
                        !f.DrumRageActive && f.DrumHits == 0 && f.DrumStrikes == 0, "Drum initial state");
                    damageBefore = enemy.CurrentHp;
                    demoBlocks = f.BlockedAttackCount;
                    demoStartHp = f.PartyHp;
                }
                else
                {
                    enemy = f.RosterManager.ActiveEnemies.First(e => e && e.IsEndlessDummy);
                    damageBefore = enemy.PracticeDamage;
                }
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
            if (demoId == "08" && freeCounterBeat >= 0 && f.WindCounters >= 2 && f.TryGetMusicBeatPosition(out double observed))
            {
                freeCounterOffset = observed - freeCounterBeat;
                freeCounterBeat = -1;
            }
            long t = f.NormalBattleBeatCount - demoStart - 1;
            if (t < step - 2) return;
            Require(t == step - 2, $"Missed beat {step-2} at {t}");
            step++;
            switch (demoId)
            {
                case "06": VerifyMonk(f, (int)t); break;
                case "07": VerifyBard(f, (int)t); break;
                case "08": VerifyWindblade(f, (int)t); break;
                case "09": VerifyDancer(f, (int)t); break;
                case "10": VerifyLancer(f, (int)t); break;
                case "11": VerifyDrummer(f, (int)t); break;
                case "12": VerifyDuelist(f, (int)t); break;
                case "14": VerifyEcho(f, (int)t); break;
                case "15": VerifyDragoon(f, (int)t); break;
                case "16": VerifyMeteor(f, (int)t); break;
                case "30": VerifyChrono(f, (int)t); break;
                case "34": VerifyCleric(f, (int)t); break;
                default: throw new InvalidOperationException("Missing demo " + demoId);
            }
        }

        static void FinishHeroDemo(int beats, string report)
        {
            Require(demoFrame == DemoFrames && File.Exists(HeroEpoch) && new FileInfo(HeroMovie).Length > 1024, "Incomplete clip");
            Finish($"PASS HeroDemo {demoId}, {beats} beats, {report}, frames={demoFrame}");
        }

        // The dummy cannot initiate an attack. Inject only an incoming projectile
        // into the normal queue. The game resolves damage, blocks and counters.
        static void DemoIncomingHit(FightCombatController f)
        {
            var type = typeof(FightCombatController);
            var queue = (IList)type.GetField("enemyHits", Private).GetValue(f);
            var hitType = queue.GetType().GetGenericArguments()[0];
            var hit = Activator.CreateInstance(hitType, true);
            var b = f.BeatClock.LatestBeat;
            hitType.GetField("version").SetValue(hit, type.GetField("rosterVersion", Private).GetValue(f));
            hitType.GetField("source").SetValue(hit, enemy);
            hitType.GetField("damage").SetValue(hit, 1f);
            hitType.GetField("launched").SetValue(hit, true);
            hitType.GetField("hitBeat").SetValue(hit, b.GlobalBeat);
            hitType.GetField("timeline").SetValue(hit, b.TimelinePositionMs);
            hitType.GetField("bar").SetValue(hit, b.Bar);
            queue.Add(hit);
        }

        static void VerifyChrono(FightCombatController f, int t)
        {
            // F accelerates one pending action. Test no target, exhausted target,
            // two queued meteors, switching targets, and a natural landing plus
            // accelerated meteor on the same beat. The last pair of meteors uses
            // only one acceleration, so the newer one must still land on beat 21.
            const string plan = "FMFBFF" + "MMFF" + "MBFF" + "BMF" + "MMF--" + "BF";
            if (t < plan.Length)
            {
                switch (plan[t])
                {
                    case 'F': Call(f, Command.Front); break;
                    case 'M': Call(f, Command.Middle); break;
                    case 'B': Call(f, Command.Back); break;
                }
            }
            int shifts = new[] { 2, 4, 8, 9, 12, 16, 19, 23 }.Count(beat => beat <= t);
            int meteors = new[] { 2, 8, 9, 13, 16, 19, 21 }.Count(beat => beat <= t);
            int plunges = new[] { 4, 12, 16, 23 }.Count(beat => beat <= t);
            double damage = enemy.PracticeDamage - damageBefore;
            int total = meteors * 5 + plunges * 6 + shifts * 2;
            Require(f.TimeShifts == shifts && f.MeteorHits == meteors && f.Landings == plunges && damage == total,
                $"Chrono beat {t}: shifts={f.TimeShifts}/{shifts}, meteors={f.MeteorHits}/{meteors}, plunges={f.Landings}/{plunges}, damage={damage}/{total}");
            if (t == plan.Length)
                FinishHeroDemo(t, $"damage={damage}, shifts={shifts}, meteors={meteors}, plunges={plunges}, pattern={plan}");
        }

        static void VerifyMeteor(FightCombatController f, int t)
        {
            // One isolated meteor, two independent three-cast runs, and four
            // same-beat meteor/plunge impacts. Sample after each normal beat.
            const string plan = "FB--" + "FFFMB-" + "FMFMB-" + "FFFMB---";
            int meteors = new[] { 3, 7, 8, 9, 13, 15, 19, 20, 21 }.Count(beat => beat <= t);
            int plunges = new[] { 9, 13, 15, 21 }.Count(beat => beat <= t);
            int total = meteors * 5 + plunges * 6;
            double damage = enemy.PracticeDamage - damageBefore;
            Require(f.MeteorHits == meteors && f.Landings == plunges && damage == total,
                $"Meteor beat {t}: hits={f.MeteorHits}/{meteors}, plunges={f.Landings}/{plunges}, damage={damage}/{total}");
            if (t == plan.Length)
            {
                FinishHeroDemo(t, $"damage={damage}, meteors={meteors}, plunges={plunges}, pattern={plan}");
                return;
            }
            switch (plan[t])
            {
                case 'F': Call(f, Command.Front); break;
                case 'M': Call(f, Command.Middle); break;
                case 'B': Call(f, Command.Back); break;
            }
        }

        static void VerifyDragoon(FightCombatController f, int t)
        {
            // J/E both call the dragoon. Landing beats 2, 9, 13 and 20
            // also launch another jump. Guard and bless deal no damage.
            const string plan = "JMJBMJEJ-JEJMJBBJEJBJM-M";
            int[] due = { 2, 4, 9, 13, 15, 20, 22 };
            int full = due.Count(beat => beat < t);
            int early = new[] { 6, 10, 17 }.Count(beat => beat < t);
            int total = full * 6 + early * 3;
            double damage = enemy.PracticeDamage - damageBefore;
            // A landing can already be resolved by the time the Editor samples this beat.
            if (!due.Contains(t))
                Require(f.Landings == full + early && damage == total,
                    $"Dragoon beat {t}: landings={f.Landings}/{full + early}, damage={damage}/{total}");
            if (t == plan.Length)
            {
                Require(!f.Airborne, "Dragoon still airborne");
                FinishHeroDemo(t, $"damage={damage}, full={full}, early={early}, pattern={plan}");
                return;
            }
            switch (plan[t])
            {
                case 'J': case 'E': Call(f, Command.Front); break;
                case 'M': Call(f, Command.Middle); break;
                case 'B': Call(f, Command.Back); break;
            }
            bool flying = plan[t] == 'J' || (t > 0 && plan[t - 1] == 'J' && plan[t] != 'E');
            Require(f.Airborne == flying, $"Dragoon beat {t}: airborne={f.Airborne}/{flying}");
        }

        static void VerifyEcho(FightCombatController f, int t)
        {
            // M/R both call Duelist (ordinary/reply). R followed immediately by M
            // must stay ordinary even if an echo landed in between. The blank beat
            // cancels an echo but preserves Duelist's previous teammate call.
            const string plan = "MFRMFBMF-RFFMBRFRFRMFBBM";
            string completed = plan.Substring(0, t);
            int echoes = new[] { 2, 5, 12, 16, 18, 21 }.Count(beat => beat < t);
            int replies = completed.Count(c => c == 'R');
            int total = 2 * (completed.Count(c => c == 'F' || c == 'M') + echoes) + 5 * replies;
            double damage = enemy.PracticeDamage - damageBefore;
            Require(f.EchoHits == echoes && f.ReplyHits == replies && damage == total,
                $"Echo beat {t}: echoes={f.EchoHits}/{echoes}, replies={f.ReplyHits}/{replies}, damage={damage}/{total}");
            if (t == plan.Length)
            {
                FinishHeroDemo(t, $"damage={damage}, echoes={echoes}, replies={replies}, pattern={plan}");
                return;
            }
            switch (plan[t])
            {
                case 'F': Call(f, Command.Front); break;
                case 'M': case 'R': Call(f, Command.Middle); break;
                case 'B': Call(f, Command.Back); break;
            }
        }

        static void VerifyDuelist(FightCombatController f, int t)
        {
            // F = ordinary 2, R = expected reply 5. Both issue the same front call.
            // Includes chained replies, direct repeats, two different teammates,
            // empty beats on both sides of a guard, and two calls to the same ally.
            const string plan = "FMRBR" + "FMBF" + "-M-R" + "MMF" + "BRMRFBR-";
            string completed = plan.Substring(0, t);
            int replies = completed.Count(c => c == 'R');
            int total = 2 * completed.Count(c => c == 'F') + 5 * replies;
            double damage = enemy.PracticeDamage - damageBefore;
            Require(f.ReplyHits == replies && damage == total,
                $"Duelist beat {t}: replies={f.ReplyHits}/{replies}, damage={damage}/{total}");
            if (t == plan.Length)
            {
                FinishHeroDemo(t, $"damage={damage}, replies={f.ReplyHits}, pattern={plan}");
                return;
            }
            switch (plan[t])
            {
                case 'F': case 'R': Call(f, Command.Front); break;
                case 'M': Call(f, Command.Middle); break;
                case 'B': Call(f, Command.Back); break;
            }
        }

        static void VerifyCleric(FightCombatController f, int t)
        {
            int blocks = f.BlockedAttackCount - demoBlocks;
            void Check(bool blessed, int lost, int guards) =>
                Require(f.Blessed == blessed && f.PartyHp == demoStartHp - lost && blocks == guards,
                    $"Cleric beat {t}: blessed={f.Blessed}/{blessed} HP={f.PartyHp}/{demoStartHp - lost} blocks={blocks}/{guards}");
            void Block()
            {
                Call(f, Command.Middle);
                DemoIncomingHit(f);
            }
            switch (t)
            {
                case 0:
                    Require(demoStartHp == f.MaxPartyHp, "Expected full HP");
                    Check(false, 0, 0);
                    Call(f, Command.Front);
                    break;
                case 1: Check(true, 0, 0); Block(); break;
                case 2: Check(false, 0, 1); DemoIncomingHit(f); break; // Consumed even at full HP.
                case 3: Check(false, 1, 1); DemoIncomingHit(f); break;
                case 4: Check(false, 2, 1); Call(f, Command.Front); break;
                case 5: Check(true, 2, 1); Call(f, Command.Front); break;
                case 6: Call(f, Command.Middle); break; // An unused guard cannot spend the blessing.
                case 7: Check(true, 2, 1); Block(); break;
                case 8: Check(false, 1, 2); Block(); break;
                case 9: Check(false, 1, 3); Call(f, Command.Front); break;
                case 10: Call(f, Command.Back); break;
                case 11: Check(true, 1, 3); DemoIncomingHit(f); break;
                case 12: Check(true, 2, 3); Block(); break;
                case 13: Check(false, 1, 4); Call(f, Command.Front); break;
                case 16: Check(true, 1, 4); break;
                case 17: Check(false, 1, 4); Block(); break; // First expired beat.
                case 18: Check(false, 1, 5); Call(f, Command.Front); break;
                case 19: Call(f, Command.Front); break;
                case 22: Check(true, 1, 5); Block(); break; // Refreshed window still open.
                case 24:
                    Check(false, 0, 6);
                    FinishHeroDemo(t, $"HP={f.PartyHp}, blocks={blocks}, healed=3, full-HP consumption, refresh and expiry");
                    break;
            }
        }

        static void VerifyDrummer(FightCombatController f, int t)
        {
            // Real Chapter 2 enemy AI, without the simulated practice projectiles.
            int blocks = f.BlockedAttackCount - demoBlocks;
            bool rage = t >= 4 && t < 11 || t >= 18;
            Require(f.DrumRageActive == rage, $"Rage beat {t}: active={f.DrumRageActive}, hits={f.DrumHits}");
            if (t == 4 || t == 11 || t == 18 || t == 24)
                Log($"Drummer t={t} rage={f.DrumRageActive} hits={f.DrumHits} extra={f.DrumStrikes} blocks={blocks} lance={f.LanceCounters} HP={f.PartyHp}");
            if (t == 4) Require(f.DrumHits == 3 && f.LanceReady, "First provocation failed");
            if (t == 12) Require(f.DrumHits == 7 && f.DrumStrikes > 0 && blocks > 0 && f.LanceCounters > 0, "Missing first rage response");
            if (t == 24)
            {
                Require(f.DrumHits == 11 && f.PartyHp > 0 && blocks > 0 && f.LanceCounters > 0, "Missing drum or counter damage");
                FinishHeroDemo(t, $"damage={damageBefore - enemy.CurrentHp}, HP={demoStartHp}->{f.PartyHp}, drum={f.DrumHits}, extra={f.DrumStrikes}, blocks={blocks}, lance={f.LanceCounters}");
                return;
            }
            // Beat 13 deliberately tests that drums during recovery do not build rage.
            if (t == 0 || t == 12) Call(f, Command.Front);
            else if (t <= 3 || t <= 11 && t % 2 == 0 || t == 13 || t >= 15 && t <= 17)
                Call(f, Command.Back);
            else Call(f, Command.Middle);
        }

        static void VerifyLancer(FightCombatController f, int t)
        {
            // Prep on 0 and 12. The first actual blocks on 4 and 15 start
            // windows [4,10) and [15,21). Thrusts and later blocks cannot extend them.
            bool ready = t >= 2 && t < 10 || t >= 14 && t < 21;
            double damage = enemy.PracticeDamage - damageBefore;
            int blocks = f.BlockedAttackCount - demoBlocks;
            Require(f.PartyHp == demoStartHp && f.LanceReady == ready,
                $"Lancer beat {t}: HP={f.PartyHp} ready={f.LanceReady}/{ready}");
            void Check(int guards, int counters, int total) =>
                Require(blocks == guards && f.WindCounters == guards && f.LanceCounters == counters && damage == total,
                    $"Lancer beat {t}: guards={blocks} blade={f.WindCounters} lance={f.LanceCounters} damage={damage}/{total}");
            switch (t)
            {
                case 2: Check(0, 0, 0); break;
                case 4: Check(0, 0, 2); break;
                case 6: Check(1, 1, 8); break;
                case 8: Check(2, 2, 12); break;
                case 12: Check(4, 3, 19); break;
                case 15: Check(5, 3, 22); break;
                case 18: Check(7, 5, 32); break;
                case 21: Check(8, 6, 38); break;
                case 24:
                    Check(9, 6, 39);
                    FinishHeroDemo(t, $"damage={damage}, blocks={blocks}, lance={f.LanceCounters}, blade={f.WindCounters}");
                    return;
            }
            switch (t)
            {
                case 0: case 1: case 2: case 5: case 8: case 12: case 14: case 17: case 20:
                    Call(f, Command.Front);
                    break;
                case 3: Call(f, Command.Middle); break; // Guard without a hit.
                case 4: case 6: case 9: case 10: case 13: case 15: case 16: case 19: case 22:
                    Call(f, Command.Middle);
                    DemoIncomingHit(f);
                    break;
                case 7: case 18: Call(f, Command.Back); break;
            }
        }

        static void VerifyDancer(FightCombatController f, int t)
        {
            double damage = enemy.PracticeDamage - damageBefore;
            void Check(int bonus, int hits, int total) =>
                Require(f.RelayBonus == bonus && f.TrioHits == hits && damage == total,
                    $"Dancer beat {t}: relay={f.RelayBonus}/{bonus} trio={f.TrioHits}/{hits} damage={damage}/{total}");
            // Three rotations, each worth 3 + 1 + (3 + 2). Check every handoff.
            if (t >= 5 && t <= 13)
            {
                int cycle = (t - 5) / 3, offset = (t - 5) % 3;
                Require(f.TailwindActive, "Lost wind during rotation");
                Check(offset == 0 ? (cycle == 0 ? 1 : 0) : 2, cycle, 3 + cycle * 9 + (offset == 0 ? 0 : offset + 2));
                Call(f, offset == 0 ? Command.Middle : offset == 1 ? Command.Front : Command.Back);
                return;
            }
            switch (t)
            {
                case 0: Check(0, 0, 0); Call(f, Command.Middle); break;
                case 1: Check(1, 0, 1); Call(f, Command.Middle); break;
                case 2:
                    Check(1, 0, 2);
                    Call(f, Command.Front);
                    DemoIncomingHit(f);
                    break;
                case 4: Check(1, 0, 3); Call(f, Command.Back); break;
                case 14: Check(0, 3, 30); Call(f, Command.Middle); break;
                case 15: Check(2, 3, 33); Call(f, Command.Middle); break;
                case 16: Check(2, 3, 36); Call(f, Command.Front); break;
                case 18: Check(2, 3, 37); Call(f, Command.Middle); break;
                case 20: Check(2, 3, 40); Call(f, Command.Front); break;
                case 22:
                    Require(!f.TailwindActive, "Expected expired wind");
                    Check(2, 3, 41); // The existing bonus retains its value at cast time.
                    Call(f, Command.Back);
                    break;
                case 24:
                    Check(0, 4, 46);
                    Require(f.WindCounters == 6, "Expected six non-consuming counters");
                    FinishHeroDemo(t, $"damage={damage}, trio={f.TrioHits}, counters={f.WindCounters}, rotation=9/3 beats");
                    break;
            }
        }

        static void VerifyWindblade(FightCombatController f, int t)
        {
            double damage = enemy.PracticeDamage - damageBefore;
            int blocks = f.BlockedAttackCount - demoBlocks;
            Require(f.PartyHp == demoStartHp, $"Unblocked projectile at beat {t}");
            switch (t)
            {
                case 0:
                    Call(f, Command.Front);
                    Require(f.GuardingCurrentBeat, "Guard not armed");
                    break;
                case 1:
                    Require(!f.GuardingCurrentBeat && f.WindCounters == 0 && damage == 0, "Unprovoked counter or long guard");
                    Call(f, Command.Front);
                    DemoIncomingHit(f);
                    break;
                case 3:
                    Require(blocks == 1 && f.WindCounters == 1 && damage == 1, "Normal parry should counter once");
                    Call(f, Command.Back);
                    break;
                case 4:
                    Require(f.TailwindActive, "Missing Tailwind");
                    Call(f, Command.Front);
                    freeCounterBeat = f.BeatClock.LatestBeat.GlobalBeat;
                    break;
                case 5:
                    Require(f.WindCounters == 2 && damage == 2 && freeCounterOffset >= .38 && freeCounterOffset <= .80,
                        $"Free counter offset={freeCounterOffset:F3}, damage={damage}");
                    Call(f, Command.Front);
                    DemoIncomingHit(f);
                    break;
                case 6:
                    Require(blocks == 2 && f.WindCounters == 3 && damage == 3, "Wind parry missed or doubled");
                    Call(f, Command.Middle);
                    break;
                case 7: Call(f, Command.Middle); break;
                case 8: Call(f, Command.Back); break;
                case 9: case 10: case 11: case 12: case 13: case 14:
                    Call(f, Command.Front);
                    if (t == 11) DemoIncomingHit(f);
                    break;
                case 15:
                    Require(f.TailwindActive && blocks == 3 && f.WindCounters == 9, "Expected six additional counters");
                    break;
                case 16:
                    Require(!f.TailwindActive, "Tailwind did not expire");
                    Call(f, Command.Front);
                    break;
                case 17:
                    Require(!f.GuardingCurrentBeat && f.WindCounters == 9, "Free counter after expiry");
                    Call(f, Command.Front);
                    DemoIncomingHit(f);
                    break;
                case 19:
                    Require(blocks == 4 && f.WindCounters == 10, "Normal block failed after expiry");
                    Call(f, Command.Middle);
                    break;
                case 20: Call(f, Command.Middle); break;
                case 21: Call(f, Command.Back); break;
                case 22: Call(f, Command.Front); break;
                case 24:
                    Require(f.WindCounters == 11 && blocks == 4, "Unexpected final counter count");
                    FinishHeroDemo(t, $"damage={damage}, blocks={blocks}, counters={f.WindCounters}, offbeat={freeCounterOffset:F3}");
                    break;
            }
        }

        static void VerifyBard(FightCombatController f, int t)
        {
            // The first trio is isolated from the mark. The archer's preparation
            // counts as one player call although it deals no damage.
            double damage = enemy.PracticeDamage - damageBefore;
            if (t > 0 && t <= 17)
                Require(f.TailwindActive == (t < 17), $"Tailwind expiry at {t}");
            switch (t)
            {
                case 0: Call(f, Command.Back); break;
                case 1: Call(f, Command.Middle); break;
                case 2: Call(f, Command.Front); break;
                case 3:
                    Require(damage == 2 && f.TrioHits == 0, "Early trio");
                    Call(f, Command.Back);
                    break;
                case 4:
                    Require(damage == 5 && f.TrioHits == 1, $"Trio expected 2 + 3, got {damage}");
                    Call(f, Command.Middle);
                    break;
                case 5: Call(f, Command.Middle); break;
                case 6:
                    Require(enemy.HasGoldAimed && damage == 7, "Arrow or mark missing");
                    Call(f, Command.Front);
                    break;
                case 8:
                    Require(demoFollowUps == 1 && f.EncoreHits == 1 && damage == 12,
                        $"Expected warrior 2 + follow-up 2 + encore 1, total={damage} follow={demoFollowUps} encore={f.EncoreHits}");
                    Call(f, Command.Back);
                    break;
                case 9:
                    Require(f.TrioHits == 2, "Second trio missing");
                    Call(f, Command.Back);
                    break;
                case 10:
                    Require(f.TrioHits == 2, "Consecutive performances repeated trio");
                    Call(f, Command.Front);
                    break;
                case 11: case 14: case 15: Call(f, Command.Front); break;
                case 12: case 13: Call(f, Command.Middle); break;
                case 17:
                    Require(enemy.HasGoldAimed, "Missing mark at expiry");
                    beforeExpiryEncores = f.EncoreHits;
                    beforeExpiryFollowUps = demoFollowUps;
                    Call(f, Command.Front);
                    break;
                case 19:
                    Require(f.EncoreHits == beforeExpiryEncores && demoFollowUps == beforeExpiryFollowUps + 1,
                        "Follow-up without Tailwind should have no encore");
                    Call(f, Command.Middle);
                    break;
                case 20: Call(f, Command.Middle); break;
                case 21: Call(f, Command.Back); break;
                case 22: Call(f, Command.Front); break;
                case 24:
                    Require(f.TailwindActive && f.TrioHits == 3 && f.EncoreHits > beforeExpiryEncores, "Tailwind restart");
                    FinishHeroDemo(t, $"damage={damage}, trio={f.TrioHits}, follow={demoFollowUps}, encore={f.EncoreHits}");
                    break;
            }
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
                FinishHeroDemo(t, $"damage={damage}");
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
