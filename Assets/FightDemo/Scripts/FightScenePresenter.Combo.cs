using UnityEngine;
using UnityEngine.UI;

namespace RhythmHunter.FightDemo
{
    public sealed partial class FightScenePresenter
    {
        [Header("Combo HUD")]
        [SerializeField] private bool showComboSpectrum = true;
        [SerializeField, Min(1)] private int spectrumFullCombo = 16;
        [SerializeField, Range(.03f,.22f)] private float spectrumMaxHeight = .14f;
        [Tooltip("成功打拍時額外跳高的幅度，依 Combo 增強。設為 0 可只顯示音樂頻譜。")]
        [SerializeField, Range(0, .16f)] private float spectrumHitHeight = .11f;
        private bool spectrumHitPending;
        private FightComboSpectrum comboSpectrum;
        [SerializeField] private Vector2 comboHudPosition = new(48, -48);
        [SerializeField, Min(0)] private float comboHopHeight = 14;
        [SerializeField, Range(.1f, 1f)] private float comboHopBeats = .65f;
        private RectTransform comboHud;
        private Text comboNumber;
        private Text comboTitle, musicStageText;
        private int displayedMusicStage = -1;
        private double musicStageFlashAt = double.NaN;
        private static readonly Color[] MusicStageColors = {
            new(.72f,.85f,1f), new(.25f,1f,.78f), new(1f,.76f,.22f), new(1f,.42f,.78f), new(.78f,.5f,1f)
        };
        private static readonly string[] MusicStageInstruments = { "鼓＋底樂", "＋貝斯", "＋吉他", "完整伴奏" };
        private double comboHopAt = double.NaN;
        private readonly System.Collections.Generic.Queue<double> comboPendingHops = new();
        private int displayedCombo = -1;

        private void OnMusicComboIncreased(int count, double atBeat)
        {
            comboPendingHops.Enqueue(atBeat);
            // Give immediate feedback even if the HUD hop is queued for the next beat.
            spectrumHitPending = true;
        }

        private RectTransform resonanceStar;
        private Transform resonanceFrom, resonanceTo;
        private double resonanceStart;

        private void ShowResonance(FightUnitSlot source, FightUnitSlot receiver)
        {
            if (!playerUiRoot || !fight.TryGetMusicBeatPosition(out resonanceStart)) return;
            resonanceFrom = source.CastEffectAnchor;
            resonanceTo = receiver.CastEffectAnchor;
            if (!resonanceStar)
            {
                resonanceStar = FightMenuUi.Rect("AstralSpark", playerUiRoot, Vector2.zero, Vector2.zero);
                void Pixel(Vector2 size, Color color)
                {
                    var r = FightMenuUi.Rect("Spark", resonanceStar, Vector2.zero, size);
                    r.pivot = Vector2.one * .5f;
                    var img = r.gameObject.AddComponent<Image>();
                    img.raycastTarget = false;
                    img.color = color;
                }
                Pixel(new Vector2(26, 6), new Color(.55f, .44f, 1));
                Pixel(new Vector2(6, 32), new Color(.55f, .44f, 1));
                Pixel(new Vector2(14, 14), new Color(.52f, .82f, 1));
                Pixel(new Vector2(8, 8), Color.white);
            }
            resonanceStar.gameObject.SetActive(true);
            UpdateResonance();
        }

        private void UpdateResonance()
        {
            if (!resonanceStar || !resonanceStar.gameObject.activeSelf) return;
            var camera = Camera.main;
            if (!camera || !resonanceFrom || !resonanceTo || !fight || fight.Pulse != BattlePulse.Astral ||
                fight.BattleEnded || fight.WaveTransitionActive || fight.TeamSkillRunning || fight.FeverBattleSuspended ||
                !fight.TryGetMusicBeatPosition(out double now) || now < resonanceStart || now >= resonanceStart + .75)
            {
                resonanceStar.gameObject.SetActive(false);
                return;
            }
            float t = (float)((now - resonanceStart) / .75);
            var point = Vector3.Lerp(resonanceFrom.position, resonanceTo.position, t);
            var screen = camera.WorldToScreenPoint(point);
            var canvasCamera = playerUiCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : playerUiCanvas.worldCamera;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(playerUiRoot, screen, canvasCamera, out var local);
            float arc = Mathf.Sin(t * Mathf.PI);
            resonanceStar.localPosition = local + Vector2.up * (24 + 52 * arc);
            resonanceStar.localScale = Vector3.one * Mathf.Min(1f + .4f * arc, (1 - t) * 5);
        }

