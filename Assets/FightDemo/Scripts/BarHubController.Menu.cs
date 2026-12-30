using System;
using UnityEngine;
using UnityEngine.UI;
using Hero = RhythmHunter.FightDemo.BarHubCatalog.Hero;

namespace RhythmHunter.FightDemo
{
    public sealed partial class BarHubController
    {
        static readonly Color Ink = new Color32(34,23,30,255);
        static readonly Color Wood = new Color32(63,39,39,255);
        static readonly Color Honey = new Color32(255,201,109,255);
        static readonly Color Cream = new Color32(255,238,209,255);
        static readonly Color Muted = new Color32(210,177,148,255);
        static readonly Color[] Bands = { new Color32(227,113,78,255), new Color32(105,202,180,255), new Color32(160,167,246,255) };
        static readonly string[] Slots = { "前衛", "中衛", "後衛" };
        FightChapterDefinition chapter;
        int stageIndex;
        FightStageDefinition Stage => chapter.Stages[stageIndex];
        FightHeroGuide.Entry Entry(Hero hero) => catalog.guide.heroes[hero.guideIndex];

        static RectTransform Box(Transform parent,int x,int y,int w,int h,Color color)
        {
            var rect = FightMenuUi.Rect("Panel",parent,new Vector2(x,-y),new Vector2(w,h));
            rect.gameObject.AddComponent<Image>().color = color;
            return rect;
        }

        Text Label(Transform parent,string title,int x,int y,int w,int h,int size,Color color,bool left=false)
        {
            var t = FightMenuUi.Label(parent,title,new Vector2(x,-y),new Vector2(w,h),font,size);
            t.color = color;
            if (left) t.alignment = TextAnchor.MiddleLeft;
            return t;
        }

        Button Key(string text,int x,int y,int w,int h,Action click,bool primary=false)
        {
            var btn = FightMenuUi.Button(page,text,new Vector2(x,-y),new Vector2(w,h),font,() => click());
            btn.image.color = primary ? Honey : new Color32(105,66,52,255);
            var label = btn.GetComponentInChildren<Text>();
            label.color = primary ? Ink : Cream;
            label.fontSize = 20;
            var colors = btn.colors;
            colors.colorMultiplier = 1;
            colors.highlightedColor = colors.selectedColor = Color.white;
            colors.normalColor = new Color(.95f,.95f,.95f);
            btn.colors = colors;
            var rim = btn.gameObject.AddComponent<Outline>();
            rim.effectColor = Honey;
            rim.effectDistance = new Vector2(2,-2);
            rim.enabled = false;
            btn.gameObject.AddComponent<BarButtonFocus>();
            return btn;
        }

        void Portrait(Hero hero,int x,int y,int size)
        {
            var img = FightMenuUi.Rect("Portrait",page,new Vector2(x,-y),new Vector2(size,size)).gameObject.AddComponent<Image>();
            img.sprite = Entry(hero).portrait;
            img.preserveAspect = true;
            img.raycastTarget = false;
        }

        void Close()
        {
            if (page)
            {
                page.gameObject.SetActive(false);
                Destroy(page.gameObject);
                page = null;
            }
            player.Interacting = false;
        }

        void Page(string title,string subtitle,Action previous)
        {
            Close();
            Hint(null);
            back = previous;
            player.Interacting = true;
            page = Box(viewport,0,0,1280,720,new Color( .05f,.025f,.045f,.76f));
            page.name = title;
            page.gameObject.AddComponent<FightMenuNavigation>();
            Box(page,98,50,1084,620,new Color32(155,99,55,255));
            Box(page,101,53,1078,614,Ink);
            Box(page,136,89,6,38,Honey);
            Label(page,title,158,80,420,52,32,Cream,true);
            Label(page,subtitle,560,86,576,42,18,Muted).alignment = TextAnchor.MiddleRight;
            Box(page,136,150,1008,2,Wood);
            Box(page,136,555,1008,2,Wood);
        }

        Button Footer()
        {
            var cancel = Key("返回",136,584,148,54,back);
            Label(page,"ESC / B 返回\n空白 / A 確認",286,584,102,54,15,Muted);
            return cancel;
        }

