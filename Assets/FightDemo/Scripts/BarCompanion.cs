using UnityEngine;
using RhythmHunter.RhythmDemo;

namespace RhythmHunter.FightDemo
{
    [DefaultExecutionOrder(-160)]
    public sealed class BarCompanion : MonoBehaviour
    {
        public SpriteRenderer Body { get; private set; }
        BarHubCatalog.Hero hero;
        FmodBeatClock clock;
        MaterialPropertyBlock lighting;
        BarPlayerController player;
        Camera view;

        public void Initialize(BarHubCatalog.Hero data, FmodBeatClock music, BarHubCatalog catalog)
        {
            hero = data;
            lighting = new MaterialPropertyBlock();
            clock = music;
            view = Camera.main;
            player = FindFirstObjectByType<BarPlayerController>();
            Body = new GameObject("Idle").AddComponent<SpriteRenderer>();
            Body.transform.SetParent(transform,false);
            Body.sharedMaterial = catalog.outline;
            Body.flipX = hero.flip;
            var ray = view.ViewportPointToRay(new Vector3(hero.feet.x/1280,1-hero.feet.y/720,0));
            new Plane(Vector3.up,Vector3.zero).Raycast(ray,out float d);
            transform.position = ray.GetPoint(d);
            var shadow = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(shadow.GetComponent<Collider>());
            shadow.transform.SetParent(transform,false);
            shadow.transform.localPosition = Vector3.up * .015f;
            shadow.transform.localRotation = Quaternion.Euler(90,0,0);
            shadow.transform.localScale = new Vector3(1.55f,.55f,1);
            shadow.GetComponent<Renderer>().sharedMaterial = catalog.shadow;
        }

        void LateUpdate()
        {
            clock.TryGetBeatPosition(out _, out float phase);
            int frame;
            if (hero.prefab.CharacterId == "Mage")
            {
                // idle_lie sprites are middle, low, high. Breathe once per beat.
                frame = phase < 0.125f || phase >= 0.875f ? 2
                    : phase >= 0.375f && phase < 0.625f ? 1 : 0;
            }
            else
            {
                frame = 2 - Mathf.Abs(2 - Mathf.FloorToInt(Mathf.Repeat(phase,1)*4));
            }
            var sprite = hero.idle[frame];
            Body.sprite = sprite;
            Body.sortingOrder = player.Feet.y < hero.feet.y ? -28 : -32;
            float height = hero.pivotAtFeet ? 0f : sprite.pivot.y * hero.scale;
            float pixel = 2 * Mathf.Tan(view.fieldOfView * Mathf.Deg2Rad / 2) / 720;
            Body.transform.position = view.ViewportToWorldPoint(new Vector3(hero.feet.x/1280,1-(hero.feet.y-height)/720,10));
            Body.transform.rotation = view.transform.rotation;
            Body.transform.localScale = Vector3.one * (10 * pixel * hero.scale * sprite.pixelsPerUnit);
            float unit = pixel * Vector3.Dot(transform.position - view.transform.position,view.transform.forward);
            var center = transform.position + Vector3.up * (height * unit);
            lighting.SetVector("_BarLightOrigin",new Vector4(center.x,center.y,center.z,unit*hero.scale*sprite.pixelsPerUnit));
            Body.SetPropertyBlock(lighting);
        }
    }
}
