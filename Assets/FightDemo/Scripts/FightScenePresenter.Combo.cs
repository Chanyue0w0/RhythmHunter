using UnityEngine;
using UnityEngine.UI;

namespace RhythmHunter.FightDemo
{
    public sealed partial class FightScenePresenter
    {
        [Header("Combo HUD")]
        [SerializeField] private Vector2 comboHudPosition = new(48, -48);
        [SerializeField, Min(0)] private float comboHopHeight = 14;
        [SerializeField, Range(.1f, 1f)] private float comboHopBeats = .65f;
        private RectTransform comboHud;
        private Text comboNumber;
        private double comboHopAt = double.NaN;
        private readonly System.Collections.Generic.Queue<double> comboPendingHops = new();
        private int displayedCombo = -1;

        private void OnMusicComboIncreased(int count, double atBeat) => comboPendingHops.Enqueue(atBeat);

        private void UpdateComboHud()
        {
            EnsureUiGroups();
            if (playerUiRoot == null || fight == null) return;
            if (comboHud == null)
            {
                comboHud = FightMenuUi.Rect("ComboHud", playerUiRoot, comboHudPosition, new Vector2(220, 110));
                var font = healthText != null ? healthText.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                var title = FightMenuUi.Label(comboHud, "COMBO", Vector2.zero, new Vector2(220, 30), font, 23);
                title.alignment = TextAnchor.MiddleLeft; title.color = Gold;
                comboNumber = FightMenuUi.Label(comboHud, "", new Vector2(0, -26), new Vector2(220, 76), font, 62);
                comboNumber.alignment = TextAnchor.MiddleLeft; comboNumber.fontStyle = FontStyle.Bold;
                comboNumber.resizeTextForBestFit = true; comboNumber.resizeTextMinSize = 26; comboNumber.resizeTextMaxSize = 62;
                var outline = comboNumber.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(0, 0, 0, .85f); outline.effectDistance = new Vector2(2, -2);
            }
            int count = fight.MusicComboCount;
            bool visible = count > 0 && !fight.BattleEnded;
            comboHud.gameObject.SetActive(visible);
            if (displayedCombo != count) { displayedCombo = count; comboNumber.text = count.ToString(); }
            if (count == 0) { comboHopAt = double.NaN; comboPendingHops.Clear(); }
            if (fight.IsPaused || fight.TimingCalibrationActive) return;
            float hop = 0;
            if (fight.TryGetMusicBeatPosition(out double now))
            {
                while (comboPendingHops.Count > 0 && now >= comboPendingHops.Peek()) comboHopAt = comboPendingHops.Dequeue();
                float t = (float)(now - comboHopAt) / Mathf.Max(.1f, comboHopBeats);
                if (t >= 0 && t <= 1) hop = Mathf.Sin(t * Mathf.PI);
            }
            comboHud.anchoredPosition = comboHudPosition + Vector2.up * (hop * comboHopHeight);
            comboHud.localScale = Vector3.one * (1 + hop * .12f);
        }
    }
}
