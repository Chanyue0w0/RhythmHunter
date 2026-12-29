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
        public Text heroName, identity, tags, notes, hp, cost;
        public Text callTitle, callText, feverTitle, feverText;
        public Text skill, condition, description, state;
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
            tags.text = data.tags;
            notes.text = data.notes;
            hp.text = data.hero.MaxHp.ToString("0.#");
            cost.text = data.hero.TeamSkillManaCost.ToString();
            callTitle.text = data.callTitle;
            callText.text = data.Format(data.callText);
            feverTitle.text = data.feverTitle;
            feverText.text = data.feverText;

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
                state.text = "尚未持有";
                skill.text = condition.text = description.text = "";
                return;
            }
            foreach (var slot in slots)
                if (slot.button == nav.InitialFocus) Preview(slot.index);
        }

        void Preview(int index)
        {
            if (index == displayed) return;
            displayed = index;
            var stone = data.stones[index];
            skill.text = stone.skill;
            condition.text = data.Format(stone.condition);
            description.text = data.Format(stone.description);
            state.text = index == data.equipped ? "已裝備" : "僅供預覽";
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
