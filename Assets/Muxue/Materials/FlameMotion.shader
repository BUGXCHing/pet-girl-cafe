Shader "PetGirlClub/Painted Flame Motion"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        [PerRendererData] _FireLevel ("Fire level", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="False" }
        Cull Off ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _FireLevel;
            struct Attributes { float4 position : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(input.position);
                output.uv = input.uv;
                return output;
            }

            float FireTongue(float3 paint)
            {
                return smoothstep(.66, .94, paint.r)
                    * smoothstep(.30, .60, paint.g)
                    * smoothstep(.18, .34, paint.r - paint.b);
            }

            fixed4 frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float t = _Time.y;
                float base = .36;
                float heatZone = smoothstep(.35, .54, uv.y) * (1 - smoothstep(.74, .91, uv.y));
                heatZone *= smoothstep(.25, .36, uv.x) * (1 - smoothstep(.66, .77, uv.x));
                float rise = max(0, uv.y - base);
                float2 shifted = uv;
                float wave = sin(uv.y * 32 - t * 11) + .45 * sin(uv.y * 51 + uv.x * 38 - t * 17);
                shifted.x += heatZone * rise * wave * (.11 + .10 * _FireLevel);
                shifted.y += heatZone * rise * (.65 * (1 - _FireLevel) + .28 * sin(t * 9 + uv.x * 23));
                fixed4 original = tex2D(_MainTex, uv);
                fixed4 warped = tex2D(_MainTex, shifted);
                // Include incoming and outgoing flame tips without dragging the dark surroundings.
                float movingFlame = max(FireTongue(original.rgb), FireTongue(warped.rgb));
                fixed4 paint = lerp(original, warped, movingFlame);
                paint.a *= (.40 + .60 * _FireLevel) * smoothstep(0, .23, _FireLevel);
                paint.rgb *= lerp(1, .92 + .08 * sin(t * 11 + uv.x * 20), movingFlame);
                return paint;
            }
            ENDCG
        }
    }
}
