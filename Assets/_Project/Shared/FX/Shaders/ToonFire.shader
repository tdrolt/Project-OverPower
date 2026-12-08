// Flat-coloured fire for particles: the sheet's grey value is each flame's heat (0 at its edge, 1 in its hot middle) and its alpha the
// shape; the heat, wavered by a scrolling noise, is cut into three flat bands of the particle's colour - a darker rim, the colour
// itself and a pale hot heart - with a crisp anti-aliased edge. A dying flame (its colour's alpha falling) shrinks to its heart instead
// of turning see-through. _BaseColor is the glow (FlameLook sets it per renderer); 1 is the plain colour, more blooms.
// Plain HLSL, no compute and no derivatives beyond fwidth: it builds for WebGL 2.
Shader "Overpower/Toon Fire"
{
    Properties
    {
        _BaseMap ("Fire sheet (grey = heat, alpha = shape)", 2D) = "white" {}
        _BaseColor ("Glow", Color) = (1, 1, 1, 1)
        _GlowScale ("Glow scale (times the glow FlameLook sets)", Range(0, 2)) = 1
        _Edge ("Heat where the flame starts", Range(0, 1)) = 0.05
        _BodyFrom ("Heat where the rim turns into the body", Range(0, 1)) = 0.26
        _HeartFrom ("Heat where the body turns into the heart", Range(0, 1)) = 0.7
        _Deepen ("Deepen: the flame's colour raised to this power, so pale team colours still burn", Range(1, 3)) = 1.6
        _RimShade ("Rim: share of the flame's colour", Range(0, 1)) = 0.5
        _HeartColor ("Heart colour", Color) = (1, 0.93, 0.62, 1)
        _HeartMix ("Heart: how far toward the heart colour", Range(0, 1)) = 0.7
        _NoiseScale ("Waver: noise cells per metre", Float) = 2.2
        _NoiseSpeed ("Waver: rise speed (m/s)", Float) = 1.6
        _NoiseAmount ("Waver: how much it bites into the heat", Range(0, 0.5)) = 0.14
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Pass
        {
            Name "ToonFire"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _GlowScale;
                half _Edge;
                half _BodyFrom;
                half _HeartFrom;
                half _Deepen;
                half _RimShade;
                half4 _HeartColor;
                half _HeartMix;
                float _NoiseScale;
                float _NoiseSpeed;
                half _NoiseAmount;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.color = input.color;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), u.x), u.y);
            }

            half Band(half value, half from, half width)
            {
                return smoothstep(from - width, from + width, value);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 sheet = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                // The noise rises through the world, so neighbouring flames waver together like one fire.
                float2 at = float2(input.positionWS.x + input.positionWS.z, input.positionWS.y) * _NoiseScale;
                at.y -= _Time.y * _NoiseSpeed * _NoiseScale;
                float waver = Noise(at) * 0.65 + Noise(at * 2.3 + 17.0) * 0.35;
                half heat = sheet.r * sheet.a - (waver - 0.5) * _NoiseAmount;
                half width = max(fwidth(heat) * 0.75, 0.004);
                // Dying eats in from the edge, slowly at first: a flame at half its life's strength has lost only its outer rim.
                half dying = 1.0 - saturate(input.color.a);
                half edge = _Edge + dying * dying * (1.0 - _Edge);

                half shown = Band(heat, edge, width);
                half body = Band(heat, _BodyFrom, width);
                half heart = Band(heat, _HeartFrom, width);
                half3 own = pow(max(input.color.rgb, 0.0001), _Deepen);
                half3 colour = lerp(own * _RimShade, own, body);
                colour = lerp(colour, lerp(own, _HeartColor.rgb, _HeartMix), heart);
                return half4(colour * _BaseColor.rgb * _GlowScale, shown);
            }
            ENDHLSL
        }
    }
}
