using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RhythmHunter.FightDemo
{
    public sealed partial class FightPauseController
    {
        static readonly string[] PositionNames = { "前衛", "中衛", "後衛" };
        RectTransform orderPage;
        Button orderButton, applyOrder, cancelOrder;
        readonly Button[] orderSlots = new Button[3];
        readonly Image[] orderPortraits = new Image[3];
        readonly Text[] orderNames = new Text[3];
        Text orderHint;
        BarHubCatalog orderCatalog;
        BarParty draft;
        int picked = -1;
        bool Ordering => orderPage && orderPage.gameObject.activeSelf;

        void BuildOrderPage(Font font, Button resume, Button restart, Button frameRate)
        {
            orderCatalog = Resources.Load<BarHubCatalog>("BarHubCatalog");
            if (!orderCatalog || !orderCatalog.guide || !musicFight || !musicFight.RosterManager ||
                musicFight.RosterManager.IsTutorialStage || gameObject.scene.name != SceneTransitionManager.Battle) return;

            orderButton = FightMenuUi.Button(pauseContent, "隊伍站位", new Vector2(-184, 320),
                new Vector2(220, 42), font, OpenOrder);
            Center((RectTransform)orderButton.transform);
            // Leave room for the title on the left and poison testing on the right.
            ((RectTransform)poisonTestButton.transform).anchoredPosition = new Vector2(345, 400);
            navigation.Line(Vector2.right, orderButton, poisonTestButton);
            navigation.Line(Vector2.up, restart, orderButton);
            navigation.Link(resume, Vector2.up, orderButton);
            navigation.Link(musicButton, Vector2.up, orderButton);
            navigation.Link(poisonTestButton, Vector2.down, frameRate);

            orderPage = FightMenuUi.Rect("PartyOrder", overlay.transform, Vector2.zero, new Vector2(1280, 720));
            Center(orderPage);
            Text Line(string value, float y, int size)
            {
                var label = FightMenuUi.Label(orderPage, value, new Vector2(0, y), new Vector2(1150, 50), font, size);
                Center(label.rectTransform);
                return label;
            }
            Line("隊伍站位", 254, 34).color = new Color(1, .85f, .5f);
            orderHint = Line("", 190, 22);
            for (int i = 0; i < 3; i++)
            {
                int slot = i;
                var button = FightMenuUi.Button(orderPage, PositionNames[i], new Vector2((i - 1) * 320, 22),
                    new Vector2(284, 236), font, () => PickPosition(slot));
                orderSlots[i] = button;
                var card = (RectTransform)button.transform;
                Center(card);
                var title = button.GetComponentInChildren<Text>();
                title.rectTransform.sizeDelta = new Vector2(284, 52);
                title.fontSize = 22;
                var portrait = FightMenuUi.Rect("Portrait", card, Vector2.zero, new Vector2(116, 116));
                Center(portrait);
                var image = orderPortraits[i] = portrait.gameObject.AddComponent<Image>();
                image.preserveAspect = true;
                image.raycastTarget = false;
                orderNames[i] = FightMenuUi.Label(card, "", new Vector2(0, -178), new Vector2(284, 48), font, 21);
            }
            Button Action(string title, int x, UnityEngine.Events.UnityAction action)
            {
                var button = FightMenuUi.Button(orderPage, title, new Vector2(x, -190), new Vector2(320, 54), font, action);
                Center((RectTransform)button.transform);
                return button;
            }
            cancelOrder = Action("取消", -180, CloseOrder);
            applyOrder = Action("套用並重開本關", 180, ApplyOrder);
            Line("調整後會從本關第一波重新開始，後續關卡沿用此順序。教學維持固定站位。", -274, 18);
            navigation.Line(Vector2.right, orderSlots);
            navigation.Line(Vector2.right, cancelOrder, applyOrder);
            navigation.Line(Vector2.down, orderSlots[0], cancelOrder);
            navigation.Line(Vector2.down, orderSlots[2], applyOrder);
            navigation.Link(orderSlots[1], Vector2.down, applyOrder);
            orderPage.gameObject.SetActive(false);
        }

        void OpenOrder()
        {
            if (!IsPaused || restarting) return;
            draft = new BarParty(orderCatalog);
            var roster = musicFight.RosterManager.HeroPrefabs;
            for (int i = 0; i < 3; i++)
            {
                var hero = Array.Find(orderCatalog.heroes, h => h.prefab && h.prefab == roster[i]);
                if (hero == null) { selectionHint.text = "目前隊伍無法調整站位"; return; }
                draft.Set(i, hero);
            }
            picked = -1;
            RefreshOrder();
            pauseContent.gameObject.SetActive(false);
            orderPage.localScale = pauseContent.localScale;
            orderPage.gameObject.SetActive(true);
            navigation.InitialFocus = orderSlots[0];
            EventSystem.current?.SetSelectedGameObject(null);
        }

        void PickPosition(int slot)
        {
            if (picked < 0) picked = slot;
            else
            {
                if (picked != slot) draft.Set(slot, draft[picked]);
                picked = -1;
            }
            RefreshOrder();
        }

        void RefreshOrder()
        {
            bool changed = false;
            for (int i = 0; i < 3; i++)
            {
                var hero = draft[i];
                var entry = orderCatalog.guide.heroes[hero.guideIndex];
                orderNames[i].text = entry.profession + "　" + entry.characterName;
                orderPortraits[i].sprite = entry.portrait;
                orderSlots[i].image.color = picked == i ? new Color(.46f, .29f, .06f) : new Color(.08f, .22f, .3f);
                changed |= hero.prefab != musicFight.RosterManager.HeroPrefabs[i];
            }
            orderHint.text = picked >= 0 ? $"已選取{PositionNames[picked]}，選另一位置交換，再按原位取消選取"
                : "選擇兩個位置交換　｜　方向鍵／搖桿移動，空白／A 確認";
            applyOrder.interactable = changed && picked < 0;
            navigation.Link(orderSlots[1], Vector2.down, applyOrder.interactable ? applyOrder : cancelOrder);
            navigation.Link(orderSlots[2], Vector2.down, applyOrder.interactable ? applyOrder : cancelOrder);
        }

        void CloseOrder()
        {
            draft = null;
            orderPage.gameObject.SetActive(false);
            pauseContent.gameObject.SetActive(true);
            navigation.InitialFocus = orderButton;
            EventSystem.current?.SetSelectedGameObject(null);
        }

        void ApplyOrder()
        {
            if (!Ordering || !IsPaused || restarting || !applyOrder.interactable) return;
            var planner = GetComponent<FightLevelPlanner>();
            if (!planner.TrySelectForReload(planner.Chapter, planner.StageIndex, out string error))
            {
                orderHint.text = error;
                return;
            }
            // Use the same session formation as the tavern. The stage selector ends
            // expeditions, so restart this encounter directly to preserve its map.
            if (draft.Confirm()) RestartBattle();
        }
    }
}
