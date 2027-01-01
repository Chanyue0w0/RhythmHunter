using System;
using UnityEngine;
using UnityEngine.InputSystem;
using static RhythmHunter.FightDemo.FightBossFinalePixels;

namespace RhythmHunter.FightDemo
{
    public sealed partial class FightBossRhythmBattle
    {
        [Header("Boss throws 繚 occasional normal goblin")]
        [SerializeField, Range(0,1)] float throwChance=.065f;
        [SerializeField, Min(0)] int maxThrows=2;
        [SerializeField, Range(0,1)] float throwStartFraction=.5f;
        bool deadFacingLeft;
        [SerializeField] Sprite[] throwFrames, shatterFrames;
        [Header("Final charge 繚 keyboard R / controller A")]
        [SerializeField] Sprite promptA, promptHeldA, keyboardPrompt, padPrompt, switchPrompt, joystickPrompt;
        [SerializeField, Range(.5f,2)] float finishScale=1;
        [SerializeField,Range(0,1)] float resistanceVolume=.95f;
        [SerializeField,Range(0,1)] float resistanceRumble=.58f;
        internal const string ParrySound="event:/SoundEffects/InCombat/Paladin_NormalParry";
        FightGamepadRumble resistanceMotor;
        float lastImpact;
        public int ChargeSounds {get; private set;}
        public int StrikeSounds {get; private set;}
        [Header("Finale timing and ordinary guard feedback")]
        [SerializeField,Range(0,1)] float guardFeedback=.45f;
        [SerializeField,Range(1,3)] float victoryDurationScale=2;
        readonly double[] guardAt={double.NegativeInfinity,double.NegativeInfinity,double.NegativeInfinity};
        bool guardShake;
        double unit => 1d/fight.BeatClock.MusicBeatsPerChartBeat;
        const int ResistBeats=3;
        const int FinalGuardBeat=ResistBeats-1;
        // chargeTicks stores the last accepted half-beat slot plus one, even across gaps.
        bool FinalGuardHit => chargeTicks>FinalGuardBeat*2;
        double chargeEnd => counterStart+ResistBeats*unit;
        // Head and tail share the chart's four stops, measured in music beats.
        internal Vector4 ChargeRibbon
        {
            get
            {
                double elapsed=(CurrentBeat-counterStart)/unit;
                if(!CounterApproaching || elapsed>=ResistBeats)return Vector4.zero;
                return new Vector4(GuideProgress(-elapsed,slideBeats),
                    GuideProgress(ResistBeats-elapsed,slideBeats),HoldingCounter?1:0,1);
            }
        }
        internal float GoldSweep => !CounterActive || !FinalGuardHit ? 0 : Mathf.Clamp01((float)((CurrentBeat-chargeEnd)/unit)*1.9f);
        public int ChargePulses {get;private set;}
        public int FinishGrade => finishGrade;
        public int GoblinCounters {get;private set;}
        int finishGrade,chargeTicks,settledGuardBeats;
        bool resistanceStarted;
        double killedAt, strikeAt;
        Vector3 deadAt, impact, strikeFrom;
        int strikeKind;
        Sprite[] hammer;
        Art2.Art2CameraController rig;
        bool padInput,joyInput;
        internal static bool Nintendo(Gamepad p)=>p!=null && (p.layout.Contains("Switch")||p.layout.Contains("JoyCon")||p.description.manufacturer=="Nintendo");
        static bool PadHeld(Gamepad p)=>p!=null && (Nintendo(p)?p.buttonEast:p.buttonSouth).isPressed;
        bool ChargeHeld => fight.FinaleHeld || HubInput.Press(0,true);
        Sprite Prompt(bool held)
        {
            var pad=Gamepad.current;
            if(Keyboard.current?.anyKey.wasPressedThisFrame==true)padInput=joyInput=false;
            if(pad!=null && (PadHeld(pad)||pad.buttonWest.isPressed||pad.buttonNorth.isPressed||pad.buttonEast.isPressed))
            {padInput=true;joyInput=false;}
            if(HubInput.Press(0,true)){joyInput=true;padInput=false;}
            if(!padInput && !joyInput)return keyboardPrompt?keyboardPrompt:pixels.keyR;
            var art=joyInput?joystickPrompt:(Nintendo(pad)?switchPrompt:padPrompt);
            return art?art:held&&promptHeldA?promptHeldA:promptA;
        }
        void ResetFinishing()
        {
            rig=view?view.GetComponent<Art2.Art2CameraController>():null;
            killedAt=strikeAt=double.NegativeInfinity;
            resistanceMotor=fight.GetComponent<FightGamepadRumble>() ?? fight.gameObject.AddComponent<FightGamepadRumble>();
            Array.Fill(guardAt,double.NegativeInfinity);
            guardShake=false;
            bonusGrade=0; unitedHit=false; UnitedErrorMs=double.NaN;
            heldThisFrame=false;
            lastImpact=float.NegativeInfinity;
            ChargeSounds=StrikeSounds=0;
            TeamParries=TeamParryMisses=TeamStrikes=0;
            teamAt=double.NegativeInfinity;
            ResetDivers();
            settledGuardBeats=chargeTicks=ChargePulses=finishGrade=GoblinCounters=0;
            resistanceStarted=false;
            padInput=Gamepad.current!=null && Gamepad.current.lastUpdateTime>(Keyboard.current?.lastUpdateTime??0);
            joyInput=false;
        }
        void ResetCamera()
        {
            if((guardShake || teamShake) && rig)rig.SetGemFinaleShake(Vector2.zero);
            teamShake=false;
            if((guardShake || resistanceStarted) && resistanceMotor)resistanceMotor.Stop();
            guardShake=false;
            if(!rig||!resistanceStarted)return;
            rig.SetGemFinaleShake(Vector2.zero);
            rig.SetFeverFocus(Vector3.zero,0,0);
        }
        void SelectThrows()
        {
            if(throwFrames==null||throwFrames.Length<2||shatterFrames==null||shatterFrames.Length<2)return;
            double end=hasCounters?counterStart:notes.Count>0?notes[notes.Count-1].beat:0;
            double firstLaunch=end*throwStartFraction;
            double previous=-100;
            int count=0;
            var rng=new System.Random();
            foreach(var n in notes)
            {
                if(count>=maxThrows)break;
                if(n.source.counter||n.source.teamCounter||n.rapid||LaunchBeat(n)<firstLaunch||n.beat-previous<10||n.beat>=counterStart-4*unit)continue;
                if(rng.NextDouble()>=throwChance)continue;
                n.goblin=true;previous=n.beat;count++;
            }
        }
        void DrawGoblin(Note n,Vector3 p,float progress,double beat)
        {
            float phase=(float)((beat-n.beat)/unit);
            float kick=Mathf.Pow(1-Mathf.Repeat(phase,1),4);
            float size=Mathf.Lerp(.72f,1.35f,progress);
            var frame=throwFrames[Mathf.FloorToInt(phase)&1];
            pixels.Stamp(frame,p+pixels.Y*(.17f*kick),size,size*(1+.1f*kick),Color.white,-1,flipX:n.lane==0);
        }
        void PlayCounterPose(int lane)
        {
            var anim=heroes[lane]?.CombatAnimator;
            if(!anim)return;
            if(!anim.Play("Attack_back"))
                anim.Play(FightCharacterCombatAnimator.CombatAnimation.NormalAttack);
        }
        void KillThrow(Note n)
        {
            PlayCounterPose(n.lane);
            deadFacingLeft=n.lane==0;
            killedAt=CurrentBeat;
            deadAt=LanePosition(n.lane,1,out _);
            GoblinCounters++;
            chartLight?.PulseLane(deadAt);
        }
        Vector3 Center => boss.CombatAnimator.TargetRenderer.bounds.center;
        Vector3 LanePosition(int lane,float t,out float width)
        {
            var target=Target(lane);
            var p=Vector3.Lerp(Center,target,t);
            var dir=target-Center;
            width=1;
            if(chartLight)chartLight.TryFitLane(view,target,t,ref p,ref dir,out width,true);
            return p;
        }
        // Only the last music beat arms all three automatic strikes.
        void ResolveFinisher(Note n)
        {
            if(!n.launched){n.launched=true;LaunchedNotes++;}
            n.perfect=!chart.unitedFinish && ChargePulses==ResistBeats*2;
            Resolve(n,FinalGuardHit);
        }
        [Header("Single full-width parry")]
        [SerializeField, Range(120,240)] float teamWindowMs=180;
        public int TeamParries {get;private set;}
        public int TeamParryMisses {get;private set;}
        public int TeamStrikes {get;private set;}
        double teamAt;

