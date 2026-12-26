using UnityEngine;
using Move = RhythmHunter.FightDemo.FightCharacterCombatAnimator.CombatAnimation;

namespace RhythmHunter.FightDemo
{
    public sealed partial class FightCombatController
    {
        FightUnitSlot dancer;
        public int RelayBonus { get; private set; }

        int TakeRelay(FightUnitSlot actor)
        {
            if (!dancer || dancer == actor || RelayBonus == 0) return 0;
            int amount = RelayBonus;
            RelayBonus = 0;
            craftEffects?.SetRelay(null,0);
            HeroSound(actor,"Dancer_Relay",.35f);
            return amount;
        }

        string Dance(FightUnitSlot actor, bool repeat)
        {
            var target = FindFrontLivingEnemy();
            if (!target || WaveTransitionActive) return "接力待命";
            dancer = actor;
            RelayBonus = TailwindActive ? 2 : 1;
            Crafts.SetRelay(actor,RelayBonus);
            HeroMotion(actor,TailwindActive);
            HeroSound(actor,"Dancer_Ring",.52f);
            if (!repeat) TriggerAimedFollowUp(actor);
            int version = rosterVersion, damage = (TailwindActive ? 3 : 1) + SpendForge(actor);
            bool wind = TailwindActive;
            ScheduleNormalImpact(actor,target,() =>
            {
                Crafts.ExtraBurst(actor,target,wind);
                ApplyHeroDamage(version,actor,target,damage,false);
            });
            return "接力之舞";
        }

        FightUnitSlot lancer;
        long spearReadyAt, spearEnd, lastThrust;
        public int LanceCounters { get; private set; }
        public bool LanceReady => SpearStatus(NormalBattleBeatCount) > 0;

        int SpearStatus(long tick)
        {
            if (!lancer) return 0;
            if (tick < spearReadyAt) return (int)(tick - spearReadyAt);
            return spearEnd == 0 ? 7 : (int)System.Math.Max(0,spearEnd-tick);
        }

        string ReadySpear(FightUnitSlot actor,long beat,bool repeat)
        {
            long tick = NormalBattleBeatCount + System.Math.Max(0,beat-latestCombatBeat);
            int status = SpearStatus(tick);
            if (status < 0) return "聖槍準備中";
            if (status == 0)
            {
                lancer = actor;
                spearReadyAt = tick + 2;
                spearEnd = 0;
                HeroMotion(actor,false);
                HeroSound(actor,"Lancer_Ready",.52f);
                Crafts.ExtraBurst(actor,actor,false);
                return "聖槍準備";
            }
            SpearHit(false,repeat);
            return "聖槍突刺";
        }

        void OnSpearBlock(long beat)
        {
            if (!LanceReady || lastThrust == beat || !IsCurrentHero(rosterVersion,lancer)) return;
            lastThrust = beat;
            if (spearEnd == 0) spearEnd = NormalBattleBeatCount + 6;
            SpearHit(true,false);
        }

        void SpearHit(bool counter,bool repeat)
        {
            var target = FindFrontLivingEnemy();
            if (!target || WaveTransitionActive) return;
            var actor = lancer;
            int version = rosterVersion;
            int damage = counter ? 3 : 2 + SpendForge(actor) + (repeat ? 0 : TakeRelay(actor));
            if (!counter && !repeat) TriggerAimedFollowUp(actor);
            HeroMotion(actor,true);
            HeroSound(actor,counter ? "Lancer_Counter" : "Lancer_Pierce",counter ? .55f : .56f);
            ScheduleNormalImpact(actor,target,() =>
            {
                if (counter) LanceCounters++;
                Crafts.ExtraBurst(actor,target,true);
                ApplyHeroDamage(version,actor,target,damage,false);
            });
        }

        sealed class DrumState
        {
            public GameObject actor;
            public int stacks;
            public long start = -1;
        }

        readonly System.Collections.Generic.Dictionary<FightUnitSlot,DrumState> drums = new();
        const int RageLength = 8, Recovery = 4;
        public int DrumStrikes { get; private set; }
        public int DrumHits { get; private set; }
        public bool DrumRageActive
        {
            get
            {
                if (drums.Count != 0)
                    foreach (var enemy in fightScene2Enemies)
                        if (DrumRageOn(enemy)) return true;
                return false;
            }
        }
        internal bool DrumRageOn(FightUnitSlot enemy) =>
            enemy && enemy.HasCharacter && enemy.CurrentHp > 0 && drums.TryGetValue(enemy,out var d) &&
            d.actor && d.actor == enemy.ActorInstance && d.start >= 0 && NormalBattleBeatCount < d.start + RageLength;