        public void Services()
        {
            Page("酒館功能","對拍酒館",Close);
            string[] names = { "玩家資料","存檔","角色升級","商店" };
            for (int i=0;i<names.Length;i++)
            {
                string name = names[i];
                Key(name,160+i%2*492,212+i/2*150,468,126,() => Placeholder(name,Services));
            }
            Footer();
        }

        void Placeholder(string name,Action previous)
        {
            Page(name,"對拍酒館",previous);
            Label(page,"尚未開放",140,282,1000,120,28,Muted);
            Footer();
        }

        static string StageTitle(FightStageDefinition stage)
        {
            if (stage.BossStage) return "哥布林王";
            if (!stage.Tutorial) return "一般戰鬥";
            if (stage.TeachesFever) return "Fever 練習";
            if (stage.TutorialFullParty) return "團隊練習";
            return Slots[(int)stage.TutorialPosition] + "練習";
        }

        public void Stages() => ShowStages(false);

        void ShowStages(bool restoreSelection)
        {
            Page("出征","哥布林洞穴　／　教學使用指定陣容",Close);
            var navigation = page.GetComponent<FightMenuNavigation>();
            navigation.SingleStepLinks = true;
            var tutorials = new System.Collections.Generic.List<Button>();
            var regions = new System.Collections.Generic.List<Button>();
            for (int c=0;c<catalog.chapters.Length;c++)
            {
                var book = catalog.chapters[c];
                int x = 136+516*c;
                Label(page,c==0 ? "教學" : "出征地區", x,168,460,44,23,Honey,true);
                int row = 0;
                for (int j=0;j<book.Stages.Count;j++)
                {
                    var stage = book.Stages[j];
                    if (!stage || !stage.IncludeInProgression || stage.BossStage) continue;
                    int index = j;
                    var key = Key(stage.Tutorial ? $"{j+1:00}　　{StageTitle(stage)}" : "哥布林洞穴",x,224+row++*64,492,52,() =>
                    {
                        chapter = book;
                        stageIndex = index;
                        Formation();
                    },!stage.Tutorial);
                    (stage.Tutorial ? tutorials : regions).Add(key);
                    key.name = $"Stage {c+1}-{j+1}";
                    if (restoreSelection ? book==chapter && j==stageIndex : !stage.Tutorial && !navigation.InitialFocus)
                        navigation.InitialFocus = key;
                }
            }
            var cancel = Footer();
            void Column(System.Collections.Generic.List<Button> column, System.Collections.Generic.List<Button> other, Vector2 across)
            {
                if (column.Count == 0) return;
                navigation.Line(Vector2.down,column.ToArray());
                navigation.Link(column[column.Count-1],Vector2.down,cancel);
                for (int i=0; i<column.Count && other.Count>0; i++)
                    navigation.Link(column[i],across,other[Math.Min(i,other.Count-1)]);
            }
            Column(tutorials,regions,Vector2.right);
            Column(regions,tutorials,Vector2.left);
            var left = tutorials.Count>0 ? tutorials : regions;
            if (left.Count>0) navigation.Link(cancel,Vector2.up,left[left.Count-1]);
            if (regions.Count>0) navigation.Link(cancel,Vector2.right,regions[0]);
        }

        Hero At(int i)
        {
            if (!Stage.Tutorial) return party[i];
            if (Stage.TutorialFullParty) return catalog.heroes[i];
            return (int)Stage.TutorialPosition == i ? Array.Find(catalog.heroes,h => h.prefab == Stage.TutorialHero) : null;
        }

