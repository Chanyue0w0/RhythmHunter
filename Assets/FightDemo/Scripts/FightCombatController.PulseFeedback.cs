using System;
using UnityEngine;

namespace RhythmHunter.FightDemo
{
    public sealed partial class FightCombatController
    {
        [Header("Pulse playtest")]
        public bool EnhancedHeavy = true;
        public bool SongAccents;
        [Range(0,2)] public int HeavyLevel = 1;
        public bool TracePulse;
        public float HeavyImpact { get; private set; }
        internal float HeavyStrength => EnhancedHeavy && Pulse == BattlePulse.Heavy ? .65f + .35f * HeavyLevel : 0;
        internal Vector3 HeavyHitPoint { get; private set; }
        internal double HeavyHitBeat { get; private set; } = double.NegativeInfinity;

        private struct PulseCall
        {
            public FightUnitSlot actor;
            public bool accent, syncAttack;
            public double targetBeat;
            public CallTrace trace;
        }
        private sealed class CallTrace
        {
            public long beat;
            public int dispatch;
            public double target, realTime;
            public string label, animation = "-", sound = "-", hit = "-";
            public string Offset(int time) => (time - target).ToString("+0;-0;0");
            public override string ToString() =>
                $"{label}  target {target:0}  call {Offset(dispatch)}  anim {animation}  sfx {sound}  hit {hit}";
        }
        private PulseCall currentCall;
        private CallTrace previousTrace, latestTrace;
        internal string TimingReadout => $"FMOD ms   {Pulse}   turn {NormalBattleBeatCount}   beat {beatClock.LatestBeat.GlobalBeat}\n{previousTrace}\n{latestTrace}";

        internal void ClearPulseFeedback()
        {
            previousTrace = latestTrace = null;
            HeavyHitBeat = double.NegativeInfinity;
        }

        private void BeginPulseCall(FightUnitSlot actor, long beat, bool repeat, double delta, bool accent)
        {
            currentCall = new PulseCall { actor = actor, accent = accent,
                syncAttack = IsSwiftAttack(actor), targetBeat = beat + (repeat ? .5 : 0) };
            if (!TracePulse || !beatClock || !beatClock.TryGetTimelinePositionMs(out int ms)) return;
            var anchor = beatClock.LatestBeat;
            previousTrace = latestTrace;
            string input = repeat ? "half" : $"input {delta:+0;-0;0}";
            if (repeat && previousTrace != null && previousTrace.beat == beat)
                input += $" gap {ms - previousTrace.dispatch} wall {(Time.realtimeSinceStartupAsDouble - previousTrace.realTime) * 1000:0}";
            latestTrace = currentCall.trace = new CallTrace {
                beat = beat, dispatch = ms, realTime = Time.realtimeSinceStartupAsDouble, label = $"#{beat} {input}",
                target = anchor.TimelinePositionMs + (beat - anchor.GlobalBeat + (repeat ? .5 : 0)) * beatClock.MillisecondsPerBeat
            };
        }

        internal void TracePulseSound()
        {
            var trace = currentCall.trace;
            if (trace != null && trace.sound == "-" && beatClock.TryGetTimelinePositionMs(out int ms))
                trace.sound = trace.Offset(ms);
        }

        internal void TracePulseAnimation(FightUnitSlot actor, FightCharacterCombatAnimator.CombatAnimation animation)
        {
            var trace = currentCall.trace;
            if (trace != null && currentCall.actor == actor && beatClock.TryGetTimelinePositionMs(out int ms))
                trace.animation = $"{animation} {trace.Offset(ms)}";
        }

        private void ResolvePulseImpact(NormalImpact hit)
        {
            var call = hit.call;
            double before = hit.target.DamageProgress;
            Vector3 point = call.accent ? hit.target.ImpactEffectAnchor.position : default;
            HeavyImpact = call.accent && !TeamSkillRunning && !BossPhaseTwoActive ? HeavyStrength : 0;
            try
            {
                hit.resolve?.Invoke();
                if (!hit.target || hit.target.DamageProgress <= before) return;
                if (call.trace != null && TracePulse && beatClock.TryGetTimelinePositionMs(out int ms))
                    call.trace.hit = call.trace.Offset(ms);
                if (HeavyImpact <= 0 || WaveTransitionActive || !TryGetMusicBeatPosition(out double now)) return;
                HeavyHitPoint = point;
                HeavyHitBeat = now;
                AudioPlayer.Play(SwordHitEvent + "_S3", .31f * HeavyImpact, point, pitch: .69f);
            }
            finally { HeavyImpact = 0; }
        }
    }
}
