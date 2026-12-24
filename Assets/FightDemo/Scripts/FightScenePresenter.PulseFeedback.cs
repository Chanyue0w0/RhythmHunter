using UnityEngine;
using UnityEngine.UI;

namespace RhythmHunter.FightDemo
{
    public sealed partial class FightScenePresenter
    {
        private Image[] goldCores;
        private Text timingHud;
        private Image[] impactRays;
        private float spectrumPulse = 1;

        private static Image PulsePixel(Transform parent, string name)
        {
            var rect = FightMenuUi.Rect(name, parent, Vector2.zero, Vector2.zero);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * .5f;
            var pixel = rect.gameObject.AddComponent<Image>();
            pixel.raycastTarget = false;
            return pixel;
        }

        private void StylePulsePoint(int index, bool accent)
        {
            var bar = approachingPoints[index].rectTransform;
            float strength = accent ? fight.HeavyStrength : 0;
            bar.localScale = new Vector3(1 + strength, 1 + .35f * strength, 1);
            if (strength > 0)
            {
                goldCores ??= new Image[approachingPoints.Length];
                if (!goldCores[index])
                {
                    var core = goldCores[index] = PulsePixel(bar, "Accent core");
                    core.color = new Color(1, 1, .82f);
                    core.rectTransform.anchorMin = new Vector2(.34f, .08f);
                    core.rectTransform.anchorMax = new Vector2(.66f, .92f);
                }
            }
            if (goldCores != null && goldCores[index]) goldCores[index].enabled = strength > 0;
        }

        private void UpdatePulseFeedback()
        {
            spectrumPulse = 1;
            if (!fight || !playerUiRoot) return;
            bool trace = fight.TracePulse && !fight.IsPaused && !fight.BattleEnded && fight.BeatClock;
            if (trace)
            {
                if (!timingHud)
                {
                    var font = healthText ? healthText.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                    timingHud = FightMenuUi.Label(playerUiRoot, "", Vector2.zero, new Vector2(980, 80), font, 17);
                    var r = timingHud.rectTransform;
                    r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f, 1);
                    r.anchoredPosition = new Vector2(0, -46);
                    timingHud.gameObject.AddComponent<Outline>().effectColor = Color.black;
                }
                timingHud.text = fight.TimingReadout;
            }
            if (timingHud) timingHud.enabled = trace;

            double now = 0;
            bool active = fight.HeavyStrength > 0 && !fight.BattleEnded && !fight.WaveTransitionActive &&
                !fight.TeamSkillRunning && !fight.FeverBattleSuspended && !fight.BossPhaseTwoActive &&
                fight.TryGetMusicBeatPosition(out now);
            long beat = (long)System.Math.Floor(now);
            if (active && fight.IsHeavyAccent(beat))
                spectrumPulse += .32f * fight.HeavyStrength * Mathf.Clamp01(1 - (float)(now - beat) * 3);
            float t = (float)((now - fight.HeavyHitBeat) / .34);
            var camera = active && t >= 0 && t < 1 ? Camera.main : null;
            if (!camera)
            {
                if (impactRays != null)
                    foreach (var ray in impactRays) ray.enabled = false;
                return;
            }
            var canvasCamera = playerUiCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : playerUiCanvas.worldCamera;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(playerUiRoot,
                camera.WorldToScreenPoint(fight.HeavyHitPoint), canvasCamera, out var center);
            impactRays ??= new Image[12];
            for (int i = 0; i < impactRays.Length; ++i)
            {
                var ray = impactRays[i];
                if (!ray) ray = impactRays[i] = PulsePixel(playerUiRoot, "Heavy spark");
                ray.enabled = true;
                float angle = i * Mathf.PI / 6;
                float radius = (18 + 56 * t * (2 - t)) * fight.HeavyStrength;
                ray.rectTransform.localPosition = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                ray.rectTransform.sizeDelta = Vector2.one * ((i % 3 == 0 ? 14 : 8) * (1 - .7f * t));
                ray.color = new Color(1, .78f + .22f * (i % 2), .21f, 1 - t * t);
            }
        }
    }
}
