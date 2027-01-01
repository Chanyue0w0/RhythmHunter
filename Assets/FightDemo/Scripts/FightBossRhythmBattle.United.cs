using System;
using UnityEngine;
using static RhythmHunter.FightDemo.FightBossFinalePixels;

namespace RhythmHunter.FightDemo
{
    public sealed partial class FightBossRhythmBattle
    {
        [Header("United finish - required second press")]
        [SerializeField, Range(100,220)] float unitedWindowMs=180;
        [SerializeField, Range(30,95)] float unitedPerfectMs=65;
        int bonusGrade;
        public double UnitedErrorMs { get; private set; }
        bool unitedHit,unitedMiss;
        double impactBeat;
        internal bool BreakthroughActive => chart && chart.unitedFinish && hasCounters && FinalGuardHit &&
            (outro || (CounterActive && CurrentBeat>=chargeEnd));

        // Original track: 101 jump, 102/103/104 impacts, final downbeat + the recorded transient.
        [SerializeField,Range(-120,160)] float unitedAccentOffsetMs=80;
        double UnitedTarget => chargeEnd+6*unit+unitedAccentOffsetMs/fight.BeatClock.ChartBeatMilliseconds;
        readonly float[] attackLengths=new float[3];
        readonly bool[] diving=new bool[3];
        bool frontIdle;
        Vector3 landingFocus;
        void ResetDivers()
        {
            unitedMiss=false;
            frontIdle=false;
            Array.Clear(diving,0,3);
            Array.Clear(attackLengths,0,3);
        }
        void RestoreDivers()
        {
            if(!frontIdle)return;
            if(transition && transition.Ready)
            {
                transition.LeapTogether(1);
                transition.SetPartyFacing(outro);
            }
            ResetDivers();
        }
        static float StopSeconds(int lane)=>lane==0?.065f:lane==1?.085f:.12f;
        void PositionDivers(double beat)
        {
            float t=(float)((beat-chargeEnd)/unit);
            // Rebuild from the same three landing anchors on every frame, never add drift.
            transition.LeapTogether(Mathf.Clamp01(t/.46f),mirrorRear:t>=.46f);
            landingFocus=Vector3.Lerp(Center,GuardTarget(1),.46f);
            if(t<.46f)return;
            if(!frontIdle)
            {
                transition.SetPartyFacing(true);
                frontIdle=true;
            }
            float secondsPerBeat=(float)(unit*fight.BeatClock.ChartBeatMilliseconds*.001);
            var aim=view.WorldToViewportPoint(Center);
            for(int i=0;i<3;i++)
            {
                var actor=heroes[i];
                if(!actor || !actor.ActorRoot)continue;
                var anim=actor.CombatAnimator;
                float age=t-1-i;
                var body=GuardTarget(i);
                var home=view.WorldToViewportPoint(body);
                var hit=new Vector3(aim.x,aim.y,home.z);
                var start=new Vector3(.5f+(1-i)*.33f,1.26f,home.z);
                if(age<-.42f)
                {
                    actor.ActorRoot.position+=view.ViewportToWorldPoint(start)-body;
                    continue;
                }
                if(!diving[i])
                {
                    diving[i]=true;
                    var attack=anim?anim.FindSequence(FightCharacterCombatAnimator.CombatAnimation.NormalAttack):null;
                    // Presentation only, including the ranger's regular firing frames.
                    if(attack!=null && anim.PlayVisualSequence(anim.TargetRenderer,attack,false,true,true))
                        for(int j=0;j<attack.Frames.Count;j++)attackLengths[i]+=attack.GetFrameBeats(j);
                }
                float run=Mathf.Max(0,age-StopSeconds(i)/secondsPerBeat);
                float windup=Mathf.Clamp01(1+age/.42f);
                float landing=Mathf.Clamp01(run/.55f);
                float phase=age<0?.42f*windup:.42f+.39f*landing+.035f*Mathf.Clamp(run-.55f,0,4);
                if(anim && attackLengths[i]>0)anim.SampleVisualSequenceBeats(attackLengths[i]*phase);
                if(landing>=1)continue;
                var pos=age<0?Vector3.Lerp(start,hit,windup):
                    Vector3.Lerp(hit,home,1-(1-landing)*(1-landing));
                actor.ActorRoot.position+=view.ViewportToWorldPoint(pos)-body;
                var tint=Hue(Kind(actor));
                float h=ScreenHeight;
                var point=ScreenPoint(pos.x,pos.y);
                var tail=age<0?ScreenPoint(start.x,start.y):ScreenPoint(hit.x,hit.y);
                var d=tail-point;
                float length=Mathf.Min(h*.31f,d.magnitude);
                float rot=Mathf.Atan2(Vector3.Dot(d,pixels.Y),Vector3.Dot(d,pixels.X))*Mathf.Rad2Deg;
                pixels.Stamp(pixels.halo,point,h*.28f,h*.28f,Fade(tint,.55f*(1-landing)),-2);
                for(int j=0;j<3;j++)
                {
                    float len=length*(1-.19f*j);
                    var center=point+d.normalized*(len*.5f)+pixels.X*((j-1)*h*.017f);
                    pixels.Stamp(pixels.chip,center,len,h*(j==1?.016f:.006f),Fade(j==1?Color.white:tint,.72f*(1-landing)),1,rot);
                }
            }
        }

