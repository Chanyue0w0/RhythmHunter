using System.Collections.Generic;

namespace RhythmHunter.FightDemo
{
    public sealed partial class FightCombatController
    {
        static readonly int[] DrumWindup = { 1 };
        // Keep references to the ordinary queue entries. Only these optional attacks
        // may be cancelled when a later authored action reserves the same guard beat.
        readonly List<ScheduledEnemyHit> drumHits = new(2);

        bool ValidDrumAttacker(FightUnitSlot enemy)
        {
            if (!rosterManager || rosterManager.IsTutorialStage || TutorialControlsEnemies ||
                IsBossMusicStage || BossActive || !enemy || !enemy.HasCharacter || enemy.IsEndlessDummy ||
                enemy.CurrentHp <= 0 || enemy.IsStunned || enemy.BossPhaseOneActionsStopped ||
                !enemy.CharacterDefinition || !enemy.CharacterDefinition.EnemyCanAttack ||
                !fightScene2Enemies.Contains(enemy)) return false;
            var id = enemy.CharacterDefinition.CharacterId;
            return id == "Goblin_Normal" || id == "Goblin_Killer" || id == "Goblin_Giant";
        }

        bool DrumBeatOccupied(long due, ScheduledEnemyHit self = null)
        {
            if (pendingEnemyAttack && pendingAttackRosterVersion == rosterVersion &&
                pendingEnemyHitCombatBeat == due) return true;
            foreach (var hit in enemyHits)
            {
                if (hit == self || hit.version != rosterVersion ||
                    (!hit.launched && (!hit.source || hit.source.CurrentHp <= 0))) continue;
                // Fractional hits use the guard of their containing beat.
                if ((long)System.Math.Floor(hit.due + .00001) == due) return true;
            }
            return false;
        }

        bool TryDrumAttack(FightUnitSlot enemy, long currentGlobalBeat)
        {
            if (!UsesFrontHeroControls || BattleEnded || TeamSkillRunning || TeamUltimateRunning ||
                WaveTransitionActive || EnemyActionsPaused || PressureRestActive ||
                !ValidDrumAttacker(enemy) || EnemyActionBusy(enemy) ||
                EnemyCadenceReady(enemy, currentGlobalBeat) ||
                DrumBeatOccupied(NormalBattleBeatCount + 1)) return false;

            // ScheduleEnemyHits immediately plays the warning. Damage, interruption,
            // slime, block feedback and counter triggers stay in the usual pipeline.
            if (!ScheduleEnemyHits(enemy, DrumWindup, enemy.AttackPower,
                enemy.CharacterDefinition.AttackInterruptible)) return false;
            drumHits.Add(enemyHits[enemyHits.Count - 1]);
            return true;
        }

        void CullDrumAttackConflict()
        {
            for (int i = drumHits.Count - 1; i >= 0; i--)
            {
                var hit = drumHits[i];
                if (enemyHits.Contains(hit))
                {
                    if (hit.version != rosterVersion || BattleEnded || WaveTransitionActive ||
                        !ValidDrumAttacker(hit.source) || DrumBeatOccupied((long)hit.due, hit))
                        enemyHits.Remove(hit);
                    else if (hit.hitBeat == long.MaxValue || IsPaused || EnemyActionsPaused)
                        continue;
                    else
                        hit.source.PlayLightAttackAt(tankSlot ? tankSlot.ImpactEffectAnchor : null);
                }
                drumHits.RemoveAt(i);
            }
        }
    }
}