        bool teamShake;

        void AdvanceTeamCounter(Note n,double beat)
        {
            if(!n.launched){n.launched=true;LaunchedNotes++;}
            var judge=fight.BossRhythmJudge;
            double ms=fight.BeatClock.ChartBeatMilliseconds;
            double error=(beat-n.beat)*ms;
            double window=Math.Max(teamWindowMs,judge.PerfectWindowMs);
            if(!n.accepted && fight.TeamCounterPressed && Math.Abs(error+judge.JudgementOffsetMs)<=window &&
                fight.GetComponent<FightPauseController>()?.ConsumedMenuInputThisFrame!=true)
                n.accepted=true;

            if(n.accepted && beat>=n.beat)
            {
                n.resolved=true;
                Hits++;
                TeamParries++;
                fight.HealBossTeamParry();
                LastJudgement="TEAM COUNTER";
                teamAt=beat;
                for(int i=0;i<3;i++)
                {
                    PlayCounterPose(i);
                    TeamStrikes++;
                    fight.AudioPlayer.Play("event:/SoundEffects/InCombat/"+sounds[Kind(heroes[i])],.42f,Center);
                    chartLight?.PulseLane(Target(i),.65f);
                }
                var away=Vector3.ProjectOnPlane(Center-Target(1),Vector3.up).normalized;
                if(bossFlash)bossFlash.CounterHit(counterFlash*.72f,counterFlashSeconds,away*counterRecoil*.65f);
                if(padInput||joyInput)resistanceMotor?.Pulse(.32f,.055f);
                NoteResolved?.Invoke(n.lane,true,n.beat);
                return;
            }
            if(error>window+Math.Max(0,-judge.JudgementOffsetMs))
            {
                n.resolved=true;
                TeamParryMisses++;
                LastJudgement="";
                NoteResolved?.Invoke(n.lane,false,n.beat);
                return;
            }

            float t=GuideProgress(n.beat-beat,slideBeats);
            var l=LanePosition(0,t,out float lw);
            var r=LanePosition(2,t,out float rw);
            float width=Mathf.Abs(Vector3.Dot(r-l,pixels.X))+(lw+rw)*.48f;
            float height=width*.155f;
            var p=LanePosition(1,t,out _)+pixels.Y*(height*.23f);
            pixels.Stamp(pixels.goldWave,p,width,height,Color.white,8);
            float key=.68f+.38f*t+(n.accepted?.16f:0);
            var button=p+pixels.Y*(.34f+height*.34f);
            pixels.Stamp(pixels.halo,button,key*1.65f,key*1.65f,Fade(Gold,.8f),14);
            pixels.Stamp(Prompt(n.accepted),button,key,key,n.accepted?Gold:Color.white,15);
        }