        void Formation()
        {
            bool fixedTeam = Stage.Tutorial;
            Page(fixedTeam ? "教學陣容" : "隊伍編排",fixedTeam ? StageTitle(Stage) : "哥布林洞穴",() => ShowStages(true));
            var navigation = page.GetComponent<FightMenuNavigation>();
            var actions = new Button[6];
            for (int i=0;i<3;i++)
            {
                int slot = i;
                int x = 136+i*344;
                var hero = At(i);
                Box(page,x,176,320,354,Wood);
                Box(page,x,176,320,5,Bands[i]);
                Label(page,Slots[i],x,188,320,36,22,Bands[i]);
                if (hero != null)
                {
                    Portrait(hero,x+94,230,132);
                    Label(page,Entry(hero).characterName,x,366,320,38,24,Cream);
                    Label(page,hero.PreviewOnly ? "僅待機" : Entry(hero).profession,x+48,404,88,40,19,Muted);
                    FightMenuUi.RoleBadge(page,Entry(hero),new Vector2(x+144,-404),font);
                    actions[2*i] = Key("角色詳情",x+20,460,fixedTeam ? 280 : 130,48,() => Profile(hero,Formation,false,"Details "+slot));
                    actions[2*i].name = "Details "+i;
                }
                else Label(page,fixedTeam ? "未出戰" : "空位",x,250,320,140,25,Muted);
                if (!fixedTeam)
                {
                    var edit = Key(hero != null ? "替換角色" : "加入角色",x+(hero != null ? 164 : 20),460,hero != null ? 136 : 280,48,
                        () => Picker(slot),hero==null);
                    edit.name = "Edit "+i;
                    actions[2*i+1] = edit;
                    if (hero==null && !navigation.InitialFocus) navigation.InitialFocus = edit;
                }
            }
            var cancel = Footer();
            bool ready = fixedTeam || party.Complete;
            var message = Label(page,fixedTeam ? "本關使用指定陣容" : ready ? "上鍵編隊　下鍵出發" : "請先補齊三個站位",820,580,324,62,18,Muted);
            var depart = Key("出發",480,584,320,54,() =>
            {
                if (!Stage.Validate(out string error)) { message.text = error; return; }
                if (!fixedTeam)
                {
                    if (!CaveExpedition.Begin(chapter,stageIndex,party,out error)) { message.text=error; return; }
                    party.Confirm();
                    Close();
                    player.Interacting = true;
                    CaveMap.Open(clock,font);
                    return;
                }
                FightLevelPlanner.SelectFromBar(chapter,stageIndex);
                if (!SceneTransitionManager.Travel(SceneTransitionManager.Battle,clock)) message.text = "無法載入戰鬥場景";
            },true);
            depart.interactable = ready;
            depart.GetComponentInChildren<Text>().fontSize = 26;
            if (ready) navigation.InitialFocus = depart;
            foreach (var action in actions)
                if (action) navigation.Link(action,Vector2.down,ready ? depart : cancel);
            navigation.Link(depart,Vector2.left,cancel);
            navigation.Link(cancel,Vector2.right,navigation.InitialFocus);
            if (actions[3]) navigation.Link(depart,Vector2.up,actions[3]);
        }

