using System;
using System.Collections.Generic;
using System.Linq;
using RhythmHunter.RhythmDemo;
using UnityEngine;

namespace RhythmHunter.FightDemo
{
    [DisallowMultipleComponent]
    public sealed class FightBossRhythmBattle : MonoBehaviour
    {
        [SerializeField] private FightCombatController fight;
        [SerializeField] private FightBossPhaseTwoTransition transition;
        [SerializeField] private Camera view;
        [SerializeField] private FightBossRhythmChart chart;
        [Header("Boss animation names: Left / Middle / Right")]
        [SerializeField] private string[] chopAnimations = { "Chop_Left", "Chop_Middle", "Chop_Right" };
        [SerializeField] private string chopIdle = "Chop_Idle";
        [Header("Prototype VFX (pooled)")]
        [SerializeField] private FightBossRhythmVisual slashPrefab;
        [Tooltip("Use a translucent pixel arc instead of the particle prefab. Set before entering battle.")]
        [SerializeField] private bool usePixelArc = true;
        [Tooltip("Fraction of a beat spent sliding into each guide. The rest is stationary.")]
        [SerializeField, Range(.15f, .8f)] float slideBeats = .38f;
        [Header("Gold counter finale")]
        [SerializeField, Min(0)] private int counterDamage = 10;
        [SerializeField, Range(0,1)] private float counterFlash = .72f;
        [SerializeField, Min(.01f)] private float counterFlashSeconds = .065f;
        [SerializeField, Min(0)] private float counterRecoil = .23f;
        private FightBossHoldRibbon ribbon;
        private FightBossArcShards counterSparks;
        private FightHitFlashController bossFlash;
        private bool hasCounters;
        private double counterStart;
        private Note endingHold;
        private double musicEndBeat;
        public bool CounterActive => hasCounters && started && CurrentBeat >= counterStart;
        internal bool CounterApproaching => hasCounters && started &&
            CurrentBeat >= counterStart + chart.travelBeats - (GuideCount - 1 + slideBeats);
        internal bool HasCounterChart => chart && chart.notes.Exists(n => n.counter);
        internal bool CounterPreviewRequested { get; set; }
        public int CounterHits { get; private set; }
        public int CounterRelays { get; private set; }
        double lastCounterSound;
        public int CounterMisses { get; private set; }
        public bool CounterFinished => CounterActive && endingHold == null && notes.All(n => !n.source.counter || n.resolved);
        public bool HoldingCounter
        {
            get
            {
                foreach (var note in notes)
                    if (!note.resolved && Sustained(note)) return true;
                return false;
            }
        }
        private FightBossPixelArc pixelArc;
        private FightBossArcShards shards;
        private FightBossPhaseTwoChartLight chartLight;
        [SerializeField] private FightBossRhythmVisual guardPrefab;
        [SerializeField] private bool guardAtHeroCastAnchor=true;
        [SerializeField] private Vector3 guardEffectOffset;
        [Header("Phase two shield placement")]
        [SerializeField] private bool guardAtHeroBodyCenter=true;
        [Tooltip("Camera right/up/forward offset. Negative Z brings the shield toward the camera.")]
        [SerializeField] private Vector3 guardCameraOffset=new(0,0,-.08f);
        [SerializeField] private Vector3[] guardLaneOffsets=new Vector3[3];
        [SerializeField] private Vector3 targetOffset = new(0, .75f, 0);
        [SerializeField, Min(.1f)] private float guardDurationBeats = 1f;
        [SerializeField, Min(.1f)] private float guardScale = 1.22f;
        [SerializeField, Min(0)] private float guardHeightAboveFeet = 1f;
        [Tooltip("Song milliseconds after an incorrect press. 0 disables input lock; does not change arrival times.")]
        [SerializeField, Min(0)] private float missLockMilliseconds = 80;
        [SerializeField, Min(1f)] private float missDamage = 1;
        [Header("Phase Two Playtesting")]
        [Tooltip("啟用後，僅在 Boss 二階段保留至少 2 HP，護甲與 Miss 照常結算。")]
        [SerializeField] private bool preventPlayerDeathForTesting = false;
        public bool PreventPlayerDeathForTesting => preventPlayerDeathForTesting;
        public enum HitSoundMode { Immediate, AlignToArrival }
        [Header("Phase Two Hit Audio (existing successful-input event)")]
        [SerializeField] private HitSoundMode hitSoundMode = HitSoundMode.AlignToArrival;
        [Tooltip("Song milliseconds. Positive plays later, negative earlier. Does not move notes or judgement.")]
        [SerializeField] private float hitSoundOffsetMs;
        [Tooltip("Minimum real-time lead for music timeline scheduling; shorter lead uses immediate feedback.")]
        [SerializeField, Min(0)] private float minimumSoundLeadMs = 25;
        public double LastInputErrorMs { get; private set; }
        public double MeanInputErrorMs => errorCount > 0 ? errorSum / errorCount : 0;
        public double InputDeviationMs => errorCount > 0 ? Math.Sqrt(Math.Max(0,errorSquareSum/errorCount-MeanInputErrorMs*MeanInputErrorMs)) : 0;
        public int InputSampleCount => errorCount;
        private int errorCount;
        private double errorSum, errorSquareSum;
        [Header("Victory presentation")]
        [SerializeField] private GameObject victoryExplosion;
        [SerializeField, Min(.1f)] private float victoryWaitSeconds = 1.2f;
        public int Hits { get; private set; }
        public int MissedNotes { get; private set; }
        public int BadInputs { get; private set; }
        public int SkippedTransitionNotes { get; private set; }
        public string LastJudgement { get; private set; } = "";
        public string ChartError { get; private set; }
        public double CurrentBeat { get; private set; }
        public int CreatedVisuals { get; private set; }
        public int LaunchedNotes { get; private set; }
        public float LaunchProgress => Mathf.Clamp01((LaunchedNotes - 1f) / Mathf.Max(1, notes.Count - SkippedTransitionNotes - 1));
        public bool Running => started && !outro && fight && fight.BossPhaseTwoActive && !fight.BattleEnded && !fight.DefeatSlowMotionActive;
        public event Action<int, bool, double> NoteResolved;
        private sealed class Note
        {
            public double beat;
            public int tick;
            public double NextBeat => beat + tick * FightBossRhythmChart.CounterIntervalBeats;
            public int lane;
            public FightBossRhythmChart.Note source;
            public bool animationStarted, accepted, resolved, skipped, launched, holding, rapid;
            public bool assisted, relayHead;
            public FightBossRhythmVisual visual;
        }
        private readonly List<Note> notes = new();
        private readonly Stack<FightBossRhythmVisual> slashPool = new(), guardPool = new();
        private readonly List<(FightBossRhythmVisual visual, int lane, double end, bool success)> guards = new();
        private readonly List<FightBossRhythmVisual> allVisuals = new();
        private readonly FightCharacterCombatAnimator.Sequence[] animations = new FightCharacterCombatAnimator.Sequence[3];
        private readonly double[] animationLeadBeats = new double[3];
        private Note displayedAttack;
        private readonly FightUnitSlot[] heroes = new FightUnitSlot[3];
        private FightUnitSlot boss;
        private FightBossGemFinale finale;
        public bool FinaleActive => finale && finale.Active;
        public FightUnitSlot Boss => boss;
        private bool started, originKnown, readySeen, outro, animationPlaying;
        private double originBeat, lockedUntil = double.NegativeInfinity;
        private float outroElapsed;
        private void OnEnable()
        {
            if (!fight) fight = GetComponent<FightCombatController>();
            if (!transition) transition = GetComponent<FightBossPhaseTwoTransition>();
            finale=GetComponent<FightBossGemFinale>();
            chartLight = GetComponentInChildren<FightBossPhaseTwoChartLight>(true);
            if (fight) { fight.BossPhaseTwoStarted += Begin; fight.BossPhaseTwoMusicEnded += BeginOutro; }
        }
        private void Begin()
        {
            Clear(); Hits = MissedNotes = BadInputs = SkippedTransitionNotes = 0; LastJudgement = "";
            var stage = fight.GetComponent<FightLevelPlanner>()?.ActiveStage;
            if (stage && stage.PulseChart) chart = stage.PulseChart;
            ChartError = null;
            errorCount=0;errorSum=errorSquareSum=LastInputErrorMs=0;
            fight.AudioPlayer.PrepareBeatSounds(fight.BossHitSoundPath);
            string error = null;
            if (!chart || !chart.Validate(out error))
            { ChartError = chart ? error : "Assign a Boss rhythm chart."; Debug.LogError(ChartError, this); return; }
            if ((!usePixelArc && !slashPrefab) || !guardPrefab || !transition || !view)
            { ChartError = "Assign transition, camera, slash and guard prefabs."; Debug.LogError(ChartError, this); return; }
            hasCounters = chart.notes.Exists(n => n.counter);
            // A counter chart owns the ending even if a legacy scene still has gem charging enabled.
            finale = hasCounters ? null : GetComponent<FightBossGemFinale>();
            CounterHits = CounterMisses = CounterRelays = 0;
            lastCounterSound = double.NegativeInfinity;
            counterStart = double.PositiveInfinity;
            boss = fight.RosterManager.ActiveEnemies.FirstOrDefault(x => x && x.BossPhaseOneProtected);
            if (!boss) { ChartError = "Protected Boss missing."; Debug.LogError(ChartError, this); return; }
            heroes[0] = fight.FrontHero.UnitSlot; heroes[1] = fight.SecondHero.UnitSlot; heroes[2] = fight.ThirdHero.UnitSlot;
            foreach (var entry in chart.notes) notes.Add(new Note { source = entry, beat = entry.arrivalBeat, lane = (int)entry.lane });
            for (int lane = 0; lane < 3; lane++)
            {
                var source = boss.CombatAnimator.FindSequence(chopAnimations[lane]);
                if (source == null || source.Frames.Count == 0) { ChartError = "Missing animation: " + chopAnimations[lane]; continue; }
                // Playback copy only: dense chart phrases may fit a chop into one beat, without changing authored data.
                var copy = new FightCharacterCombatAnimator.Sequence();
                copy.Configure(source.Animation, source.Frames, source.FramesPerSecond, -1, -1, -1);
                float total = Enumerable.Range(0, source.Frames.Count).Sum(i => source.GetFrameBeats(i));
                copy.ConfigureFrameBeats(Enumerable.Range(0, source.Frames.Count).Select(i => source.GetFrameBeats(i) / Mathf.Max(.01f, total) * chart.animationBeats));
                animations[lane] = copy;
                // First marked frame is the release point; unmarked legacy sequences release at the end.
                int releaseFrame = Enumerable.Range(0, source.Frames.Count).Where(source.PlaysAttackEffectAt).DefaultIfEmpty(source.Frames.Count).First();
                animationLeadBeats[lane] = Enumerable.Range(0, releaseFrame).Sum(i => (double)copy.GetFrameBeats(i));
            }
            if (ChartError != null) { Debug.LogError(ChartError, this); notes.Clear(); return; }
            started = true;
            Prewarm(false); Prewarm(true);
            if (pixelArc != null) shards ??= pixelArc.CreateShards(transform);
            if (hasCounters)
            {
                ribbon ??= new FightBossHoldRibbon(transform);
                counterSparks ??= new FightBossArcShards(transform, ribbon.Material);
                bossFlash = boss.GetComponentInChildren<FightHitFlashController>(true);
            }
        }
        private bool ReadBeat(out double beat)
        {
            beat = 0; var clock = fight.BeatClock;
            if (!clock || clock.BossSectionJumpInProgress || !clock.HasTimingAnchor ||
                !clock.TryGetTimelinePositionMs(out int continuous) || !clock.TryGetRawTimelinePositionMs(out int raw) ||
                !clock.TryGetMarkerPosition("Normal_End", out int start)) return false;
            double global = clock.LatestBeat.GlobalBeat + (continuous - clock.LatestBeat.TimelinePositionMs) / clock.MillisecondsPerBeat;
            if (!originKnown)
            {
                originBeat = global - (raw - start) / clock.MillisecondsPerBeat;
                // FMOD markers use integer milliseconds; remove sub-millisecond marker rounding on a whole beat.
                if (Math.Abs(originBeat - Math.Round(originBeat)) < .02) originBeat = Math.Round(originBeat);
                originKnown = true;
            }
            var track = clock.BattleTrack;
            bool variableTempo = track == PulseTrack.Heavy || track == PulseTrack.Swift;
            if (variableTempo)
            {
                // After a seek the first callback may land on the next turn. Anchor the
                // chart to song position and express calibrated inputs in the same grid.
                beat = (track.Beat(raw / 1000d) - track.BossBeat) / clock.MusicBeatsPerChartBeat;
                originBeat = global - beat * clock.MusicBeatsPerChartBeat;
            }
            else beat = global - originBeat;
            counterStart = double.PositiveInfinity;
            foreach (var note in notes)
            {
                note.beat = note.source.EffectiveBeat(clock.ChartBeatMilliseconds, beat, raw - start);
                if (note.source.counter) counterStart = Math.Min(counterStart, note.beat - chart.travelBeats);
            }
            notes.Sort((a, b) => a.beat.CompareTo(b.beat));
            // Free-time notes need their calibrated order, not the rounded beat in the asset.
            if (!readySeen)
            {
                for (int i = 0; i < notes.Count; i++)
                {
                    var current = notes[i];
                    current.rapid = false;
                    if (current.source.counter) continue;
                    for (int j = i - 1; j >= 0 && current.beat - notes[j].beat < .75; j--)
                        if (!notes[j].source.counter && notes[j].lane == current.lane)
                            current.rapid = notes[j].rapid = true;
                }
            }
            // The music marker may fall between quarter beats. Sustain the final keycap
            // across that fraction without adding an off-grid hit.
            endingHold = null;
            if (hasCounters && notes.Count > 0 && clock.TryGetMarkerPosition("Boss_End", out int end))
            {
                var last = notes[notes.Count - 1];
                musicEndBeat = variableTempo
                    ? (track.Beat(end / 1000d) - track.BossBeat) / clock.MusicBeatsPerChartBeat
                    : (end - start) / clock.MillisecondsPerBeat;
                double gap = musicEndBeat - last.beat - last.source.Duration;
                if (!last.skipped && last.source.Duration > 0 && gap > 0 && gap < FightBossRhythmChart.CounterIntervalBeats)
                    endingHold = last;
            }
            return true;
        }
        private void Update()
        {
            if (!started) return;
            if (!fight || !fight.BossPhaseTwoActive || fight.BattleEnded || fight.DefeatSlowMotionActive) { Clear(); return; }
            foreach (var visual in allVisuals) if (visual && visual.gameObject.activeSelf) visual.SetPaused(fight.IsPaused || fight.TimingCalibrationActive);
            if (fight.IsPaused || fight.TimingCalibrationActive) return;
            shards?.Tick(Time.deltaTime);
            counterSparks?.Tick(Time.deltaTime);
            if (outro)
            {
                outroElapsed += Time.deltaTime;
                if (outroElapsed >= victoryWaitSeconds && (!boss || !boss.DeathPresentationPending)) fight.CompleteBossRhythmBattle();
                return;
            }
            if (!ReadBeat(out double beat)) return;
            CurrentBeat = beat;
            boss.SetBossSurvivalHealth(1 - fight.BossPhaseTwoSecondsRemaining / Mathf.Max(.01f, fight.BossPhaseTwoDurationSeconds));
            if (!transition.Ready) return;
            if (CounterPreviewRequested)
            {
                CounterPreviewRequested = false;
                if (hasCounters && JumpBeforeCounters()) return;
                Debug.LogWarning("無法跳至反擊段，繼續原本譜面。", this);
            }
            if (!readySeen)
            {
                readySeen = true;
                if (fight.BeatClock.TryGetRawTimelinePositionMs(out int raw) && fight.BeatClock.TryGetMarkerPosition("Normal_End", out int start) &&
                    !chart.ValidateTiming(fight.BeatClock.ChartBeatMilliseconds, beat, raw - start, fight.BossRhythmJudge.PerfectWindowMs, out string timingError))
                { Debug.LogWarning("[Boss chart] " + timingError, this); }
                foreach (var note in notes) if (note.beat - chart.travelBeats - animationLeadBeats[note.lane] < beat)
                { note.resolved = note.skipped = true; SkippedTransitionNotes++; }
            }
            if (animationPlaying && boss.CombatAnimator.VisualSequenceComplete)
            { boss.CombatAnimator.InterruptPlayback(); boss.CombatAnimator.SetIdleOverride(chopIdle); animationPlaying = false; }
            if(finale && finale.Advance(beat))return;
            AdvanceNotes(beat);
            if (animationPlaying && displayedAttack != null)
                boss.CombatAnimator.SampleVisualSequenceBeats(beat - (LaunchBeat(displayedAttack) - animationLeadBeats[displayedAttack.lane]));
            for (int i = guards.Count - 1; i >= 0; i--)
            {
                var guard = guards[i]; float remaining = (float)(guard.end - beat);
                if (remaining <= 0) { Return(guard.visual, true); guards.RemoveAt(i); continue; }
                guard.visual.Present(GuardTarget(guard.lane), view.transform.rotation, guardScale,
                    guard.success ? new Color(.25f, .9f, 1, Mathf.Clamp01(remaining / guardDurationBeats))
                        : new Color(.5f, .75f, 1, .6f * Mathf.Clamp01(remaining / guardDurationBeats)));
            }
        }
        private bool JumpBeforeCounters()
        {
            // Seek on the native song timeline. ReadBeat will rebuild the continuous beat origin.
            var clock = fight.BeatClock;
            double leadIn = Math.Max(GuideCount, chart.travelBeats + 1);
            double first = counterStart + chart.travelBeats;
            double target = Math.Max(0, first - leadIn);
            var track = clock.BattleTrack;
            int offset = track == PulseTrack.Heavy || track == PulseTrack.Swift
                ? (int)Math.Round(1000 * (track.Seconds(track.BossBeat + target * clock.MusicBeatsPerChartBeat)
                    - track.Seconds(track.BossBeat)))
                : (int)Math.Round(target * clock.MillisecondsPerBeat);
            if (!clock.JumpToBossSection(offset)) return false;
            ClearVisuals();
            fight.AudioPlayer.StopBeatSounds();
            boss.CombatAnimator.InterruptPlayback();
            boss.CombatAnimator.SetIdleOverride(chopIdle);
            displayedAttack = null;
            animationPlaying = originKnown = readySeen = false;
            lockedUntil = double.NegativeInfinity;
            CurrentBeat = 0;
            Hits = MissedNotes = BadInputs = SkippedTransitionNotes = LaunchedNotes = 0;
            CounterHits = CounterMisses = errorCount = 0;
            CounterRelays = 0;
            lastCounterSound = double.NegativeInfinity;
            errorSum = errorSquareSum = LastInputErrorMs = 0;
            LastJudgement = "";
            foreach (var note in notes)
            {
                note.tick = 0;
                note.assisted = note.relayHead = note.holding = false;
                note.accepted = note.resolved = note.skipped = note.animationStarted = note.launched = false;
            }
            return true;
        }

