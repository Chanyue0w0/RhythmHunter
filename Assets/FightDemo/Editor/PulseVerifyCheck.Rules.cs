using System;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using RhythmHunter.FightDemo;
using RhythmHunter.RhythmDemo;
using Position = RhythmHunter.FightDemo.FightRosterManager.PartyPosition;
using Command = RhythmHunter.FightDemo.FightInputRouter.HeroCommand;

namespace RhythmHunter.FightDemoEditor
{
    static partial class PulseVerifyCheck
    {
        // Keep the original six test-stage indices stable for existing bookmarks.
        static readonly int[] RuleStages = { 6, 1, 2, 0, 2, 1, 1, 0, 2, 6, 1 };
        static readonly Position[] SwordPositions = {
            Position.Back, Position.Front, Position.Middle, Position.Back, Position.Front,
            Position.Middle, Position.Back, Position.Front, Position.Middle, Position.Back, Position.Front
        };
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        static long issued, songBeat;
        static int repeats, received, calls, arrows;
        static float gauge;
        static double damageBefore;
        static double offbeat;
        static FightUnitSlot enemy;

        static void ArrangeParty()
        {
            var catalog = Resources.Load<BarHubCatalog>("BarHubCatalog");
            var party = new BarParty(catalog);
            party.Set((int)SwordPositions[index], catalog.heroes.First(h => h.prefab.EnableSwordCharge));
            if (index == 4) party.Set(2, catalog.heroes.First(h => h.prefab.EnableAimedFollowUp));
            Require(party.Confirm(), "Cannot arrange party");
        }

        // Supply a known judgement at a real FMOD turn. Damage, animations and
        // half-beat dispatch then run through the live combat update.
        static void Call(FightCombatController f, Command command, bool miss = false)
        {
            var b = f.BeatClock.LatestBeat;
            var nearest = new FmodBeatClock.NearestBeat(b.GlobalBeat, b.Bar, b.Beat, b.TimelinePositionMs, 0);
            var result = new FmodRhythmJudge.Result(miss ? FmodRhythmJudge.Grade.Miss : FmodRhythmJudge.Grade.Perfect,
                0, b.TimelinePositionMs, b.TimelinePositionMs, nearest, false, "Pulse test");
            typeof(FightCombatController).GetMethod("ApplyHeroJudgement", Private)
                .Invoke(f, new object[] { f.GetHeroForCommand(command), command, result });
            issued = f.NormalBattleBeatCount;
            songBeat = b.GlobalBeat;
        }

        static Button OrderButton(string label) => UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
            .First(b => b.name == label && b.interactable);

