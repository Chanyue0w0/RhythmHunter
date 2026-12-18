using RhythmHunter.RhythmDemo;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static RhythmHunter.FightDemo.CavePixels;

namespace RhythmHunter.FightDemo
{
    public sealed class CaveMap : MonoBehaviour
    {
        const int Gold=0xffcc76, White=0xf4ecd5, Muted=0x9ab7b3;
        const string Icons=".xTFNQGB";
        static readonly string[] Titles={"空地","岩壁","礦坑寶箱","餘燼營火","迷路的礦工","未知動靜","哥布林哨兵","哥布林王"};
        static readonly string[] Details={"可安全通過。","無法通行。","取得一個寶箱。","回復 2 HP，限用一次。","向礦工打聽伏兵的位置。","可能安全通過，\n也可能遭到伏擊。","勝利後繼續探索。","擊敗首領，完成出征。"};
        readonly CavePixels pixels = new();
        readonly RectTransform[] tiles = new RectTransform[36];
        readonly RawImage[] icons = new RawImage[16];
        CaveGrid run;
        FmodBeatClock clock;
        Font font;
        RectTransform root, cursor;
        Text hp, stats, title, detail, entryLabel, action, back, message;
        Image health, go;
        RawImage preview;
        int selected;
        bool retreat, armed;
        Vector2Int heldDirection;
        static Vector2 Cell(int i) => new(448+96*(i%4),-156-96*(i/4));

        public static void Open(FmodBeatClock music,Font uiFont)
        {
            var canvas = new GameObject("Goblin Cave",typeof(Canvas),typeof(CanvasScaler)).GetComponent<Canvas>();
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder=32000;
            var scaler=canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1280,720);
            scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            var map=canvas.gameObject.AddComponent<CaveMap>();
            map.clock=music;
            map.font=uiFont;
            map.run=CaveExpedition.Run;
            map.Build();
        }

        Image Box(int x,int y,int w,int h,int color)
        {
            var img=FightMenuUi.Rect("Bar",root,new Vector2(x,-y),new Vector2(w,h)).gameObject.AddComponent<Image>();
            img.color=ColorOf(color);
            return img;
        }
        Text Label(string content,int x,int y,int w,int h,int size,int color,bool center=false)
        {
            var t=FightMenuUi.Label(root,content,new Vector2(x,-y),new Vector2(w,h),font,size);
            t.color=ColorOf(color);
            t.alignment=center ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
            return t;
        }
        RawImage Pixel(Transform parent,int x,int y,int size,char key)
        {
            var img=FightMenuUi.Rect("Tile "+key,parent,new Vector2(x,-y),new Vector2(size,size)).gameObject.AddComponent<RawImage>();
            img.texture=pixels.Get(key);
            return img;
        }
        void Build()
        {
            root=FightMenuUi.Rect("Map",transform,Vector2.zero,new Vector2(1280,720));
            root.anchorMin=root.anchorMax=root.pivot=Vector2.one*.5f;
            Box(-4096,-4096,8192,8192,0x080f15);
            Label("出 征    /    01",54,151,260,32,17,Gold);
            Label("哥布林洞穴",52,187,280,54,36,White);
            Box(54,256,236,2,0x294047);
            var catalog=Resources.Load<BarHubCatalog>("BarHubCatalog");
            UseMapMusic(catalog.mapMusicEventPath);
            var party=new BarParty(catalog);
            for (int i=0;i<3;i++)
            {
                var face=Box(54+72*i,280,58,58,0xffffff);
                face.sprite=catalog.guide.heroes[party[i].guideIndex].portrait;
                face.preserveAspect=true;
            }
            hp=Label("",54,352,240,36,21,White);
            Box(54,394,230,10,0x35252c);
            health=Box(54,394,230,10,0xe56e51);
            stats=Label("",54,428,270,120,21,Muted);
            for (int i=0;i<36;i++)
            {
                int x=i%6,y=i/6;
                bool border=x==0||x==5||y==0||y==5;
                int j=x-1+(y-1)*4;
                bool wall=border || run[j]==CaveTile.Wall;
                var img=Pixel(root,352+x*96,60+y*96,96,(char)((wall?'w':'a')+i%4));
                tiles[i]=img.rectTransform;
                if (border)
                {
                    img.color=new Color(.68f,.77f,.84f);
                    if ((x==0||x==5)&&(y==1||y==4)) Pixel(tiles[i],24,24,48,'F');
                }
                else icons[j]=Pixel(tiles[i],16,16,64,'.');
            }
            cursor=Pixel(root,0,0,96,'*').rectTransform;
            preview=Pixel(root,982,144,80,'.');
            entryLabel=Label("",985,236,267,32,18,Gold);
            title=Label("",984,269,280,50,31,White);
            detail=Label("",985,323,240,90,20,Muted);
            go=Box(985,438,238,54,Gold);
            action=Label("",985,438,238,54,21,0x10171a,true);
            back=Label("",985,502,238,50,18,Muted,true);
            message=Label("",312,655,656,48,19,Gold,true);
            Label("方向鍵 / WASD / 搖桿　選格",34,655,310,48,16,Muted);
            Label("Enter / A　確認　　Esc / B　返回",957,655,320,48,16,Muted);
            selected=run.Position;
            Refresh();
        }