        // The visual lead-in is shared. Counter input still opens on the chart's original cue.
        internal const int GuideCount = 4;
        double LaunchBeat(Note note) => note.beat - (GuideCount - 1 + slideBeats);

        internal static float GuideProgress(double remaining, float slide, bool rapid = false)
        {
            // Half-beat volleys use intermediate stops. Keep the initial slide from the boss.
            if (rapid && remaining <= GuideCount - 1)
            {
                float steps = Mathf.Max(0, (float)remaining * 2);
                float whole = Mathf.Floor(steps);
                float partial = Mathf.SmoothStep(0, 1, (steps - whole) / slide);
                return 1 - (whole + partial) / (2 * GuideCount);
            }
            // Evaluate directly from song time, including after a pause or seek.
            float progress = 0;
            for (int stop = 0; stop < GuideCount; stop++)
                progress += Mathf.SmoothStep(1, 0, (float)(remaining - stop) / slide);
            return progress / GuideCount;
        }

        private void AdvanceNotes(double beat)
        {
            double window = fight.BossRhythmJudge.PerfectWindowMs / fight.BeatClock.ChartBeatMilliseconds;
            ribbon?.BeginFrame();
            foreach (var note in notes)
            {
                if ((note.resolved && note != endingHold) || (finale && finale.WillReplaceNote(note.beat))) continue;
                double launch = LaunchBeat(note);
                if (launch - animationLeadBeats[note.lane] > beat) continue;
                if (!note.animationStarted)
                {
                    note.animationStarted = true;
                    if (beat < launch + .01)
                    { boss.CombatAnimator.PlayVisualSequence(boss.CombatAnimator.TargetRenderer, animations[note.lane], false, true); displayedAttack = note; animationPlaying = true; }
                }
                if (note.source.counter)
                {
                    if (beat >= launch) AdvanceHold(note, beat, window);
                    continue;
                }
                if (beat >= launch && note.visual == null)
                { note.visual = Rent(false); LaunchedNotes++; }
                if (note.visual)
                {
                    var origin = boss.CastEffectAnchor ? boss.CastEffectAnchor.position : boss.ActorRoot.position;
                    float t = GuideProgress(note.beat - beat, slideBeats, note.rapid);
                    Vector3 target = Target(note.lane);
                    Vector3 position = Vector3.Lerp(origin, target, t);
                    Vector3 direction = target - origin;
                    float scale = 1;
                    if (chartLight && chartLight.TryFitLane(view, target, t, ref position, ref direction, out float width, true))
                        scale = pixelArc?.ScaleToFit(width, t) ?? 1;
                    note.visual.PresentFlight(position, direction, view.transform.rotation, scale,
                        note.accepted ? new Color(1, .85f, .25f, 1) : new Color(1, .2f, .12f, 1),
                        t, chartLight ? chartLight.FloorHeight : 0, beat, note.rapid);
                }
                if (note.accepted && beat >= note.beat) Resolve(note, true);
                // Delay only failure settlement through the same calibrated late-input window; visual arrival stays exact.
                else if (!note.accepted && beat > note.beat + window + Math.Max(0, -fight.BossRhythmJudge.JudgementOffsetMs) / fight.BeatClock.ChartBeatMilliseconds)
                    Resolve(note, false);
                if (fight.DefeatSlowMotionActive || fight.BattleEnded) break;
            }
            ribbon?.EndFrame();
        }

