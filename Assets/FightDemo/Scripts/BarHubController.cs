using System;
using System.Collections.Generic;
using RhythmHunter.RhythmDemo;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RhythmHunter.FightDemo
{
    [DefaultExecutionOrder(-150)]
    public sealed partial class BarHubController : MonoBehaviour
    {
        sealed class Target
        {
            public Vector2 feet;
            public float radius, height;
            public string title;
            public SpriteRenderer sprite;
            public Action open;
        }

        FmodBeatClock clock;
        BarPlayerController player;
        BarHubCatalog catalog;
        BarParty party;
        Font font;
        RectTransform viewport, page;
        Text prompt;
        SpriteRenderer highlight;
        Material gold;
        Target nearest;
        readonly List<Target> targets = new();
        bool usingPad;
        Action back;
        public bool IsOpen => page;

        public void Initialize(FmodBeatClock music, Font uiFont)
        {
            clock = music;
            font = uiFont;
            player = FindFirstObjectByType<BarPlayerController>();
            catalog = Resources.Load<BarHubCatalog>("BarHubCatalog");
            party = new BarParty(catalog);
            var canvas = new GameObject("Bar Hub", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 80;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280,720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            viewport = FightMenuUi.Rect("Room",canvas.transform,Vector2.zero,new Vector2(1280,720));
            viewport.anchorMin = viewport.anchorMax = viewport.pivot = Vector2.one * .5f;
            var hint = Box(viewport,0,0,202,40,Ink);
            Box(hint,0,38,202,2,Honey);
            prompt = Label(hint,"",0,0,202,38,18,Honey);
            hint.gameObject.SetActive(false);

            gold = new Material(catalog.outline);
            gold.SetFloat("_OutlineOnly",1);
            gold.SetFloat("_OutlineEnabled",1);
            gold.SetFloat("_WidthPreset",3);
            gold.SetFloat("_PixelSnap",0);
            gold.SetColor("_OutlineColor",new Color(1,.84f,.38f));
            highlight = new GameObject("Interaction highlight").AddComponent<SpriteRenderer>();
            highlight.sharedMaterial = gold;
            highlight.enabled = false;
            void Register(string name, float x, float y, float height, string title, Action open)
            {
                var obj = GameObject.Find(name);
                targets.Add(new Target { feet = new Vector2(x,y), height = height, radius = 106, title = title,
                    sprite = obj ? obj.GetComponent<SpriteRenderer>() : null, open = open });
            }
            Register("back_door",910,262,220,"選擇關卡",Stages);
            Register("counter",300,370,176,"商店",() => Placeholder("商店",Close));
            var counter = GameObject.Find("counter")?.GetComponent<SpriteRenderer>();
            var bartender = Resources.Load<BarBartender>("BarBartender");
            if (counter && bartender)
                Instantiate(bartender, counter.transform, false).Initialize(clock, counter);
            Register("boiler",566,370,246,"角色升級",() => Placeholder("角色升級",Close));
            Register("controlpanel",1040,262,232,"酒館功能",Services);
            var obstacles = new List<Rect>();
            void AddCompanion(BarHubCatalog.Hero hero, bool guest)
            {
                if (hero.idle == null || hero.idle.Length == 0) return;
                string title = guest ? hero.prefab.DisplayName : Entry(hero).characterName;
                var npc = new GameObject(title).AddComponent<BarCompanion>();
                npc.Initialize(hero,clock,catalog);
                targets.Add(new Target { feet = hero.feet, height = 150, radius = 118, title = title,
                    sprite = npc.Body, open = () => Profile(hero,Close,guest) });
                obstacles.Add(new Rect(hero.feet.x-52,hero.feet.y-26,104,46));
            }
            foreach (var hero in catalog.heroes) AddCompanion(hero,false);
            foreach (var guest in catalog.guests) AddCompanion(guest,true);
            player.CompanionBounds = obstacles.ToArray();
        }

        void Update()
        {
            if (Time.timeScale == 0 || CaveExpedition.Exploring || SceneTransitionManager.Busy) { Hint(null); return; }
            var kb = Keyboard.current;
            var pad = Gamepad.current;
            if (IsOpen)
            {
                if (HubInput.Back || HubInput.Pause) back();
                return;
            }
            if (pad != null && (pad.leftStick.ReadValue().sqrMagnitude > .04f || pad.rightStick.ReadValue().sqrMagnitude > .04f ||
                pad.dpad.IsPressed() || pad.buttonSouth.isPressed)) usingPad = true;
            if (HubInput.Stick(true).sqrMagnitude>.04f || HubInput.Press(0)) usingPad=true;
            if (kb?.anyKey.isPressed == true) usingPad = false;
            Target best = null;
            float distance = float.MaxValue;
            foreach (var t in targets)
            {
                float d = Vector2.Distance(player.Feet,t.feet);
                if (d < distance && d <= t.radius) { best = t; distance = d; }
            }
            Hint(best);
            if (best != null && (kb?.eKey.wasPressedThisFrame == true || HubInput.Confirm))
                best.open();
        }

        void Hint(Target target)
        {
            if (nearest != target)
            {
                nearest = target;
                prompt.transform.parent.gameObject.SetActive(target != null);
                highlight.enabled = target?.sprite != null;
                if (highlight.enabled)
                {
                    highlight.transform.SetParent(target.sprite.transform,false);
                    highlight.sortingLayerID = target.sprite.sortingLayerID;
                }
            }
            if (target == null) return;
            clock.TryGetBeatPosition(out _,out float phase);
            var hint = (RectTransform)prompt.transform.parent;
            hint.anchoredPosition = new Vector2(target.feet.x-101,-target.feet.y+target.height+Mathf.Round(4*Mathf.Pow(1-phase,3)));
            prompt.text = (usingPad ? "[ A ]   " : "[E / 空白]  ") + target.title;
        }

        void LateUpdate()
        {
            if (!highlight.enabled) return;
            var source = nearest.sprite;
            highlight.sprite = source.sprite;
            highlight.flipX = source.flipX;
            highlight.flipY = source.flipY;
            highlight.sortingOrder = source.sortingOrder + 1;
        }

        void OnDestroy()
        {
            if (gold) Destroy(gold);
            if (highlight) Destroy(highlight.gameObject);
            if (viewport) Destroy(viewport.parent.gameObject);
        }
    }
}
