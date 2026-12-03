using UnityEngine;

namespace PetGirlClub
{
    public sealed class DeskLamp : MonoBehaviour
    {
        static readonly int Lamp = Shader.PropertyToID("_RoomDeskLamp");
        AmbientSound sound;
        Light bulb;
        float levelBlend;

        void Awake()
        {
            sound = GetComponent<AmbientSound>();
            var glow = new GameObject("Desk lamp glow");
            glow.transform.SetParent(transform, false);
            glow.transform.localPosition = new Vector3(.14f, .50f, -1.4f);
            bulb = glow.AddComponent<Light>();
            bulb.type = LightType.Point;
            bulb.color = new Color(1f, .69f, .38f);
            bulb.range = 5.2f;
            bulb.intensity = 0;
            bulb.renderMode = LightRenderMode.ForcePixel;
        }

        void LateUpdate()
        {
            int level = sound ? sound.Level : 0;
            float target = level == 2 ? 1 : level == 1 ? .47f : 0;
            levelBlend = Mathf.MoveTowards(levelBlend, target, 2.5f * Time.deltaTime);
            bulb.intensity = levelBlend * .72f;
            Vector3 shade = transform.TransformPoint(new Vector3(.12f, .75f, 0));
            Shader.SetGlobalVector(Lamp, new Vector4(shade.x, shade.y, levelBlend, 1));
        }

        void OnDisable()
        {
            if (bulb) bulb.intensity = 0;
            Shader.SetGlobalVector(Lamp, Vector4.zero);
        }
    }
}