        bool Sustained(Note note) => note.assisted || (note.holding && fight.IsBossLaneHeld(note.lane));

        // A clean handoff lets the departing hero finish just the overlapping tail.
        // The new hero still needs to be held. Never grant ticks prior to the handoff.
        private void TryRelay(Note next, double beat, double window)
        {
            if (next.tick != 0 || next.relayHead || Math.Abs(next.beat - beat) > window) return;
            foreach (var previous in notes)
            {
                if (!previous.source.counter || previous.resolved || previous.lane == next.lane ||
                    previous.beat >= next.beat || previous.beat + previous.source.Duration < next.beat ||
                    previous.assisted || !previous.holding || !fight.IsBossLaneHeld(previous.lane)) continue;
                previous.assisted = true;
                next.relayHead = true;
                CounterRelays++;
                break;
            }
        }

        private void AdvanceHold(Note note, double beat, double window)
        {
            if (!note.launched) { note.launched = true; LaunchedNotes++; }
            bool held = Sustained(note);
            note.holding = held;
            double late = window + Math.Max(0, -fight.BossRhythmJudge.JudgementOffsetMs) / fight.BeatClock.ChartBeatMilliseconds;
            while (!note.resolved && beat >= note.NextBeat)
            {
                if (held || note.accepted) Resolve(note, true);
                else if (beat > note.NextBeat + late) Resolve(note, false);
                else break;
            }
            if (!note.resolved || note == endingHold)
                ribbon.Draw(view, chartLight, Target(note.lane), beat - note.beat,
                    note == endingHold ? musicEndBeat - note.beat : note.source.Duration, slideBeats, held, note.assisted);
        }

