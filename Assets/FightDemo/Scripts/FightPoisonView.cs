using UnityEngine;
using UnityEngine.UI;

namespace RhythmHunter.FightDemo
{
    [DefaultExecutionOrder(100)]
    public sealed class FightPoisonView : MonoBehaviour
    {
        FightCombatController fight;
        RectTransform hud, skull;
        readonly Image[] pips = new Image[4];
        Texture2D skullTexture;
        GameObject fog;
        Material material;
        float phase, flash, fade, intensity, visualTime;
        bool wasActive;
        static readonly Color32 Lime = new(184,237,62,255);
        static readonly Color32 Dark = new(45,71,23,255);
        static readonly int FogId = Shader.PropertyToID("_Fog");

        public void Configure(FightCombatController owner)
        {
            fight = owner;
            fight.PoisonTick += Pulse;
        }
        void Pulse() => flash = 1;
        void Build()
        {
            hud = FightMenuUi.Rect("Poison countdown",transform,new Vector2(-16,-128),new Vector2(216,60));
            hud.anchorMin = hud.anchorMax = hud.pivot = Vector2.one;
            skull = FightMenuUi.Rect("Skull",hud,new Vector2(30,-30),new Vector2(55,55));
            skull.pivot = new Vector2(.5f,.5f);
            string[] rows = { "...#####...", ".##+++++##.", ".#+++++++#.", "#+++++++++#", "#+##+++##+#",
                              "#+##+++##+#", "#++++#++++#", ".#+++++++#.", "..#+###+#..", "..#+#+#+#..", "..#######.." };
            skullTexture = new Texture2D(11,11,TextureFormat.RGBA32,false) { filterMode = FilterMode.Point };
            for (int y=0;y<11;y++)
                for (int x=0;x<11;x++)
                    skullTexture.SetPixel(x,10-y,rows[y][x]=='+' ? Lime : rows[y][x]=='#' ? Color.black : Color.clear);
            skullTexture.Apply(false,true);
            var icon = skull.gameObject.AddComponent<RawImage>();
            icon.texture = skullTexture;
            icon.raycastTarget = false;
            for (int i=0;i<4;i++)
            {
                var border = FightMenuUi.Rect("Beat "+(i+1),hud,new Vector2(68+i*38,-15),new Vector2(30,30));
                var outline = border.gameObject.AddComponent<Image>();
                outline.color = Color.black;
                outline.raycastTarget = false;
                pips[i] = FightMenuUi.Rect("Fill",border,new Vector2(4,-4),new Vector2(22,22)).gameObject.AddComponent<Image>();
                pips[i].raycastTarget = false;
            }
            // A horizontal quad above the arena floor, rendered before transparent actor cards.
            var shader = Resources.Load<Shader>("OvertimePoison");
            if (!shader) return;
            material = new Material(shader);
            fog = new GameObject("Overtime floor mist",typeof(MeshFilter),typeof(MeshRenderer));
            fog.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            fog.transform.SetPositionAndRotation(new Vector3(0,.045f,0),Quaternion.Euler(90,0,0));
            fog.transform.localScale = new Vector3(80,60,1);
            var renderer = fog.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        void LateUpdate()
        {
            if (!fight) return;
            bool active = fight.PoisonActive && fight.isActiveAndEnabled;
            if (!active && !wasActive && fade<=0) return;
            if (!hud) Build();
            if (wasActive != active)
            {
                hud.gameObject.SetActive(active);
                if (active) { phase = 0; flash = 0; fade = 0; intensity = fight.PoisonIntensity; }
                wasActive = active;
            }
            var clock = fight.BeatClock;
            float seconds = clock && clock.MillisecondsPerBeat>0 ? (float)clock.MillisecondsPerBeat*.001f : .5f;
            float delta = fight.IsPaused || (active && fight.PoisonFrozen) ? 0 : Time.deltaTime / seconds;
            flash = Mathf.MoveTowards(flash,0,delta*3.5f);
            fade = Mathf.MoveTowards(fade,active ? 1 : 0,delta*.75f);
            if (active)
            {
                if (delta>0 && clock && clock.TryGetBeatPosition(out long beat,out float p))
                    phase = beat == clock.LatestBeat.GlobalBeat ? p : beat > clock.LatestBeat.GlobalBeat ? .999f : 0;
                visualTime = fight.PoisonBeats + phase;
                intensity = Mathf.MoveTowards(intensity,fight.PoisonIntensity,delta*.5f);
                int interval = fight.PoisonInterval;
                int lit = 4 - Mathf.FloorToInt(4*((fight.PoisonBeats%interval)+phase)/interval);
                if (flash>.78f) lit=0;
                for (int i=0;i<4;i++) pips[i].color = i<lit ? Lime : Dark;
                skull.localScale = Vector3.one*(1+.15f*flash);
            }
            if (!fog) return;
            fog.SetActive(fade>0);
            material.SetVector(FogId,new Vector4(visualTime,intensity,flash,fade*fight.PoisonFogOpacity));
        }

        void OnDisable() { if (fog) fog.SetActive(false); }
        void OnDestroy()
        {
            if (fight) fight.PoisonTick -= Pulse;
            if (fog) Destroy(fog);
            if (material) Destroy(material);
            if (skullTexture) Destroy(skullTexture);
        }
    }
}
