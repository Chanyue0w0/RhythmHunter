using UnityEngine;
using RhythmHunter.RhythmDemo;

namespace RhythmHunter.FightDemo
{
    // Configure data before roster (-500) spawns and before FMOD initializes.
    [DefaultExecutionOrder(-1000), DisallowMultipleComponent]
    public sealed class FightLevelPlanner : MonoBehaviour
    {
        [SerializeField] private FightChapterDefinition chapter;
        [Tooltip("Zero-based index in Chapter.Stages. Selected before entering Play Mode.")]
        [SerializeField, Min(0)] private int stageIndex;
        [SerializeField] private FightRosterManager roster;
        [SerializeField] private FmodBeatClock beatClock;
        [SerializeField] private FightEnvironmentSelector environmentSelector;
        [Tooltip("Chapters available in the pause-menu test selector. Explicit references also include their stages in builds.")]
        [SerializeField] private FightChapterDefinition[] selectableChapters = System.Array.Empty<FightChapterDefinition>();
        public System.Collections.Generic.IReadOnlyList<FightChapterDefinition> SelectableChapters => selectableChapters;
        static string selectedScene;
        static FightChapterDefinition runtimeChapter;
        static int runtimeStage;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSessionSelection(){selectedScene=null;runtimeChapter=null;runtimeStage=0;previewBoss=previewCounters=false;}
        static bool previewBoss, previewCounters;
        public static void SelectFromBar(FightChapterDefinition target, int index)
        {
            selectedScene = SceneTransitionManager.Battle;
            runtimeChapter = target;
            runtimeStage = index;
            previewBoss = previewCounters = false;
        }
        public bool TrySelectForReload(FightChapterDefinition target, int index, out string error, bool phaseTwo = false, bool counters = false)
        {
            if(target==null || (target!=chapter && System.Array.IndexOf(selectableChapters,target)<0))
            {error="Chapter is not available in this scene.";return false;}
            if(index<0||index>=target.Stages.Count||target.Stages[index]==null)
            {error="Stage is not configured.";return false;}
            var stage=target.Stages[index];
            if(!stage.Validate(out error))return false;
            if((phaseTwo || counters) && !stage.BossStage){error="請先選擇首領關卡。";return false;}
            var environment=stage.Environment?stage.Environment:target.DefaultEnvironment;
            if(environmentSelector&&!environmentSelector.CanApply(environment,out error))return false;
            selectedScene=gameObject.scene.path;runtimeChapter=target;runtimeStage=index;previewBoss=phaseTwo || counters;previewCounters=counters;
            error=null;return true;
        }
        public FightChapterDefinition Chapter => chapter;
        public int StageIndex => stageIndex;
        public FightStageDefinition SelectedStage => chapter != null && stageIndex >= 0 && stageIndex < chapter.Stages.Count ? chapter.Stages[stageIndex] : null;
        public FightStageDefinition ActiveStage { get; private set; }
        public bool TryFindNextStage(out FightChapterDefinition nextChapter, out int nextIndex)
        {
            nextChapter = null; nextIndex = -1;
            var ordered = new System.Collections.Generic.List<FightChapterDefinition>();
            foreach (var entry in selectableChapters) if (entry && !ordered.Contains(entry)) ordered.Add(entry);
            if (chapter && !ordered.Contains(chapter)) ordered.Insert(0, chapter);
            int current = ordered.IndexOf(chapter);
            if (current < 0) return false;
            for (int c = current; c < ordered.Count; c++)
                for (int s = c == current ? stageIndex + 1 : 0; s < ordered[c].Stages.Count; s++)
                {
                    var candidate = ordered[c].Stages[s];
                    if (!candidate || !candidate.IncludeInProgression) continue;
                    if (!candidate.Validate(out string error))
                    { Debug.LogWarning($"[Next Stage] Skipping {candidate.name}: {error}", candidate); continue; }
                    var environment = candidate.Environment ? candidate.Environment : ordered[c].DefaultEnvironment;
                    if (environmentSelector && !environmentSelector.CanApply(environment, out error))
                    { Debug.LogWarning($"[Next Stage] Skipping {candidate.name}: {error}", candidate); continue; }
                    nextChapter = ordered[c]; nextIndex = s; return true;
                }
            return false;
        }
        public FightEnvironmentDefinition SelectedEnvironment => SelectedStage != null && SelectedStage.Environment != null
            ? SelectedStage.Environment : chapter != null ? chapter.DefaultEnvironment : null;
        public string ConfigurationError { get; private set; }

        private void Awake()
        {
            bool selected = runtimeChapter && (selectedScene == gameObject.scene.path || selectedScene == gameObject.scene.name);
            bool jumpToBoss = selected && previewBoss;
            bool jumpToCounters = selected && previewCounters;
            previewBoss = previewCounters = false;
            if(selected){chapter=runtimeChapter;stageIndex=runtimeStage;}
            if (chapter == null) return; // Legacy scenes retain their own roster and song.
            var stage = SelectedStage;
            if (stage == null) { Fail("Selected Chapter/Stage is missing."); return; }
            if (roster == null || beatClock == null) { Fail("Roster or song clock reference is missing."); return; }
            if (beatClock.IsReady) { Fail("Stage must be selected before the song clock initializes."); return; }
            if (environmentSelector != null && !environmentSelector.CanApply(SelectedEnvironment, out string environmentError))
            { Fail(environmentError); return; }
            if (!roster.TryConfigureStage(stage, out string error)) { Fail(error); return; }
            if (environmentSelector != null) environmentSelector.TryApply(SelectedEnvironment, out _);
            beatClock.Configure(stage.MusicEventPath, beatClock.MusicStartDelaySeconds, false, beatClock.MusicVolume);
            beatClock.ConfigureBattleTrack();
            // Guided practice may continue indefinitely. Reuse the song's native loop,
            // without enabling a stage deadline or overtime Pressure.
            // The combat deadline must not disable music looping in normal/practice stages.
            // BossMusicStage disarms the native loop only when phase one is cleared.
            beatClock.ConfigureStageSections(true);
            ActiveStage = stage;
            GetComponent<FightCombatController>()?.SetBattlePulse(stage.Pulse);
            if(jumpToBoss && stage.BossStage)
            {
                if (jumpToCounters) GetComponent<FightBossRhythmBattle>().CounterPreviewRequested = true;
                GetComponent<FightBossStageDebug>()?.QueuePhaseTwo();
            }
        }
        private void Fail(string message)
        {
            ConfigurationError = message;
            Debug.LogError("[FightLevelPlanner] " + message + " Existing scene configuration retained.", this);
        }
    }
}