        // Craft effects are cleared in phase two. Use the existing chart sprite pool instead.
        void DrawTeamHeal(Vector3 torso,float t)
        {
            float a=Mathf.Clamp01((1-t)*2.2f);
            pixels.Stamp(pixels.halo,torso,2.6f,2.6f,Fade(Green,a*.62f),23);
            pixels.Stamp(pixels.ring,torso+pixels.Y*(t*.65f-.58f),1.65f+t*.42f,.46f,Fade(Green,a*.86f),24);
            for(int i=-1;i<=1;i++)
            {
                float size=i==0?.42f:.26f;
                var p=torso+pixels.X*(i*.72f)+pixels.Y*(1.14f*t+(i==0?.69f:i<0?.08f:-.22f));
                for(int pass=0;pass<2;pass++)
                {
                    float extra=pass==0?.075f:0;
                    var tint=Fade(pass==0?Ink:Green,a);
                    pixels.Stamp(pixels.chip,p,size+extra,size*.34f+extra,tint,32+pass);
                    pixels.Stamp(pixels.chip,p,size*.34f+extra,size+extra,tint,32+pass);
                }
            }
        }
        void AdvanceTeamStrikes(double beat)
        {
            double age=(beat-teamAt)/unit;
            if(teamShake && rig)rig.SetGemFinaleShake(Vector2.zero);
            teamShake=false;
            if(age<0 || age>=1.2)return;
            for(int lane=0;lane<3;lane++)DrawTeamHeal(GuardTarget(lane),(float)age/1.2f);
            if(age>=.72)return;
            float t=(float)age/.72f;
            for(int lane=0;lane<3;lane++)
            {
                SelectStrike(lane);
                impact+=pixels.X*((lane-1)*.58f);
                pixels.Stamp(pixels.star,strikeFrom,1.2f*(1-t),1.2f*(1-t),Fade(Gold,1-t),25);
                DrawStrike(t*1.65f,true);
            }
            if(rig)
            {
                teamShake=true;
                rig.SetGemFinaleShake(new Vector2(Mathf.Sin(t*33),Mathf.Cos(t*27))*.074f*Mathf.Clamp01(1-4*t));
            }
        }

