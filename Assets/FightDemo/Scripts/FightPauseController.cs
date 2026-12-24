using RhythmHunter.RhythmDemo;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace RhythmHunter.FightDemo
{
    [DefaultExecutionOrder(-200)]
    public sealed partial class FightPauseController : MonoBehaviour
    {
        FmodBeatClock clock;
        GameObject overlay;
        FightMenuNavigation navigation;
        Button musicButton;
        float previousTimeScale;
        bool restarting;
        bool tutorialReading, appliedPause;
        public bool IsPaused { get; private set; }
        public bool MenuReady => overlay != null;
        int lastMenuCloseFrame = -1;
        const string FrameRateKey = "RhythmHunter.Fight.FrameRate";
        static readonly int[] FrameRates = { 60, 90, 120, 144, 165, 240, 0 }; // 0 follows display refresh.
        int frameRateIndex, previousVSync, previousFrameRate;
        bool frameRateConfigured;
        Text frameRateLabel;
        public bool ConsumedMenuInputThisFrame => lastMenuCloseFrame == Time.frameCount;

        public void Configure(FmodBeatClock source, Canvas canvas, Font font)
        {
            clock = source;
            var panel = FightMenuUi.Rect("PauseOverlay",canvas.transform,Vector2.zero,Vector2.zero);
            panel.anchorMin = Vector2.zero; panel.anchorMax = Vector2.one; panel.offsetMin = panel.offsetMax = Vector2.zero;
            panel.gameObject.AddComponent<Image>().color = new Color(.01f,.025f,.05f,.9f);
            overlay = panel.gameObject;
            guideFont = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft JhengHei", "Noto Sans CJK TC", "Arial" }, 24);
            font = guideFont;
            pauseContent = FightMenuUi.Rect("PauseContent", panel, Vector2.zero, new Vector2(1280, 720)); Center(pauseContent);
            var hint = FightMenuUi.Label(pauseContent,"已暫停　｜　START / ESC 繼續　・　方向鍵／搖桿選擇　・　空白 / A 確認　・　B 返回",new Vector2(0,-336),new Vector2(1160,32),font,18);
            Center(hint.rectTransform);
            var resume = FightMenuUi.Button(pauseContent,"繼續戰鬥",new Vector2(-480,-40),new Vector2(224,46),font,TogglePause);
            Center((RectTransform)resume.transform);
            var restart = FightMenuUi.Button(pauseContent, "重新開始　[F9]", new Vector2(-240,-40),new Vector2(224,46),font,RestartBattle);
            Center((RectTransform)restart.transform);
            musicButton = FightMenuUi.Button(pauseContent,"音樂與音律測試",new Vector2(0,-40),new Vector2(224,46),font,() => ShowMusicPage(true));
            Center((RectTransform)musicButton.transform);
            var frameRate = FightMenuUi.Button(pauseContent, "FrameRate", new Vector2(240,-40), new Vector2(224,46), font, CycleFrameRate);
            Center((RectTransform)frameRate.transform);
            var bar = FightMenuUi.Button(pauseContent, "返回酒館", new Vector2(480,-40), new Vector2(224,46), font, ReturnToBar);
            Center((RectTransform)bar.transform);
            frameRateLabel = frameRate.GetComponentInChildren<Text>();
            previousVSync = QualitySettings.vSyncCount;
            previousFrameRate = Application.targetFrameRate;
            frameRateConfigured = true;
            frameRateIndex = System.Array.IndexOf(FrameRates, PlayerPrefs.GetInt(FrameRateKey, 120));
            if (frameRateIndex < 0) frameRateIndex = System.Array.IndexOf(FrameRates, 120);
            ApplyFrameRate();
            navigation = overlay.AddComponent<FightMenuNavigation>();
            navigation.SingleStepLinks = true;
            BuildMusicPage(panel, font);
            var selector = FightMenuUi.Rect("StageSelector", pauseContent, new Vector2(0, -80), Vector2.zero); Center(selector);
            navigation.Line(Vector2.right,resume,restart,musicButton,frameRate,bar);
            BuildStageSelector(selector,font,resume,restart,frameRate,bar);
            BuildHeroGuide(pauseContent,font,resume,frameRate);
            FitPauseContent();
            overlay.SetActive(false);
        }

        void CycleFrameRate()
        {
            frameRateIndex = (frameRateIndex + 1) % FrameRates.Length;
            ApplyFrameRate();
            PlayerPrefs.SetInt(FrameRateKey, FrameRates[frameRateIndex]);
        }

        void ApplyFrameRate()
        {
            int fps = FrameRates[frameRateIndex];
            QualitySettings.vSyncCount = fps == 0 ? 1 : 0;
            Application.targetFrameRate = fps == 0 ? -1 : fps;
            frameRateLabel.text = fps == 0 ? "幀率：垂直同步　>" : $"幀率：{fps} FPS　>";
        }

        static void Center(RectTransform rect)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f,.5f);
        }

        void Update()
        {
            if (SceneTransitionManager.Busy || CaveExpedition.Exploring) return;
            if (IsPaused) { FitPauseContent(); RefreshMusicPage(); }
            if (restarting) return;
            if (IsPaused && HubInput.Back)
            {
                if (Ordering) CloseOrder();
                else if (musicPageOpen) ShowMusicPage(false);
                else SetPaused(false);
                return;
            }
            if (Ordering && (HubInput.Pause || (Keyboard.current?.escapeKey.wasPressedThisFrame ?? false)))
            {
                CloseOrder();
                return;
            }
            if (Keyboard.current?.f9Key.wasPressedThisFrame ?? false)
            {
                RestartBattle();
                return;
            }
            if (HubInput.Pause ||
                (Keyboard.current?.escapeKey.wasPressedThisFrame ?? false) ||
                (Keyboard.current?.f8Key.wasPressedThisFrame ?? false)) TogglePause();
        }

        public void TogglePause() => SetPaused(!IsPaused);

        public void SetPaused(bool value)
        {
            if (value && GetComponent<FightStageResults>()?.Completed == true) return;
            if (value && GetComponent<FightCombatController>()?.DefeatSlowMotionActive == true) return;
            if (restarting) return;
            if (clock == null || value == IsPaused) return;
            IsPaused = value;
            if (value) navigation.InitialFocus = null;
            if (value && loadStage) RefreshStageLabels();
            if (!value) lastMenuCloseFrame = Time.frameCount;
            if (!value) { GetComponent<FightCombatController>()?.SaveMusicSettings(); PlayerPrefs.Save(); }
            if (!value && Ordering) CloseOrder();
            if (!value && musicPageOpen) ShowMusicPage(false);
            ApplyPauseState();
            if (overlay != null) { overlay.SetActive(value); if (value) overlay.transform.SetAsLastSibling(); }
        }

        public void SetTutorialReading(bool value)
        {
            tutorialReading = value;
            ApplyPauseState();
        }
        private void ApplyPauseState()
        {
            bool value = IsPaused || tutorialReading;
            if (restarting || clock == null || value == appliedPause || !clock.SetPaused(value)) return;
            if (value) { previousTimeScale = Time.timeScale; Time.timeScale = 0; }
            else Time.timeScale = previousTimeScale;
            appliedPause = value;
        }

        void ReturnToBar()
        {
            if (!IsPaused || restarting || !SceneTransitionManager.Travel(SceneTransitionManager.Bar, clock)) return;
            CaveExpedition.End();
            GetComponent<FightCombatController>()?.SaveMusicSettings();
            restarting = true;
            overlay.GetComponent<FightMenuNavigation>().Ready = false;
        }

        public void RestartBattle()
        {
            if (!Application.isPlaying || restarting) return;
            var resultPanel = GetComponent<FightVictoryPanel>();
            if (resultPanel && resultPanel.IsVisible && !resultPanel.ActionsReady) return;
            Scene scene = gameObject.scene;
            if (string.IsNullOrEmpty(scene.path))
            {
                Debug.LogWarning("Save the battle scene before restarting it.", this);
                return;
            }
#if !UNITY_EDITOR
            if (!Application.CanStreamedLevelBeLoaded(scene.path))
            {
                Debug.LogError("Cannot restart: the battle scene is missing from the build scene list.", this);
                return;
            }
#endif
            restarting = true;
            // Restore global time before unloading. OnDisable must not restore it twice.
            Time.timeScale = 1;
            IsPaused = false;
            clock?.StopMusic();
            // Reload authored formation, resources, waves and entrance/debug settings.
            // In the Editor this also supports saved scenes outside the build list.
#if UNITY_EDITOR
            // Runtime scene objects are about to be destroyed. Do not leave their
            // built-in inspectors targeting the old instances during scene reload.
            var selected = UnityEditor.Selection.objects;
            var retained = new System.Collections.Generic.List<Object>();
            foreach (var item in selected)
                if (item != null && UnityEditor.EditorUtility.IsPersistent(item)) retained.Add(item);
            if (retained.Count != selected.Length)
            {
                UnityEditor.Selection.objects = retained.ToArray();
                UnityEditor.ActiveEditorTracker.sharedTracker.ForceRebuild();
            }
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path,
                new LoadSceneParameters(LoadSceneMode.Single));
#else
            SceneManager.LoadScene(scene.path, LoadSceneMode.Single);
#endif
        }

        void OnDisable()
        {
            if (SceneTransitionManager.Busy && restarting) return;
            if (!appliedPause) return;
            if (clock != null) clock.SetPaused(false);
            Time.timeScale = previousTimeScale;
            IsPaused = false;
            tutorialReading = appliedPause = false;
            if (overlay != null) overlay.SetActive(false);
        }

        void OnDestroy()
        {
            if (frameRateConfigured)
            {
                QualitySettings.vSyncCount = previousVSync;
                Application.targetFrameRate = previousFrameRate;
            }
            if (guideFont) Destroy(guideFont);
            if (overlay != null) { if(Application.isPlaying) Destroy(overlay); else DestroyImmediate(overlay); }
        }
    }
}
