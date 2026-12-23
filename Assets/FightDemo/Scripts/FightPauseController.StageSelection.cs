using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RhythmHunter.FightDemo
{
    public sealed partial class FightPauseController
    {
        readonly List<FightChapterDefinition> chapters=new();
        readonly List<int> stageIndices=new();
        int chapterChoice,stageChoice;
        Text chapterLabel,stageLabel,selectionHint;
        Button loadStage, poisonTestButton;
        Button bossStart, bossAction, bossCounter;
        Text bossLabel, bossHint;
        FightChapterDefinition bossChapter;
        int bossIndex;
        bool confirmSkip;
        void BuildStageSelector(Transform parent,Font font,Button resume,Button restart,Button frameRate,Button bar)
        {
            var planner=GetComponent<FightLevelPlanner>();
            if(!planner)return;
            foreach(var item in planner.SelectableChapters)if(item&&!chapters.Contains(item))chapters.Add(item);
            if(planner.Chapter&&!chapters.Contains(planner.Chapter))chapters.Add(planner.Chapter);
            chapterChoice=Mathf.Max(0,chapters.IndexOf(planner.Chapter));
            Text Label(string text, int x, int y, int width, int size)
            {
                var label=FightMenuUi.Label(parent,text,new Vector2(x,y),new Vector2(width,38),font,size);
                Center(label.rectTransform);
                label.resizeTextForBestFit=true;
                label.resizeTextMinSize=13;
                label.resizeTextMaxSize=size;
                return label;
            }
            Button ActionButton(string text,int x,int y,int width,UnityEngine.Events.UnityAction action)
            {
                var button=FightMenuUi.Button(parent,text,new Vector2(x,y),new Vector2(width,42),font,action);
                Center((RectTransform)button.transform);
                return button;
            }
            void Panel(string name,int x,int width)
            {
                var rect=FightMenuUi.Rect(name,parent,new Vector2(x,-108),new Vector2(width,238));
                Center(rect);
                var background=rect.gameObject.AddComponent<Image>();
                background.color=new Color(.045f,.10f,.15f,.97f);
                background.raycastTarget=false;
            }
            Panel("StagePanel",-264,636);
            Panel("BossPanel",327,510);
            var accent=new Color(.48f,.86f,1);
            Label("關卡切換",-270,-6,620,21).color=accent;
            chapterLabel=Label("",-270,-52,520,20);
            stageLabel=Label("",-270,-104,520,19);
            var chapterLeft=ActionButton("<",-540,-52,52,()=>ChangeChapter(-1));
            var chapterRight=ActionButton(">",12,-52,52,()=>ChangeChapter(1));
            var stageLeft=ActionButton("<",-540,-104,52,()=>ChangeStage(-1));
            var stageRight=ActionButton(">",12,-104,52,()=>ChangeStage(1));
            loadStage=ActionButton("進入所選關卡",-270,-158,370,LoadSelection);
            selectionHint=Label("",-270,-207,640,16);

            Label("Boss 測試",330,-6,500,21).color=accent;
            bossLabel=Label("",330,-36,490,18);
            bossStart=ActionButton("從 Boss 第一階段開始",330,-75,400,LoadBoss);
            bossAction=ActionButton("直達 Boss 第二階段",330,-121,400,UseBossAction);
            bossCounter=ActionButton("直達反擊前 4 拍",330,-167,400,PreviewCounters);
            bossHint=Label("",330,-207,510,16);
            // Keep vertical movement inside each panel. Cross panels only with left/right.
            navigation.Line(Vector2.down,resume,chapterLeft,stageLeft,loadStage);
            navigation.Line(Vector2.down,musicButton,chapterRight,stageRight);
            navigation.Link(restart,Vector2.down,chapterLeft);
            navigation.Link(stageRight,Vector2.down,loadStage);
            navigation.Line(Vector2.down,frameRate,bossStart,bossAction,bossCounter);
            navigation.Link(bar,Vector2.down,bossStart);
            navigation.Line(Vector2.right,chapterLeft,chapterRight,bossStart);
            navigation.Line(Vector2.right,stageLeft,stageRight,bossAction);
            navigation.Line(Vector2.right,loadStage,bossCounter);
            poisonTestButton = ActionButton("毒圈測試",0,400,328,() =>
            {
                var fight = GetComponent<FightCombatController>();
                if (!fight || !fight.CanTestPoison) return;
                fight.CyclePoisonTest();
                SetPaused(false);
            });
            navigation.Line(Vector2.up,musicButton,poisonTestButton);
            navigation.Link(resume,Vector2.up,poisonTestButton);
            navigation.Link(restart,Vector2.up,poisonTestButton);
            navigation.Link(frameRate,Vector2.up,poisonTestButton);
            navigation.Link(bar,Vector2.up,poisonTestButton);
            BuildOrderPage(font, resume, restart, frameRate);
            PopulateStages();stageChoice=Mathf.Max(0,stageIndices.IndexOf(planner.StageIndex));RefreshStageLabels();
        }
        void PopulateStages()
        {
            stageIndices.Clear();stageChoice=0;
            if(chapters.Count==0)return;
            var chapter=chapters[chapterChoice];
            for(int i=0;i<chapter.Stages.Count;i++)if(chapter.Stages[i])stageIndices.Add(i);
        }
        void ChangeChapter(int delta)
        {if(chapters.Count==0)return;chapterChoice=(chapterChoice+delta+chapters.Count)%chapters.Count;PopulateStages();RefreshStageLabels();}
        void ChangeStage(int delta)
        {if(stageIndices.Count==0)return;stageChoice=(stageChoice+delta+stageIndices.Count)%stageIndices.Count;RefreshStageLabels();}
        void RefreshStageLabels()
        {
            RefreshBossActions();
            var fight = GetComponent<FightCombatController>();
            poisonTestButton.interactable = fight && fight.CanTestPoison;
            poisonTestButton.GetComponentInChildren<Text>().text = !poisonTestButton.interactable ? "毒圈測試（戰鬥中可用）" :
                fight.PoisonStage == 5 ? "關閉毒圈測試" : $"毒圈測試 {fight.PoisonStage+1}/5（會扣血）";
            chapterLabel.text=chapters.Count>0?chapters[chapterChoice].DisplayName:"未設定章節";
            loadStage.interactable=stageIndices.Count>0;
            if(stageIndices.Count==0){stageLabel.text="此章節沒有可用關卡";selectionHint.text="請切換章節";return;}
            var chapter=chapters[chapterChoice];var stage=chapter.Stages[stageIndices[stageChoice]];
            stageLabel.text=stage.DisplayName;
            var environment=stage.Environment?stage.Environment:chapter.DefaultEnvironment;
            selectionHint.text=$"{(stage.Tutorial?"教學":stage.BossStage?"首領戰":"戰鬥")}  /  {(environment?environment.DisplayName:"洞窟")}　・　切換後從關卡開頭開始";
        }
        void RefreshBossActions()
        {
            confirmSkip=false;
            var planner=GetComponent<FightLevelPlanner>();
            var fight=GetComponent<FightCombatController>();
            bossChapter=null;
            // Prefer the current boss, then the selected stage, then a configured boss.
            if(planner.ActiveStage && planner.ActiveStage.BossStage)
            {
                bossChapter=planner.Chapter;
                bossIndex=planner.StageIndex;
            }
            else if(stageIndices.Count>0 && chapters[chapterChoice].Stages[stageIndices[stageChoice]].BossStage)
            {
                bossChapter=chapters[chapterChoice];
                bossIndex=stageIndices[stageChoice];
            }
            else foreach(var chapter in chapters)
            {
                if(bossChapter)break;
                for(int i=0;i<chapter.Stages.Count;i++)
                    if(chapter.Stages[i] && chapter.Stages[i].BossStage)
                    { bossChapter=chapter; bossIndex=i; break; }
            }
            bossLabel.text=bossChapter?bossChapter.Stages[bossIndex].DisplayName:"未設定首領戰";
            bossStart.interactable=bossChapter;
            bool phaseTwo=fight && fight.BossPhaseTwoActive;
            bossAction.GetComponentInChildren<Text>().text=phaseTwo?"跳過第二階段並結算":"直達 Boss 第二階段";
            bossAction.interactable=bossChapter && fight && !fight.BattleEnded &&
                (phaseTwo ? fight.CanSkipBossPhaseTwo : GetComponent<FightBossStageDebug>() != null);
            bossCounter.interactable=bossAction.interactable && fight.BossRhythm && fight.BossRhythm.HasCounterChart;
            bossHint.text=!bossChapter?"":phaseTwo
                ? (fight.CanSkipBossPhaseTwo?"跳過剩餘譜面，直接進入勝利結算":"轉場或收尾中，暫時無法跳過")
                : fight && fight.IsBossMusicStage?"直達會保留本場隊伍與生命值":"直達會載入首領戰，本次略過第一階段";
        }
        void LoadBoss()
        {
            if(bossChapter && !TryLoadStage(bossChapter,bossIndex,out string error))bossHint.text=error;
        }
        void UseBossAction()
        {
            if(!IsPaused || !bossAction.interactable)return;
            var fight=GetComponent<FightCombatController>();
            if(fight.BossPhaseTwoActive)
            {
                if(!fight.CanSkipBossPhaseTwo)return;
                if(!confirmSkip)
                {
                    confirmSkip=true;
                    bossAction.GetComponentInChildren<Text>().text="再次確認　跳過並結算";
                    bossHint.text="按 ESC 返回戰鬥可取消";
                    return;
                }
                SetPaused(false);
                fight.SkipBossPhaseTwo();
            }
            else if(fight.IsBossMusicStage)
            {
                GetComponent<FightBossStageDebug>().QueuePhaseTwo();
                SetPaused(false);
            }
            else if(!TryLoadStage(bossChapter,bossIndex,out string error,true))bossHint.text=error;
        }
        void PreviewCounters()
        {
            if(!IsPaused || !bossCounter.interactable)return;
            var fight=GetComponent<FightCombatController>();
            if(fight.IsBossMusicStage)
            {
                fight.BossRhythm.CounterPreviewRequested=true;
                if(!fight.BossPhaseTwoActive)GetComponent<FightBossStageDebug>().QueuePhaseTwo();
                SetPaused(false);
            }
            else if(!TryLoadStage(bossChapter,bossIndex,out string error,true,true))bossHint.text=error;
        }
        void LoadSelection()
        {
            if(stageIndices.Count==0)return;
            if(!TryLoadStage(chapters[chapterChoice],stageIndices[stageChoice],out string error))selectionHint.text=error;
        }
        public bool TryLoadStage(FightChapterDefinition chapter,int index,out string error)
            => TryLoadStage(chapter,index,out error,false);
        bool TryLoadStage(FightChapterDefinition chapter,int index,out string error,bool phaseTwo,bool counters=false)
        {
            if(!Application.isPlaying||restarting||string.IsNullOrEmpty(gameObject.scene.path))
            {error="Stage loading requires a saved, running battle scene.";return false;}
#if !UNITY_EDITOR
            if(!Application.CanStreamedLevelBeLoaded(gameObject.scene.path))
            {error="Battle scene is missing from the build scene list.";return false;}
#endif
            var planner=GetComponent<FightLevelPlanner>();
            if(!planner){error="No Level Planner in this scene.";return false;}
            if(!planner.TrySelectForReload(chapter,index,out error,phaseTwo,counters))return false;
            CaveExpedition.End();
            RestartBattle();return true;
        }
    }
}
