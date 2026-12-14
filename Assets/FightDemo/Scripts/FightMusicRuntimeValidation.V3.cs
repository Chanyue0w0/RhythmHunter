#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.IO;
using System.Linq;
using RhythmHunter.RhythmDemo;
using UnityEngine;
using UnityEngine.UI;

namespace RhythmHunter.FightDemo
{
    public sealed partial class FightMusicRuntimeValidation
    {
        int v3Stage, v3HeldCount;
        Color v3PreviousColor;
        long v3LastInput = long.MinValue;
        void V3Next(int value) { step=value;at=Now; }
        void V3Mix(int stage)
        {
            var mix=ReadMix();
            Check(mix[0]<-79 && Math.Abs(mix[5])<.001,"Original track leaked");
            for(int i=0;i<4;i++) Check(Math.Abs(mix[i+1]-(i<stage?0:20*Mathf.Log10(.18f)))<.02,"V3 stage "+stage+" layer "+i+" = "+mix[i+1]);
        }
        bool V3Input(bool duplicate=false)
        {
            foreach(var enemy in fight.FeverEnemies) if(enemy) enemy.RestoreFullHealth();
            var judge=fight.GetComponent<FmodRhythmJudge>();
            if(!clock.TryGetTimelinePositionMs(out int ms) || !clock.TryGetNearestBeat(ms+judge.JudgementOffsetMs,out var beat) ||
                Math.Abs(beat.DeltaMs)>=35 || beat.GlobalBeat<=v3LastInput) return false;
            v3LastInput=beat.GlobalBeat;
            int before=fight.MusicSuccessCount;
            fight.SubmitHeroCommand(FightInputRouter.HeroCommand.Middle);
            if(fight.MusicSuccessCount==before) return false; // Input may be locked briefly after Fever or a wave entry.
            Check(fight.MusicSuccessCount==before+1,"Success counted more than once");
            if(duplicate)
            {
                fight.SubmitHeroCommand(FightInputRouter.HeroCommand.Middle);
                Check(fight.MusicComboCount==0 && fight.MusicSuccessCount==before+1,"Duplicate Miss changed unlock progress");
            }
            return true;
        }
        void V3Hud(int stage)
        {
            var presenter=fight.GetComponent<FightScenePresenter>();
            var title=Field<Text>(presenter,"comboTitle");
            var number=Field<Text>(presenter,"comboNumber");
            Check(title && title.fontSize>=36 && number.resizeTextMaxSize>=74,"Combo text not enlarged");
            Check(fight.PresentedMusicStage==stage,"HUD stage did not follow transition");
            if(stage>1) Check(title.color!=v3PreviousColor,"HUD stage color unchanged");
            v3PreviousColor=title.color;
            if(Application.isEditor) ScreenCapture.CaptureScreenshot(Path.Combine(output,"v3-stage-"+stage+".png"));
        }
        void V3Button(string name)
        {
            var button=FindObjectsByType<Button>(FindObjectsSortMode.None).FirstOrDefault(b=>b.name==name);
            Check(button,"Missing music button: "+name);button.onClick.Invoke();
        }
        void V3Model()
        {
            var model=new FightMusicCombo();model.Reset();model.SetEligible(true);
            Check(model.Accept(1),"Model input");model.Miss();
            Check(model.Count==0 && model.TotalSuccesses==1 && !model.Accept(1),"Miss farming");
            model.Accept(10);model.Break();model.SetEligible(false);
            Check(!model.Accept(11) && model.TotalSuccesses==2,"Locked input farming");
            model.Reset();Check(model.TotalSuccesses==0,"Reset must clear unlocks");
            string old=PlayerPrefs.GetString(FightMusicPreferences.StorageKey,"");
            PlayerPrefs.SetString(FightMusicPreferences.StorageKey,"{\"schema\":1,\"version\":2,\"volume\":0.4,\"riseBeats\":2,\"fallBeats\":4}");
            var migrated=FightMusicPreferences.Load();
            Check(migrated.version==BattleMusicVersion.Original && migrated.schema==3 && migrated.rewardRiseBeats==1 && Math.Abs(migrated.volume-.4f)<.001,"Preference migration");
            PlayerPrefs.SetString(FightMusicPreferences.StorageKey,JsonUtility.ToJson(new FightMusicPreferences.Settings { schema=2,version=BattleMusicVersion.LayeredV3,volume=.42f }));
            migrated=FightMusicPreferences.Load();
            Check(migrated.version==BattleMusicVersion.Original && Math.Abs(migrated.volume-.42f)<.001,"Saved V3 must return to original");
            PlayerPrefs.SetString(FightMusicPreferences.StorageKey,old);
        }
        void ValidateV3()
        {
            if(step==0)
            {
                V3Model();fight.MusicRiseBeats=1;fight.MusicFallBeats=4;
                Check(fight.MusicSuccessCount==0 && fight.MusicComboCount==0,"Opening progress not reset");
                V3Mix(1);V3Hud(1);v3Stage=2;V3Next(1);Log("V3 drums + quiet full-arrangement bed; migration and input model passed");
            }
            else if(step==1)
            {
                int threshold=v3Stage==2?4:v3Stage==3?8:16;
                if(fight.MusicSuccessCount<threshold) V3Input();
                if(fight.MusicSuccessCount>=threshold) V3Next(2);
            }
            else if(step==2 && Now-at>1.6)
            {
                V3Mix(v3Stage);V3Hud(v3Stage);
                Log("Unlocked stage "+v3Stage+" at successes="+fight.MusicSuccessCount);
                if(v3Stage==2)
                {
                    fight.SetFrontHeroHealthSystemEnabled(true);fight.ApplyPartyDamage(1,clock.LatestBeat.GlobalBeat);fight.SetFrontHeroHealthSystemEnabled(false);
                    Check(fight.MusicComboCount==0 && fight.MusicSuccessCount==4,"Damage cleared unlocks");V3Next(3);
                }
                else if(v3Stage==3) {PauseCheck();v3Stage=4;V3Next(1);}
                else V3Next(7);
            }
            else if(step==3 && Now-at>2.8)
            {
                V3Mix(2);Check(fight.UnlockedMusicStage==2,"Silence/damage removed unlock");
                var presenter=fight.GetComponent<FightScenePresenter>();
                Check(!Field<RectTransform>(presenter,"comboHud").gameObject.activeSelf && Field<Text>(presenter,"musicStageText").gameObject.activeSelf,"Zero Combo/stage visibility");
                if(Application.isEditor) ScreenCapture.CaptureScreenshot(Path.Combine(output,"v3-damage-retained.png"));
                fight.SetFeverSuspended(true);fight.BeginFeverPerformance();V3Next(4);
            }
            else if(step==4 && Now-at>1.7)
            {
                V3Mix(4);Check(fight.MusicSuccessCount==4,"Fever awarded free progress");
                PauseCheck();V3Next(5);
            }
            else if(step==5)
            {
                fight.EndFeverPerformance();fight.SetFeverSuspended(false);V3Next(6);
            }
            else if(step==6 && Now-at>2.8)
            {
                V3Mix(2);Check(fight.UnlockedMusicStage==2,"Fever lost prior unlock");
                Log("Damage/silence retained music; Fever full + pause + return to unlocked stage passed");
                v3Stage=3;V3Next(1);
            }
            else if(step==7 && V3Input(true)) {v3HeldCount=fight.MusicSuccessCount;V3Next(8);}
            else if(step==8 && Now-at>2.8)
            {
                V3Mix(4);Check(fight.MusicSuccessCount==v3HeldCount,"Miss lost total");
                if(fight.WaveCount>1)
                {
                    int oldWave=fight.CurrentWave;
                    Set(fight,"<AwaitingNextWave>k__BackingField",true);Set(fight,"waveWaitBeatsRemaining",0);
                    fight.GetType().GetMethod("AdvanceWaveBoundary",Flags).Invoke(fight,null);
                    Check(fight.CurrentWave==oldWave+1 && fight.MusicSuccessCount==v3HeldCount,"Wave boundary lost progress");
                    Log("Real next-wave spawn retained music unlocks");
                }
                fight.MusicTesting=FightCombatController.MusicTestMode.ManualStage;fight.ManualMusicStage=1;V3Next(9);
            }
            else if(step==9 && Now-at>2.8)
            {V3Mix(1);fight.MusicVersion=BattleMusicVersion.LayeredV2;V3Next(10);}
            else if(step==10 && Now-at>.5)
            {
                var mix=ReadMix();Check(Math.Abs(mix[1]-20*Mathf.Log10(.7f))<.02 && mix[2]>-10,"V2 weights not restored at unchanged intensity");
                fight.MusicVersion=BattleMusicVersion.LayeredV3;V3Next(11);
            }
            else if(step==11 && Now-at>.5)
            {
                V3Mix(1);pause.SetPaused(true);pause.ShowMusicPage(true);
                V3Button("階段 ＋");V3Button("階段 ＋");V3Button("階段 ＋");V3Button("階段 ＋");
                Check(fight.ManualMusicStage==4,"V3 manual stage must clamp at four");
                V3Button("恢復音樂預設");
                Check(fight.MusicVersion==BattleMusicVersion.Original && fight.MusicTesting==FightCombatController.MusicTestMode.Automatic && fight.MusicSuccessCount==v3HeldCount,"Defaults lost unlocks");
                if(Application.isEditor) ScreenCapture.CaptureScreenshot(Path.Combine(output,"v3-menu.png"));
                V3Next(12);
            }
            else if(step==12 && Now-at>.5) {pause.SetPaused(false);V3Next(13);}
            else if(step==13 && Now-at>1.7)
            {
                Original.getVolume(out float original);Layers.getVolume(out float layers);
                Check(original>0 && layers==0 && !clock.MusicProgressionFilterAttached,"Original mix not restored");
                Check(sawOutput,"No actual audio output detected");
                Log("V2/V3 same-intensity switching, four manual stages, menu/reset and actual V3 output passed");
                Finish(true);
            }
        }
    }
}
#endif
