using RhythmHunter.RhythmDemo;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace RhythmHunter.FightDemo
{
    [DefaultExecutionOrder(-200), RequireComponent(typeof(FmodBeatClock))]
    public sealed class BarPauseController : MonoBehaviour
    {
        const string VolumeKey = "RhythmHunter.Bar.MusicVolume";
        FmodBeatClock clock;
        GameObject overlay;
        Text volume;
        Font font;
        float previousScale;
        bool paused;
        BarHubController hub;

        void Start()
        {
            clock = GetComponent<FmodBeatClock>();
            clock.SetMusicVolume(PlayerPrefs.GetFloat(VolumeKey, clock.MusicVolume));
            if (!EventSystem.current)
                new GameObject("Bar EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            var canvas = new GameObject("Bar Pause", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            overlay = canvas.gameObject;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            font = Font.CreateDynamicFontFromOSFont(new[] {"Microsoft JhengHei", "Noto Sans CJK TC", "Arial"}, 24);
            hub = gameObject.AddComponent<BarHubController>();
            hub.Initialize(clock, font);
            var shade = FightMenuUi.Rect("Shade", canvas.transform, Vector2.zero, Vector2.zero);
            shade.anchorMin = Vector2.zero;
            shade.anchorMax = Vector2.one;
            shade.offsetMin = shade.offsetMax = Vector2.zero;
            shade.gameObject.AddComponent<Image>().color = new Color(.045f, .025f, .045f, .78f);
            var panel = FightMenuUi.Rect("Menu", shade, Vector2.zero, new Vector2(460, 476));
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(.5f,.5f);
            panel.gameObject.AddComponent<Image>().color = new Color(.14f,.085f,.085f,.98f);

            Text Label(string text, int y, int size)
            {
                var label = FightMenuUi.Label(panel, text, new Vector2(230,-y), new Vector2(440,42), font, size);
                label.rectTransform.pivot = new Vector2(.5f,.5f);
                return label;
            }
            Button AddButton(string title, int x, int y, int width, UnityEngine.Events.UnityAction action)
            {
                var button = FightMenuUi.Button(panel,title,new Vector2(x,-y),new Vector2(width,46),font,action);
                ((RectTransform)button.transform).pivot = new Vector2(.5f,.5f);
                button.image.color = new Color(.35f,.21f,.15f);
                return button;
            }
            Label("對拍酒館", 43, 30).color = new Color(1,.8f,.46f);
            var resume = AddButton("繼續遊戲",230,103,360,() => Pause(false));
            var depart = AddButton("出征與教學",230,161,360,EnterBattle);
            volume = Label("",224,19);
            var quieter = AddButton("音量 − 5%",137,269,174,() => Adjust(-.05f));
            var louder = AddButton("音量 ＋ 5%",323,269,174,() => Adjust(.05f));
            var services = AddButton("酒館功能",137,342,174,() => { Pause(false); hub.Services(); });
            var quit = AddButton("離開遊戲",323,342,174,Quit);
            Label("ESC / START 繼續　方向鍵選擇　空白 / A 確認",428,16);
            var nav = overlay.AddComponent<FightMenuNavigation>();
            nav.SingleStepLinks = true;
            nav.InitialFocus = resume;
            void Pair(Button from, Vector2 direction, Button to)
            {
                nav.Link(from,direction,to);
                nav.Link(to,-direction,from);
            }
            Pair(resume,Vector2.down,depart);
            Pair(depart,Vector2.down,quieter);
            nav.Link(louder,Vector2.up,depart);
            Pair(quieter,Vector2.right,louder);
            Pair(quieter,Vector2.down,services);
            Pair(louder,Vector2.down,quit);
            Pair(services,Vector2.right,quit);
            overlay.SetActive(false);
        }

        void Update()
        {
            if (SceneTransitionManager.Busy || CaveExpedition.Exploring || hub.IsOpen) return;
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true || HubInput.Pause ||
                (paused && HubInput.Back)) Pause(!paused);
        }

        void Pause(bool value)
        {
            if (value == paused || SceneTransitionManager.Busy) return;
            if (value) previousScale = Time.timeScale;
            paused = value;
            Time.timeScale = value ? 0 : previousScale;
            clock.SetPaused(value);
            volume.text = $"酒館音樂音量　{clock.MusicVolume:P0}";
            overlay.SetActive(value);
            if (!value) PlayerPrefs.Save();
        }

        void Adjust(float delta)
        {
            clock.SetMusicVolume(clock.MusicVolume + delta);
            PlayerPrefs.SetFloat(VolumeKey, clock.MusicVolume);
            volume.text = $"酒館音樂音量　{clock.MusicVolume:P0}";
        }

        void EnterBattle()
        {
            Pause(false);
            hub.Stages();
        }

        void Quit()
        {
            PlayerPrefs.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void OnDisable()
        {
            if (!paused || SceneTransitionManager.Busy) return;
            Time.timeScale = previousScale;
            if (clock) clock.SetPaused(false);
            if (overlay) overlay.SetActive(false);
            paused = false;
        }

        void OnDestroy()
        {
            if (overlay) Destroy(overlay);
            if (font) Destroy(font);
        }
    }
}