        void GuardImpact(int lane)
        {
            if(guardFeedback<=0)return;
            guardAt[lane]=CurrentBeat;
            chartLight?.PulseLane(Target(lane),guardFeedback);
            if(Gamepad.current!=null && Gamepad.current.lastUpdateTime>(Keyboard.current?.lastUpdateTime??0))
                resistanceMotor?.Pulse(resistanceRumble*guardFeedback,.048f);
        }
        void DrawGuardImpacts(double beat)
        {
            float strongest=0;
            for(int i=0;i<3;i++)
            {
                float age=(float)((beat-guardAt[i])/unit);
                if(age<0 || age>=.27f)continue;
                float fade=1-age/.27f;
                var p=GuardTarget(i)+pixels.Y*.38f;
                float diameter=1.9f-.9f*fade;
                pixels.Stamp(pixels.ring,p,diameter,diameter*.78f,Fade(Ice,guardFeedback*fade*1.6f),8);
                pixels.Stamp(pixels.star,p,1.15f*fade,.87f*fade,Fade(Color.white,guardFeedback*fade*2),9);
                strongest=Mathf.Max(strongest,fade);
            }
            if(rig && (strongest>0 || guardShake))
                rig.SetGemFinaleShake(Vector2.up*(.1f*guardFeedback*strongest*strongest*Mathf.Cos((1-strongest)*10)));
            guardShake=strongest>0;
        }
        // Settle before reading the new slot so late input cannot cover a previous beat.
        void SettleResistance(double beat)
        {
            if(!hasCounters || !chart.unitedFinish)return;
            while(settledGuardBeats<ResistBeats && beat>=counterStart+(settledGuardBeats+1)*unit)
            {
                int index=settledGuardBeats++;
                if(chargeTicks>index*2)continue;
                long global=(long)Math.Round(originBeat+counterStart/unit+index);
                fight.ApplyPartyDamage(1,global);
                if(fight.DefeatSlowMotionActive || fight.BattleEnded)return;
            }
        }
        void DrawFinale(double beat)
        {
            float death=(float)((beat-killedAt)/unit);
            if(death>=0&&death<.72f)
            {
                float t=death/.72f;
                pixels.Stamp(shatterFrames[t<.4f?0:1],deadAt+pixels.Y*(.92f*Mathf.Sin(t*Mathf.PI)),1.35f,1.45f,Fade(Color.white,1-t*t),12,deadFacingLeft?-24*t:24*t,deadFacingLeft);
                pixels.Burst(deadAt,t,Green,1.55f);
            }
            if(!CounterApproaching)return;
            float elapsed=(float)((beat-counterStart)/unit);
            float pulse=Mathf.Pow(1-Mathf.Repeat(elapsed,1),4);
            var x=pixels.X;var y=pixels.Y;
            if(elapsed<ResistBeats)
            {
                bool held=heldThisFrame=ChargeHeld;
                if(!resistanceStarted)
                {
                    resistanceStarted=true;
                    boss.CombatAnimator.Play(chopAnimations[1]);
                }
                // Six distinct half-beat slots. Never replay a missed slot on resume.
                int slot=Mathf.FloorToInt(elapsed*2);
                if(held && slot>=chargeTicks && slot<ResistBeats*2)
                {
                    chargeTicks=slot+1;
                    lastImpact=elapsed;
                    ChargePulses++;
                    bool strong=slot%2==0;
                    if(fight.AudioPlayer.Play(ParrySound,resistanceVolume*(strong?1:.84f),GuardTarget(1),false,
                        (strong?1f:1.09f)+slot*.018f))ChargeSounds++;
                    else if(fight.AudioPlayer.PlayBeatSound(fight.BossHitSoundPath,fight.BossHitSoundVolume,0,false,0))
                        ChargeSounds++;
                    if(PadHeld(Gamepad.current))resistanceMotor.Pulse(resistanceRumble*(strong?1:.8f),.075f);
                    foreach(var hero in heroes)hero?.CombatAnimator?.Play("Defence_back");
                }
                bool finalBeat=elapsed>=FinalGuardBeat;
                Color accent=finalBeat?Gold:Lilac;
                float hitAge=elapsed-lastImpact;
                float hit=1-Mathf.Clamp01(hitAge/.32f);
                float t=GuideProgress(-elapsed,slideBeats);
                var l=LanePosition(0,t,out float lw);
                var m=LanePosition(1,t,out _);
                var r=LanePosition(2,t,out float rw);
                float width=Mathf.Abs(Vector3.Dot(r-l,x))+(lw+rw)*.48f;
                float height=width*.115f;
                pixels.Stamp(pixels.halo,Center,4+1.2f*pulse,3.4f,Fade(Violet,.55f+.27f*pulse),1);
                m+=y*(height*.23f); // The low centre sits on the guard line.
                // The gold cap follows the ribbon tail, independently of the final beat input window.
                float tailT=ChargeRibbon.y;
                if(tailT>0)
                {
                    var left=LanePosition(0,tailT,out float leftWidth);
                    var right=LanePosition(2,tailT,out float rightWidth);
                    float span=Mathf.Abs(Vector3.Dot(right-left,x))+(leftWidth+rightWidth)*.48f;
                    float h=span*.115f;
                    var tail=LanePosition(1,tailT,out _)+y*(h*.23f);
                    pixels.Stamp(pixels.goldWave,tail,span,h,Color.white,4);
                }
                pixels.Stamp(pixels.wave,m,width,height,Color.white,-2);
                pixels.Stamp(pixels.wave,m+y*(.19f+.1f*pulse),width*.97f,height,Fade(Violet,.32f),-3);
                for(int i=0;i<22;i++)
                {
                    float u=Mathf.Repeat(i*.618f+elapsed*1.35f,1);
                    float side=(i%2==0?1:-1)*(i/2+.4f)/22;
                    pixels.Stamp(pixels.chip,m+x*width*side+y*(height*(-.09f+side*side*1.24f)+u*.67f),.075f,.23f*(1-u),Fade(i%3==0?Lilac:Violet,1-u),3);
                }
                if(hit>0)
                {
                    pixels.Stamp(pixels.wave,m+y*((1-hit)*.29f),width,height,Fade(accent,hit*.9f),3);
                    for(int i=0;i<3;i++)
                    {
                        var point=GuardTarget(i)+y*.52f;
                        pixels.Stamp(pixels.star,point,.96f*hit,.96f*hit,Fade(Color.white,hit),9);
                        pixels.Stamp(pixels.ring,point,2.15f-hit,1.4f-hit*.7f,Fade(accent,hit),8);
                    }
                }
                float key=1.08f+.12f*pulse+.32f*hit;
                // Keep the prompt above the mage and leave the timing line visible.
                var button=m+y*(height*.26f+Mathf.Lerp(.32f,1.98f,t));
                var prompt=Prompt(held);
                if(prompt==promptA || prompt==promptHeldA)prompt=pixels.holdA;
                pixels.Stamp(pixels.halo,button,key*1.9f,key*1.9f,Fade(finalBeat?Gold:Violet,held?.96f:.65f),15);
                pixels.Stamp(prompt,button,key,key,finalBeat?new Color32(255,205,76,255):new Color32(227,219,255,255),16);
                for(int i=0;i<2;i++)
                    pixels.Stamp(pixels.chevron,button-y*(key*.5f+.13f+i*.18f+.055f*(1-pulse)),
                        .36f,.22f,accent,17);
                if(rig && elapsed>=0)rig.SetGemFinaleShake(hit>0 ? new Vector2(Mathf.Sin(hitAge*51),Mathf.Cos(hitAge*43))*(.1f*hit*hit) : Vector2.zero);
            }
            else
            {
                if(chart.unitedFinish && FinalGuardHit)return;
                if(rig)rig.SetGemFinaleShake(Vector2.zero);
            }
            for(int i=0;i<3;i++)
            {
                float left=ResistBeats+i-elapsed;
                if(left<0 || (elapsed>=ResistBeats && !FinalGuardHit))continue;
                float power=.12f+.17f*Mathf.Clamp01(elapsed/ResistBeats)+ChargePulses*(.256f/ResistBeats)+.12f*pulse;
                var c=elapsed>=FinalGuardBeat?Gold:Lilac;
                var p=GuardTarget(i);
                pixels.Stamp(pixels.halo,p,3.1f,3.1f,Fade(c,power*.82f),1);
                pixels.Stamp(pixels.ring,p-y*.63f,1.25f+.2f*pulse,.35f,Fade(c,power),2);
                for(int j=0;j<8;j++)
                {
                    float u=Mathf.Repeat(elapsed*.87f+j*.382f,1);
                    pixels.Stamp(pixels.chip,p+x*((j%2==0?1:-1)*(.4f+.07f*(j%4)))+y*(1.85f*u-.75f),.067f,.14f,Fade(c,power*(1-u)),2);
                }
            }
            float age=(float)((beat-strikeAt)/unit);
            if(age>=0 && age<.95f)DrawStrike(age*2);
        }
        static readonly string[] sounds = {"Warrior_SlashHit","Mage_Guard_M11","Ranger_Fire_S03","Dwarf_HolyHammer_SH03","Alchemist_Potion_PU01","Monk_Break"};
        void Strike(Note n)
        {
            if(!chart.unitedFinish)PlayCounterPose(n.lane);
            strikeAt=n.beat;
            SelectStrike(n.lane);
            if(!chart.unitedFinish && n==notes[notes.Count-1])finishGrade=n.perfect?2:1;
            if(fight.AudioPlayer.Play("event:/SoundEffects/InCombat/"+sounds[strikeKind],1,impact))StrikeSounds++;
        }
        void SelectStrike(int lane)
        {
            strikeKind=Kind(heroes[lane]);
            strikeFrom=GuardTarget(lane);
            impact=Center;
            hammer=heroes[lane]?.CharacterDefinition?.ExpansionEffects;
        }
        void DrawStrike(float age,bool team=false)
        {
            float t=Mathf.Clamp01(age/1.65f),a=1-t,s=finishScale*(team?.48f:.88f+(.096f/ResistBeats)*ChargePulses);
            var p=impact;var x=pixels.X;var y=pixels.Y;
            var color=Hue(strikeKind);
            pixels.Stamp(pixels.star,strikeFrom,a*1.7f,a*1.7f,Fade(color,a),25);
            switch(strikeKind)
            {
                case 0:
                    for(int i=0;i<3;i++)
                        pixels.Stamp(pixels.slash,p+y*(i-1)*t*.7f,6*s,(i==1?.42f:.87f)*a,Fade(i==1?Color.white:color,a),37+i,43);
                    break;
                case 1:
                    for(int i=0;i<12;i++)
                    {
                        float vx=(i-5.5f)/5.5f;
                        float h=(2.4f-.14f*(i%4))*Mathf.Sin(t*Mathf.PI);
                        pixels.Stamp(pixels.smoke,p+(x*vx*(.4f+t*2.8f)+y*(h-1.25f*t))*s,.45f*a,.85f*a,Fade(i%3==0?Color.white:Ice,a),37,-vx*48);
                    }
                    pixels.Stamp(pixels.ring,p-y*.6f,(1+5*t)*s,1.5f*t,Fade(Ice,a),36);
                    break;
                case 2:
                    float d=(1.6f+3*t)*s;
                    pixels.Stamp(pixels.ring,p,d,d,Fade(Green,a),36);
                    for(int i=0;i<4;i++)
                    {
                        Vector3 axis=i<2?x:y;
                        pixels.Stamp(pixels.chip,p+axis*d*(i%2==0?.5f:-.5f),.76f,.09f,Fade(Green,a),37,i<2?0:90);
                    }
                    pixels.Stamp(pixels.slash,p,6*s,a*.19f,Fade(Color.white,a),39,12);
                    break;
                case 3:
                    if(hammer!=null&&hammer.Length>0)
                    {
                        var frame=hammer[Mathf.Min(hammer.Length-1,(int)(t*hammer.Length))];
                        pixels.Stamp(frame,p+y*(Mathf.Max(0,1-age*7)*2.3f+.8f),4.25f*s,3.2f*s,Fade(Color.white,1-t*t),38);
                    }
                    pixels.Stamp(pixels.ring,p-y*.92f,6*s*t,1.7f*t,Fade(Gold,a),37);
                    break;
                case 4:
                    for(int i=0;i<3;i++)
                    {
                        float u=(age-.24f*i-.18f)/1.05f;
                        var pos=p+(x*(i-1)*1.24f+y*(i==1?.67f:-.21f))*s;
                        var tint=i==0?Green:i==1?color:Gold;
                        if(u<0)
                        {
                            pixels.Stamp(pixels.bottle,pos,.92f,1.11f,Ink,37,20*(1-i));
                            pixels.Stamp(pixels.bottle,pos,.76f,.93f,tint,38,20*(1-i));
                        }
                        else if(u<1)
                        {
                            pixels.Stamp(pixels.smoke,pos,(.5f+u*2)*s,(.5f+u*2)*s,Fade(tint,.72f*(1-u)),31);
                            pixels.Burst(pos,u,tint,2.55f*s);
                        }
                    }
                    break;
                case 5:
                    float w=(1.2f+Mathf.Min(1,t*6)*1.5f)*s;
                    pixels.Stamp(pixels.fist,p,w+.22f,w+.22f,Fade(Red,a),37,-14);
                    pixels.Stamp(pixels.fist,p,w,w,Fade(Color.white,a),38,-14);
                    pixels.Stamp(pixels.ring,p,w+3*t,w+3*t,Fade(Red,a),36);
                    break;
            }
            if(strikeKind!=4)pixels.Burst(p,t,color,3.7f*s);
            if(team || chart.unitedFinish)return;
            float weight=Mathf.Clamp01(1-age*2.5f);
            if(rig)
            {
                rig.SetGemFinaleShake(new Vector2(Mathf.Sin(age*66),Mathf.Cos(age*48))*.105f*weight);
                if(finishGrade>=2)
                {
                    float zoom=Mathf.SmoothStep(0,1,age*3);
                    rig.SetFeverFocus(p,.28f*zoom,.15f*zoom);
                }
            }
        }
        const float BlastStep=.16f;
        int smallBlasts;
        bool deathStarted;
        Vector3 escapeStart, escapeDelta;
        const float EscapeDuration=.42f;
        bool Escaping => hasCounters && finishGrade==0;
        float BlastLead => hasCounters && finishGrade>0 ? 3*BlastStep : 0;

