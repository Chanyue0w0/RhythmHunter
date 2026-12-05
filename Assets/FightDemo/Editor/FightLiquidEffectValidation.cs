using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
namespace RhythmHunter.FightDemo.Editor
{
    [InitializeOnLoad]
    static class FightLiquidEffectValidation
    {
        const string Request="Temp/LiquidEffectPlay.request", Original="LiquidEffectTest.Original";
        const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
        static double deadline, nextAt;
        static int step, impacts;
        static FightLiquidRetaliation effect;
        static FightCombatController fight;
        static FightUnitSlot target;
        static GameObject[] oldShields;
        static readonly float[] sampleAges={.025f,.09f,.22f,.42f,.68f};
        static FightLiquidEffectValidation()
        {
            EditorApplication.update+=Poll;
            EditorApplication.playModeStateChanged+=state=>
            {
                if(state!=PlayModeStateChange.EnteredEditMode || SessionState.GetInt(Original,-1)<0)return;
                var planner=UnityEngine.Object.FindFirstObjectByType<FightLevelPlanner>();
                if(planner)
                {
                    var data=new SerializedObject(planner);
                    data.FindProperty("chapter").objectReferenceValue=AssetDatabase.LoadAssetAtPath<FightChapterDefinition>(SessionState.GetString(Original+".Chapter",""));
                    data.FindProperty("stageIndex").intValue=SessionState.GetInt(Original,0);data.ApplyModifiedPropertiesWithoutUndo();
                }
                SessionState.EraseInt(Original);
            };
        }
        static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
        static void OnImpact(FightUnitSlot unit){if(unit==target)impacts++;}
        static void Poll()
        {
            if(!File.Exists(Request)||EditorApplication.isCompiling||EditorApplication.isUpdating)return;
            try
            {
                if(!EditorApplication.isPlaying)
                {
                    if(deadline!=0){Finish("FAIL: interrupted Play Mode");return;}
                    if(EditorApplication.isPlayingOrWillChangePlaymode)return;
                    var planner=UnityEngine.Object.FindFirstObjectByType<FightLevelPlanner>();
                    Check(planner!=null,"Battle scene required");
                    SessionState.SetInt(Original,planner.StageIndex);
                    SessionState.SetString(Original+".Chapter",AssetDatabase.GetAssetPath(planner.Chapter));
                    var data=new SerializedObject(planner);
                    data.FindProperty("chapter").objectReferenceValue=AssetDatabase.LoadAssetAtPath<FightChapterDefinition>("Assets/FightDemo/Levels/Chapter01.asset");
                    data.FindProperty("stageIndex").intValue=3;data.ApplyModifiedPropertiesWithoutUndo();
                    EditorApplication.isPlaying=true;return;
                }
                if(deadline==0)deadline=EditorApplication.timeSinceStartup+60;
                Application.runInBackground=true;
                Check(EditorApplication.timeSinceStartup<deadline,$"Timeout step {step}; awaiting={fight?.AwaitingBattleStart}, entrance={fight?.BattleEntranceRunning}, wave={fight?.WaveTransitionActive}");
                fight=UnityEngine.Object.FindFirstObjectByType<FightCombatController>();
                if(!fight)return;
                if(fight.AwaitingBattleStart){fight.TryBeginBattle();return;}
                if(fight.BattleEntranceRunning || fight.WaveTransitionActive)return;
                if(step==0)
                {
                    var tutorial=fight.GetComponent<FightTutorialController>();
                    if(!tutorial || tutorial.StepIndex<0)return;
                    var hud=UnityEngine.Object.FindFirstObjectByType<FightPartyResourceHud>(FindObjectsInactive.Include);
                    Check(hud!=null,"Resource HUD missing");
                    hud.Refresh();
                    var icons=hud.GetComponentsInChildren<UnityEngine.UI.Image>(true);
                    Check(icons.Length>0 && icons.All(icon=>icon.rectTransform.sizeDelta==Vector2.one*104),"HP/armor icons must use 104px dimensions");
                    // Keep dialogue from obstructing previews, retain battle suspension via pause.
                    typeof(FightTutorialController).GetField("modal",Flags).GetValue(tutorial).AsGameObject().SetActive(false);
                    var mage=fight.SecondHero.UnitSlot;var receiver=fight.TankSlot;
                    target=fight.FeverEnemies.First(x=>x&&x.CurrentHp>0);
                    fight.MageSlimeAttached+=OnImpact;
                    mage.PlayGuardAt(false,receiver);
                    var tracked=(System.Collections.IList)typeof(FightUnitSlot).GetField("shieldVisuals",Flags).GetValue(receiver);
                    Check(tracked.Count>0,"Shield tracking missing");
                    var old=tracked.Cast<GameObject>().ToArray(); oldShields=old;
                    foreach(var shield in old)foreach(var ps in shield.GetComponentsInChildren<ParticleSystem>())ps.Simulate(.2f,false,true);
                    Check(old.SelectMany(x=>x.GetComponentsInChildren<ParticleSystem>()).Any(ps=>ps.particleCount>0),"Visible shield particles required");
                    var before=UnityEngine.Object.FindObjectsByType<FightLiquidRetaliation>(FindObjectsSortMode.None);
                    typeof(FightCombatController).GetMethod("CastMageRetaliation",Flags).Invoke(fight,new object[]{mage,receiver});
                    effect=UnityEngine.Object.FindObjectsByType<FightLiquidRetaliation>(FindObjectsSortMode.None).Except(before).Single();
                    Check(old.All(x=>x&&x.activeInHierarchy&&x.GetComponent<FightShieldFade>()),"Original shield must remain on break");
                    Check(tracked.Count==0,"Shield tracking not cleared");
                    var shieldParticle=old[0].GetComponentsInChildren<ParticleSystem>().First(ps=>ps.name=="Shield");
                    var particles=new ParticleSystem.Particle[shieldParticle.main.maxParticles];
                    Check(shieldParticle.GetParticles(particles)>0,"Missing shield particle");
                    var space=shieldParticle.main.simulationSpace;
                    var particleTransform=space==ParticleSystemSimulationSpace.Custom ? shieldParticle.main.customSimulationSpace : shieldParticle.transform;
                    var particleCenter=space==ParticleSystemSimulationSpace.World ? particles[0].position : particleTransform.TransformPoint(particles[0].position);
                    Check(Vector3.Distance(effect.ShieldOrigin,particleCenter)<.001f,"Shield visual origin mismatch");
                    Check(effect.HasTarget && target!=null,"Missing target");
                    Check(Resources.Load<FightLiquidRetaliation>("ShieldLiquidRetaliation")!=null,"Missing prefab");
                    Check(Vector3.Dot(effect.SprayOrigin-effect.ShieldOrigin,Camera.main.transform.right)<0,"Left rupture expected");
                    fight.GetComponent<FightPauseController>().SetPaused(true);
                    // Hide pause menu/canvas while frozen; a presentation-only capture mode.
                    step=1;nextAt=EditorApplication.timeSinceStartup+.7;return;
                }
                if(EditorApplication.timeSinceStartup<nextAt)return;
                if(step>=1 && step<=sampleAges.Length)
                {
                    float previous=effect.EffectAge;
                    if(step==1)Check(previous<.05f,"Pause failed to freeze effect");
                    float desired=sampleAges[step-1];float delta=Mathf.Max(0,desired-previous);
                    foreach(var shield in oldShields)
                    {
                        if(!shield||!shield.activeInHierarchy)continue;
                        var fade=shield.GetComponent<FightShieldFade>();
                        typeof(FightShieldFade).GetMethod("Advance",Flags).Invoke(fade,new object[]{delta});
                    }
                    double beats=delta*1000/Math.Max(1,fight.BeatClock.MillisecondsPerBeat);
                    typeof(FightLiquidRetaliation).GetMethod("Advance",Flags).Invoke(effect,new object[]{beats,delta});
                    foreach(var ps in effect.GetComponentsInChildren<ParticleSystem>())ps.Simulate(delta,false,false);
                    // Preview includes normal camera view; capture handled after disabling menu roots below.
                    foreach(var canvas in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                        if(canvas.GetComponentsInChildren<Transform>(true).Any(t=>t.name=="PauseOverlay"))canvas.enabled=false;
                    ScreenCapture.CaptureScreenshot($"Temp/LiquidPreview-{step}.png");
                    step++;nextAt=EditorApplication.timeSinceStartup+.4;return;
                }
                Check(impacts==1,"Expected one impact/debuff");
                Check(fight.HasMageWeaken(target),"Missing weaken");
                Check(effect.Impacted,"Impact missing");
                Check(oldShields.All(x=>x&&x.activeInHierarchy),"Shield must still be fading at 0.68 seconds");
                fight.SecondHero.UnitSlot.PlayGuardAt(false,fight.TankSlot);
                Check(oldShields.All(x=>x&&x.activeInHierarchy),"Recasting must not cut off the previous shield fade");
                foreach(var shield in oldShields)
                    typeof(FightShieldFade).GetMethod("Advance",Flags).Invoke(shield.GetComponent<FightShieldFade>(),new object[]{.2f});
                Check(oldShields.All(x=>!x||!x.activeInHierarchy),"Original shield fade cleanup missing");
                typeof(FightLiquidRetaliation).GetMethod("Advance",Flags).Invoke(effect,new object[]{1d,1f});
                Check(!effect.gameObject.activeInHierarchy,"Rupture cleanup missing");
                fight.SecondHero.UnitSlot.PlayGuardAt(false,fight.TankSlot);
                Check(!effect.gameObject.activeInHierarchy,"Replacement cleanup missing");
                Check(oldShields.All(x=>!x||!x.activeInHierarchy),"Old shield replacement cleanup missing");
                Finish("PASS: 104px HUD, original shield and rupture fade and clean up; pause, one impact and debuff.");
            }
            catch(Exception e){Finish("FAIL: "+e);}
        }
        static GameObject AsGameObject(this object obj)=>(GameObject)obj;
        static void Finish(string result)
        {
            if(fight)fight.MageSlimeAttached-=OnImpact;
            File.WriteAllText("Temp/LiquidEffectPlay.result",result);File.Delete(Request);
            deadline=nextAt=0;step=impacts=0;effect=null;target=null;
            EditorApplication.isPlaying=false;
        }
    }
}
