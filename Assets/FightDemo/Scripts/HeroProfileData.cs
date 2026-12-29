using System;
using UnityEngine;

namespace RhythmHunter.FightDemo
{
    [CreateAssetMenu(menuName = "Rhythm Hunter/Hero Profile")]
    public sealed class HeroProfileData : ScriptableObject
    {
        public FightCharacterDefinition hero;
        public Sprite[] idle;
        public string heroName, identity, tags;
        [TextArea] public string notes;
        public string callTitle, feverTitle;
        [TextArea] public string callText, feverText;
        public enum Availability { NotDeveloped, Missing, Owned }

        [Serializable]
        public class Stone
        {
            public string title, skill;
            public Availability availability;
            public Sprite lit, dim;
            public string condition;
            [TextArea] public string description;
        }
        [Tooltip("最多三顆，索引從 0 開始。預覽不改變戰鬥配置。")]
        [Range(0,2)] public int equipped;
        public Stone[] stones;

        public string Format(string value)
        {
            return (value ?? "").Replace("{hit}",hero.NormalAbilityPower.ToString("0.#"))
                .Replace("{limit}",(hero.SwordHitsPerStage * 2).ToString())
                .Replace("{beats}",hero.SwordFullChargeBeats.ToString())
                .Replace("{slash}",hero.SwordChargedDamage.ToString("0.#"))
                .Replace("{extra}",hero.SwordDelayedDamage.ToString("0.#"))
                .Replace("{delay}",Mathf.Approximately(hero.SwordDelayedHitBeats,.5f) ? "半拍" : $"{hero.SwordDelayedHitBeats:0.##} 拍");
        }
    }
}
