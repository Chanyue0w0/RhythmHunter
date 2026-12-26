using UnityEngine;

namespace RhythmHunter.FightDemo
{
    // Both the original line art and authored particle VFX use the same note pool/timeline.
    public sealed class FightBossRhythmVisual : MonoBehaviour
    {
        [SerializeField] private Vector3 facingOffset;
        [SerializeField] private bool faceTravelDirection;
        [Tooltip("Local direction toward the target. Thruster exhaust points +Z, so its travel direction is -Z.")]
        [SerializeField] private Vector3 localTravelDirection=Vector3.back;
        [SerializeField] private bool localParticleSimulation;
        [Header("Flight-local visual shape (does not move the hit point)")]
        [SerializeField] private Vector3 visualScale=Vector3.one;
        [SerializeField,Min(.01f)] private float stretchLengthMultiplier=1;
        private Transform visualRoot;
        private Quaternion authoredRotation;
        private LineRenderer line;
        private float baseWidth;
        private Vector3 baseScale;
        private ParticleSystem[] particles;
        private bool paused, restartPending;
        private MaterialPropertyBlock properties;
        private MeshRenderer arcRenderer;
        private Transform arcShadow;
        private MeshFilter arcFire;
        private Mesh[] fireFrames;
        internal void SetArcRenderer(MeshRenderer renderer, Transform shadow, MeshFilter fire, Mesh[] frames)
        {
            arcRenderer = renderer;
            arcShadow = shadow;
            arcFire = fire;
            fireFrames = frames;
        }
        private void Awake()
        {
            line=GetComponent<LineRenderer>();if(line)baseWidth=line.widthMultiplier;
            baseScale=transform.localScale;authoredRotation=transform.localRotation;
            // Keep trajectory rotation/position on the root; deform only the authored visuals.
            if(faceTravelDirection)
            {
                var children=new Transform[transform.childCount];
                for(int i=0;i<children.Length;i++)children[i]=transform.GetChild(i);
                visualRoot=new GameObject("FlightVisualShape_Runtime").transform;
                visualRoot.SetParent(transform,false);
                foreach(var child in children)child.SetParent(visualRoot,false);
                visualRoot.localScale=visualScale;
            }
            particles=GetComponentsInChildren<ParticleSystem>(true);
            foreach(var renderer in GetComponentsInChildren<ParticleSystemRenderer>(true))
                if(renderer.renderMode==ParticleSystemRenderMode.Stretch)renderer.lengthScale*=stretchLengthMultiplier;
            foreach(var p in particles){var main=p.main;main.stopAction=ParticleSystemStopAction.None;main.playOnAwake=false;if(localParticleSimulation)main.simulationSpace=ParticleSystemSimulationSpace.Local;}
        }
        // Only phase-two instances use this envelope. Leave the shared mage prefab intact.
        internal void ConfigureGuard()
        {
            foreach (var p in particles)
            {
                var main = p.main;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                main.simulationSpeed = 1f;
                var tint = p.colorOverLifetime;
                if (!tint.enabled || tint.color.mode != ParticleSystemGradientMode.Gradient) continue;
                var gradient = tint.color.gradient;
                gradient.alphaKeys = new[] {
                    new GradientAlphaKey(.55f, 0f), new GradientAlphaKey(.73f, .1f),
                    new GradientAlphaKey(.61f, .68f), new GradientAlphaKey(0f, 1f)
                };
                tint.color = gradient;
            }
        }
        internal void SetGuardLifetime(float seconds)
        {
            foreach (var p in particles)
            {
                var main = p.main;
                main.startLifetime = seconds;
            }
        }
        private void OnEnable()
        {
            paused=false;restartPending=true;
            foreach(var p in particles)if(p)p.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        private void OnDisable()
        {
            foreach(var p in particles)if(p)p.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);
            paused=false;
        }
        public void SetPaused(bool value)
        {
            if(paused==value)return;paused=value;
            foreach(var p in particles)if(p&&p.gameObject.activeInHierarchy){if(value)p.Pause(false);else p.Play(false);}
        }
        public void PresentFlight(Vector3 position, Vector3 direction, Quaternion cameraFacing, float scale, Color color,
            float progress, float floorHeight, double beat, bool rapid)
        {
            if (arcRenderer)
            {
                // The bright edge points down in local space. Align it to the lane in camera space.
                Vector3 local = Quaternion.Inverse(cameraFacing) * direction;
                float angle = Mathf.Atan2(local.x, -local.y) * Mathf.Rad2Deg;
                float approach = progress * progress;
                var roll = Quaternion.AngleAxis(angle, Vector3.forward);
                var pitch = Quaternion.AngleAxis(Mathf.Lerp(14, -19, approach), Vector3.right);
                transform.SetPositionAndRotation(position, cameraFacing * roll * pitch);
                // Reset both transforms on every presentation since normal and rapid arcs share a pool.
                transform.localScale = Vector3.Scale(baseScale * scale, rapid ? new Vector3(.86f,.57f,.65f) : Vector3.one);
                arcFire.transform.localScale = rapid ? new Vector3(1,.55f,1) : Vector3.one;
                arcShadow.gameObject.SetActive(!rapid);
                Vector3 forward = Vector3.ProjectOnPlane(cameraFacing * Vector3.forward, Vector3.up).normalized;
                Vector3 shadowPosition = position + forward * .45f;
                shadowPosition.y = floorHeight + .025f;
                arcShadow.SetPositionAndRotation(shadowPosition, Quaternion.LookRotation(forward) * Quaternion.Euler(0, -angle, 0));
                // Use chart time so the fire also freezes on pause and follows seeks.
                float phase = (float)(beat - System.Math.Floor(beat));
                int frame = Mathf.Min(fireFrames.Length - 1, (int)(phase * fireFrames.Length));
                if (arcFire.sharedMesh != fireFrames[frame]) arcFire.sharedMesh = fireFrames[frame];
                properties ??= new MaterialPropertyBlock();
                Color tint = Color.Lerp(new Color(.92f,.88f,1f,.95f), Color.white, progress);
                properties.SetColor("_Color", color.g > .5f ? new Color(1, 1.65f, 1.5f, 1) : tint);
                arcRenderer.SetPropertyBlock(properties);
                return;
            }
            var facing=cameraFacing;
            if(faceTravelDirection && direction.sqrMagnitude>.000001f)
                facing=Quaternion.LookRotation(direction.normalized,Vector3.up)*Quaternion.Inverse(Quaternion.LookRotation(localTravelDirection.sqrMagnitude>.000001f?localTravelDirection.normalized:Vector3.forward,Vector3.up))*authoredRotation;
            Present(position,facing,scale,color);
        }
        public void Present(Vector3 position, Quaternion facing, float scale, Color color)
        {
            transform.SetPositionAndRotation(position, facing*Quaternion.Euler(facingOffset));
            transform.localScale = baseScale * scale;
            if(visualRoot)visualRoot.localScale=visualScale;
            // World-space particles must start at the new note origin, never at the old pooled position.
            if(restartPending)
            {
                restartPending=false;
                foreach(var p in particles)if(p&&p.gameObject.activeInHierarchy){p.Play(false);if(paused)p.Pause(false);}
            }
            // Particle colors stay authored; the legacy guard/line retains judgement tinting.
            if(!line)return;
            line.startColor = line.endColor = color;
            properties ??= new MaterialPropertyBlock();
            properties.SetColor("_BaseColor", color); line.SetPropertyBlock(properties);
            line.widthMultiplier = baseWidth;
        }
    }
}