        private void UpdateComboHud()
        {
            EnsureUiGroups();
            if (playerUiRoot == null || fight == null) return;
            if (comboHud == null)
            {
                comboHud = FightMenuUi.Rect("ComboHud", playerUiRoot, comboHudPosition, new Vector2(280, 132));
                var font = healthText != null ? healthText.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                comboTitle = FightMenuUi.Label(comboHud, "COMBO", Vector2.zero, new Vector2(280, 46), font, 36);
                comboTitle.alignment = TextAnchor.MiddleLeft; comboTitle.fontStyle = FontStyle.Bold;
                comboNumber = FightMenuUi.Label(comboHud, "", new Vector2(0, -42), new Vector2(280, 86), font, 74);
                comboNumber.alignment = TextAnchor.MiddleLeft; comboNumber.fontStyle = FontStyle.Bold;
                comboNumber.resizeTextForBestFit = true; comboNumber.resizeTextMinSize = 26; comboNumber.resizeTextMaxSize = 74;
                var outline = comboNumber.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(0, 0, 0, .85f); outline.effectDistance = new Vector2(2, -2);
                var titleOutline = comboTitle.gameObject.AddComponent<Outline>();
                titleOutline.effectColor = outline.effectColor; titleOutline.effectDistance = new Vector2(1,-1);
                musicStageText = FightMenuUi.Label(playerUiRoot,"",comboHudPosition + new Vector2(0,-140),new Vector2(380,36),font,21);
                musicStageText.gameObject.name = "MusicStageHud";
                musicStageText.alignment = TextAnchor.MiddleLeft;
                var stageOutline = musicStageText.gameObject.AddComponent<Outline>();
                stageOutline.effectColor = outline.effectColor; stageOutline.effectDistance = new Vector2(1,-1);
            }
            int count = fight.MusicComboCount;
            bool showSpectrum = showComboSpectrum && !fight.BattleEnded && !fight.TimingCalibrationActive &&
                (count > 0 || (comboSpectrum && comboSpectrum.Strength > 0));
            if (showSpectrum && !comboSpectrum)
            {
                var root = UiGroup("ComboSpectrum", playerUiRoot);
                root.SetAsFirstSibling();
                comboSpectrum = root.gameObject.AddComponent<FightComboSpectrum>();
                comboSpectrum.raycastTarget = false;
            }
            if (comboSpectrum)
            {
                comboSpectrum.enabled = showSpectrum;
                if (showSpectrum && !fight.IsPaused)
                    comboSpectrum.Display(fight.BeatClock, count, spectrumFullCombo, spectrumMaxHeight * spectrumPulse,
                        spectrumHitPending, spectrumHitHeight);
            }
            if (!showSpectrum || !fight.IsPaused) spectrumHitPending = false;
            bool visible = count > 0 && !fight.BattleEnded;
            comboHud.gameObject.SetActive(visible);
            if (displayedCombo != count) { displayedCombo = count; comboNumber.text = count.ToString(); }
            int stage = Mathf.Clamp(fight.PresentedMusicStage,1,fight.MusicStageCount);
            bool hasBeat = fight.TryGetMusicBeatPosition(out double musicBeat);
            if (displayedMusicStage != stage)
            {
                if (displayedMusicStage >= 0 && hasBeat) musicStageFlashAt = musicBeat;
                displayedMusicStage = stage;
            }
            float flash = hasBeat ? Mathf.Clamp01(1-(float)(musicBeat-musicStageFlashAt)/.75f) : 0;
            if (float.IsNaN(flash)) flash = 0;
            var stageColor = Color.Lerp(MusicStageColors[stage-1],Color.white,flash*.8f);
            comboTitle.color = comboNumber.color = musicStageText.color = stageColor;
            musicStageText.gameObject.SetActive(fight.UsesRewardMusic && !fight.BattleEnded && hasBeat);
            musicStageText.text = $"音樂 {stage}/{fight.MusicStageCount}  {MusicStageInstruments[Mathf.Min(3,stage-1)]}" +
                (fight.MusicTesting != FightCombatController.MusicTestMode.Automatic ? " · 試聽" :
                    count == 0 && stage == fight.UnlockedMusicStage && stage > 1 ? " · 已保留" : "");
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
