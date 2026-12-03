Shader "PetGirlClub/Painted Sprite Light"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        [PerRendererData] _RoomRain ("Rain parameters", Vector) = (0,0,0,0)
        _Color ("Tint", Color) = (1,1,1,1)
        _ReceiveLight ("Additional light", Range(0,1)) = 0.16
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="True" }
        Cull Off ZWrite Off
        CGPROGRAM
        #pragma surface surf Lambert alpha:fade vertex:SpriteVertex nofog nolightmap nodynlightmap
        sampler2D _MainTex;
        fixed4 _Color;
        half _ReceiveLight;
        float4 _RoomRain;
        float4 _RoomDeskLamp;

        float RainPane(float2 uv)
        {
            float left = smoothstep(.16, .24, uv.x);
            float right = 1 - smoothstep(.72, .84, uv.x + max(0, uv.y - .67) * .56);
            float sill = smoothstep(.10, .18, uv.y - uv.x * .45);
            return left * right * sill;
        }

        float RainStreaks(float2 uv, float2 scale, float speed, float density)
        {
            float2 cells = (uv + float2(uv.y * .025, _Time.y * speed)) * scale;
            float2 id = floor(cells);
            float seed = frac(sin(dot(id, float2(12.9898, 78.233))) * 43758.5453);
            float2 within = frac(cells);
            float thin = 1 - smoothstep(.038, .12, abs(within.x - (.21 + .58 * seed)));
            float tail = smoothstep(.01, .22, within.y) * (1 - smoothstep(.39, .74, within.y));
            return thin * tail * step(1 - density, seed);
        }

        float3 DeskLampShade(float3 color, float2 world)
        {
            float2 relative = world - _RoomDeskLamp.xy;
            float2 shadeUV = (relative + float2(0, .05)) / float2(1.46, .81);
            float shade = 1 - smoothstep(.67, 1.10, length(shadeUV));
            float2 poolUV = (relative + float2(.64, 3.43)) / float2(4.20, 2.64);
            float pool = 1 - smoothstep(.05, 1, length(poolUV));
            float warm = smoothstep(.02, .25, color.r - color.b);
            float reduction = _RoomDeskLamp.w * (1 - _RoomDeskLamp.z);
            return color * (1 - reduction * (shade * float3(.78, .68, .58)
                + pool * warm * float3(.53, .44, .31)));
        }
        struct Input { float2 uv_MainTex; fixed4 tint; float3 worldPos; };
        void SpriteVertex(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input,o);
            o.tint = v.color * _Color;
            v.normal = float3(0,0,-1);
        }
        void surf(Input i, inout SurfaceOutput o)
        {
            fixed4 c = tex2D(_MainTex,i.uv_MainTex) * i.tint;
            c.rgb = DeskLampShade(c.rgb, i.worldPos.xy);
            if (_RoomRain.x > .001)
            {
                float2 uv = i.uv_MainTex;
                float amount = _RoomRain.x;
                float pane = RainPane(uv);
                float glazing = smoothstep(.025, .19, c.b);
                float rain = RainStreaks(uv, float2(128, 25), .35 + .37 * amount, .28 + .48 * amount);
                rain += RainStreaks(uv + .037, float2(173, 18), .55 + .43 * amount, .31 * amount);
                c.rgb = saturate(c.rgb + pane * rain * glazing * amount * float3(.29, .44, .59));
                if (_RoomRain.y > .001)
                {
                    float column = uv.x - _RoomRain.z;
                    float skyGlow = .54 + .46 * exp(-9 * column * column);
                    float segment = uv.y * 17;
                    float bend = lerp(sin(floor(segment) * 7.13), sin((floor(segment) + 1) * 7.13), frac(segment));
                    float boltX = _RoomRain.z + (uv.y - .7) * .09 + bend * .024;
                    float bolt = (1 - smoothstep(.0015, .006, abs(uv.x - boltX))) * smoothstep(.46, .58, uv.y);
                    // Transmit more sky light through the glass than through the dark mullions.
                    float transmission = pane * lerp(.08, 1, glazing);
                    float illumination = _RoomRain.y * transmission * (.64 * skyGlow + .28 * bolt);
                    c.rgb = lerp(c.rgb, float3(.81, .89, 1), illumination);
                }
            }
            o.Emission = c.rgb;
            o.Albedo = c.rgb * _ReceiveLight * (1-c.rgb*.55);
            o.Alpha = c.a;
        }
        ENDCG
    }
    Fallback "Sprites/Default"
}
