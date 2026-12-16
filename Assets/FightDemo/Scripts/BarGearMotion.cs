using UnityEngine;

namespace RhythmHunter.FightDemo
{
    [DisallowMultipleComponent, RequireComponent(typeof(SceneBeatMotionManager))]
    public sealed class BarGearMotion : MonoBehaviour
    {
        [SerializeField] Transform upperRight;
        [SerializeField] Transform lowerLeft;
        [SerializeField, Range(0, 10)] float shakeDegrees = 5;
        [SerializeField, Range(.1f, 1)] float shakeBeats = .4f;

        SceneBeatMotionManager motion;
        Quaternion upperRest, lowerRest;

        void OnEnable()
        {
            if (!upperRight || !lowerLeft) return;
            upperRest = upperRight.localRotation;
            lowerRest = lowerLeft.localRotation;
            motion = GetComponent<SceneBeatMotionManager>();
            motion.BeatSampled += Apply;
        }

        void OnDisable()
        {
            if (!motion) return;
            motion.BeatSampled -= Apply;
            if (upperRight) upperRight.localRotation = upperRest;
            if (lowerLeft) lowerLeft.localRotation = lowerRest;
            motion = null;
        }

        void Apply(long beat, float phase)
        {
            // FMOD beat zero is the first downbeat. Four two-beat pairs make a full turn.
            // Absolute angles keep the teeth aligned across dropped frames and music loops.
            float angle = ((beat & 7) / 2) * 90f;
            if ((beat & 1) == 0)
            {
                float t = Mathf.Clamp01(phase / shakeBeats);
                angle += shakeDegrees * Mathf.Sin(4 * Mathf.PI * t) * (1 - t) * (1 - t);
            }
            else
            {
                angle += Mathf.SmoothStep(0, 90, phase);
            }
            upperRight.localRotation = upperRest * Quaternion.AngleAxis(-angle, Vector3.forward);
            lowerLeft.localRotation = lowerRest * Quaternion.AngleAxis(angle, Vector3.forward);
        }
    }
}