        static bool TestRules(FightCombatController f)
        {
            if (!f.TryGetMusicBeatPosition(out double now) || f.NormalBattleBeatCount < 1) return false;
            var turn = f.NormalBattleBeatCount;
            var sword = f.RosterManager.GetHeroAtPosition(SwordPositions[index]);
            if (index == 4 && step == 1)
            {
                f.GetComponent<FightPauseController>().SetPaused(true);
                OrderButton("隊伍站位").onClick.Invoke();
                OrderButton("後衛").onClick.Invoke();
                OrderButton("中衛").onClick.Invoke();
                OrderButton("取消").onClick.Invoke();
                Require(f.ThirdHero.UnitSlot.CharacterDefinition.EnableAimedFollowUp, "Cancel changed formation");
                OrderButton("隊伍站位").onClick.Invoke();
                OrderButton("中衛").onClick.Invoke();
                OrderButton("後衛").onClick.Invoke();
                step = 10;
                return false;
            }
            if (step == 10)
            {
                ScreenCapture.CaptureScreenshot("Temp/PulseOrder.png");
                step++;
                return false;
            }
            if (step == 11)
            {
                step++;
                OrderButton("套用並重開本關").onClick.Invoke();
                return false;
            }
            if (step == 12)
            {
                if (f.BattleEntranceRunning || f.WaveTransitionActive) return false;
                Require(f.SecondHero.UnitSlot.CharacterDefinition.EnableAimedFollowUp, "ESC swap not applied");
            }
            if (step == 1 || step == 12)
            {
                if (now - f.BeatClock.LatestBeat.GlobalBeat > .14 || turn % 2 == 0) return false;
                Require(f.Pulse == chapter.Stages[RuleStages[index]].Pulse, "Wrong pulse");
                Require(f.MusicComboCount == 0 && f.GetSwordChargeStage(sword) == 1, "State leaked");
                enemy = f.RosterManager.ActiveEnemies.First(e => e && e.HasCharacter);
                Require(enemy.IsEndlessDummy && !enemy.CharacterDefinition.EnemyCanAttack && !f.StageDeadlineEnabled, "Not endless dummy practice");
                Require(enemy.TakeDamage(enemy.MaxHp + 1, FightUnitSlot.DamageKind.DamageOverTime, false, false) > enemy.MaxHp &&
                    enemy.CurrentHp == enemy.MaxHp && !f.BattleEnded, "Lethal dummy damage");
                Require(sword.CharacterDefinition.EnableSwordCharge, "Wrong warrior position");
                damageBefore = enemy.PracticeDamage;
                repeats = received = calls = 0;
                f.HeroCalled += _ => calls++;
                f.AstralChargeReceived += (a,b) => { Require(b == f.ThirdHero.UnitSlot, "Wrong receiver"); received++; };
                f.SwiftCallExecuted += actor => {
                    Require(actor == f.SecondHero.UnitSlot, "Wrong repeat");
                    f.TryGetMusicBeatPosition(out double at);
                    offbeat = at - songBeat;
                    repeats++;
                };
                Log($"Test {index} {f.Pulse} turn={turn} period={f.BeatClock.MillisecondsPerBeat:F1} HP={enemy.HealthReadout}");
                f.TracePulse = true;
                step = 2;
                if (index == 4)
                {
                    arrows = 0;
                    f.AimedProjectileContact += followUp => { if (!followUp) arrows++; };
                }
                if (f.Pulse == BattlePulse.Swift)
                {
                    Call(f, Command.Middle);
                    gauge = f.TeamSkillGaugeExact;
                    Require(f.MusicComboCount == 1, "First Swift input");
                    if (index == 4) Require(f.GetAimedShotProgress(f.SecondHero.UnitSlot) == 1, "First downbeat did not aim");
                    if (index == 8)
                    {
                        f.ApplyPartyDamage(1, songBeat);
                        Require(f.MusicComboCount == 0, "Damage did not break Combo");
                    }
                }
                else Call(f, (Command)SwordPositions[index]);
                return false;
            }
            if (step == 2 && now - songBeat >= .7)
            {
                Require(enemy.CurrentHp == enemy.MaxHp && !f.BattleEnded, "Dummy lost health");
                Log($"damage={enemy.PracticeDamage - damageBefore} sword={f.GetSwordChargeStage(sword)} resonance={received} repeats={repeats} combo={f.MusicComboCount}");
                if (f.Pulse == BattlePulse.Swift)
                {
                    Log($"offbeat={offbeat:F3} gauge={f.TeamSkillGaugeExact}");
                    Require(repeats == 1 && offbeat >= .49 && offbeat < .7 && calls == 1 &&
                        gauge == f.TeamSkillGaugeExact && f.MusicComboCount == (index == 8 ? 0 : 1), "Swift call count or timing");
                    if (index == 8) return true;
                    if (index == 4)
                    {
                        Require(f.GetAimedShotProgress(f.SecondHero.UnitSlot) == 0 && arrows == 0, "Expected only a half-beat shot in flight");
                    }
                    step = 5;
                    return false;
                }
                Require(enemy.PracticeDamage - damageBefore == sword.NormalAbilityPower, "Base damage mismatch");
                Require(received == (index == 3 ? 1 : 0) && f.GetSwordChargeStage(sword) == (index == 3 ? 3 : 2),
                    "Charge mismatch");
                if (index == 3)
                    Require(GameObject.Find("AstralSpark"), "Missing Astral feedback");
                if (f.Pulse != BattlePulse.Heavy) return true;
                var ui = UnityEngine.Object.FindFirstObjectByType<FightScenePresenter>();
                var bars = (Image[])typeof(FightScenePresenter).GetField("approachingPoints", Private).GetValue(ui);
                Require(bars[0].color.b < .2f && bars[0].color.r > .95f && bars[2].color.b > .5f, "Heavy preview");
                Require(bars[0].rectTransform.localScale.y > 1.3f && bars[2].rectTransform.localScale.y == 1, "Accent scale");
                if (index == 10)
                {
                    f.GetComponent<FightPauseController>().SetPaused(true);
                    OrderButton("音樂與音律測試").onClick.Invoke();
                    for (int n = 0; n < 4; n++) OrderButton("Pulse " + n).onClick.Invoke();
                    Require(!f.EnhancedHeavy && f.SongAccents && f.HeavyLevel == 2 && !f.TracePulse, "ESC pulse controls");
                    OrderButton("Pulse 0").onClick.Invoke();
                    OrderButton("Pulse 3").onClick.Invoke();
                    step = 20;
                    return false;
                }
                if (index == 1) ScreenCapture.CaptureScreenshot("Temp/PulseHeavy.png");
                step++;
            }
            if (step == 20)
            {
                ScreenCapture.CaptureScreenshot("Temp/PulseMenu.png");
                step++;
                return false;
            }
            if (step == 21)
            {
                f.GetComponent<FightPauseController>().SetPaused(false);
                step = 3;
                return false;
            }
            if (step == 3 && turn > issued)
            {
                if (index == 10)
                {
                    long raw = (long)Math.Round(PulseTrack.Heavy.Beat(f.BeatClock.LatestRawBeatMs / 1000d));
                    Require(f.IsHeavyAccent(f.BeatClock.LatestBeat.GlobalBeat) == ((raw & 1) == 0), "Source beat mismatch");
                    Log($"B source={raw} turn={turn}");
                    if ((raw & 1) != 0) return false;
                }
                Require(f.IsHeavyAccent(f.BeatClock.LatestBeat.GlobalBeat), "Gold and attack parity disagree");
                damageBefore = enemy.PracticeDamage;
                Call(f, (Command)SwordPositions[index]);
                step++;
            }
            if (step == 4 && now - songBeat >= .7)
            {
                Log((string)typeof(FightCombatController).GetProperty("TimingReadout", Private).GetValue(f));
                var spark = GameObject.Find("Heavy spark");
                if (index == 1 || index == 10) Require(spark != null, "Missing Heavy impact");
                Log($"Heavy {SwordPositions[index]} damage={enemy.PracticeDamage - damageBefore}");
                int multiplier = SwordPositions[index] == Position.Front ? 2 : 1;
                Require(enemy.PracticeDamage - damageBefore == multiplier * sword.NormalAbilityPower, "Accent damage");
                return true;
            }
            if (step == 5 && now - songBeat >= 1.12)
            {
                Require(repeats == 1 && calls == 1, "Recursive repeat");
                Log((string)typeof(FightCombatController).GetProperty("TimingReadout", Private).GetValue(f));
                if (index == 2) Require(f.GetSwordChargeStage(sword) == 3, "Missing second sword hit");
                else
                {
                    Require(enemy.PracticeDamage > damageBefore && arrows == 1, "No arrow after aim");
                    Call(f, Command.Middle);
                    Require(f.GetAimedShotProgress(f.SecondHero.UnitSlot) == 1, "Second downbeat did not aim");
                    step = 7;
                    return false;
                }
                Call(f, Command.Middle, true);
                Require(f.MusicComboCount == 0, "Miss did not clear Combo");
                if (index != 2) return true;
                typeof(FightCombatController).GetField("teamSkillGauge", Private).SetValue(f, f.TeamSkillGaugeMax);
                Require(f.TryStartTeamSkill(), "Cannot begin Team Skill");
                frozen = turn;
                step++;
            }
            if (step == 7 && now - songBeat >= 1.12)
            {
                Log($"ESC swap: ranger calls={calls} repeats={repeats} arrow contacts={arrows} combo={f.MusicComboCount}");
                Require(arrows == 2 && repeats == 2 && calls == 2 && f.MusicComboCount == 2 && f.GetAimedShotProgress(f.SecondHero.UnitSlot) == 0,
                    "Expected one offbeat arrow for each downbeat aim");
                return true;
            }
            if (step == 6)
            {
                Require(repeats == 1, "Leaked repeat");
                if (f.TeamSkillRunning)
                {
                    Require(f.NormalBattleBeatCount == frozen, "Performance advanced a normal turn");
                    return false;
                }
                if (turn > frozen) { Log("Team Skill freeze/resume OK"); return true; }
            }
            return false;
        }
    }
}
