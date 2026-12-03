using UnityEngine;

namespace PetGirlClub
{
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class HearthFlame : MonoBehaviour
    {
        static readonly int Fire = Shader.PropertyToID("_FireLevel");
        public Light firelight;
        [Range(0, 8)] public float fullIntensity = 1.65f;

        AmbientSound hearth;
        SpriteRenderer flame;
        MaterialPropertyBlock properties;
        float amount;

        void Awake()
        {
            hearth = GetComponentInParent<AmbientSound>();
            flame = GetComponent<SpriteRenderer>();
            properties = new MaterialPropertyBlock();
        }

        void LateUpdate()
        {
            int level = hearth ? hearth.Level : 0;
            float target = level == 2 ? 1 : level == 1 ? .43f : 0;
            amount = Mathf.MoveTowards(amount, target, 2.2f * Time.deltaTime);
            float flicker = .92f + .06f * Mathf.Sin(Time.time * 11f) + .02f * Mathf.Sin(Time.time * 19f);
            if (firelight) firelight.intensity = fullIntensity * amount * flicker;
            flame.enabled = amount > .005f;
            if (!flame.enabled) return;
            flame.GetPropertyBlock(properties);
            properties.SetFloat(Fire, amount);
            flame.SetPropertyBlock(properties);
        }
    }
}
