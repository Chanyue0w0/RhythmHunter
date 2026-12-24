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
        Button[] benchButtons;
        const int BenchPageSize = 3;
        int benchFirst;
        Text benchHeading;
        Button prevBench, nextBench;
        BarHubCatalog.Hero[] bench;
        Image[] benchPortraits;
        Text[] benchNames;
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
            orderButton.GetComponentInChildren<Text>().text = "隊伍編排";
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
            Line("隊伍編排", 303, 34).color = new Color(1, .85f, .5f);
            orderHint = Line("", 250, 22);
            for (int i = 0; i < 3; i++)
            {
                int slot = i;
                var button = FightMenuUi.Button(orderPage, PositionNames[i], new Vector2((i - 1) * 320, 93),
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
                var button = FightMenuUi.Button(orderPage, title, new Vector2(x, -235), new Vector2(320, 54), font, action);
                Center((RectTransform)button.transform);
                return button;
            }
            cancelOrder = Action("取消", -180, CloseOrder);
            applyOrder = Action("套用並重開本關", 180, ApplyOrder);
            Line("套用後從第一波重新開始，後續關卡沿用此隊伍。教學使用固定陣容。", -305, 18);
            bench = new BarHubCatalog.Hero[orderCatalog.heroes.Length - 3];
            int count = Math.Min(BenchPageSize, bench.Length);
            benchButtons = new Button[count];
            benchNames = new Text[count];
            benchPortraits = new Image[count];
            benchHeading = Line("候補", -58, 19);
            benchHeading.color = new Color(1, .85f, .5f);
            if (bench.Length > count)
            {
                Button PageButton(string text, int dir)
                {
                    var b = FightMenuUi.Button(orderPage,text,new Vector2(dir*180,-56),
                        new Vector2(130,40),font,()=>TurnBench(dir));
                    Center((RectTransform)b.transform);
                    return b;
                }
                prevBench = PageButton("＜ 上一頁",-1);
                nextBench = PageButton("下一頁 ＞",1);
                navigation.Line(Vector2.right,prevBench,nextBench);
                navigation.Link(prevBench,Vector2.up,orderSlots[0]);
                navigation.Link(nextBench,Vector2.up,orderSlots[2]);
            }
            for (int i = 0; i < count; i++)
            {
                int slot = i;
                float x = (i - (count - 1) * .5f) * 388;
                var b = benchButtons[i] = FightMenuUi.Button(orderPage, "Reserve " + i, new Vector2(x, -134),
                    new Vector2(380, 94), font, () => PickPosition(benchFirst + 3 + slot));
                Center((RectTransform)b.transform);
                var portrait = FightMenuUi.Rect("Portrait", b.transform, new Vector2(12, -7), new Vector2(80, 80));
                var img = benchPortraits[i] = portrait.gameObject.AddComponent<Image>();
                img.preserveAspect = true;
                img.raycastTarget = false;
                var name = benchNames[i] = b.GetComponentInChildren<Text>();
                name.rectTransform.sizeDelta = new Vector2(278, 94);
                name.rectTransform.anchoredPosition = new Vector2(96, 0);
                name.fontSize = 19;
            }
            navigation.Line(Vector2.right, orderSlots);
            navigation.Line(Vector2.right, cancelOrder, applyOrder);
            navigation.Line(Vector2.right, benchButtons);
            orderPage.gameObject.SetActive(false);
        }

        void TurnBench(int delta)
        {
            int pages = (bench.Length + BenchPageSize - 1) / BenchPageSize;
            benchFirst = (benchFirst / BenchPageSize + pages + delta) % pages * BenchPageSize;
            RefreshOrder();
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
            int next = 0;
            foreach (var hero in orderCatalog.heroes)
                if (draft.Position(hero) < 0) bench[next++] = hero;
            picked = -1;
            benchFirst = 0;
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
                if (picked == slot) picked = -1;
                else if (slot < 3 && picked < 3)
                {
                    draft.Set(slot, draft[picked]);
                    picked = -1;
                }
                else if (slot >= 3 && picked >= 3) picked = slot;
                else
                {
                    int position = Math.Min(slot, picked);
                    int reserve = Math.Max(slot, picked) - 3;
                    var outgoing = draft[position];
                    draft.Set(position, bench[reserve]);
                    bench[reserve] = outgoing;
                    picked = -1;
                }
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
                orderNames[i].text = entry.characterName + " · " + entry.role + (hero.PreviewOnly ? "（僅待機）" : "");
                orderNames[i].fontSize = hero.PreviewOnly ? 17 : 20;
                orderPortraits[i].sprite = entry.portrait;
                orderSlots[i].image.color = picked == i ? new Color(.46f, .29f, .06f) : new Color(.08f, .22f, .3f);
                changed |= hero.prefab != musicFight.RosterManager.HeroPrefabs[i];
            }
            orderHint.text = picked < 0 ? "選兩名隊員交換站位，或選隊員與候補換人　｜　空白／A 確認"
                : picked < 3 ? $"已選取{PositionNames[picked]}，選其他站位交換，或選候補替換"
                : $"已選取{orderCatalog.guide.heroes[bench[picked-3].guideIndex].characterName}，請選擇上陣位置，再按同一名候補可取消";
            applyOrder.interactable = changed && picked < 0;
            int visible = Math.Min(benchButtons.Length, bench.Length - benchFirst);
            if (prevBench)
            {
                benchHeading.text = $"候補　{benchFirst/BenchPageSize+1} / {(bench.Length+BenchPageSize-1)/BenchPageSize}";
                navigation.Link(prevBench,Vector2.down,benchButtons[0]);
                navigation.Link(nextBench,Vector2.down,benchButtons[visible-1]);
            }
            for (int i = 0; i < benchButtons.Length; ++i)
            {
                benchButtons[i].gameObject.SetActive(i < visible);
                if (i >= visible) continue;
                ((RectTransform)benchButtons[i].transform).anchoredPosition = new Vector2((i-(visible-1)*.5f)*388,-134);
                var hero = bench[benchFirst+i];
                var entry = orderCatalog.guide.heroes[hero.guideIndex];
                benchNames[i].text = entry.characterName + " · " + entry.role +
                    (hero.PreviewOnly ? "\n僅待機，攻擊與 Fever 未開放" : "");
                benchPortraits[i].sprite = entry.portrait;
                benchButtons[i].image.color = picked == benchFirst+i+3 ? new Color(.46f, .29f, .06f) : new Color(.08f, .22f, .3f);
                navigation.Link(benchButtons[i], Vector2.down, i >= visible/2 && applyOrder.interactable ? applyOrder : cancelOrder);
                navigation.Link(benchButtons[i],Vector2.up, picked >= 0 && picked < 3 ? orderSlots[picked] :
                    orderSlots[visible == 1 ? 1 : i*2/(visible-1)]);
                if (prevBench)
                {
                    navigation.Link(benchButtons[i],Vector2.left,i == 0 ? prevBench : benchButtons[i-1]);
                    navigation.Link(benchButtons[i],Vector2.right,i == visible-1 ? nextBench : benchButtons[i+1]);
                }
            }
            for(int i=0;i<3;i++)
                navigation.Link(orderSlots[i],Vector2.down,visible == 0 ? cancelOrder : benchButtons[i*(visible-1)/2]);
            navigation.Link(cancelOrder,Vector2.up,visible == 0 ? orderSlots[0] : benchButtons[0]);
            navigation.Link(applyOrder,Vector2.up,visible == 0 ? orderSlots[2] : benchButtons[visible-1]);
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
