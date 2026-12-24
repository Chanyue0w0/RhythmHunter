using System;
using System.Linq;
using RhythmHunter.FightDemo;
using RhythmHunter.RhythmDemo;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace RhythmHunter.FightDemoEditor
{
    static partial class PulseVerifyCheck
    {
        [MenuItem("Rhythm Hunter/Diagnostics/Pulse battles/Swift practice endurance")]
        static void PracticeRun() => RequestTest(Test.Practice);

        [MenuItem("Rhythm Hunter/Diagnostics/Pulse battles/Swift Fever boundary")]
        static void PracticeBoundaryRun() => RequestTest(Test.PracticeBoundary);

        [MenuItem("Rhythm Hunter/Diagnostics/Pulse battles/Swift pause timing")]
        static void PracticeTimingRun() => RequestTest(Test.PracticeTiming);

        static void PracticeParty()
        {
            var catalog = Resources.Load<BarHubCatalog>("BarHubCatalog");
            var party = new BarParty(catalog);
            party.Set(0, catalog.heroes.First(h => h.prefab.EnableSwordCharge));
            party.Set(1, catalog.heroes.First(h => h.prefab.EnableAimedFollowUp));
            Require(party.Confirm(), "Practice formation");
        }

        static int pausedInput, sent, accepted, downFrame, rawLast, wraps, firstMs, lastFrame;
        static bool pressed, didPause, releasedFever, finishedFever;
        static double nextTap, feverDamage;
        static long nextTurn;
        static void Tap(GamepadButton button)
        {
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(button));
            pressed = true;
            downFrame = Time.frameCount;
        }

        static bool Practice(FightCombatController f, FightPauseController pause, double now)
        {
            if (lastFrame == Time.frameCount || !f.TryGetMusicBeatPosition(out double pos)) return false;
            lastFrame = Time.frameCount;
            var fever = f.GetComponent<FightFeverController>();
            var clock = f.BeatClock;
            if (step == 1)
            {
                f.TracePulse = true;
                pad = InputSystem.AddDevice<Gamepad>();
                pausedInput = sent = accepted = repeats = arrows = calls = wraps = rawLast = 0;
                pressed = didPause = releasedFever = finishedFever = false;
                nextTurn = (long)pos + 3;
                enemy = f.RosterManager.ActiveEnemies.First(e => e && e.HasCharacter);
                if (test == Test.PracticeBoundary)
                    typeof(FightCombatController).GetField("teamSkillGauge", Private).SetValue(f, f.TeamSkillGaugeMax - 1);
                Require(f.SecondHero.UnitSlot.CharacterDefinition.EnableAimedFollowUp, "Expected middle archer");
                f.HeroCalled += c => {
                    calls++;
                    if (c.RhythmResult.Judgement == FmodRhythmJudge.Grade.Perfect) accepted++;
                    clock.TryGetTimelinePositionMs(out firstMs);
                    if (sent <= 9 || calls != accepted && sent % 20 == 0)
                        Log($"Pad {sent} {c.RhythmResult.Judgement} delta={c.RhythmResult.DeltaMs:F0}");
                };
                f.SwiftCallExecuted += actor => {
                    repeats++;
                    if (clock.TryGetTimelinePositionMs(out int t) && repeats <= 9)
                    {
                        Log($"Repeat {repeats} fromInput={t-firstMs}ms");
                        Log((string)typeof(FightCombatController).GetProperty("TimingReadout", Private).GetValue(f));
                    }
                };
                f.AimedProjectileContact += follow => { if (!follow) arrows++; };
                fever.ChargeSucceeded += () => releasedFever = true;
                step = 2;
            }
            Require(!f.BattleEnded && !f.PoisonActive && enemy.CurrentHp == enemy.MaxHp, "Practice interrupted");
            if (pressed && downFrame != Time.frameCount)
            {
                InputSystem.QueueStateEvent(pad, new GamepadState());
                pressed = false;
                return false;
            }
            if (clock.TryGetRawTimelinePositionMs(out int raw))
            {
                if (raw < rawLast - 5000) { wraps++; Log($"Loop {rawLast}->{raw} beat={pos:F2}"); }
                rawLast = raw;
            }
            if (step == 3)
            {
                Require(f.NormalBattleBeatCount == frozen && repeats == pausedInput - 1, "Advanced during pause");
                if (now - pausedAt >= .8)
                {
                    pause.SetPaused(false);
                    Log($"Resume at {pos:F3} frame {Time.frameCount}");
                    step = 2;
                }
                return false;
            }
            if (step == 4)
            {
                if (fever.Active)
                {
                    if (fever.CurrentPhase == FightFeverController.Phase.Charging && now > nextTap)
                    { Tap(GamepadButton.South); nextTap = now + .085; }
                    return false;
                }
                Require(releasedFever && enemy.PracticeDamage > feverDamage, "Fever sequence failed");
                Log($"Fever returned, damage={enemy.PracticeDamage-feverDamage} repeats={repeats} arrows={arrows}");
                finishedFever = true;
                step = 2;
                nextTurn = (long)pos + 2;
            }
            if (test == Test.PracticeBoundary && finishedFever && pos > nextTurn + .1)
            {
                Log($"After resume: accepted={accepted} repeats={repeats} arrows={arrows} combo={f.MusicComboCount}");
                Require(accepted == 2 && repeats == 2 && arrows == 2, "Accepted aim lost at Fever boundary");
                return true;
            }
            if (test == Test.PracticeTiming && sent >= 9)
            {
                if (pos < nextTurn + .15) return false;
                Require(accepted == 9 && repeats == 9 && arrows == 9 && pausedInput == 7, "Pause changed shot count");
                return true;
            }
            bool checkPause = test == Test.PracticeTiming ? accepted % 3 == 1 && accepted != pausedInput :
                !didPause && accepted == 4;
            if (checkPause && repeats == accepted - 1)
            {
                pausedInput = accepted;
                didPause = true; frozen = f.NormalBattleBeatCount; pausedAt = now;
                Log($"Pause at {pos:F3}");
                pause.SetPaused(true); step = 3; return false;
            }
            if (!finishedFever && f.TeamSkillReady && (test == Test.PracticeBoundary || pos > nextTurn + .1))
            {
                Log($"Starting Fever after {accepted} inputs");
                feverDamage = enemy.PracticeDamage;
                Tap(GamepadButton.South); step = 4; return false;
            }
            if (wraps >= 2 && pos > nextTurn + .25)
            {
                Log($"Endurance sent={sent} calls={calls} perfect={accepted} repeats={repeats} arrows={arrows} combo={f.MusicComboCount} damage={enemy.PracticeDamage}");
                Require(didPause && finishedFever && calls == sent && accepted == repeats && arrows == repeats, "Practice input counts");
                return true;
            }
            if (wraps >= 2 || (!finishedFever && f.TeamSkillReady) || (test == Test.PracticeBoundary && sent >= 2)) return false;
            if (pos >= nextTurn + (sent % 3 - 1) * .13 - .08)
            {
                Tap(GamepadButton.North);
                sent++; nextTurn++;
                if (sent % 40 == 0) Log($"At {sent}: combo={f.MusicComboCount} shots={arrows} gauge={f.TeamSkillGauge}");
            }
            return false;
        }
    }
}