        void AdvanceDrums(long beat)
        {
            if (drums.Count == 0) return;
            foreach (var enemy in fightScene2Enemies)
            {
                if (!DrumRageOn(enemy)) continue;
                long age = NormalBattleBeatCount - drums[enemy].start;
                if (age > 0 && age % 2 == 1 && TryDrumAttack(enemy,beat)) DrumStrikes++;
            }
        }

        string PlayDrum(FightUnitSlot actor,long beat,bool repeat)
        {
            var target = FindFrontLivingEnemy();
            if (!target || WaveTransitionActive) return "戰鼓待命";
            bool angry = DrumRageOn(target);
            long tick = NormalBattleBeatCount + System.Math.Max(0,beat-latestCombatBeat);
            bool trigger = false;
            if (!BossActive && GetComponent<FightLevelPlanner>()?.ActiveStage?.Tutorial != true)
            foreach (var e in fightScene2Enemies)
            {
                if (!e || !e.HasCharacter || e.CurrentHp <= 0 || e.IsEndlessDummy ||
                    e.CharacterDefinition.CharacterId is not ("Goblin_Normal" or "Goblin_Killer" or "Goblin_Giant")) continue;
                if (!drums.TryGetValue(e,out var d) || d.actor != e.ActorInstance)
                    drums[e] = d = new DrumState { actor = e.ActorInstance };
                if (d.start >= 0 && tick < d.start + RageLength + Recovery) continue;
                if (++d.stacks < 3) continue;
                d.start = tick;
                d.stacks = 0;
                trigger = true;
            }
            HeroMotion(actor,angry || trigger);
            HeroSound(actor,trigger ? "Drummer_Provoke" : angry ? "Drummer_Rage" : "Drummer_Beat",trigger ? .84f : angry ? .71f : .64f);
            if (!repeat) TriggerAimedFollowUp(actor);
            int damage = (angry ? 5 : 2) + SpendForge(actor) + (repeat ? 0 : TakeRelay(actor));
            int version = rosterVersion;
            ScheduleNormalImpact(actor,target,() =>
            {
                DrumHits++;
                Crafts.ExtraBurst(actor,target,angry || trigger);
                ApplyHeroDamage(version,actor,target,damage,false);
            });
            return angry ? "戰鼓共振" : "激戰鼓聲";
        }

        FightUnitSlot cleric;
        long blessingEnd;
        public bool Blessed => cleric && NormalBattleBeatCount < blessingEnd;
        string Bless(FightUnitSlot actor,long beat)
        {
            cleric = actor;
            blessingEnd = NormalBattleBeatCount + System.Math.Max(0,beat-latestCombatBeat) + 4;
            HeroMotion(actor,false);
            HeroSound(actor,"Cleric_Bless",.52f);
            Crafts.ExtraBurst(actor,actor,false);
            return "聖音祝福";
        }

        void ConsumeBlessing()
        {
            if (!Blessed || !IsCurrentHero(rosterVersion,cleric)) return;
            blessingEnd = 0;
            HealPartyHealth(cleric,1);
            HeroMotion(cleric,true);
            HeroSound(cleric,"Cleric_Heal",.65f);
            foreach (var unit in rosterManager.ActiveHeroes)
                if (unit && unit.HasCharacter) Crafts.ExtraBurst(cleric,unit,true);
        }

        FightUnitSlot previousCall, penultimateCall;
        bool replyReady;
        public int ReplyHits { get; private set; }

        string Duel(FightUnitSlot actor,bool repeat)
        {
            var target = FindFrontLivingEnemy();
            if (!target || WaveTransitionActive) return "雙劍待命";
            bool reply = replyReady && !repeat;
            replyReady = false;
            HeroMotion(actor,reply);
            HeroSound(actor,reply ? "Duelist_Reply" : "Duelist_Cut",.6f);
            int damage = (reply ? 5 : 2) + SpendForge(actor) + (repeat ? 0 : TakeRelay(actor));
            if (!repeat) TriggerAimedFollowUp(actor);
            int version = rosterVersion;
            ScheduleNormalImpact(actor,target,() =>
            {
                if (reply) ReplyHits++;
                Crafts.ExtraBurst(actor,target,reply);
                ApplyHeroDamage(version,actor,target,damage,false);
            });
            return reply ? "回應斬" : "雙鳴斬";
        }

