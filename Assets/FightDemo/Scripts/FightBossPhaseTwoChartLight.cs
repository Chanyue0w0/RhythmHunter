using UnityEngine;
using UnityEngine.Rendering;
namespace RhythmHunter.FightDemo
{
    [DisallowMultipleComponent]
    public sealed class FightBossPhaseTwoChartLight : MonoBehaviour
    {
        [SerializeField] private FightCombatController fight;
        [SerializeField] private FightBossPhaseTwoTransition transition;
        [SerializeField] private Transform origin;
        [SerializeField] private Transform[] heroDestinations;
        [SerializeField] private Shader fanShader;
        [Header("Phase two chart spotlight (no shadows)")]
        [SerializeField] private bool lightingEnabled=true;
        [SerializeField] private bool spotEnabled=true;
        [SerializeField] private bool groundFanEnabled=true;
        [SerializeField] private Color lightColor=new(.65f,.8f,1,1);
        [SerializeField,Min(0)] private float intensity=2;
        [SerializeField,Min(.1f)] private float lightHeight=4;
        [SerializeField,Range(1,170)] private float spotAngle=65;
        [SerializeField,Min(1)] private float minimumRange=18;
        [Header("Ground chart area")]
        [SerializeField,Min(0)] private float extraLengthPastHeroes=3;
        [SerializeField,Min(1)] private float minimumLength=12;
        [SerializeField,Min(.1f)] private float startWidth=1.8f;
        [SerializeField,Min(.1f)] private float endWidth=9;
        [Tooltip("Symmetric edge fade as a fraction of the chart width at each depth.")]
        [SerializeField,Range(.001f,.5f)] private float edgeFeather=.1f;
        [SerializeField,Min(0)] private float fanBrightness=.18f;
        [SerializeField] private float groundY=.025f;
        [SerializeField,Min(.01f)] private float fadeSeconds=.6f;
        [Header("Lane separators")]
        [SerializeField] private bool separatorsEnabled=true;
        [SerializeField] private Shader separatorShader;
        [SerializeField,Range(0,1)] private float separatorOpacity=.58f;
        [SerializeField,Min(.001f)] private float separatorWidth=.105f;
        [SerializeField,Min(0)] private float separatorStartSpread=.15f;
        [Header("Beat guides")]
        [Tooltip("Projected guard height. 1 is the party's foot line, 0.93 is near waist level.")]
        [SerializeField, Range(.6f,1.1f)] float guardDepth = .93f;
        [SerializeField, Range(0,.15f)] float guideCurve = .015f;
        float guardDistance;
        Vector4 occupiedGuides;
        [SerializeField,Range(0,1)] float beatLampIntensity = .75f;
        double relayBeat = double.NegativeInfinity;
        internal void RelayBurst() => relayBeat = fight.BossRhythm.CurrentBeat;
        MeshRenderer separators;Mesh separatorMesh;Material separatorMaterial;
        readonly Vector3[] separatorVertices=new Vector3[8];
        readonly float[] heroOffsets=new float[3];
        Light spot;MeshRenderer fan;Mesh mesh;Material material;GameObject visuals;
        readonly Vector3[] vertices=new Vector3[4];
        [SerializeField,Min(.01f)] private float extensionSeconds=.35f;
        [Header("Fire illumination")]
        [SerializeField] private bool fireFlickerEnabled=true;
        [SerializeField,Range(0,1)] private float fireFlickerAmount=.18f;
        [SerializeField,Min(0)] private float fireFlickerSpeed=3;
        [SerializeField] private Color fireWarmColor=new(1,.58f,.25f,1);
        [SerializeField,Range(0,1)] private float fireColorVariation=.2f;
        [Header("Gold counter lane")]
        [SerializeField, Min(.01f)] float pulseSeconds = .18f;
        [SerializeField, ColorUsage(false, true)] Color pulseColor = new(1f, .72f, .18f);
        [SerializeField, Range(0, 1)] float pulseStrength = .46f;
        Vector4 lanePulse;
        // Determine the lane from the actual hero destination. Camera left can be local +X.
        internal void PulseLane(Vector3 target,float strength=1)
        {
            if (!fan || !separators) return;
            Vector3 local = fan.transform.InverseTransformPoint(target);
            float t = Mathf.Clamp01(local.z / Mathf.Max(.01f, vertices[2].z));
            Vector4 edges = LaneEdges();
            int lane = local.x < Mathf.Lerp(edges.x, edges.z, t) ? 0 :
                       local.x < Mathf.Lerp(edges.y, edges.w, t) ? 1 : 2;
            lanePulse[lane] = Mathf.Max(lanePulse[lane],strength);
        }
        Vector4 LaneEdges() => new(
            (separatorVertices[0].x + separatorVertices[1].x) * .5f,
            (separatorVertices[4].x + separatorVertices[5].x) * .5f,
            (separatorVertices[2].x + separatorVertices[3].x) * .5f,
            (separatorVertices[6].x + separatorVertices[7].x) * .5f);

