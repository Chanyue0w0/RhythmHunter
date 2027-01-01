using System;
using UnityEngine;

namespace RhythmHunter.FightDemo
{
    public sealed partial class FightCombatController
    {
        const int ForgeKind = 6, PotionKind = 7;
        internal const int ForgeLimit = 3;
        const int ForgeDamagePerStack = 2, BrewDuration = 8;
        FightUnitSlot forgedHero, brewer;
        Sprite forgeArtwork;
        long lastBrewTurn;
        public event Action HolyHammerHit;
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
            ResetExpansion();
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
            return spent * ForgeDamagePerStack;
        }

        string Forge(FightUnitSlot actor, long beat)
        {
            if (ForgeStacks == ForgeLimit && forgedHero)
            {
                var target = FindFrontLivingEnemy();
                if (!target || WaveTransitionActive) return "聖錘待命";
                float damage = PartyHp + SpendForge(forgedHero) + TakeRelay(actor);
                int version = rosterVersion;
                AudioPlayer.Play("event:/SoundEffects/InCombat/Dwarf_HolyHammer_SH03", 1f, target.transform.position);
                Crafts.Hammer(target, actor.CharacterDefinition.ExpansionEffects);
                TriggerAimedFollowUp(actor);
                ApplyBossBreak(actor.CharacterDefinition.BasicBreakPower, beat);
                double before = target.DamageProgress;
                ApplyHeroDamage(version, actor, target, damage, false, suppressCameraShake: true);
                if (target && target.DamageProgress > before) HolyHammerHit?.Invoke();
                return $"聖錘 {damage:0}";
            }
            if (frontHero.UnitSlot == null || !frontHero.UnitSlot.HasCharacter) return "缺少前衛";
            forgedHero = frontHero.UnitSlot;
            forgeArtwork = actor.CharacterDefinition.ForgeIcon;
            ForgeStacks++;
            TryGrantExtraCharge(forgedHero);
            // Acknowledge the accepted call immediately. The later anvil flash is visual only.
            string strikeSound = "event:/SoundEffects/InCombat/Dwarf_Forge_F02_" + ForgeStacks;
            AudioPlayer.Play(strikeSound, 1f, actor.transform.position);
            PulseCraft(forgedHero, ForgeKind, jump: ForgeStacks == ForgeLimit);
            Crafts.Strike(actor, forgedHero);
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
            // One motion per brewing beat, even if a call also adds progress this turn.
            if (!PotionReady) HeroMotion(brewer, false);
        }

        void AddPotionProgress(long amount)
        {
            bool wasReady = PotionReady;
            PotionAge = (int)Math.Min(BrewDuration * 2, PotionAge + amount);
            if (!PotionRefined && wasReady == PotionReady) return;
            PulseCraft(brewer, PotionKind, jump: true);
            Crafts.Sparkle(brewer, PotionRefined);
            AudioPlayer.Play(PotionRefined
                ? "event:/SoundEffects/InCombat/Alchemist_Potion_PR01"
                : "event:/SoundEffects/InCombat/Alchemist_Potion_PN01", 1f, brewer.transform.position);
        }

        void PlayBrewCall(FightUnitSlot actor)
        {
            AudioPlayer.Play("event:/SoundEffects/InCombat/Alchemist_Brew_BR03", 1f, actor.transform.position);
            PulseCraft(actor, PotionKind);
        }

        string Brew(FightUnitSlot actor, long beat)
        {
            long turn = NormalBattleBeatCount + Math.Max(0, beat - latestCombatBeat);
            if (!brewer)
            {
                brewer = actor;
                lastBrewTurn = turn;
                PotionAge = 1;
                HeroMotion(actor, false);
                PlayBrewCall(actor);
                return "開始調製";
            }
            AdvancePotion(turn);
            if (!PotionReady)
            {
                AddPotionProgress(1);
                if (!PotionReady) PlayBrewCall(actor);
                return PotionReady ? "藥水完成" : $"調製中 {PotionAge}/{BrewDuration}";
            }
            bool refined = PotionRefined;
            HeroMotion(actor, false);
            PulseCraft(actor, PotionKind, true);
            brewer = null;
            PotionAge = 0;
            if (refined && TryCleansePartyDebuff != null)
                foreach (Func<bool> cleanse in TryCleansePartyDebuff.GetInvocationList())
                    if (cleanse()) break;
            HealPartyHealth(actor, refined ? 2 : 1);
            foreach (var unit in rosterManager.ActiveHeroes)
                if (unit && unit.HasCharacter) Crafts.Heal(unit, refined);
            AudioPlayer.Play("event:/SoundEffects/InCombat/Alchemist_Potion_PU01", 1f, actor.transform.position);
            return refined ? "精煉藥水" : "治療藥水";
        }

        void DrawCraftEffects()
        {
            if (craftEffects == null) return;
            if (battleEnded || BossPhaseTwoActive) craftEffects.Clear();
            else
            {
                if (meteors.Count > 0)
                    craftEffects.SetMeteor(meteors[0].owner,meteors.Count,(int)(meteors[0].due-NormalBattleBeatCount),FindFrontLivingEnemy());
                else craftEffects.SetMeteor(null,0,0,null);
                craftEffects.SetBlessing(cleric,Blessed ? (int)(blessingEnd-NormalBattleBeatCount) : 0);
                craftEffects.SetLance(lancer,SpearStatus(NormalBattleBeatCount));
                craftEffects.SetSong(bard,partner ? readyTrio ? 2 : 1 : 0,
                    Mathf.Clamp((int)(windUntil-NormalBattleBeatCount),0,8));
                craftEffects.Draw(forgedHero, ForgeStacks, activeStatusIcons, PotionReady, PotionRefined);
            }
        }

        FightCraftEffects craftEffects;
        FightCraftEffects Crafts => craftEffects ??= new FightCraftEffects(transform, statusIconCamera);
    }
}