        void DrawUnited(double beat)
        {
            float t=(float)((beat-chargeEnd)/unit);
            double target=UnitedTarget;
            double ms=fight.BeatClock.ChartBeatMilliseconds;
            double error=(beat-target)*ms+fight.BossRhythmJudge.JudgementOffsetMs;
            // The guard unlocks the dives. The final prompt requires a fresh press.
            if(bonusGrade==0 && Math.Abs(error)<=unitedWindowMs && fight.TeamCounterPressed &&
                fight.GetComponent<FightPauseController>()?.ConsumedMenuInputThisFrame!=true)
            {
                UnitedErrorMs=error;
                bonusGrade=Math.Abs(error)<=unitedPerfectMs?3:2;
            }

            var focus=landingFocus;
            if(bonusGrade==0 && error>unitedWindowMs)
            {
                unitedMiss=true;
                return;
            }
            if(beat<target || bonusGrade==0)
            {
                if(rig)
                {
                    float zoom=Mathf.SmoothStep(0,1,t*.21f);
                    rig.SetFeverFocus(focus,.32f*zoom,.23f*zoom);
                    rig.SetGemFinaleShake(Vector2.zero);
                }
                float age=(float)((beat-strikeAt)/unit);
                if(CounterHits>0 && age>=0 && age<1)
                {
                    float secondsOld=age*(float)(ms*unit*.001);
                    int lane=CounterHits-1;
                    float stop=StopSeconds(lane);
                    DrawStrike(.12f+Mathf.Max(0,secondsOld-stop)*4.7f);
                    if(rig)rig.SetGemFinaleShake(new Vector2(Mathf.Sin(secondsOld*116),Mathf.Cos(secondsOld*94))*
                        ((.067f+.024f*lane)*Mathf.Clamp01(1-secondsOld/(stop+.08f))));
                }
                for(int i=0;i<CounterHits;i++)
                {
                    float glow=.67f+.2f*Mathf.Cos(t*5+i);
                    var p=Center+pixels.X*((i-1)*.24f);
                    pixels.Stamp(pixels.slash,p,2.1f,.14f,Fade(Gold,glow),41,90+(i-1)*42);
                }
                if(t<.55f)DrawBreak(t);
                if(t>=4)DrawConvergence(Mathf.Min(2,(float)(2*(beat-chargeEnd-4*unit)/(target-chargeEnd-4*unit))));
                return;
            }
            if(!unitedHit)
            {
                unitedHit=true;
                Empower(beat);
                Prompt(false);
                if(bossFlash)bossFlash.CounterHit(counterFlash,counterFlashSeconds,Vector3.zero);
                fight.AudioPlayer.Play("event:/SoundEffects/InCombat/Ranger_FeverBlast_M02",.86f,Center);
            }
            float seconds=(float)((beat-impactBeat)*ms*.001);
            bool perfect=finishGrade==3;
            float power=perfect?1.48f:finishGrade==2?1.22f:1;
            float ageSec=Mathf.Max(0,seconds-(perfect?.1f:0));
            if(rig)
            {
                float pull=1-Mathf.SmoothStep(0,1,ageSec/.36f);
                rig.SetFeverFocus(focus,.36f*pull,.205f*power*pull);
                rig.SetGemFinaleShake(new Vector2(Mathf.Sin(ageSec*121),Mathf.Sin(ageSec*96))*
                    (.14f*power*Mathf.Clamp01(1-ageSec/.24f)));
            }
            if(perfect && seconds<.1f){DrawImpactFrame();return;}
            float a=Mathf.Clamp01(1-ageSec/.38f);
            for(int i=0;i<3;i++)
            {
                var c=Hue(Kind(heroes[i]));
                var origin=view.WorldToViewportPoint(GuardTarget(i));
                var end=view.WorldToViewportPoint(Center);
                var from=ScreenPoint(origin.x,origin.y+.085f);
                var d=ScreenPoint(end.x,end.y)-from;
                float angle=Mathf.Atan2(Vector3.Dot(d,pixels.Y),Vector3.Dot(d,pixels.X))*Mathf.Rad2Deg;
                pixels.Stamp(pixels.chip,from+d*.5f,d.magnitude,.31f*a,c,44,angle);
                pixels.Stamp(pixels.chip,from+d*.5f,d.magnitude,.115f*a,Color.white,45,angle);
            }
            pixels.Burst(Center,ageSec/.6f,Gold,6*power);
            pixels.Stamp(pixels.chip,ScreenPoint(.5f,.5f),ScreenHeight*view.aspect*1.2f,ScreenHeight*1.2f,
                Fade(Color.white,.48f*Mathf.Clamp01(1-ageSec/.11f)),55);
            float size=(2+ageSec*22)*power;
            pixels.Stamp(pixels.ring,Center,size,size,Fade(Gold,a),47);
            pixels.Stamp(pixels.star,Center,12*power*a,6*a,Color.white,48);
        }
        void Empower(double beat)
        {
            finishGrade=bonusGrade;
            impactBeat=beat;
            fight.AudioPlayer.Play(ParrySound,.95f,Center,false,1.13f);
            if(padInput || joyInput)resistanceMotor.Pulse(finishGrade==3?1:.82f,.16f);
        }
        Vector3 ScreenPoint(float x,float y)=>view.ViewportToWorldPoint(new Vector3(x,y,10));
        float ScreenHeight => Vector3.Distance(ScreenPoint(0,1),ScreenPoint(0,0));
        void DrawBreak(float t)
        {
            float h=ScreenHeight;
            float u=t/.55f;
            for(int j=0;j<24;j++)
            {
                int side=j%2==0?1:-1;
                var p=ScreenPoint(.5f+side*(.015f*(j%12)+u*.38f),.31f+.08f*(j%5)+.17f*u);
                pixels.Stamp(pixels.chip,p,h*.054f,h*.012f,Fade(j%3==0?Lilac:Violet,1-u),35,side*(34+j*31*u));
            }
        }
        void DrawConvergence(float t)
        {
            float h=ScreenHeight;
            var key=ScreenPoint(.5f,.62f);
            float fade=Mathf.Clamp01(t*6);
            pixels.Stamp(pixels.chip,ScreenPoint(.5f,.5f),h*view.aspect*1.1f,h*1.1f,
                Fade(Color.black,.32f*fade+.25f*Mathf.Clamp01((t-1.75f)*4)),-20);
            for(int i=0;i<3;i++)
            {
                var c=Hue(Kind(heroes[i]));
                var source=view.WorldToViewportPoint(GuardTarget(i));
                var from=ScreenPoint(source.x,source.y);
                pixels.Stamp(pixels.halo,from,h*.29f,h*.29f,Fade(c,.6f),-1);
                for(int j=0;j<10;j++)
                {
                    float u=t*.74f-i*.06f-j*.048f;
                    if(u<0 || u>1)continue;
                    var p=Vector3.Lerp(from,key,u)+pixels.X*((i-1)*h*.035f*Mathf.Sin(u*Mathf.PI));
                    float w=h*(.019f-.0014f*j);
                    pixels.Stamp(pixels.chip,p,w,w,j==0?Color.white:c,49,45);
                }
            }
            var prompt=Prompt(false);
            if(prompt==promptA || prompt==promptHeldA)prompt=pixels.holdA;
            float s=h*.148f*fade;
            float diameter=h*Mathf.Lerp(.326f,.192f,t*.5f);
            pixels.Stamp(pixels.halo,key,s*2.5f,s*2.5f,Fade(Gold,.82f),50);
            pixels.Stamp(pixels.ring,key,diameter,diameter,Fade(bonusGrade>0?Color.white:Gold,fade),51);
            pixels.Stamp(pixels.ring,key,h*.192f,h*.192f,Fade(Color.white,.7f*fade),52);
            pixels.Stamp(prompt,key,s,s,bonusGrade>0?Color.white:new Color32(255,209,85,255),53);
        }
        void DrawImpactFrame()
        {
            float h=ScreenHeight;
            pixels.Blackout(ScreenPoint(.5f,.5f),h*view.aspect*1.2f,h*1.2f,30060);
            var king=boss.CombatAnimator.TargetRenderer;
            pixels.Mask(king,Vector3.zero,Color.white,30063);
            var v=view.WorldToViewportPoint(Center);
            for(int side=-1;side<=1;side+=2)
            {
                var p=ScreenPoint(v.x,v.y)+(pixels.X*side*.315f-pixels.Y*.12f)*h;
                pixels.Stamp(pixels.slash,p,h*.38f,h*.045f,Gold,30064,-side*23);
                pixels.Stamp(pixels.star,p,h*.085f,h*.085f,Color.white,30065);
            }
            for(int i=0;i<3;i++)
            {
                var r=heroes[i].CombatAnimator.TargetRenderer;
                var tint=Hue(Kind(heroes[i]));
                for(int side=-1;side<=1;side+=2)
                {
                    pixels.Mask(r,pixels.X*(side*.036f),tint,30062);
                    pixels.Mask(r,pixels.Y*(side*.036f),tint,30062);
                }
                pixels.Mask(r,Vector3.zero,Color.black,30063);
            }
            for(int i=0;i<24;i++)
            {
                float theta=i*15*Mathf.Deg2Rad;
                var dir=pixels.X*Mathf.Cos(theta)+pixels.Y*Mathf.Sin(theta);
                pixels.Stamp(pixels.chip,ScreenPoint(v.x,v.y)+dir*h*.36f,h*(.27f+.055f*(i%4)),h*.005f,
                    i%3==0?Gold:Color.white,30061,i*15);
            }
        }
    }
}
