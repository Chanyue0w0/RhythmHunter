using System;
using RhythmHunter.RhythmDemo;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RhythmHunter.FightDemo
{
    public sealed class HeroProfilePanel : MonoBehaviour
    {
        [Serializable]
        public class Slot
        {
            public Button button;
            public Image gem, highlight;
            public Text title;
            [NonSerialized] public int index;
            [NonSerialized] public Vector3 size;
        }
        public HeroProfileData data;
        public HeroProfileData[] additionalProfiles = Array.Empty<HeroProfileData>();
        public Text context, callHint;
        public Image callIcon, triggerIcon;
        public Sprite single, consecutive, separated, automatic, callToRelease;

        public HeroProfileData FindProfile(FightCharacterDefinition hero)
        {
            if (data && data.hero == hero) return data;
            foreach (var profile in additionalProfiles)
                if (profile && profile.hero == hero) return profile;
            return null;
        }
        public Text heroName, identity, notes, cost;
        public Text[] tags;
        public Image heartTemplate;
        public Text callTitle, callText, feverTitle, feverText;
        public Text skill, condition, description;
        public Image idle, wheel;
        public Button close;
        public Slot[] slots;
        public Sprite empty;
        public Color activeColor, inactiveColor;
        [Range(0, .25f)] public float pulse = .06f;
        public float degreesPerBeat = -2;
        [Min(1)] public int idleBeats = 1;

        FmodBeatClock clock;
        int displayed = -1, previousFocus;
        Quaternion startAngle;
        public int PreviewIndex => displayed;

        public void Open(Font font, FmodBeatClock music, Action onBack)
        {
            clock = music;
            startAngle = wheel.rectTransform.localRotation;
            foreach (var text in GetComponentsInChildren<Text>(true)) text.font = font;
            close.onClick.AddListener(() => onBack());
            heroName.text = data.heroName;
            identity.text = data.identity;
            context.text = data.identity.Split('·')[0].Trim() + "   /   音能石預覽";
            idle.sprite = data.idle.Length > 0 ? data.idle[0] : null;
            idle.enabled = idle.sprite != null;
            idle.rectTransform.sizeDelta = data.portraitSize;
            idle.rectTransform.anchoredPosition = data.portraitOffset;
            notes.text = data.notes;
            int countHearts = Mathf.CeilToInt(data.hero.MaxHp / FightCombatUnits.PointsPerIcon);
            var heart = heartTemplate.transform.parent;
            heart.gameObject.SetActive(countHearts > 0);
            for (int i = 0; i < countHearts; i++)
            {
                var fill = i == 0 ? heartTemplate : Instantiate(heart, heart.parent).Find(heartTemplate.name).GetComponent<Image>();
                fill.fillAmount = FightPartyResourceHud.UnitFill(data.hero.MaxHp, i);
            }
            cost.text = data.hero.TeamSkillManaCost.ToString();
            var nav = GetComponent<FightMenuNavigation>();
            nav.SingleStepLinks = true;
            Button first = null, last = null;
            int count = 0;
            for (int i=0; i<Math.Min(3,data.stones.Length) && count<slots.Length; i++)
            {
                var stone = data.stones[i];
                if (stone.availability == HeroProfileData.Availability.NotDeveloped) continue;
                var slot = slots[count++];
                slot.index = i;
                slot.size = slot.gem.transform.localScale;
                slot.button.gameObject.SetActive(true);
                slot.highlight.enabled = false;
                bool owned = stone.availability == HeroProfileData.Availability.Owned;
                slot.button.interactable = owned;
                slot.title.text = owned ? stone.title : "";
                slot.gem.sprite = owned ? stone.dim : empty;
                if (!owned) continue;
                slot.button.onClick.AddListener(() => Preview(slot.index));
                if (!first) first = slot.button;
                if (last) nav.Line(Vector2.right,last,slot.button);
                nav.Link(slot.button,Vector2.down,close);
                last = slot.button;
                if (i == data.equipped) nav.InitialFocus = slot.button;
            }
            for (int i=count; i<slots.Length; i++) slots[i].button.gameObject.SetActive(false);
            if (!nav.InitialFocus) nav.InitialFocus = first ? first : close;
            if (!first)
            {
                ShowAbilities(null);
                return;
            }
            foreach (var slot in slots)
                if (slot.button == nav.InitialFocus) Preview(slot.index);
        }

        void ShowAbilities(HeroProfileData.Stone stone)
        {
            string Pick(string value, string fallback) => string.IsNullOrWhiteSpace(value) ? fallback : value;
            var labels = stone?.tags != null && stone.tags.Length > 0 ? stone.tags : data.tags;
            for (int i = 0; i < tags.Length; i++)
            {
                bool visible = i < labels.Length && !string.IsNullOrWhiteSpace(labels[i]);
                tags[i].transform.parent.gameObject.SetActive(visible);
                if (visible) tags[i].text = labels[i];
            }

            callIcon.sprite = stone?.callNode switch
            {
                HeroProfileData.CallNode.Consecutive => consecutive,
                HeroProfileData.CallNode.Separated => separated,
                _ => single
            };

            triggerIcon.enabled = stone != null;
            triggerIcon.sprite = stone?.trigger == HeroProfileData.Trigger.CallToRelease ? callToRelease : automatic;
            callHint.text = stone?.callHint ?? "";
            callTitle.text = Pick(stone?.callTitle, data.callTitle);
            callText.text = data.Format(Pick(stone?.callText, data.callText));
            feverTitle.text = Pick(stone?.feverTitle, data.feverTitle);
            feverText.text = data.Format(Pick(stone?.feverText, data.feverText));
            skill.text = stone?.skill ?? "";
            condition.text = data.Format(stone?.condition);
            description.text = data.Format(stone?.description);
        }

        void Preview(int index)
        {
            if (index == displayed) return;
            displayed = index;
            var stone = data.stones[index];
            ShowAbilities(stone);
            foreach (var slot in slots)
            {
                if (!slot.button.gameObject.activeSelf || !slot.button.interactable) continue;
                bool on = slot.index == index;
                slot.highlight.enabled = on;
                slot.title.color = on ? activeColor : inactiveColor;
                slot.gem.transform.localScale = slot.size;
                slot.gem.sprite = on ? stone.lit : data.stones[slot.index].dim;
                if (on) GetComponent<FightMenuNavigation>().Link(close,Vector2.up,slot.button);
            }
        }

        void LateUpdate()
        {
            var focus = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            int id = focus ? focus.GetInstanceID() : 0;
            if (id != previousFocus)
            {
                previousFocus = id;
                foreach (var slot in slots)
                    if (slot.button.gameObject == focus && slot.button.interactable) Preview(slot.index);
            }
            if (!clock || !clock.TryGetBeatPosition(out long beat,out float phase)) return;
            float t = Mathf.Repeat(beat+phase, idleBeats)/idleBeats;
            if (data.idle.Length > 0)
            {
                int end = data.idle.Length-1;
                idle.sprite = data.idle[end - Mathf.Abs(end - Mathf.FloorToInt(t*end*2))];
            }
            wheel.rectTransform.localRotation = startAngle * Quaternion.Euler(0,0,(beat+phase)*degreesPerBeat);
            foreach (var slot in slots)
                if (slot.highlight.enabled && slot.button.gameObject.activeSelf)
                    slot.gem.transform.localScale = slot.size * (1+pulse*Mathf.Pow(1-phase,3));
        }
    }
}