        void Picker(int slot,int first=0)
        {
            const int perPage = 5;
            int total = catalog.heroes.Length;
            int count = Mathf.Min(perPage,total-first);
            var current = party[slot];
            string pages = total > perPage ? $"　{first/perPage+1} / {(total+perPage-1)/perPage}" : "";
            Page(Slots[slot] + (current == null ? "　加入角色" : "　替換角色"),"選擇角色後立即更新陣容"+pages,Formation);
            var navigation = page.GetComponent<FightMenuNavigation>();
            navigation.SingleStepLinks = true;
            var details = new Button[count];
            Button previousChoice = null;
            for (int i=first;i<first+count;i++)
            {
                var hero = catalog.heroes[i];
                int old = party.Position(hero);
                int col = i-first;
                int x = 136+(perPage-count)*102+col*204;
                Box(page,x,170,192,370,Wood);
                Box(page,x,170,192,4,old < 0 ? Muted : Bands[old]);
                Portrait(hero,x+43,182,106);
                Label(page,Entry(hero).characterName,x,288,192,36,21,Cream);
                FightMenuUi.RoleBadge(page,Entry(hero),new Vector2(x+43,-325),font);
                Label(page,old < 0 ? "待命" : Slots[old]+" · 上陣中",x,366,192,28,17,old < 0 ? Muted : Bands[old]);
                if (hero.PreviewOnly) Label(page,"技能未開放",x,393,192,26,16,Honey);
                string action = old == slot ? "目前位置" : old < 0 ? "選用" : current == null ? "移至"+Slots[slot] : "交換站位";
                var choose = Key(action,x+12,425,168,46,() => { party.Set(slot,hero); Formation(); },true);
                choose.name = "Choose " + i;
                choose.interactable = old != slot;
                if (old < 0 && !navigation.InitialFocus) navigation.InitialFocus = choose;
                string focusName = "PickerDetails "+i;
                details[col] = Key("角色詳情",x+12,480,168,44,() => Profile(hero,() => Picker(slot,first),false,focusName));
                details[col].name = focusName;
                if (!choose.interactable) continue;
                navigation.Line(Vector2.down,choose,details[col]);
                if (previousChoice) navigation.Line(Vector2.right,previousChoice,choose);
                previousChoice = choose;
            }
            if (!navigation.InitialFocus) navigation.InitialFocus = previousChoice ? previousChoice : details[0];
            navigation.Line(Vector2.right,details);
            var cancel = Footer();
            var prev = first > 0 ? Key("上一頁",490,584,132,54,() => Picker(slot,first-perPage)) : null;
            var next = first+count < total ? Key("下一頁",646,584,132,54,() => Picker(slot,first+perPage)) : null;
            var remove = current != null ? Key("移出隊伍",938,584,206,54,() => { party.Set(slot,null); Formation(); }) : null;
            Button last = cancel;
            navigation.Link(cancel,Vector2.up,details[0]);
            void Connect(Button button,int col)
            {
                if (!button) return;
                navigation.Line(Vector2.right,last,button);
                navigation.Link(button,Vector2.up,details[col]);
                last = button;
            }
            Connect(prev,(count-1)/2);
            Connect(next,count/2);
            Connect(remove,count-1);
            for (int col=0;col<count;col++)
            {
                var target = next && (col>=count/2 || !prev) ? next : prev ? prev : cancel;
                navigation.Link(details[col],Vector2.down,target);
            }
        }

        void Profile(Hero hero,Action previous,bool guest = false,string focusName = null)
        {
            var template = Resources.Load<HeroProfilePanel>("AlexProfile");
            var profile = !guest && template ? template.FindProfile(hero.prefab) : null;
            if (profile)
            {
                Close();
                Hint(null);
                player.Interacting = true;
                back = () =>
                {
                    previous();
                    if (!page || focusName == null) return;
                    var target = page.Find(focusName);
                    if (target) page.GetComponent<FightMenuNavigation>().InitialFocus = target.GetComponent<Button>();
                };
                var panel = Instantiate(template,viewport,false);
                panel.data = profile;
                page = (RectTransform)panel.transform;
                panel.Open(font,clock,back);
                return;
            }
            var entry = Entry(hero);
            Page(guest ? hero.prefab.DisplayName : entry.characterName,"",previous);
            Label(page,guest ? "酒館訪客" : entry.profession,890,87,124,40,20,Muted).alignment = TextAnchor.MiddleRight;
            FightMenuUi.RoleBadge(page,entry,new Vector2(1030,-87),font);
            Box(page,136,180,318,348,Wood);
            Portrait(hero,161,205,268);
            Label(page,hero.introduction,490,171,648,82,20,Cream,true);
            if (guest)
            {
                Label(page,"暫未加入隊伍",136,472,318,42,20,Muted);
                Footer();
                return;
            }
            Label(page,$"生命 {hero.prefab.MaxHp:0}　　 防禦 {hero.prefab.Defense}",136,472,318,42,20,Cream);
            Label(page,"戰鬥技巧",490,264,640,36,20,Honey,true);
            Label(page,hero.PreviewOnly ? "可上陣測試站位，攻擊與 Fever 尚未開放。" : entry.abilities,490,300,640,68,19,Cream,true);
            Label(page,"站位被動",490,380,640,34,20,Honey,true);
            for (int i=0;i<3;i++)
            {
                Label(page,Slots[i],490,420+i*36,76,32,18,Bands[i],true);
                string passive = hero.Passive(i);
                Label(page,string.IsNullOrEmpty(passive) ? "尚未開放" : passive,570,420+i*36,560,32,18,Muted,true);
            }
            Footer();
        }
    }
}
