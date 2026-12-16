using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RhythmHunter.FightDemo
{
    [DisallowMultipleComponent, RequireComponent(typeof(SceneBeatMotionManager))]
    public sealed class BarAtmosphere : MonoBehaviour
    {
        [Header("壁燈呼吸")]
        [SerializeField] bool breathe = true;
        [SerializeField, Range(1,16)] int lightBeats = 4;
        [SerializeField, Range(0,.3f)] float lightAmount = .105f;
        [Header("燈下浮塵")]
        [SerializeField] bool dust = true;
        [SerializeField, Range(1,24)] int dustPerLamp = 11;
        [SerializeField, Range(2,24)] int dustBeats = 12;
        [SerializeField, Range(0,1)] float dustOpacity = .53f;
        [Header("煉金氣泡")]
        [SerializeField] bool bubbles = true;
        [SerializeField, Range(1,16)] int bubbleBeats = 4;
        [SerializeField, Range(0,1)] float bubbleOpacity = .82f;
        [Header("瓶口蒸氣")]
        [SerializeField] bool steam = true;
        [SerializeField, Range(2,32)] int steamBeats = 8;
        [SerializeField, Range(0,1)] float steamOpacity = .45f;

        [SerializeField, HideInInspector] Shader pixelShader;
        [SerializeField, HideInInspector] Light[] lamps;
        [SerializeField, HideInInspector] MeshRenderer[] halos;
        [SerializeField, HideInInspector] Transform tube, amberFlask, mintFlask;

        static readonly int HaloColor = Shader.PropertyToID("_HaloColor");
        const float Tau = 2 * Mathf.PI;
        readonly List<Vector3> vertices = new(512);
        readonly List<Color32> colors = new(512);
        readonly List<int> indices = new(768);
        SceneBeatMotionManager motion;
        Camera view;
        Mesh mesh;
        MeshRenderer pixels;
        Material pixelMaterial;
        MaterialPropertyBlock block;
        float[] baseline;
        Color[] glow;
        long beat;
        float phase;
        bool sampled;
        bool linear;

        void Awake()
        {
            motion = GetComponent<SceneBeatMotionManager>();
            linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            view = Camera.main;
            block = new MaterialPropertyBlock();
            baseline = new float[lamps.Length];
            glow = new Color[lamps.Length];
            var layer = new GameObject("Bar dust and alchemy",typeof(MeshFilter),typeof(MeshRenderer));
            layer.transform.SetParent(transform,false);
            mesh = new Mesh { name = "Bar particles" };
            mesh.MarkDynamic();
            layer.GetComponent<MeshFilter>().sharedMesh = mesh;
            pixels = layer.GetComponent<MeshRenderer>();
            pixelMaterial = new Material(pixelShader);
            pixelMaterial.mainTexture = Texture2D.whiteTexture;
            pixels.sharedMaterial = pixelMaterial;
            pixels.sortingOrder = -39; // Above lamp glows, behind the player and companions.
            pixels.shadowCastingMode = ShadowCastingMode.Off;
            pixels.receiveShadows = false;
        }

        void OnEnable()
        {
            for (int i=0;i<lamps.Length;i++)
            {
                baseline[i] = lamps[i].intensity;
                glow[i] = halos[i].sharedMaterial.GetColor(HaloColor);
            }
            motion.BeatSampled += Sample;
        }

        void OnDisable()
        {
            if (motion) motion.BeatSampled -= Sample;
            if (pixels) pixels.enabled = false;
            for (int i=0;i<lamps.Length;i++)
            {
                if (lamps[i]) lamps[i].intensity = baseline[i];
                if (halos[i]) halos[i].SetPropertyBlock(null);
            }
        }

        void OnDestroy()
        {
            if (mesh) Destroy(mesh);
            if (pixelMaterial) Destroy(pixelMaterial);
            if (pixels) Destroy(pixels.gameObject);
        }

        void Sample(long index,float fraction)
        {
            beat = index;
            phase = fraction;
            sampled = true;
        }

        float Cycle(int beats) => ((beat % beats + beats) % beats + phase) / beats;

        // The room uses a 1280 x 720 reference frame. Sample after prop motion, including flask lift.
        Vector2 Anchor(Transform source)
        {
            Vector3 p = view.WorldToViewportPoint(source.position);
            return new Vector2(p.x * 1280,p.y * 720);
        }

        void LateUpdate()
        {
            if (!sampled || !view || Time.timeScale == 0) return;
            sampled = false;
            vertices.Clear();
            colors.Clear();
            indices.Clear();
            float wave = Mathf.Cos(Cycle(lightBeats) * Tau);
            for (int i=0;i<lamps.Length;i++)
            {
                float pulse = breathe ? lightAmount * wave : 0;
                lamps[i].intensity = baseline[i] * (1 + pulse);
                Color tint = glow[i];
                tint.a *= 1 + pulse * 2.5f;
                block.SetColor(HaloColor,tint);
                halos[i].SetPropertyBlock(block);
                if (dust) Motes(Anchor(halos[i].transform),i);
            }
            if (bubbles)
            {
                var center = Anchor(tube) + new Vector2(8,-8);
                var flask = Anchor(mintFlask);
                for (int i=0;i<4;i++)
                {
                    float t = Mathf.Repeat(Cycle(bubbleBeats) + i*.25f,1);
                    float drift = Mathf.Sin((t+i*.37f)*Tau);
                    Bubble(center + new Vector2(5*drift,Mathf.Lerp(-31,32,t)),t,i%2==0);
                    if (i%2==0) Bubble(flask + new Vector2(9*drift,Mathf.Lerp(-14,0,t)),t,false);
                }
            }
            if (steam)
            {
                float t = Cycle(steamBeats);
                Plume(Anchor(amberFlask)+new Vector2(0,22),t,1);
                Plume(Anchor(mintFlask)+new Vector2(0,20),Mathf.Repeat(t+.5f,1),-1);
            }
            pixels.enabled = vertices.Count > 0;
            if (!pixels.enabled) return;
            const float depth = 10;
            pixels.transform.SetPositionAndRotation(view.ViewportToWorldPoint(new Vector3(0,0,depth)),view.transform.rotation);
            pixels.transform.localScale = Vector3.one * (2*depth*Mathf.Tan(view.fieldOfView*Mathf.Deg2Rad*.5f)/720);
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices,0);
        }

        void Motes(Vector2 lamp,int side)
        {
            for (int i=0;i<dustPerLamp;i++)
            {
                float seed = i + side*29;
                float t = Mathf.Repeat(Cycle(dustBeats)+seed*.618034f,1);
                float x = (Mathf.Repeat(seed*.41421f+.27f,1)-.5f)*139;
                x += 12*Mathf.Sin(Tau*t+seed*2.71f);
                float a = Mathf.Sin(Mathf.PI*t)*(.78f+.22f*Mathf.Cos(Tau*t*3+seed));
                float size = i%4==0 ? 3 : 2;
                Pixel(lamp+new Vector2(x,Mathf.Lerp(-112,38,t)),size,size,new Color(1,.77f,.34f,a*dustOpacity));
            }
        }

        void Bubble(Vector2 pos,float t,bool ring)
        {
            var tint = new Color(.88f,1,.97f,bubbleOpacity*Mathf.Sin(Mathf.PI*t));
            if (!ring) { Pixel(pos,3,3,tint); return; }
            Pixel(pos+Vector2.up*2,4,2,tint);
            Pixel(pos+Vector2.left*2,2,3,tint);
            // A darker lower rim keeps the bubble readable against the glowing liquid.
            tint = new Color(.04f,.48f,.43f,tint.a*.76f);
            Pixel(pos+Vector2.right*2,2,3,tint);
            Pixel(pos+Vector2.down*2,3,2,tint);
        }

        void Plume(Vector2 origin,float cycle,float direction)
        {
            for (int i=0;i<7;i++)
            {
                float t = (cycle-i*.027f)/.33f;
                if (t<=0 || t>=1) continue;
                float x = direction*(Mathf.Sin(t*8)*7*t+9*t);
                float opacity = Mathf.Sin(Mathf.PI*t)*(1-t)*steamOpacity;
                Pixel(origin+new Vector2(x,t*49),4+9*t,5,new Color(.84f,.94f,.88f,opacity));
            }
        }

        // Reuse one mesh for all particles. Every edge lands on the reference pixel grid.
        void Pixel(Vector2 center,float width,float height,Color color)
        {
            float x = Mathf.Round(center.x-width*.5f), y = Mathf.Round(center.y-height*.5f);
            float r = x+Mathf.Round(width), top = y+Mathf.Round(height);
            int start = vertices.Count;
            vertices.Add(new Vector3(x,y));
            vertices.Add(new Vector3(r,y));
            vertices.Add(new Vector3(r,top));
            vertices.Add(new Vector3(x,top));
            Color32 tint = linear ? color.linear : color;
            for (int i=0;i<4;i++) colors.Add(tint);
            indices.Add(start); indices.Add(start+1); indices.Add(start+2);
            indices.Add(start); indices.Add(start+2); indices.Add(start+3);
        }
    }
}