        void BeginVictory()
        {
            smallBlasts=0;
            deathStarted=false;
            if(hasCounters)impact=Center;
            if(Escaping)
            {
                escapeStart=boss.ActorRoot.position;
                float depth=view.WorldToViewportPoint(escapeStart).z;
                escapeDelta=view.transform.up*Mathf.Max(14f,
                    Vector3.Distance(view.ViewportToWorldPoint(new Vector3(.5f,1,depth)),
                        view.ViewportToWorldPoint(new Vector3(.5f,0,depth)))*1.25f);
                transition.BeginEscape(boss);
            }
            else if(!hasCounters)StartOriginalDeath();
        }
        void DrawVictory()
        {
            if(!hasCounters)return;
            pixels.Begin();
            if(Escaping)
            {
                float rise=Mathf.Clamp01(outroElapsed/EscapeDuration);
                if(boss && boss.ActorRoot)
                    boss.ActorRoot.position=escapeStart+escapeDelta*(rise*(1.5f-.5f*rise));
                pixels.End();
                return;
            }
            const string blast="event:/SoundEffects/InCombat/Ranger_FeverBlast_M02";
            // Death can overlap the musical tail. Its local clock pauses with combat.
            for(int i=0;i<3;i++)
            {
                float age=(outroElapsed-i*BlastStep)/.31f;
                if(age<0 || age>=1)continue;
                var point=impact+pixels.X*(i==0?-.94f:i==1?.88f:-.25f)+pixels.Y*(i==0?.48f:i==1?-.4f:.86f);
                if(i>=smallBlasts)
                {
                    smallBlasts=i+1;
                    fight.AudioPlayer.Play(blast,.38f+i*.07f,point,false,1.42f-i*.12f);
                }
                pixels.Stamp(pixels.smoke,point,1.8f*age,1.8f*age,Fade(Red,1-age),28);
                pixels.Burst(point,age,Gold,2.6f+i*.36f);
            }
            if(outroElapsed<BlastLead){pixels.End();return;}
            if(!deathStarted)
            {
                fight.AudioPlayer.Play(blast,1,impact,false,.85f);
                StartOriginalDeath();
            }
            float t=Mathf.Clamp01((outroElapsed-BlastLead)/Mathf.Min(victoryWaitSeconds,1.05f));
            float size=finishGrade>=2?8.4f:5.6f;
            if(t<1)
            {
                for(int i=0;i<10;i++)
                {
                    float theta=i*2.4f,u=Mathf.Clamp01(t*1.28f-i*.026f);
                    float d=size*(.37f+.16f*Mathf.Sin(theta*4))*Mathf.Sin(u*Mathf.PI);
                    Vector3 p=impact+(pixels.X*Mathf.Cos(theta)+pixels.Y*Mathf.Sin(theta))*size*.28f*Mathf.Sqrt(u);
                    pixels.Stamp(pixels.smoke,p,d,d,Fade(Ink,1-u),26);
                    pixels.Stamp(pixels.smoke,p,d*.87f,d*.87f,Fade(i%2==0?Red:Gold,1-u),27);
                }
                pixels.Burst(impact,t,Gold,size);
                if(finishGrade>=2)pixels.Burst(impact,t*1.8f,Color.white,size*.72f);
            }
            if(rig)
            {
                rig.SetGemFinaleShake(new Vector2(Mathf.Sin(t*83),Mathf.Cos(t*64))*(finishGrade>=2?.18f:.1f)*Mathf.Clamp01(1-3*t));
                float weight=finishGrade>=2?1-Mathf.SmoothStep(0,1,t*1.5f):0;
                rig.SetFeverFocus(impact,.28f*weight,.15f*weight);
            }
            pixels.End();
        }
    }
}