        public void Submit(FightInputRouter.HeroCommand command, double inputAgeMs, string profile)
        {
            if(finale && ReadBeat(out double finaleBeat) && finale.Advance(finaleBeat))
            {
                CurrentBeat=finaleBeat;
                if(command==FightInputRouter.HeroCommand.TeamSkill)finale.Press();
                return;
            }
            int lane = (int)command;
            if (!Running || !transition.Ready || lane < 0 || lane > 2 || fight.IsPaused || fight.TimingCalibrationActive || !originKnown) return;
            var judge = fight.BossRhythmJudge; judge.SetInputProfile(profile);
            if (!ReadBeat(out double now)) return;
            CurrentBeat = now;
            if (!judge.TryGetEvaluatedBeat(inputAgeMs, out double global)) return;
            JudgeLane(lane, (global - originBeat) / fight.BeatClock.MusicBeatsPerChartBeat);
        }
        private void JudgeLane(int lane, double beat)
        {
            // Visual input feedback is independent of timing and the miss lock.
            heroes[lane]?.CombatAnimator?.Play("Defence_back");
            if (beat < lockedUntil) return;
            double window = fight.BossRhythmJudge.PerfectWindowMs / fight.BeatClock.ChartBeatMilliseconds;
            var note = FindNearestNote(lane, beat, window);
            // During mixed chart transitions, a visible ordinary wave still owns its guard input.
            if (CounterActive || (CounterApproaching && note == null &&
                !notes.Exists(n => !n.source.counter && !n.resolved)))
            {
                // A fresh press starts or rejoins a hold. Extra presses never add pulses.
                foreach (var hold in notes)
                    if (hold.source.counter && !hold.resolved && hold.lane == lane &&
                        beat >= hold.beat - Math.Max(.5, window) && beat <= hold.beat + hold.source.Duration + window)
                    {
                        // Rejoining cannot recover a pulse whose judgement window has closed.
                        while (!hold.resolved && beat > hold.NextBeat + window)
                            Resolve(hold, false);
                        if (!hold.resolved) hold.holding = true;
                        break;
                    }
                if (note == null) return;
                if (note.source.counter)
                {
                    TryRelay(note, beat, window);
                    note.accepted = true;
                    if (CurrentBeat >= note.NextBeat) Resolve(note, true);
                    return;
                }
            }
            // Retrigger one shield per hero without stacking translucent particles.
            for (int i = guards.Count - 1; i >= 0; i--)
            {
                if (guards[i].lane != lane) continue;
                Return(guards[i].visual, true);
                guards.RemoveAt(i);
            }
            var guard = Rent(true);
            double end = Math.Max(CurrentBeat, note != null ? note.beat : CurrentBeat) + guardDurationBeats;
            guards.Add((guard, lane, end, note != null));
            guard.SetGuardLifetime((float)((end - CurrentBeat) * fight.BeatClock.ChartBeatMilliseconds * .001));
            guard.Present(GuardTarget(lane), view.transform.rotation, guardScale, note != null ? Color.cyan : new Color(.5f,.75f,1,.6f));
            if (note == null)
            { BadInputs++; LastJudgement = "MISS"; lockedUntil = beat + missLockMilliseconds / fight.BeatClock.ChartBeatMilliseconds; return; }
            note.accepted = true; LastJudgement = "BLOCK";
            LastInputErrorMs=(beat-note.beat)*fight.BeatClock.ChartBeatMilliseconds;
            errorCount++;errorSum+=LastInputErrorMs;errorSquareSum+=LastInputErrorMs*LastInputErrorMs;
            if(fight.BeatClock.TryGetTimelinePositionMs(out int nowMs))
                fight.AudioPlayer.PlayBeatSound(fight.BossHitSoundPath,fight.BossHitSoundVolume,
                    nowMs+(note.beat-CurrentBeat)*fight.BeatClock.ChartBeatMilliseconds+hitSoundOffsetMs,
                    hitSoundMode==HitSoundMode.AlignToArrival,minimumSoundLeadMs);
            // Successful input owns audio; impact resolves at arrival without replaying the sound.
            if (CurrentBeat >= note.beat) Resolve(note, true);
        }
        private Note FindNearestNote(int lane, double beat, double window)
        {
            Note best = null;
            double bestDistance = double.PositiveInfinity;
            foreach (var candidate in notes)
            {
                if (candidate.resolved || candidate.accepted || candidate.lane != lane || (finale && finale.WillReplaceNote(candidate.beat))) continue;
                double distance = Math.Abs(candidate.NextBeat - beat);
                if (distance > window + 1e-6) continue;
                if (best == null || distance < bestDistance - 1e-9 ||
                    (Math.Abs(distance - bestDistance) <= 1e-9 && candidate.beat < best.beat))
                { best = candidate; bestDistance = distance; }
            }
            return best;
        }
        private void Resolve(Note note, bool blocked)
        {
            if (note.resolved) return;
            double arrival = note.NextBeat;
            note.resolved = ++note.tick >= note.source.TickCount;
            note.accepted = false;
            if (note.resolved && note != endingHold) note.holding = false;
            if (note.visual)
            {
                if (blocked) shards?.Burst(note.visual.transform, view.transform);
                Return(note.visual, false);
                note.visual = null;
            }
            if (blocked)
            {
                Hits++;
                if (note.source.counter) Counter(note);
                else fight.ReportBossGuard(heroes[note.lane]);
            }
            else if (note.source.counter)
            {
                CounterMisses++;
                LastJudgement = "";
            }
            else
            {
                MissedNotes++; LastJudgement = "MISS";
                fight.ApplyPartyDamage(missDamage, (long)Math.Round(originBeat + note.beat * fight.BeatClock.MusicBeatsPerChartBeat));
            }
            NoteResolved?.Invoke(note.lane, blocked, arrival);
        }
        private void Counter(Note note)
        {
            LastJudgement = "COUNTER";
            // Last full beat of the final hold. This is a team animation, not three extra ticks.
            bool teamFinish = CounterRelays >= 2 && note == notes[notes.Count - 1] &&
                              note.tick - 1 == Mathf.Max(0, note.source.TickCount / 4 - 1) * 4;
            if (teamFinish)
            {
                foreach (var hero in heroes) hero?.CombatAnimator?.Play("Attack_back");
            }
            else heroes[note.lane]?.CombatAnimator?.Play("Attack_back");
            double at = note.beat + (note.tick - 1) * FightBossRhythmChart.CounterIntervalBeats;
            bool relay = note.relayHead && note.tick == 1;
            bool accent = teamFinish || relay || note.resolved || (note.tick - 1) % 4 == 0;
            if (at > lastCounterSound + .001)
            {
                fight.AudioPlayer.PlayBeatSound(fight.BossHitSoundPath, fight.BossHitSoundVolume * (accent ? 1 : .72f), 0, false, 0);
                lastCounterSound = at;
            }
            CounterHits++;
            Vector3 target = Target(note.lane);
            if (teamFinish)
            {
                for (int lane = 0; lane < 3; lane++) chartLight?.PulseLane(Target(lane));
            }
            else chartLight?.PulseLane(target);
            var renderer = boss.CombatAnimator.TargetRenderer;
            Vector3 center = renderer ? renderer.bounds.center : boss.ImpactEffectAnchor.position;
            counterSparks.CounterImpact(center, view.transform, teamFinish ? 2.4f : relay ? 2 : accent ? 1.45f : .8f);
            if (relay || teamFinish) chartLight?.RelayBurst();
            // HP follows the music until Boss_End, even when every gold note is hit.
            if (counterDamage > 0) fight.ShowCounterNumber(boss, counterDamage);
            // Resolve advances the tick exactly once, including the offbeat of a hold.
            Vector3 away = Vector3.ProjectOnPlane(center - Target(1), Vector3.up).normalized;
            if (bossFlash) bossFlash.CounterHit(counterFlash, counterFlashSeconds, away * counterRecoil * (accent ? 1.45f : .7f));
        }

