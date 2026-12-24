using System;
using UnityEngine;

namespace RhythmHunter.FightDemo
{
    public sealed partial class FightCombatController
    {
        const int ForgeKind = 6, PotionKind = 7;
        const int ForgeLimit = 4, BrewDuration = 8;
        FightUnitSlot forgedHero, brewer;
        Sprite forgeArtwork;
        long lastBrewTurn;
        public int ForgeStacks { get; private set; }
        public int PotionAge { get; private set; }
        public bool BrewingPotion => brewer != null;
        public bool PotionReady => BrewingPotion && PotionAge >= BrewDuration;
        public bool PotionRefined => BrewingPotion && PotionAge >= BrewDuration * 2;

        // Each provider removes one party-wide condition and returns true only on success.
        // The overtime hazard is a stage rule and does not register here.
        public event Func<bool> TryCleansePartyDebuff;

        void ResetCrafting()
        {
            forgedHero = brewer = null;
            ForgeStacks = PotionAge = 0;
            craftEffects?.Clear();
        }

        void PulseCraft(FightUnitSlot unit, int kind, bool consumed = false, bool jump = false)
        {
            if (!consumed) RefreshStatusIcons(unit);
            foreach (var icon in activeStatusIcons)
                if (icon && icon.Kind == kind && icon.Target == unit && !icon.Finishing)
                {
                    icon.Trigger(consumed, jump);
                    break;
                }
        }

        // Reserve once at attack launch. Delayed explosions and passive shots never enter here.
        int SpendForge(FightUnitSlot unit)
        {
            if (!unit || unit != forgedHero) return 0;
            int spent = ForgeStacks;
            PulseCraft(unit, ForgeKind, true);
            ForgeStacks = 0;
            forgedHero = null;
            return spent;
        }

        string Forge(FightUnitSlot actor, long beat)
        {
            if (ForgeStacks == ForgeLimit && forgedHero)
            {
                var target = FindFrontLivingEnemy();
                if (!target || WaveTransitionActive) return "聖錘待命";
                float damage = PartyHp + SpendForge(forgedHero);
                int version = rosterVersion;
                Crafts.Hammer(target);
                TriggerAimedFollowUp(actor);
                ApplyBossBreak(actor.CharacterDefinition.BasicBreakPower, beat);
                ScheduleNormalImpact(actor, target, () =>
                {
                    AudioPlayer.Play(SwordHitEvent + "_S3", .9f, target.transform.position, pitch: .78f);
                    ApplyHeroDamage(version, actor, target, damage, false);
                }, delayBeats: FightCraftEffects.HammerContact);
                return $"聖錘 {damage:0}";
            }
            if (frontHero.UnitSlot == null || !frontHero.UnitSlot.HasCharacter) return "缺少前衛";
            forgedHero = frontHero.UnitSlot;
            forgeArtwork = actor.CharacterDefinition.ForgeIcon;
            ForgeStacks++;
            PulseCraft(forgedHero, ForgeKind, jump: ForgeStacks == ForgeLimit);
            Crafts.Strike(actor, forgedHero);
            AudioPlayer.Play("event:/SoundEffects/InCombat/Paladin_NormalParry", .56f, actor.transform.position,
                pitch: .8f + .1f * ForgeStacks);
            return $"鍛造 {ForgeStacks}/{ForgeLimit}";
        }

        void AdvancePotion(long turn)
        {
            if (!brewer || PotionRefined) return;
            // Early inputs may already have counted the upcoming combat beat.
            if (turn <= lastBrewTurn) return;
            long elapsed = turn - lastBrewTurn;
            lastBrewTurn = turn;
            AddPotionProgress(elapsed);
        }

        void AddPotionProgress(long amount)
        {
            bool wasReady = PotionReady;
            PotionAge = (int)Math.Min(BrewDuration * 2, PotionAge + amount);
            if (!PotionRefined && wasReady == PotionReady) return;
            PulseCraft(brewer, PotionKind, jump: true);
            Crafts.Sparkle(brewer, PotionRefined);
            AudioPlayer.Play("event:/SoundEffects/InCombat/Mage_Guard_M11", .4f, brewer.transform.position,
                pitch: PotionRefined ? 1.4f : 1.15f);
        }

        string Brew(FightUnitSlot actor, long beat)
        {
            long turn = NormalBattleBeatCount + Math.Max(0, beat - latestCombatBeat);
            if (!brewer)
            {
                brewer = actor;
                lastBrewTurn = turn;
                PotionAge = 1;
                PulseCraft(actor, PotionKind);
                return "開始調製";
            }
            AdvancePotion(turn);
            if (!PotionReady)
            {
                AddPotionProgress(1);
                if (!PotionReady) PulseCraft(actor, PotionKind);
                return PotionReady ? "藥水完成" : $"調製中 {PotionAge}/{BrewDuration}";
            }
            bool refined = PotionRefined;
            PulseCraft(actor, PotionKind, true);
            brewer = null;
            PotionAge = 0;
            if (refined && TryCleansePartyDebuff != null)
                foreach (Func<bool> cleanse in TryCleansePartyDebuff.GetInvocationList())
                    if (cleanse()) break;
            HealPartyHealth(actor, refined ? 2 : 1);
            foreach (var unit in rosterManager.ActiveHeroes)
                if (unit && unit.HasCharacter) Crafts.Heal(unit, refined);
            AudioPlayer.Play("event:/SoundEffects/InCombat/Mage_Guard_M11", .55f, actor.transform.position);
            return refined ? "精煉藥水" : "治療藥水";
        }

        void DrawCraftEffects()
        {
            if (craftEffects == null) return;
            if (battleEnded || BossPhaseTwoActive) craftEffects.Clear();
            else craftEffects.Draw(forgedHero, ForgeStacks, activeStatusIcons, PotionReady, PotionRefined);
        }

        FightCraftEffects craftEffects;
        FightCraftEffects Crafts => craftEffects ??= new FightCraftEffects(transform, statusIconCamera);
    }
}
