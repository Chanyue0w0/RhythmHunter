using UnityEngine;
using RhythmHunter.RhythmDemo;

namespace RhythmHunter.FightDemo
{
    internal static class CaveExpedition
    {
        public static CaveGrid Run { get; private set; }
        static FightChapterDefinition chapter;
        static int normal, boss;
        static CaveEncounters encounters;
        public static string BattleMusic => chapter.Stages[normal].MusicEventPath;
        public static bool Exploring => Run != null && Run.Entry == CaveEntry.None;
        public static bool InBattle => Run != null && Run.Entry != CaveEntry.None;
        public static bool ReturnToMap => InBattle && !Run.IsBoss;
        public static float InitialHp(float max) => InBattle ? Mathf.Min(max,Run.Hp) : max;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void End()
        {
            Run = null;
            encounters = null;
            chapter = null;
        }

        public static bool Begin(FightChapterDefinition book,int stage,BarParty party,out string error)
        {
            error = "找不到哥布林王關卡";
            boss = -1;
            for (int i=0;i<book.Stages.Count;i++)
                if (book.Stages[i] && book.Stages[i].BossStage) { boss=i; break; }
            if (boss<0 || !book.Stages[boss].Validate(out error)) return false;
            if (!CaveEncounters.TryCreate(book,out encounters,out error)) return false;
            if (!Application.CanStreamedLevelBeLoaded(SceneTransitionManager.Battle))
            { error = "無法載入戰鬥場景"; return false; }
            chapter = book;
            normal = stage;
            float hp = 0;
            for (int i=0;i<3;i++) hp += party[i].prefab.MaxHp;
            Run = new CaveGrid(System.Guid.NewGuid().GetHashCode(),hp);
            return true;
        }

        public static bool EnterBattle(FmodBeatClock clock)
        {
            if (!InBattle || !SceneTransitionManager.Travel(SceneTransitionManager.Battle,clock)) return false;
            FightLevelPlanner.SelectFromBar(chapter,Run.IsBoss ? boss : encounters.ForBattle(Run.Wins));
            return true;
        }
    }
}
