using UnityEngine;
using UnityEngine.UI;

namespace RhythmHunter.FightDemo
{
    public sealed partial class FightPauseController
    {
        RectTransform pauseContent;
        Font guideFont;
        void BuildHeroGuide(Transform parent, Font font, Button resume, Button frameRate)
        {
            var guide = Resources.Load<FightHeroGuide>("FightHeroGuide");
            if (!guide || guide.heroes.Length == 0) return;
            const int perPage = 6;
            int pages = (guide.heroes.Length + perPage - 1) / perPage;
            var cards = new GameObject[guide.heroes.Length];
            var title = FightMenuUi.Label(parent, "勇者情報", new Vector2(-412, 320), new Vector2(310, 42), font, 28);
            Center(title.rectTransform); title.color = new Color(1, .84f, .5f);
            for (int i = 0; i < guide.heroes.Length; i++)
            {
                var entry = guide.heroes[i];
                int count = Mathf.Min(perPage,guide.heroes.Length-i+i%perPage);
                float x = (i%perPage-(count-1)*.5f)*196;
                var card = FightMenuUi.Rect("HeroGuide" + i, parent, new Vector2(x, 147), new Vector2(184, 286));
                cards[i]=card.gameObject;
                Center(card);
                var background = card.gameObject.AddComponent<Image>();
                background.color = new Color(.045f, .10f, .15f, .97f); background.raycastTarget = false;
                var portraitRect = FightMenuUi.Rect("Portrait", card, new Vector2(0, 80), new Vector2(100, 100)); Center(portraitRect);
                var portrait = portraitRect.gameObject.AddComponent<Image>();
                portrait.sprite = entry?.portrait; portrait.preserveAspect = true; portrait.raycastTarget = false;
                portrait.enabled = portrait.sprite;
                void Line(string name, string value, float y, int size, Color color, float height = 28)
                {
                    var label = FightMenuUi.Label(card, value ?? "???", new Vector2(0, y), new Vector2(172, height), font, size);
                    label.name = name; Center(label.rectTransform); label.color = color;
                    label.resizeTextForBestFit = true;
                    label.resizeTextMinSize = 12;
                    label.resizeTextMaxSize = size;
                }
                Line("CharacterName", entry?.characterName, 10, 22, new Color(1, .86f, .56f));
                Line("Profession", entry?.profession, -24, 19, Color.white);
                if (entry != null && entry.roleIcon)
                    FightMenuUi.RoleBadge(card,entry,new Vector2(39,-178),font);
                else Line("Role", entry?.role, -55, 19, new Color(.48f, .83f, 1));
                Line("Abilities", entry?.abilities, -105, 18, new Color(.85f, .9f, .95f), 64);
            }
            if (pages == 1) return;
            int page = 0;
            void Turn(int step)
            {
                page = (page+step+pages)%pages;
                title.text = $"勇者情報　{page+1} / {pages}";
                for (int i=0;i<cards.Length;i++) cards[i].SetActive(i/perPage==page);
            }
            Turn(0);
            Button PageButton(string text,int x,int step)
            {
                var button = FightMenuUi.Button(parent,text,new Vector2(x,320),new Vector2(110,42),font,()=>Turn(step));
                Center((RectTransform)button.transform);
                return button;
            }
            var prev = PageButton("＜ 上一頁",-8,-1);
            var next = PageButton("下一頁 ＞",111,1);
            navigation.Line(Vector2.right,prev,next);
            navigation.Line(Vector2.up,musicButton,prev);
            navigation.Line(Vector2.up,frameRate,next);
            if (orderButton) navigation.Line(Vector2.right,orderButton,prev);
            else navigation.Link(resume,Vector2.up,prev);
            if (poisonTestButton)
            {
                ((RectTransform)poisonTestButton.transform).anchoredPosition = new Vector2(345,400);
                navigation.Line(Vector2.right,next,poisonTestButton);
            }
        }
        void FitPauseContent()
        {
            if (!pauseContent || !overlay) return;
            var bounds = ((RectTransform)overlay.transform).rect.size;
            pauseContent.localScale = Vector3.one * Mathf.Min(bounds.x / 1280f, bounds.y / 720f);
            if (Ordering) orderPage.localScale = pauseContent.localScale;
        }
    }
}
