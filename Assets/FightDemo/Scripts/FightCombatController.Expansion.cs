using UnityEngine;
using Move = RhythmHunter.FightDemo.FightCharacterCombatAnimator.CombatAnimation;

namespace RhythmHunter.FightDemo
{
    public sealed partial class FightCombatController
    {
        public int InnerPower { get; private set; }
        const int MonkLimit = 3;
        void ResetExpansion()
        {
            InnerPower = 0;
            craftEffects?.SetPower(null, 0);
        }

        bool GainInnerPower(FightUnitSlot actor)
        {
            if (InnerPower >= MonkLimit) return false;
            Crafts.SetPower(actor, ++InnerPower);
            if (InnerPower == MonkLimit) HeroSound(actor, "Dwarf_Forge_F02_3", .32f);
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
            int damage = (full ? 10 : 2) + SpendForge(actor);
            if (!repeat) TriggerAimedFollowUp(actor);
            int version = rosterVersion;
            ScheduleNormalImpact(actor, target, () =>
            {
                HeroSound(actor, full ? "Dwarf_HolyHammer_SH03" : "Warrior_SlashHit", full ? .9f : .55f);
                Crafts.ExtraBurst(actor, target, full);
                ApplyHeroDamage(version, actor, target, damage, false);
                if (!full && version == rosterVersion && !battleEnded && GainInnerPower(actor))
                    OnHeroCharged(actor);
            });
            return full ? "崩山擊" : "震拳";
        }
    }
}