        FightUnitSlot echoOwner;
        long echoBeat;
        public int EchoHits { get; private set; }

        void TryEcho(FightUnitSlot next,long beat)
        {
            var owner = echoOwner;
            echoOwner = null;
            if (!owner || next == owner || beat != echoBeat + 1 || !IsCurrentHero(rosterVersion,owner)) return;
            EchoStrike(owner,true,false);
        }

        string EchoStrike(FightUnitSlot actor,bool afterimage,bool repeat)
        {
            var target = FindFrontLivingEnemy();
            if (!target || WaveTransitionActive) return "回聲待命";
            HeroMotion(actor,afterimage);
            HeroSound(actor,afterimage ? "Echo_Shade" : "Echo_Cut",afterimage ? .43f : .51f);
            int version = rosterVersion;
            int damage = afterimage ? 2 : 2 + SpendForge(actor) + (repeat ? 0 : TakeRelay(actor));
            if (!afterimage && !repeat) TriggerAimedFollowUp(actor);
            ScheduleNormalImpact(actor,target,() =>
            {
                if (afterimage) EchoHits++;
                Crafts.ExtraBurst(actor,target,afterimage);
                ApplyHeroDamage(version,actor,target,damage,false);
            });
            return "回聲斬";
        }

        FightUnitSlot jumper;
        long landAt;
        int plungeBonus;
        public bool Airborne => jumper;
        public int Landings { get; private set; }

        long ActionTick(long beat) => NormalBattleBeatCount + (beat > latestCombatBeat ? 1 : 0);

        string Leap(FightUnitSlot actor,long beat,bool repeat)
        {
            if (repeat) return "躍升中";
            long tick = ActionTick(beat);
            if (jumper)
            {
                bool early = tick < landAt;
                Land(early);
                if (early) return "緊急落地";
            }
            if (!FindFrontLivingEnemy() || WaveTransitionActive) return "躍升待命";
            jumper = actor;
            landAt = tick + 2;
            plungeBonus = SpendForge(actor) + TakeRelay(actor);
            TriggerAimedFollowUp(actor);
            HeroMotion(actor,false);
            HeroSound(actor,"Dragoon_Leap",.54f);
            Crafts.SetJump(actor,2);
            return "脈衝躍升";
        }

        void AdvanceJump()
        {
            if (!jumper) return;
            if (landAt <= NormalBattleBeatCount) Land(false);
            else Crafts.SetJump(jumper,(int)(landAt-NormalBattleBeatCount));
        }

        void Land(bool early)
        {
            var actor = jumper;
            jumper = null;
            Crafts.SetJump(null,0);
            var target = FindFrontLivingEnemy();
            if (!target || WaveTransitionActive || !IsCurrentHero(rosterVersion,actor)) return;
            HeroMotion(actor,true);
            HeroSound(actor,early ? "Dragoon_Dive" : "Dragoon_Drop",early ? .5f : .75f);
            Crafts.ExtraBurst(actor,target,!early);
            Landings++;
            ApplyHeroDamage(rosterVersion,actor,target,(early ? 3 : 6)+plungeBonus,false);
        }

        struct MeteorCast
        {
            public long due;
            public int damage;
            public FightUnitSlot owner;
        }
        readonly System.Collections.Generic.List<MeteorCast> meteors = new(4);
        public int MeteorHits { get; private set; }

        string CastMeteor(FightUnitSlot actor,long beat,bool repeat)
        {
            if (!FindFrontLivingEnemy() || WaveTransitionActive) return "隕星待命";
            meteors.Add(new MeteorCast
            {
                due = ActionTick(beat) + 3,
                owner = actor,
                damage = 5 + SpendForge(actor) + (repeat ? 0 : TakeRelay(actor))
            });
            HeroMotion(actor,false);
            HeroSound(actor,"Meteor_Cast",.5f);
            if (!repeat) TriggerAimedFollowUp(actor);
            return "隕星預約";
        }

