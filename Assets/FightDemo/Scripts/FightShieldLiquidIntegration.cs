using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RhythmHunter.FightDemo
{
    public sealed partial class FightUnitSlot
    {
        private readonly List<GameObject> shieldVisuals = new();
        private readonly List<GameObject> brokenShieldVisuals = new();
        private FightLiquidRetaliation brokenShieldLiquid;
        internal FightShieldFade BrokenShieldFrame { get; private set; }
        internal void RegisterBrokenLiquid(FightLiquidRetaliation effect) { brokenShieldLiquid = effect; }
        internal void RegisterShieldVisual(GameObject effect)
        {
            // Existing broken shields finish their fade; their battle-effect owners handle cleanup.
            brokenShieldVisuals.Clear();
            BrokenShieldFrame = null;
            if (brokenShieldLiquid) brokenShieldLiquid.ReleaseShell();
            brokenShieldLiquid = null;
            shieldVisuals.RemoveAll(x => !x);
            if (!effect) return;
            var fade = effect.GetComponent<FightShieldFade>() ?? effect.AddComponent<FightShieldFade>();
            fade.TrackAppearance(CombatController);
            shieldVisuals.Add(effect);
        }
        internal void BreakShieldVisuals()
        {
            foreach (var effect in shieldVisuals)
                if (effect)
                {
                    var fade = effect.GetComponent<FightShieldFade>() ?? effect.AddComponent<FightShieldFade>();
                    fade.Begin(.85f, .2f);
                    BrokenShieldFrame = fade;
                    brokenShieldVisuals.Add(effect);
                }
            shieldVisuals.Clear();
        }
    }

    public sealed partial class FightCombatController
    {
        private FightLiquidRetaliation SpawnShieldLiquidEffect(FightUnitSlot actor, FightUnitSlot receiver, FightUnitSlot target, bool retaliate)
        {
            if (!receiver || !actor || !actor.CharacterDefinition) return null;
            receiver.BreakShieldVisuals();
            var prefab = Resources.Load<FightLiquidRetaliation>("ShieldLiquidRetaliation");
            var visual = prefab ? Instantiate(prefab) : new GameObject("ShieldLiquidRetaliation").AddComponent<FightLiquidRetaliation>();
            SceneManager.MoveGameObjectToScene(visual.gameObject, gameObject.scene);
            int version = rosterVersion;
            bool hasTarget = retaliate && target != null && target.CurrentHp > 0;
            visual.Initialize(this, receiver, hasTarget ? target : null, statusIconCamera != null ? statusIconCamera : Camera.main,
                Mathf.Min(.12f, actor.CharacterDefinition.QteProjectileFlightBeats),
                () => IsCurrentHero(version, actor) && !battleEnded && !WaveTransitionActive &&
                    (!hasTarget || IsCurrentHeroAction(version, actor, target) && target.CurrentHp > 0),
                () => ApplyMageSlime(actor, target));
            receiver.RegisterBrokenLiquid(visual);
            return visual;
        }
    }
}