        void Refresh()
        {
            for (int i=0;i<16;i++)
            {
                var icon=icons[i];
                icon.enabled=i==run.Position || (run[i]!=CaveTile.Wall && run[i]!=CaveTile.Floor);
                icon.texture=pixels.Get(i==run.Position ? 'P' : Icons[(int)run[i]]);
                var floor=icon.transform.parent.GetComponent<RawImage>();
                bool nearby=run.CanEnter(i) || i==run.Position;
                floor.color=nearby ? Color.white : new Color(.62f,.72f,.76f);
                icon.color=nearby ? Color.white : new Color(.65f,.7f,.75f);
            }
            message.text=run.Message;
            stats.text=$"勝場　{run.Wins}　　寶箱　{run.Chests}\n\n探索　{run.Visits} / 14";
            hp.text=$"HP    {run.Hp:0.#} / {run.MaxHp:0.#}";
            health.rectTransform.sizeDelta=new Vector2(230*run.Hp/run.MaxHp,10);
            cursor.anchoredPosition=Cell(selected);
            int tile=(int)run[selected];
            bool here=selected==run.Position;
            preview.texture=pixels.Get(here ? 'P' : Icons[tile]);
            entryLabel.text=retreat ? "撤退" : here ? "隊伍" : run[selected] switch
            {
                CaveTile.Boss or CaveTile.Guard => "優勢進場",
                CaveTile.Unknown => "遇敵時劣勢進場",
                _ => run.Visited(selected) ? "已探索" : "未探索"
            };
            title.text=retreat ? "確定撤退？" : here ? "目前位置" : Titles[tile];
            detail.text=retreat ? "結束出征，返回酒館。" : here ? "選取相鄰的一格前進。" : Details[tile];
            go.color=ColorOf(retreat || run.CanEnter(selected) ? Gold : 0x68807f);
            action.text=retreat ? "確認撤退" : here ? "選擇方向" : "前進";
            back.text=retreat ? "取消" : "撤退回酒館";
        }

        void Update()
        {
            if (SceneTransitionManager.Busy) return;
            if (!armed)
            {
                armed=!FightMenuNavigation.ConfirmHeld && !HubInput.Press(0,true);
                return;
            }
            var kb=Keyboard.current;
            bool confirm=HubInput.Confirm || kb?.enterKey.wasPressedThisFrame==true || kb?.spaceKey.wasPressedThisFrame==true;
            bool cancel=HubInput.Back || HubInput.Pause;
            var stick=HubInput.Stick();
            if (stick.sqrMagnitude<.09f) heldDirection=default;
            var step=HubInput.Direction(stick);
            if (step==heldDirection) step=default;
            else if (step!=default) heldDirection=step;
            if (kb!=null)
            {
                if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) step=Vector2Int.up;
                else if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) step=Vector2Int.down;
                else if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame) step=Vector2Int.left;
                else if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) step=Vector2Int.right;
            }
            int next=selected;
            if (step!=default)
            {
                next=run.Position+step.x-4*step.y;
            }
            var mouse=Mouse.current;
            if (mouse!=null && (mouse.delta.ReadValue()!=Vector2.zero || mouse.leftButton.wasPressedThisFrame))
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(root,mouse.position.ReadValue(),null,out var p);
                p=new Vector2(640+p.x,360-p.y);
                if (step==default && new Rect(448,156,384,384).Contains(p))
                    next=(int)(p.x-448)/96+4*((int)(p.y-156)/96);
                if (mouse.leftButton.wasPressedThisFrame)
                {
                    confirm |= new Rect(985,438,238,54).Contains(p);
                    cancel |= new Rect(985,502,238,50).Contains(p);
                }
            }
            if (cancel) { retreat=!retreat; Refresh(); return; }
            if (!run.CanEnter(next)) next=run.Position;
            if (!retreat && next!=selected) { selected=next; Refresh(); }
            if (!confirm) return;
            if (retreat)
            {
                if (SceneTransitionManager.Travel(SceneTransitionManager.Bar,clock)) CaveExpedition.End();
                return;
            }
            if (run.CanEnter(selected)) run.Move(selected);
            if (run.Entry!=CaveEntry.None)
            {
                bool ambush=run.Entry==CaveEntry.Ambush;
                entryLabel.text=ambush ? "劣勢進場" : "優勢進場";
                title.text=ambush ? "遭遇伏擊" : Titles[(int)run[selected]];
                preview.texture=pixels.Get(run.IsBoss ? 'B' : 'G');
                message.text=entryLabel.text;
                if (!CaveExpedition.EnterBattle(clock)) message.text="無法載入戰鬥，確認重試或撤退";
                return;
            }
            Refresh();
        }

        void UseMapMusic(string mapEvent)
        {
            if (!clock) return;
            bool battleTrack=string.IsNullOrWhiteSpace(mapEvent);
            string path=battleTrack ? CaveExpedition.BattleMusic : mapEvent.Trim();
            if (clock.MusicEventPath==path && clock.IsPlaying) return;
            clock.Configure(path,0,false,clock.MusicVolume);
            clock.ConfigureStageSections(battleTrack);
            clock.RestartMusic();
        }

        void LateUpdate()
        {
            // Every tile attacks on the same FMOD beat, with its own weight and decay.
            long beat=0;
            float phase=1;
            if (!clock || !clock.IsPlaying || !clock.TryGetBeatPosition(out beat,out phase)) phase=1;
            for (int i=0;i<36;i++)
            {
                int x=i%6,y=i/6;
                bool border=x==0||x==5||y==0||y==5;
                int cell=(y-1)*4+x-1;
                bool stone=border || run[cell]==CaveTile.Wall;
                int variation=(int)((beat+i*7+i/6)%3);
                float strength=stone ? 2 : cell==run.Position ? 6 : run.CanEnter(cell) ? 5 : 3;
                float t=Mathf.Clamp01(phase*(3.2f+variation*.4f));
                float lift=Mathf.Round((strength+variation)*(1-t)*(1-t));
                tiles[i].anchoredPosition=new Vector2(352+x*96,-60-y*96+lift);
                if (!border && cell==selected) cursor.anchoredPosition=tiles[i].anchoredPosition;
            }
        }
        void OnDestroy() => pixels.Dispose();
    }
}