        void ResolveMeteors()
        {
            while (meteors.Count > 0 && meteors[0].due <= NormalBattleBeatCount)
            {
                var cast = meteors[0];
                meteors.RemoveAt(0);
                craftEffects?.SetMeteor(null,0,0,null);
                var actor = cast.owner;
                var target = FindFrontLivingEnemy();
                if (!target || battleEnded || WaveTransitionActive || !IsCurrentHero(rosterVersion,actor)) continue;
                MeteorHits++;
                HeroMotion(actor,true);
                HeroSound(actor,"Meteor_Fall",.72f);
                Crafts.ExtraBurst(actor,target,true);
                ApplyHeroDamage(rosterVersion,actor,target,cast.damage,false);
            }
        }

        FightUnitSlot clockTarget;
        public int TimeShifts { get; private set; }

        bool Accelerate(FightUnitSlot ally)
        {
            if (!ally || !IsCurrentHero(rosterVersion,ally)) return false;
            if (ally == jumper)
            {
                plungeBonus += 2;
                Land(false);
                return true;
            }
            // One call advances only the oldest pending cast. Later reservations keep their timing.
            if (meteors.Count > 0 && meteors[0].owner == ally)
            {
                var cast = meteors[0];
                cast.due -= 2;
                cast.damage += 2;
                meteors[0] = cast;
                ResolveMeteors();
                return true;
            }
            if (ally == lancer && SpearStatus(NormalBattleBeatCount) < 0)
            {
                spearReadyAt = NormalBattleBeatCount;
                return true;
            }
            if (ally == brewer && !PotionRefined)
            {
                AddPotionProgress(2);
                return true;
            }
            return false;
        }

        string WindClock(FightUnitSlot actor,bool repeat)
        {
            var ally = clockTarget;
            bool shifted = !repeat && Accelerate(ally);
            if (shifted) TimeShifts++;
            HeroMotion(actor,shifted);
            HeroSound(actor,shifted ? "Chrono_Shift" : "Chrono_Tick",shifted ? .44f : .36f);
            Crafts.ExtraBurst(actor,shifted ? ally : actor,shifted);
            return shifted ? "發條加速" : "沒有可加速的等待";
        }

        public int InnerPower { get; private set; }
        const int MonkLimit = 3;
        void ResetExpansion()
        {
            drumHits.Clear();
            clockTarget = null;
            TimeShifts = 0;
            meteors.Clear();
            MeteorHits = 0;
            craftEffects?.SetMeteor(null,0,0,null);
            jumper = null;
            craftEffects?.SetJump(null,0);
            Landings = 0;
            echoOwner = null;
            EchoHits = 0;
            previousCall = penultimateCall = null;
            replyReady = false;
            ReplyHits = 0;
            cleric = null;
            blessingEnd = 0;
            drums.Clear();
            DrumStrikes = DrumHits = 0;
            lancer = null;
            lastThrust = -1;
            LanceCounters = 0;
            dancer = null;
            RelayBonus = 0;
            craftEffects?.SetRelay(null,0);
            bard = partner = null;
            windUntil = 0;
            readyTrio = false;
            TrioHits = EncoreHits = 0;
            WindCounters = 0;
            InnerPower = 0;
            craftEffects?.SetPower(null, 0);
        }

        public int WindCounters { get; private set; }

        string BraceBlade(FightUnitSlot actor,long beat,bool repeat)
        {
            if (repeat || mageGuards.Exists(g=>g.start==beat && g.actor==actor)) return "架劍中";
            var guard = new MageGuard { actor=actor, receiver=actor, start=beat,
                end=beat+1, version=rosterVersion, blade=true };
            mageGuards.Add(guard);
            ArmGuard(beat,1);
            HeroMotion(actor,false);
            HeroSound(actor,"Windblade_Guard",.58f);
            Crafts.ExtraBurst(actor,actor,false);
            if (TailwindActive)
            {
                float delay = TryGetMusicBeatPosition(out double now)
                    ? Mathf.Clamp((float)(beat+.5-now),.01f,1f) : .5f;
                QueueBladeCounter(guard,delay);
            }
            return "架劍";
        }

