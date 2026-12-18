using System;
using System.Collections.Generic;

namespace RhythmHunter.FightDemo
{
    // Keep the chapter order intact for manual selection and retries.
    internal sealed class CaveEncounters
    {
        readonly List<int> order;

        public static bool TryCreate(FightChapterDefinition chapter,out CaveEncounters encounters,out string error)
        {
            encounters=null;
            var indices=new List<int>();
            var seen=new HashSet<FightStageDefinition>();
            for (int i=0;i<chapter.Stages.Count;i++)
            {
                var stage=chapter.Stages[i];
                if (!stage || !stage.CaveEncounter || !seen.Add(stage)) continue;
                if (stage.Tutorial || stage.BossStage)
                {
                    error=$"{stage.DisplayName} 是教學或首領關，不能加入洞穴戰鬥池";
                    return false;
                }
                if (!stage.Validate(out error))
                {
                    error=$"{stage.DisplayName}　{error}";
                    return false;
                }
                indices.Add(i);
            }
            if (indices.Count==0)
            {
                error="請在章節中設定洞穴出征關卡";
                return false;
            }
            encounters=new CaveEncounters(indices);
            error=null;
            return true;
        }

        CaveEncounters(List<int> indices)
        {
            order=indices;
            var random=new Random(Guid.NewGuid().GetHashCode());
            for (int i=order.Count-1;i>0;i--)
            {
                int j=random.Next(i+1);
                (order[i],order[j])=(order[j],order[i]);
            }
        }

        public int ForBattle(int wins) => order[wins%order.Count];
    }
}
