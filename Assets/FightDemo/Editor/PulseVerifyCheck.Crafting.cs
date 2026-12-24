using System.Linq;
using UnityEditor;
using UnityEngine;
using RhythmHunter.FightDemo;
using Command = RhythmHunter.FightDemo.FightInputRouter.HeroCommand;

namespace RhythmHunter.FightDemoEditor
{
    static partial class PulseVerifyCheck
    {
        [MenuItem("Rhythm Hunter/Diagnostics/Pulse battles/Crafting")]
        static void CraftingRun() => RequestTest(Test.Crafting);

        static long craftStart;
        static int cleanses;
        static float hammerDamage;
        static double hammerStart;
        static bool hammerHit;
        static int hammerPulses;
        static Vector2 hammerKick;
        static void VerifyCrafting()
        {
            var f = Object.FindFirstObjectByType<FightCombatController>();
            if (!f) return;
            var pause = f.GetComponent<FightPauseController>();
            if (step == 0)
            {
                var catalog = Resources.Load<BarHubCatalog>("BarHubCatalog");
                var party = new BarParty(catalog);
                party.Set(0, catalog.heroes[index == 1 ? 3 : index == 2 ? 2 : 0]);
                party.Set(1, catalog.heroes[index == 1 ? 1 : 3]);
                party.Set(2, catalog.heroes[4]);
                Require(party.Confirm(), "Party");
                pause.SetPaused(true);
                if (!pause.TryLoadStage(chapter, 0, out string error)) throw new System.Exception(error);
                step++;
                return;
            }
            if (f.GetComponent<FightLevelPlanner>().ActiveStage != chapter.Stages[0]) return;
            if (f.AwaitingBattleStart) { f.TryBeginBattle(); return; }
            if (f.BattleEntranceRunning || f.WaveTransitionActive || !f.BeatClock.HasTimingAnchor ||
                f.NormalBattleBeatCount < 1 || !f.TryGetMusicBeatPosition(out double now)) return;
            if (step == 1)
            {
                Require(f.Pulse == BattlePulse.Astral && !f.BrewingPotion && f.ForgeStacks == 0, "Initial state");
                enemy = f.RosterManager.ActiveEnemies.First(e => e && e.IsEndlessDummy);
                damageBefore = enemy.PracticeDamage;
                craftStart = f.NormalBattleBeatCount;
                Require(f.ThirdHero.UnitSlot.NormalAbilityBehavior == FightCharacterDefinition.AbilityBehavior.BrewPotion, "Brew slot");
                if (index < 2) Require((index == 0 ? f.SecondHero : f.FrontHero).UnitSlot.MaxHp == 4, "Smith HP");
                Log($"Lineup {index} HP={f.PartyHp}");
                mask = cleanses = 0;
                f.TryCleansePartyDebuff += () => { cleanses++; return true; };
                f.TryCleansePartyDebuff += () => { cleanses++; return true; };
                step++;
            }
            long t = f.NormalBattleBeatCount - craftStart;
            if (index == 1 && t == 6 && step == 9 && hammerHit && mask == 0 && now - hammerStart >= .61)
            {
                ScreenCapture.CaptureScreenshot("Temp/PulseHammerFade.png");
                mask++;
            }
            if (index == 0 && (t == 9 || t == 29) && step == t+3 && now-songBeat > .32 && mask != t)
            {
                ScreenCapture.CaptureScreenshot(t == 9 ? "Temp/PulseHeal.png" : "Temp/PulseRefinedHeal.png");
                mask = (int)t;
            }
            if (index == 0 && t == 1 && step == 4)
            {
                if (mask == 0 && now-songBeat > .12) { ScreenCapture.CaptureScreenshot("Temp/PulseLift.png"); mask++; }
                else if (mask == 1 && now-songBeat > .4) { ScreenCapture.CaptureScreenshot("Temp/PulseSmith.png"); mask++; }
                else if (mask == 2 && now-songBeat > .66) { ScreenCapture.CaptureScreenshot("Temp/PulseRecoil.png"); mask++; }
            }
            if (t < step - 2) return;
            step++;
            if (index == 0)
            {
                switch (t)
                {
                    case 0:
                        f.ApplyPartyDamage(3, f.BeatClock.LatestBeat.GlobalBeat);
                        Call(f, Command.Back);
                        Require(f.PotionAge == 1, "Brew must start at one"); break;
                    case 1: case 3:
                        Call(f, Command.Middle);
                        Require(f.GetSwordChargeStage(f.FrontHero.UnitSlot) == (t == 1 ? 2 : 3), "One charge per forge");
                        break;
                    case 2:
                        Require(f.PotionAge == 3, "Natural progress");
                        Call(f, Command.Back);
                        Require(f.PotionAge == 4, "Brew call bonus"); break;
                    case 4:
                        Require(f.ForgeStacks == 2 && f.PotionAge == 6, "Interrupted progress");
                        ScreenCapture.CaptureScreenshot("Temp/PulseForge.png"); break;
                    case 5:
                        Require(f.PotionAge == 7, "Before final bonus");
                        Call(f, Command.Back);
                        Require(f.PotionReady && f.PotionAge == 8 && f.PartyHp == f.MaxPartyHp-3, "Bonus should finish without consuming");
                        Log("Brew started at 1, extra calls reached 8 without consuming");
                        break;
                    case 6: Call(f, Command.Front); break;
                    case 7:
                        Require(f.ForgeStacks == 0 && enemy.PracticeDamage - damageBefore == f.FrontHero.UnitSlot.CharacterDefinition.SwordChargedDamage + f.FrontHero.UnitSlot.CharacterDefinition.SwordDelayedDamage + 4, "Forged charged sword");
                        break;
                    case 8:
                        Require(f.PotionReady && !f.PotionRefined, "Ready after bonus");
                        ScreenCapture.CaptureScreenshot("Temp/PulseReady.png"); break;
                    case 9:
                        Call(f, Command.Back);
                        Require(!f.BrewingPotion && f.PartyHp == f.MaxPartyHp-2 && cleanses == 0, "Normal heal");
                        break;
                    case 10: Call(f, Command.Back); break;
                    case 12: case 13: Call(f, Command.Front); break;
                    case 14:
                        Require(f.GetSwordChargeStage(f.FrontHero.UnitSlot) == 3, "No full charge");
                        int remaining = f.GetSwordChargeBeatsRemaining(f.FrontHero.UnitSlot);
                        Call(f, Command.Middle);
                        Require(f.GetSwordChargeBeatsRemaining(f.FrontHero.UnitSlot) == remaining && f.ForgeStacks == 1,
                            "Full sword must keep its deadline and accept the damage buff");
                        damageBefore = enemy.PracticeDamage;
                        break;
                    case 15: Call(f, Command.Front); break;
                    case 17:
                        Require(f.PotionReady && f.PotionAge == 8, "Passive completion");
                        var data = f.FrontHero.UnitSlot.CharacterDefinition;
                        Require(enemy.PracticeDamage - damageBefore == data.SwordChargedDamage + data.SwordDelayedDamage + 2,
                            $"Charged bonus including explosion {enemy.PracticeDamage-damageBefore}");
                        Log("Charged slash +2 once including delayed damage");
                        break;
                    case 24: Require(f.PotionReady && !f.PotionRefined, "Early refinement"); break;
                    case 25:
                        Require(f.PotionRefined, "Refine eight beats after completion");
                        ScreenCapture.CaptureScreenshot("Temp/PulseRefined.png"); break;
                    case 28: ScreenCapture.CaptureScreenshot("Temp/PulseFlask.png"); break;
                    case 29:
                        Call(f, Command.Back);
                        Require(!f.BrewingPotion && f.PartyHp == f.MaxPartyHp && cleanses == 1, "Refined heal");
                        Log("Sword +4, potion +8/+16, heals 1/2, cleansed once");
                        break;
                    case 30:
                        index++; step = 0; break;
                }
            }
            else if (index == 1)
            {
                switch (t)
                {
                    case 0: case 2: case 3: Call(f, Command.Front); break;
                    case 1: Call(f, Command.Middle); break;
                    case 5:
                        Require(f.ForgeStacks == 3 && enemy.PracticeDamage == damageBefore, "Forging through guard");
                        f.ApplyPartyDamage(2, f.BeatClock.LatestBeat.GlobalBeat);
                        ScreenCapture.CaptureScreenshot("Temp/PulseGold.png"); break;
                    case 6:
                        hammerDamage = f.PartyHp + 6;
                        hammerStart = now;
                        hammerHit = false;
                        hammerPulses = 0;
                        hammerKick = Vector2.zero;
                        var shake = Object.FindFirstObjectByType<RhythmHunter.FightDemo.Art2.Art2BattleCameraShake>();
                        Require(shake && shake.combat == f && shake.cameraController, "Missing battle camera");
                        f.HolyHammerHit += () =>
                        {
                            hammerPulses++;
                            var type = shake.GetType();
                            float strength = (float)type.GetField("hitStrength", Private).GetValue(shake);
                            hammerKick = (Vector2)type.GetField("hitDirection", Private).GetValue(shake) * strength;
                        };
                        enemy.DamageConfirmed += (_, _) =>
                        {
                            if (hammerHit || !f.TryGetMusicBeatPosition(out double hit)) return;
                            hammerHit = true;
                            Log($"Holy hammer hit at +{hit - hammerStart:F3} beats");
                            ScreenCapture.CaptureScreenshot("Temp/PulseContact.png");
                        };
                        Call(f, Command.Front);
                        Require(hammerHit && hammerPulses == 1 && enemy.PracticeDamage - damageBefore == hammerDamage,
                            "Holy hammer must hit and shake during the accepted call");
                        Log("Hammer damage and camera kick confirmed before call returned");
                        Require(f.ForgeStacks == 0, "Hammer consumption"); break;
                    case 8:
                        Log($"Hammer expected {hammerDamage}, actual {enemy.PracticeDamage-damageBefore}");
                        Log($"Hammer pulses {hammerPulses}, kick {hammerKick:F3}");
                        Require(hammerPulses == 1 && hammerKick.y < -.06f && Mathf.Abs(hammerKick.x) < .02f, "Hammer shake");
                        Require(enemy.PracticeDamage - damageBefore == hammerDamage, "Holy hammer");
                        Call(f, Command.Front);
                        Require(f.ForgeStacks == 1, "Reforge");
                        index++; step = 0; break;
                }
            }
            else if (index == 2)
            {
                if (t == 0) Call(f, Command.Middle);
                if (t == 1) { Call(f, Command.Front); Require(f.ForgeStacks == 1, "Aim spent forge"); }
                if (t == 2) { Call(f, Command.Front); Require(f.ForgeStacks == 0, "Shot missed forge"); }
                if (t == 3)
                {
                    Require(enemy.PracticeDamage - damageBefore == f.FrontHero.UnitSlot.NormalAbilityPower + 2, "Arrow bonus");
                    index++; step = 0;
                }
            }
            else
            {
                // Compare twelve calls per pattern, with time for the final delayed explosion.
                if (t < 12) Call(f, Command.Front);
                if (t == 13 || t == 27 || t == 41)
                {
                    Log($"Astral 12 calls {(t == 13 ? "warrior" : t == 27 ? "alternating" : "hammer")} damage={enemy.PracticeDamage-damageBefore}, HP={f.PartyHp}");
                    damageBefore = enemy.PracticeDamage;
                }
                if (t >= 14 && t < 26) Call(f, t % 2 == 0 ? Command.Middle : Command.Front);
                if (t >= 28 && t < 40) Call(f, Command.Middle);
                if (t == 41)
                {
                    Require(f.ForgeStacks == 0, "Repeated hammer consumption");
                }
                if (t == 42 || t == 43) Call(f, Command.Middle);
                if (t >= 44 && t <= 47)
                {
                    Require(f.GetSwordChargeStage(f.FrontHero.UnitSlot) == 3, "Expected full sword for four hits");
                    Call(f, Command.Front);
                }
                if (t == 49)
                {
                    double total = enemy.PracticeDamage - damageBefore;
                    Log($"Two forge calls + four warrior calls damage={total}");
                    var sword = f.FrontHero.UnitSlot.CharacterDefinition;
                    Require(total == 4 * (sword.SwordChargedDamage + sword.SwordDelayedDamage) + 4,
                        "Forge must only enhance the first of four charged slashes");
                    Finish("PASS Crafting");
                }
            }
        }
    }
}
