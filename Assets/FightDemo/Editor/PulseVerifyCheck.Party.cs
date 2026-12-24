using System.Linq;
using RhythmHunter.FightDemo;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RhythmHunter.FightDemoEditor
{
    static partial class PulseVerifyCheck
    {
        [MenuItem("Rhythm Hunter/Diagnostics/Pulse battles/Party selection")]
        static void PartyRun() => RequestTest(Test.Party);

        static void VerifyParty()
        {
            void Press(string name) => OrderButton(name).onClick.Invoke();
            if (step >= 5)
            {
                var bar = Object.FindFirstObjectByType<BarHubController>();
                if (!bar) return;
                if (step == 5)
                {
                    bar.Stages();
                    Press("Stage 2-1");
                    Press("Edit 0");
                    ScreenCapture.CaptureScreenshot("Temp/PulsePicker.png");
                    step++;
                    return;
                }
                if (step == 6)
                {
                    Press("Choose 1");
                    Press("Edit 0");
                    Press("Choose 3");
                    Press("Edit 2");
                    Press("Choose 2");
                    Press("Edit 2");
                    Press("Choose 4");
                    var party = (BarParty)typeof(BarHubController).GetField("party", Private).GetValue(bar);
                    Require(party.Complete && party[0].prefab.CharacterId == "Dwarf" &&
                        party[2].prefab.CharacterId == "Alchemist" && party[1].prefab.EnableSwordCharge,
                        "Tavern did not swap the active party");
                    ScreenCapture.CaptureScreenshot("Temp/PulseParty.png");
                    step++;
                    return;
                }
                Finish("PASS Party");
                return;
            }

            var f = Object.FindFirstObjectByType<FightCombatController>();
            if (!f) return;
            var pause = f.GetComponent<FightPauseController>();
            if (step == 0)
            {
                var catalog = Resources.Load<BarHubCatalog>("BarHubCatalog");
                Require(catalog.heroes.Select(h => h.prefab).Distinct().Count() == 5, "Expected five unique heroes");
                Require(new BarParty(catalog).Confirm(), "Default team");
                pause.SetPaused(true);
                if (!pause.TryLoadStage(chapter, 1, out string error)) throw new System.Exception(error);
                step++;
                return;
            }
            if (f.GetComponent<FightLevelPlanner>().ActiveStage != chapter.Stages[1]) return;
            if (f.AwaitingBattleStart) { f.TryBeginBattle(); return; }
            if (f.BattleEntranceRunning || f.WaveTransitionActive || !f.BeatClock.HasTimingAnchor) return;
            if (step == 1)
            {
                pause.SetPaused(true);
                Press("隊伍站位");
                Press("前衛"); Press("Reserve 0"); Press("取消");
                Require(f.FrontHero.UnitSlot.CharacterDefinition.EnableSwordCharge, "Cancel replaced active hero");
                Press("隊伍站位");
                Press("中衛"); Press("Reserve 0");
                Press("Reserve 1"); Press("後衛");
                Press("前衛"); Press("中衛");
                ScreenCapture.CaptureScreenshot("Temp/PulseBench.png");
                step++;
                return;
            }
            if (step == 2) { Press("套用並重開本關"); step++; return; }
            if (step == 3)
            {
                if (pause.IsPaused || f.NormalBattleBeatCount < 2) return;
                var slots = f.RosterManager.ActiveHeroes;
                Require(slots.Count == 3 && slots.All(h => h && h.HasCharacter) &&
                    slots[0].CharacterDefinition.CharacterId == "Dwarf" &&
                    slots[1].CharacterDefinition.EnableSwordCharge &&
                    slots[2].CharacterDefinition.CharacterId == "Alchemist", "Wrong battle party");
                Require(slots[0].NormalAbilityBehavior == FightCharacterDefinition.AbilityBehavior.Forge &&
                    slots[2].NormalAbilityBehavior == FightCharacterDefinition.AbilityBehavior.BrewPotion, "Unexpected ability");
                ScreenCapture.CaptureScreenshot("Temp/PulseLineup.png");
                Log("Heavy practice: Dwarf / Warrior / Alchemist");
                step++;
                return;
            }
            step++;
            EditorSceneManager.LoadSceneInPlayMode("Assets/FightDemo/Scenes/BarScene.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
        }
    }
}