        void QueueBladeCounter(MageGuard guard,float delay)
        {
            if (guard.counterQueued || WaveTransitionActive) return;
            var target = FindFrontLivingEnemy();
            if (!target) return;
            guard.counterQueued = true;
            var actor = guard.actor;
            ScheduleNormalImpact(actor,target,() =>
            {
                HeroMotion(actor,true);
                HeroSound(actor,"Windblade_Riposte",.52f);
                Crafts.ExtraBurst(actor,target,true);
                WindCounters++;
                ApplyHeroDamage(guard.version,actor,target,1,false);
            },delayBeats:delay);
        }

        FightUnitSlot bard, partner;
        bool readyTrio;
        long windUntil;
        public bool TailwindActive => bard && NormalBattleBeatCount < windUntil;
        public int EncoreHits { get; private set; }
        public int TrioHits { get; private set; }

        void TrackEnsemble(FightUnitSlot actor,long beat)
        {
            if (actor.CharacterDefinition.NormalAbilityType != FightCharacterDefinition.AbilityBehavior.Chrono)
                clockTarget = actor;
            TryEcho(actor,beat);
            if (actor.CharacterDefinition.NormalAbilityType == FightCharacterDefinition.AbilityBehavior.Echo)
            {
                echoOwner = actor;
                echoBeat = beat;
            }
            replyReady = actor == penultimateCall && previousCall && actor != previousCall;
            penultimateCall = previousCall;
            previousCall = actor;
            if (!bard || bard == actor) return;
            if (!partner) partner = actor;
            else if (actor != partner) readyTrio = true;
        }

        string PerformSong(FightUnitSlot actor, long beat, bool repeat)
        {
            bool trio = !repeat && bard == actor && readyTrio;
            bard = actor;
            windUntil = NormalBattleBeatCount + System.Math.Max(0,beat-latestCombatBeat) + 8;
            if (!repeat) { partner = null; readyTrio = false; }
            HeroMotion(actor,trio);
            HeroSound(actor,trio ? "Bard_Trio" : "Bard_Wind",trio ? .73f : .53f);
            Crafts.ExtraBurst(actor,actor,false);
            if (!trio) return "疾風旋律";
            var target = FindFrontLivingEnemy();
            if (!target || WaveTransitionActive) return "三重奏";
            TriggerAimedFollowUp(actor);
            int damage = 3 + SpendForge(actor) + TakeRelay(actor), version = rosterVersion;
            ScheduleNormalImpact(actor,target,() =>
            {
                TrioHits++;
                Crafts.ExtraBurst(actor,target,true);
                ApplyHeroDamage(version,actor,target,damage,false);
            });
            return "三重奏";
        }

        bool GainInnerPower(FightUnitSlot actor)
        {
            if (InnerPower >= MonkLimit) return false;
            Crafts.SetPower(actor, ++InnerPower);
            if (InnerPower == MonkLimit) HeroSound(actor, "Monk_Focus", .42f);
            return true;
        }

        void HeroSound(FightUnitSlot actor, string clip, float volume) =>
            AudioPlayer.Play("event:/SoundEffects/InCombat/" + clip, volume, actor.transform.position);

        void HeroMotion(FightUnitSlot actor, bool special) =>
            actor.PlayCombatAnimation(special ? Move.HeavyAttack : Move.NormalAttack, null, null, null);

        string StrikeMonk(FightUnitSlot actor, bool repeat, long beat)
        {
            var target = FindFrontLivingEnemy();
            if (!target || WaveTransitionActive) return "震拳待命";
            bool full = InnerPower == MonkLimit;
            if (full) Crafts.SetPower(actor, InnerPower = 0);
            HeroMotion(actor, full);
            int damage = (full ? 10 : 2) + SpendForge(actor) + (repeat ? 0 : TakeRelay(actor));
            if (!repeat) TriggerAimedFollowUp(actor);
            int version = rosterVersion;
            ScheduleNormalImpact(actor, target, () =>
            {
                HeroSound(actor, full ? "Monk_Break" : "Monk_Palm", full ? .77f : .55f);
                Crafts.ExtraBurst(actor, target, full);
                ApplyHeroDamage(version, actor, target, damage, false);
                if (!full && version == rosterVersion && !battleEnded && GainInnerPower(actor))
                    OnHeroCharged(actor);
            });
            return full ? "崩山擊" : "震拳";
        }
    }
}
