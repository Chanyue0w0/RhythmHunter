using RhythmHunter.RhythmDemo;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RhythmHunter.FightDemo
{
    public sealed class BarPlayerController : MonoBehaviour
    {
        [SerializeField] Camera view;
        [SerializeField] FmodBeatClock clock;
        [SerializeField] SpriteRenderer body;
        [SerializeField] SpriteRenderer shadowCaster;
        static readonly int LightOrigin = Shader.PropertyToID("_BarLightOrigin");
        MaterialPropertyBlock lighting;
        [SerializeField] Sprite[] walk;
        [SerializeField] Sprite[] idle;
        [SerializeField, Min(1)] float speed = 310;
        [SerializeField, Range(.5f, 1.5f)] float characterScale = .8f;
        [SerializeField, Range(0, .6f)] float stickDeadZone = .16f;
        [SerializeField, Range(0, 10)] float stepLift = 3;
        [SerializeField, Min(1)] float fallbackBpm = 120;
        [SerializeField] Vector2 spawn = new Vector2(650, 570);
        [Tooltip("Foot clearance in the 1280×720 Bar preview, measured from the upper left.")]
        [SerializeField] Rect[] obstacles = {
            new Rect(60, 220, 180, 110),  // storage stack
            new Rect(60, 330, 110, 24),   // front barrel
            new Rect(204, 212, 516, 151), // counter
            new Rect(230, 312, 92, 73), new Rect(406, 312, 92, 73), new Rect(566, 312, 92, 73),
            // Left chair, table, right chair. Chairs sit slightly behind the table.
            new Rect(639, 423, 104, 70), new Rect(719, 443, 155, 70), new Rect(851, 423, 103, 70),
            new Rect(219, 511, 104, 70), new Rect(299, 531, 155, 70), new Rect(431, 511, 103, 70)
        };

        readonly WoodSteps steps = new();
        float stride;
        Vector2 feet;
        long beat;
        float phase;
        bool facingRight;
        int width, height;
        public bool IsWalking { get; private set; }
        public Vector2 Feet => feet;
        public bool Interacting { get; set; }
        public Rect[] CompanionBounds { get; set; } = System.Array.Empty<Rect>();

        void Awake()
        {
            lighting = new MaterialPropertyBlock();
            feet = spawn;
            FitView();
            Pose();
        }

        void FitView()
        {
            width = Screen.width;
            height = Screen.height;
            float ratio = (float)width / Mathf.Max(1, height) / (16f / 9);
            view.rect = ratio > 1 ? new Rect((1 - 1 / ratio) / 2, 0, 1 / ratio, 1)
                                  : new Rect(0, (1 - ratio) / 2, 1, ratio);
            view.aspect = 16f / 9;
        }

        Vector2 ReadMove()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                var keys = new Vector2(keyboard.dKey.ReadValue() - keyboard.aKey.ReadValue(),
                                       keyboard.sKey.ReadValue() - keyboard.wKey.ReadValue());
                if (keys != Vector2.zero) return keys.normalized;
            }

            Vector2 strongest = HubInput.Stick();
            strongest.y = -strongest.y;
            return strongest.normalized * Mathf.InverseLerp(stickDeadZone, 1, strongest.magnitude);
        }

        bool Clear(Vector2 point)
        {
            foreach (var area in CompanionBounds) if (area.Contains(point)) return false;
            if (point.y < 264 || point.y > 662) return false;
            float wall = Mathf.Lerp(164, 58, Mathf.InverseLerp(250, 533, point.y));
            if (point.x < wall || point.x > 1280 - wall) return false;
            if (point.x > 1132 && point.y < 535) return false;
            foreach (var rect in obstacles) if (rect.Contains(point)) return false;
            return true;
        }

        void Update()
        {
            if (width != Screen.width || height != Screen.height) FitView();
            if (Interacting || Time.timeScale == 0 || SceneTransitionManager.Busy) { IsWalking = false; return; }
            Vector2 input = ReadMove();
            if (Mathf.Abs(input.x) > .05f) facingRight = input.x > 0;
            Vector2 before = feet;
            Vector2 delta = input * (speed * Time.deltaTime);
            // Short, independent axis steps allow sliding along tables even after a slow frame.
            int count = Mathf.Max(1, Mathf.CeilToInt(delta.magnitude / 4));
            delta /= count;
            for (int i = 0; i < count; i++)
            {
                if (Clear(feet + new Vector2(delta.x, 0))) feet.x += delta.x;
                if (Clear(feet + new Vector2(0, delta.y))) feet.y += delta.y;
            }
            IsWalking = before != feet;
            stride = IsWalking ? (feet - before).magnitude / (speed * Time.deltaTime) : 0f;
        }

        // Sample after FmodBeatClock.Update has drained this frame's callbacks.
        void LateUpdate()
        {
            Pose();
            if (!IsWalking || Interacting || Time.timeScale == 0 || SceneTransitionManager.Busy) return;
            string path = steps.Contact(beat, phase, stride);
            if (path != null) FMODUnity.RuntimeManager.PlayOneShot(path, transform.position);
        }

        // Pose plants alternate feet on the first half of each music beat.
        sealed class WoodSteps
        {
            readonly System.Random random = new();
            readonly int[,] variants = { { 1, 2, 3, 4 }, { 1, 2, 3, 4 }, { 1, 2, 3, 4 } };
            readonly int[] remaining = new int[3];
            readonly int[] last = new int[3];
            long lastBeat = long.MinValue;
            int previousLevel = 1;

            public string Contact(long beat, float phase, float stride)
            {
                if (stride <= 0 || phase >= .5f || beat == lastBeat) return null;
                lastBeat = beat;

                // Stick pressure follows actual movement. Vary full-speed keyboard strides gently.
                int level = stride < .55f ? 0 : 1;
                if (stride > .9f && previousLevel == 1)
                {
                    int accent = random.Next(8);
                    if (accent == 0) level = 0;
                    else if (accent == 1) level = 2;
                }
                previousLevel = level;
                if (remaining[level] == 0) remaining[level] = 4;
                int count = remaining[level];
                int pick = random.Next(count);
                if (count == 4 && variants[level, pick] == last[level])
                    pick = (pick + 1 + random.Next(3)) % 4;
                int value = variants[level, pick];
                int end = --remaining[level];
                variants[level, pick] = variants[level, end];
                variants[level, end] = last[level] = value;
                return "event:/SoundEffects/Tavern/Tavern_TW03_" + "LMH"[level] + value;
            }
        }

        void Pose()
        {
            if (clock && clock.TryGetBeatPosition(out long songBeat, out float songPhase))
            {
                beat = songBeat;
                phase = songPhase;
            }
            else if (!clock || !clock.HasTimingAnchor)
            {
                float time = Time.time * fallbackBpm / 60;
                beat = Mathf.FloorToInt(time);
                phase = time - beat;
            }
            // Plant a foot while walking or reach the highest idle pose on each beat.
            // Switching states selects the current pose without restarting the cycle.
            int contact = (beat & 1) == 0 ? 1 : 3;
            int frame = (contact + (phase >= .5f ? 1 : 0)) % 4;
            int breath = 2 - Mathf.Abs(2 - Mathf.FloorToInt(phase * 4));
            body.sprite = IsWalking ? walk[frame] : idle[breath];
            body.flipX = facingRight;
            body.sortingOrder = feet.y < 478 ? -30 : feet.y < 566 ? -20 : -10;

            var screen = new Vector3(feet.x / 1280, 1 - feet.y / 720, 0);
            var ray = view.ViewportPointToRay(screen);
            var ground = new Plane(Vector3.up, Vector3.zero);
            ground.Raycast(ray, out float distance);
            transform.position = ray.GetPoint(distance);
            // Keep the feet on XZ, and project artwork ahead of the wall to prevent clipping at the back.
            const float depth = 10;
            float units = 2 * depth * Mathf.Tan(view.fieldOfView * Mathf.Deg2Rad / 2) / 720;
            float scale = characterScale * Mathf.Lerp(.39f, .53f, Mathf.InverseLerp(264, 662, feet.y));
            float lift = IsWalking ? stepLift * Mathf.Sin(Mathf.PI * phase) : 0;
            screen.z = depth;
            screen.y += ((IsWalking ? 240 : 224) * scale + lift) / 720;
            body.transform.position = view.ViewportToWorldPoint(screen);
            body.transform.rotation = view.transform.rotation;
            body.transform.localScale = Vector3.one * (units * scale * body.sprite.pixelsPerUnit);

            // The drawn sprite is always 10 units from the camera. Cast and sample light
            // from an upright copy at the actual floor position instead.
            float footDepth = Vector3.Dot(transform.position - view.transform.position, view.transform.forward);
            float worldPixel = units * footDepth / depth;
            float cardScale = worldPixel * scale * body.sprite.pixelsPerUnit;
            float pivotHeight = worldPixel * ((IsWalking ? 240 : 224) * scale + lift);
            Vector3 center = transform.position + Vector3.up * pivotHeight;
            if (shadowCaster)
            {
                shadowCaster.transform.position = center;
                shadowCaster.transform.localScale = Vector3.one * cardScale;
                shadowCaster.sprite = body.sprite;
                shadowCaster.flipX = body.flipX;
            }
            body.GetPropertyBlock(lighting);
            lighting.SetVector(LightOrigin, new Vector4(center.x, center.y, center.z, cardScale));
            body.SetPropertyBlock(lighting);
        }
    }
}