        private Vector3 Target(int lane)
        {
            var actor = heroes[lane];
            var foot = actor && actor.ActorInstance ? actor.ActorInstance.transform.Find("FootAnchor") : null;
            return (foot ? foot.position : actor ? actor.transform.position : transform.position) + targetOffset;
        }
        private Vector3 GuardTarget(int lane)
        {
            var actor=heroes[lane];
            var sprite=actor&&actor.CombatAnimator?actor.CombatAnimator.TargetRenderer:null;
            Vector3 position=guardAtHeroBodyCenter&&sprite?sprite.bounds.center:
                guardAtHeroCastAnchor&&actor&&actor.CastEffectAnchor?actor.CastEffectAnchor.position:Target(lane);
            // Back-facing frames have different padding and weapons. Keep the shield
            // at torso height through the transition from defence to idle.
            var foot=actor&&actor.ActorInstance?actor.ActorInstance.transform.Find("FootAnchor"):null;
            if(guardAtHeroBodyCenter&&foot&&view)
                position=foot.position+view.transform.up*guardHeightAboveFeet;
            Vector3 offset=guardCameraOffset+(guardLaneOffsets!=null&&lane<guardLaneOffsets.Length?guardLaneOffsets[lane]:Vector3.zero);
            return position+guardEffectOffset+(view?view.transform.TransformDirection(offset):offset);
        }
        private FightBossRhythmVisual CreateVisual(bool guard)
        {
            var visual = !guard && usePixelArc
                ? (pixelArc ??= new FightBossPixelArc()).Create(transform)
                : Instantiate(guard ? guardPrefab : slashPrefab, transform);
            if (guard) visual.ConfigureGuard();
            allVisuals.Add(visual);
            CreatedVisuals++;
            return visual;
        }
        private FightBossRhythmVisual Rent(bool guard)
        {
            var pool = guard ? guardPool : slashPool;
            FightBossRhythmVisual visual;
            if (pool.Count > 0) visual = pool.Pop();
            else visual = CreateVisual(guard);
            visual.gameObject.SetActive(true); return visual;
        }
        private void Prewarm(bool guard)
        {
            var pool = guard ? guardPool : slashPool;
            while (pool.Count < 8)
            {
                Return(CreateVisual(guard), guard);
            }
        }
        private void Return(FightBossRhythmVisual visual, bool guard)
        { if (!visual) return; visual.gameObject.SetActive(false); (guard ? guardPool : slashPool).Push(visual); }
        private void BeginOutro()
        {
            if (!started || outro || fight.BattleEnded || fight.DefeatSlowMotionActive) return;
            if (ReadBeat(out double beat)) { CurrentBeat = beat; if(!finale || !finale.Advance(beat))AdvanceNotes(beat); }
            // The late window for the final tick closes when the song ends.
            if (endingHold != null && !endingHold.resolved && endingHold.NextBeat <= musicEndBeat)
                Resolve(endingHold, Sustained(endingHold));
            if (fight.DefeatSlowMotionActive || fight.BattleEnded) return;
            outro = true; outroElapsed = 0; ClearVisuals();
            if (boss)
            {
                if (victoryExplosion)
                {
                    var effect = Instantiate(victoryExplosion, boss.ActorRoot.position, victoryExplosion.transform.rotation);
                    (effect.GetComponent<FightBattleEffect>() ?? effect.AddComponent<FightBattleEffect>()).Configure(fight, false, 5);
                }
                bool gemFinish=finale&&finale.Active;
                if(gemFinish&&!finale.HasDisplayedBeamDamageThisBeat&&finale.BeamDamage>0)fight.ShowEnemyDamageNumber(boss,finale.BeamDamage);
                // Music-end execution is independent of participation, including zero presses.
                boss.ReleaseBossPhaseOneProtection(); boss.TakeDamage(Mathf.Max(99999,boss.CurrentHp), FightUnitSlot.DamageKind.Direct, true, !gemFinish && !hasCounters);
                finale?.BossDied();
            }
        }
        internal void SkipRemainingNotes()
        {
            ClearVisuals();
            foreach(var note in notes)note.resolved=note.skipped=true;
            fight.AudioPlayer.StopBeatSounds();
        }
        public void EnterGemFinale()
        {
            SkipRemainingNotes();
            boss?.CombatAnimator?.InterruptPlayback();boss?.CombatAnimator?.SetIdleOverride(chopIdle);
            displayedAttack=null;animationPlaying=false;
        }
        private void ClearVisuals()
        {
            shards?.Clear();
            counterSparks?.Clear();
            ribbon?.Clear();
            foreach (var note in notes) note.holding = false;
            endingHold = null;
            if (bossFlash && CounterHits > 0) bossFlash.ClearFlash();
            foreach (var note in notes) if (note.visual) { Return(note.visual, false); note.visual = null; }
            foreach (var guard in guards) Return(guard.visual, true); guards.Clear();
        }
        private void Clear()
        {
            hasCounters = false;
            if(fight)fight.AudioPlayer.StopBeatSounds();
            ClearVisuals(); notes.Clear(); started = originKnown = readySeen = outro = animationPlaying = false;
            lockedUntil = double.NegativeInfinity; CurrentBeat = 0; LaunchedNotes = 0; displayedAttack = null;
        }
        private void OnDisable()
        {
            if (fight) { fight.BossPhaseTwoStarted -= Begin; fight.BossPhaseTwoMusicEnded -= BeginOutro; }
            Clear(); foreach (var visual in allVisuals) if (visual) Destroy(visual.gameObject);
            allVisuals.Clear(); slashPool.Clear(); guardPool.Clear();
            shards?.Dispose();
            shards = null;
            counterSparks?.Dispose();
            counterSparks = null;
            ribbon?.Dispose();
            ribbon = null;
            pixelArc?.Dispose();
            pixelArc = null;
        }
    }
}