        float fireTime;
        float extension;float weight;bool ended;
        void OnEnable(){if(fight){fight.BossPhaseTwoStarted+=Begin;fight.BossPhaseTwoMusicEnded+=End;}}
        void Begin(){relayBeat=double.NegativeInfinity;occupiedGuides=lanePulse=Vector4.zero;ended=false;weight=0;extension=0;fireTime=0;}
        void End(){lanePulse=Vector4.zero;ended=true;}
        void CreateVisuals()
        {
            visuals=new GameObject("PhaseTwoChartLight_Runtime");visuals.transform.SetParent(transform,false);
            var lamp=new GameObject("BossChartSpotLight_NoShadows");lamp.transform.SetParent(visuals.transform,false);
            spot=lamp.AddComponent<Light>();spot.type=LightType.Spot;spot.shadows=LightShadows.None;
            if(separatorShader)
            {
                var lines=new GameObject("ChartLaneSeparators_NoShadows");lines.transform.SetParent(visuals.transform,false);
                separatorMesh=new Mesh{name="Chart lane separators"};separatorMesh.vertices=separatorVertices;
                separatorMesh.uv=new[]{Vector2.zero,Vector2.right,Vector2.up,Vector2.one,Vector2.zero,Vector2.right,Vector2.up,Vector2.one};
                separatorMesh.triangles=new[]{0,2,1,1,2,3,4,6,5,5,6,7};
                lines.AddComponent<MeshFilter>().sharedMesh=separatorMesh;separators=lines.AddComponent<MeshRenderer>();
                separators.sortingOrder = -2;
                separators.shadowCastingMode=ShadowCastingMode.Off;separators.receiveShadows=false;
                separatorMaterial=new Material(separatorShader);separators.sharedMaterial=separatorMaterial;
            }
            if(!fanShader)return;
            var plane=new GameObject("ChartGroundFan_NoShadows");plane.transform.SetParent(visuals.transform,false);
            mesh=new Mesh{name="Phase two chart fan"};mesh.vertices=vertices;
            mesh.uv=new[]{Vector2.zero,Vector2.right,Vector2.up,Vector2.one};mesh.triangles=new[]{0,2,1,1,2,3};
            plane.AddComponent<MeshFilter>().sharedMesh=mesh;fan=plane.AddComponent<MeshRenderer>();
            fan.sortingOrder = -3;
            fan.shadowCastingMode=ShadowCastingMode.Off;fan.receiveShadows=false;
            material=new Material(fanShader);fan.sharedMaterial=material;
        }
        void LateUpdate()
        {
            if(!fight||!transition||!origin)return;
            if(fight.IsPaused||fight.TimingCalibrationActive)return;
            bool settled=transition.Ready;
            bool breaking=fight.BossRhythm && fight.BossRhythm.BreakthroughActive;
            bool active=!breaking&&lightingEnabled&&fight.BossPhaseTwoActive&&settled&&!(fight.BossRhythm && fight.BossRhythm.FinaleActive)&&!ended&&!fight.BattleEnded&&!fight.DefeatSlowMotionActive;
            weight=Mathf.MoveTowards(weight,active?1:0,Time.unscaledDeltaTime/Mathf.Max(.01f,breaking?.16f:fadeSeconds));
            if(active)extension=Mathf.MoveTowards(extension,1,Time.unscaledDeltaTime/Mathf.Max(.01f,extensionSeconds));
            if(weight<=0){extension=0;if(visuals)visuals.SetActive(false);return;}
            if(!visuals)CreateVisuals();visuals.SetActive(true);
            fireTime+=Time.unscaledDeltaTime*fireFlickerSpeed;
            float noise=Mathf.PerlinNoise(fireTime,7.3f);
            float fireGain=fireFlickerEnabled?1+(noise*2-1)*fireFlickerAmount:1;
            Color fireColor=fireFlickerEnabled?Color.Lerp(lightColor,fireWarmColor,noise*fireColorVariation):lightColor;
            Vector3 target=Vector3.zero;int count=0;
            if(heroDestinations!=null)foreach(var t in heroDestinations)if(t){target+=t.position;count++;}
            target=count>0?target/count:origin.position+Vector3.back*10;
            Vector3 from=new(origin.position.x,groundY,origin.position.z);
            Vector3 direction=Vector3.ProjectOnPlane(target-from,Vector3.up).normalized;
            if(direction.sqrMagnitude<.01f)direction=Vector3.back;
            float furthest=Vector3.Dot(target-from,direction);
            guardDistance=Mathf.Max(.1f,furthest*guardDepth);
            if(heroDestinations!=null)foreach(var t in heroDestinations)if(t)furthest=Mathf.Max(furthest,Vector3.Dot(t.position-from,direction));
            float length=Mathf.Max(minimumLength,furthest+extraLengthPastHeroes);
            float reveal=Mathf.SmoothStep(0,1,extension);
            float shownLength=Mathf.Max(.001f,length*reveal);
            float shownWidth=Mathf.Lerp(startWidth,endWidth,reveal);
            spot.transform.position=from+Vector3.up*lightHeight;
            spot.transform.rotation=Quaternion.LookRotation(from+direction*shownLength*.65f-spot.transform.position,Vector3.up);
            spot.enabled=spotEnabled;spot.shadows=LightShadows.None;spot.color=fireColor;spot.intensity=intensity*weight*fireGain;
            spot.range=Mathf.Lerp(lightHeight,Mathf.Max(minimumRange,Mathf.Sqrt(length*length+lightHeight*lightHeight)+2),reveal);
            spot.spotAngle=spotAngle;spot.innerSpotAngle=spotAngle*.8f;
            if(separators)
            {
                separators.enabled=separatorsEnabled;
                separators.transform.SetPositionAndRotation(from+Vector3.up*.005f,Quaternion.LookRotation(direction,Vector3.up));
                Vector3 right=Vector3.Cross(Vector3.up,direction);
                int valid=0;
                if(heroDestinations!=null)foreach(var t in heroDestinations)if(t&&valid<3)heroOffsets[valid++]=Vector3.Dot(t.position-from,right);
                if(valid==3)System.Array.Sort(heroOffsets);
                for(int i=0;i<2;i++)
                {
                    float start=(i==0?-1:1)*separatorStartSpread;
                    float middle=valid==3?(heroOffsets[i]+heroOffsets[i+1])*.5f:(i==0?-1:1)*endWidth/6;
                    float end=start+(middle-start)*shownLength/Mathf.Max(.1f,Vector3.Dot(target-from,direction));
                    // The shader uses the central half of the strip. Leave room for pixel steps.
                    float half=separatorWidth;int v=i*4;
                    separatorVertices[v]=new(start-half,0,0);separatorVertices[v+1]=new(start+half,0,0);
                    separatorVertices[v+2]=new(end-half,0,shownLength);separatorVertices[v+3]=new(end+half,0,shownLength);
                }
                separatorMesh.vertices=separatorVertices;separatorMesh.RecalculateBounds();
                separatorMaterial.SetColor("_Color",new Color(0,0,0,separatorOpacity*weight));
            }
            if(fan)
            {
                fan.enabled=groundFanEnabled;fan.transform.SetPositionAndRotation(from,Quaternion.LookRotation(direction,Vector3.up));
                vertices[0]=new(-startWidth*.5f,0,0);vertices[1]=new(startWidth*.5f,0,0);
                vertices[2]=new(-shownWidth*.5f,0,shownLength);vertices[3]=new(shownWidth*.5f,0,shownLength);
                mesh.vertices=vertices;mesh.RecalculateBounds();
                material.SetColor("_Color",fireColor*(fanBrightness*weight*fireGain));
                material.SetVector("_ChartGeometry",new Vector4(startWidth,shownWidth,shownLength,Mathf.Clamp(edgeFeather,.001f,.5f)));
                material.SetVector("_FireMotion",new Vector4(fireTime,fireFlickerEnabled?fireFlickerAmount:0,0,0));
                material.SetVector("_LaneEdges", LaneEdges());
                var battle = fight.BossRhythm;
                material.SetVector("_ChargeRibbon", battle ? battle.ChargeRibbon : Vector4.zero);
                material.SetFloat("_GoldSweep", battle ? battle.GoldSweep : 0);
                bool showGuides = battle && battle.Running;
                double beat = battle ? battle.CurrentBeat : 0;
                float beatPulse = Mathf.Pow(1 - Mathf.Repeat((float)beat, 1), 5);
                float relay = beat < relayBeat ? 0 : Mathf.Clamp01(1 - (float)(beat - relayBeat) * 2);
                material.SetVector("_BeatLamps",new Vector4(beatPulse, beatLampIntensity, relay,
                    battle && battle.CounterActive ? 1 : 0));
                material.SetVector("_BeatGuides", new Vector4(guardDistance, guideCurve,
                    showGuides ? weight * reveal : 0, FightBossRhythmBattle.GuideCount));
                material.SetVector("_OccupiedGuides", occupiedGuides);
                occupiedGuides = Vector4.zero;
                float brightness = battle && battle.CounterActive ? .64f : 1;
                material.SetVector("_LanePulse", lanePulse * (weight * pulseStrength * brightness));
                material.SetColor("_LaneGold", pulseColor);
                for (int i = 0; i < 3; i++)
                    lanePulse[i] = Mathf.Max(0, lanePulse[i] - Time.unscaledDeltaTime / pulseSeconds);
                material.SetVector("_DoorCone",Vector4.zero);
                // Do not match any scene light: this unshadowed ground overlay only marks the chart area.
                material.SetVector("_DoorLightPosition",new Vector4(100000,100000,100000,0));
            }
        }
        // Sample both edges of the target lane at the note's screen height.
        internal bool TryFitLane(Camera view, Vector3 target, float progress, ref Vector3 position,
            ref Vector3 direction, out float width, bool followGuides = false)
        {
            width = 0;
            if (!fan || !separators || !separators.gameObject.activeInHierarchy || extension <= 0)
                return false;
            Vector3 point = view.WorldToScreenPoint(position);
            Vector3 goal = view.WorldToScreenPoint(target);
            Vector3 start = view.WorldToScreenPoint(fan.transform.position);
            if (point.z <= 0 || start.y <= goal.y) return false;
            // Project constant world-space travel. Farther segments occupy fewer screen pixels.
            float ratio = view.orthographic ? 1 : Mathf.Clamp(start.z / Mathf.Max(goal.z, .01f), 1, 2);
            float projected = progress / Mathf.Lerp(ratio, 1, progress);
            point.y = Mathf.Lerp(start.y, goal.y, projected);
            if (followGuides)
            {
                // Solve z + curve*x² = depth along the centre of this widening lane.
                // Project the same ground point as BossDoorFan, keeping the blade above the floor.
                Vector3 local = fan.transform.InverseTransformPoint(target);
                Vector4 edges = LaneEdges();
                float length = Mathf.Max(.01f, vertices[2].z);
                float side = local.z / length;
                int lane = local.x < Mathf.LerpUnclamped(edges.x, edges.z, side) ? 0 :
                    local.x < Mathf.LerpUnclamped(edges.y, edges.w, side) ? 1 : 2;
                // Multiple projectiles may be resting in the same lane on different rows.
                float row = progress * FightBossRhythmBattle.GuideCount;
                int resting = Mathf.RoundToInt(row);
                if (resting > 0 && resting < FightBossRhythmBattle.GuideCount && Mathf.Abs(row - resting) < .01f)
                    occupiedGuides[lane] = (int)occupiedGuides[lane] | (1 << (resting - 1));
                float depth = progress * guardDistance;
                float z = depth;
                for (int i = 0; i < 3; i++)
                {
                    float f = z / length;
                    float a = Mathf.LerpUnclamped(edges.x, edges.z, f);
                    float b = Mathf.LerpUnclamped(edges.y, edges.w, f);
                    float half = Mathf.LerpUnclamped(vertices[1].x, vertices[3].x, f);
                    float x = .5f * (lane == 0 ? a - half : lane == 1 ? a + b : b + half);
                    z = Mathf.Max(0, depth - guideCurve * x * x);
                }
                point.y = view.WorldToScreenPoint(fan.transform.TransformPoint(0, 0, z)).y;
            }
            float left = float.NegativeInfinity, right = float.PositiveInfinity;
            float leftSlope = 0, rightSlope = 0;
            void Edge(Transform root, Vector3 from, Vector3 to)
            {
                Vector2 a = view.WorldToScreenPoint(root.TransformPoint(from));
                Vector2 b = view.WorldToScreenPoint(root.TransformPoint(to));
                if (Mathf.Abs(b.y - a.y) < .01f) return;
                float slope = (b.x - a.x) / (b.y - a.y);
                float x = a.x + slope * (point.y - a.y);
                if (a.x + slope * (goal.y - a.y) < goal.x)
                {
                    if (x > left) { left = x; leftSlope = slope; }
                }
                else if (x < right) { right = x; rightSlope = slope; }
            }
            Edge(fan.transform, vertices[0], vertices[2]);
            Edge(fan.transform, vertices[1], vertices[3]);
            for (int i = 0; i < 8; i += 4)
                Edge(separators.transform, (separatorVertices[i] + separatorVertices[i+1]) * .5f,
                    (separatorVertices[i+2] + separatorVertices[i+3]) * .5f);
            if (!float.IsFinite(right - left) || right <= left) return false;
            point.x = (left + right) * .5f;
            // Reproject onto a plane above the floor. Reusing the old depth after
            // changing screen Y can push the lower edge behind the ground mesh.
            var ray = view.ScreenPointToRay(point);
            var flightPlane = new Plane(Vector3.up, -(groundY + 1.25f));
            if (!flightPlane.Raycast(ray, out float distance)) return false;
            position = ray.GetPoint(distance);
            point.z = view.WorldToScreenPoint(position).z;
            float tilt = -(leftSlope + rightSlope) * .5f;
            direction = view.transform.TransformDirection(tilt, -1, 0);
            width = Vector3.Distance(position, view.ScreenToWorldPoint(point + Vector3.right * (right - left)))
                / Mathf.Sqrt(1 + tilt * tilt);
            return true;
        }

        internal float FloorHeight => groundY;

        void OnDisable()
        {
            if(fight){fight.BossPhaseTwoStarted-=Begin;fight.BossPhaseTwoMusicEnded-=End;}
            weight=0;if(visuals)Destroy(visuals);if(mesh)Destroy(mesh);if(material)Destroy(material);
            if(separatorMesh)Destroy(separatorMesh);if(separatorMaterial)Destroy(separatorMaterial);
            separatorMesh=null;separatorMaterial=null;separators=null;
            visuals=null;mesh=null;material=null;
        }
    }
}
