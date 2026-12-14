using UnityEngine;
using UnityEngine.UI;
using RhythmHunter.RhythmDemo;

namespace RhythmHunter.FightDemo
{
    // Both sides share a single mesh. Bass starts at the corners, treble faces the play area.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class FightComboSpectrum : MaskableGraphic
    {
        private FightComboSpectrum() => useLegacyMeshGeneration = false;
        private const int Bands = 44;
        private readonly float[] bins = new float[512];
        private readonly float[] levels = new float[Bands];
        private float strength, heightLimit;
        private FmodBeatClock source;
        public float Strength => strength;
        public float Peak { get; private set; }

        public void Display(FmodBeatClock clock, int combo, int fullAt, float maxHeight)
        {
            if (clock != source)
            {
                if (source) source.ReleaseMusicSpectrum();
                source = clock;
            }
            if (!source || !source.IsPlaying) { ClearSpectrum(); return; }
            if (source.IsPaused) return;
            float target = combo > 0 ? Mathf.Lerp(.2f, 1, Mathf.Clamp01(combo / (float)Mathf.Max(1,fullAt))) : 0;
            float dt = Time.unscaledDeltaTime;
            strength = Mathf.MoveTowards(strength, target, dt * (target > strength ? 4 : 2.5f));
            if (strength <= 0) { ClearSpectrum(); return; }
            heightLimit = maxHeight;
            int count = source.ReadMusicSpectrum(bins);
            Peak = 0;
            int start = 1;
            for (int i = 0; i < Bands; i++)
            {
                int end = Mathf.Max(start + 1, Mathf.RoundToInt(Mathf.Pow(480f,(i+1f)/Bands)));
                float amplitude = 0;
                for (int j = start; j < end && j < count; j++) amplitude = Mathf.Max(amplitude,bins[j]);
                start = end;
                float next = Mathf.Clamp01((20 * Mathf.Log10(Mathf.Max(1e-6f,amplitude)) + 72) / 53);
                float response = next > levels[i] ? 30 : 7;
                levels[i] = Mathf.Lerp(levels[i],next,1-Mathf.Exp(-response*dt));
                Peak = Mathf.Max(Peak, levels[i]);
            }
            SetVerticesDirty();
        }

        private void ClearSpectrum()
        {
            if (source) source.ReleaseMusicSpectrum();
            source = null;
            strength = Peak = 0;
            System.Array.Clear(levels,0,levels.Length);
            SetVerticesDirty();
        }

        protected override void OnDisable()
        {
            ClearSpectrum();
            base.OnDisable();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (strength <= 0 || Peak < .005f) return;
            Rect r = rectTransform.rect;
            float pitch = r.width * .445f / Bands;
            float half = Mathf.Max(.6f,pitch*.18f);
            float cap = Mathf.Min(r.height*heightLimit, r.width*.09f);
            for (int i=0;i<Bands;i++)
            {
                float x = (i+.65f)*pitch;
                float edge = i/(Bands-1f);
                float shape = (.13f + .87f*Mathf.Exp(-edge*6)) * (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.76f,1.06f,edge)));
                float h = cap * shape * (.23f+.77f*strength) * (.12f+levels[i]*.88f);
                float alpha = strength * Mathf.Clamp01(Peak*4) * (.65f+.35f*levels[i]);
                for (int side=0;side<2;side++)
                {
                    float center = side==0 ? r.xMin+x : r.xMax-x;
                    Bar(mesh,center,r.yMin,half*2.4f,h+half*2,new Color(.42f,.77f,1,alpha*.22f));
                    Bar(mesh,center,r.yMin,half,h,new Color(.95f,.98f,1,alpha));
                }
            }
        }

        private static void Bar(VertexHelper mesh,float x,float y,float w,float h,Color tint)
        {
            int index = mesh.currentVertCount;
            mesh.AddVert(new Vector3(x-w,y),tint,Vector2.zero);
            mesh.AddVert(new Vector3(x-w,y+h),tint,Vector2.zero);
            mesh.AddVert(new Vector3(x+w,y+h),tint,Vector2.zero);
            mesh.AddVert(new Vector3(x+w,y),tint,Vector2.zero);
            mesh.AddTriangle(index,index+1,index+2);
            mesh.AddTriangle(index,index+2,index+3);
        }
    }
}
