using UnityEngine;

namespace PetGirlClub
{
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class WindowRain : MonoBehaviour
    {
        static readonly int Rain = Shader.PropertyToID("_RoomRain");
        SpriteRenderer glass;
        AmbientSound sound;
        MaterialPropertyBlock properties;
        float amount;
        float nextFlash;
        float flashStart = -10;
        float flashX;
        bool wasHeavy;

        void Awake()
        {
            glass = GetComponent<SpriteRenderer>();
            sound = GetComponent<AmbientSound>();
            properties = new MaterialPropertyBlock();
        }

        void LateUpdate()
        {
            int level = sound ? sound.Level : 0;
            float target = level == 2 ? 1f : level == 1 ? .44f : 0;
            amount = Mathf.MoveTowards(amount, target, Time.deltaTime * 2.5f);
            bool heavy = level == 2;
            float now = Time.time;
            if (heavy && !wasHeavy)
            {
                flashStart = -10f;
                nextFlash = now + .35f;
            }
            if (heavy && now >= nextFlash)
            {
                flashStart = now;
                flashX = Random.Range(.39f, .66f);
                nextFlash = now + Random.Range(6.5f, 9f);
            }
            wasHeavy = heavy;
            float elapsed = now - flashStart;
            float flash = heavy
                ? Mathf.SmoothStep(0, 1, elapsed / .18f) *
                  (1 - Mathf.SmoothStep(0, 1, (elapsed - .32f) / .83f))
                : 0;
            glass.GetPropertyBlock(properties);
            properties.SetVector(Rain, new Vector4(amount, flash, flashX, 0));
            glass.SetPropertyBlock(properties);
        }
    }
}
