// Draws 0/1 glyphs as camera-facing quads, one instance per glyph.
// Instance data comes from a StructuredBuffer filled by GlyphRenderer.cs.
// Additive blend: glyphs glow on the dark background and need no sorting.
Shader "Bit/Glyph"
{
    Properties
    {
        _MainTex ("Glyph atlas (0 | 1)", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }

        Pass
        {
            Name "Glyphs"
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // Must match GlyphInstance in GlyphRenderer.cs (8 floats).
            struct Glyph
            {
                float3 position;   // local to the renderer's transform
                float size;        // world units
                float glyph;       // 0 or 1
                float brightness;  // multiplies _Color
                float phase;       // 0..1, random per glyph
                float flicker;     // 0..1, how restless this glyph is
            };

            StructuredBuffer<Glyph> _Glyphs;
            float4x4 _LocalToWorld;
            float4 _Color;
            float _FadeNear;
            float _FadeFar;
            float _Drift;
            float _FlipRate;

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 color : TEXCOORD1;
            };

            static const float2 Corners[6] =
            {
                float2(-0.5, -0.5), float2(0.5, -0.5), float2(0.5, 0.5),
                float2(-0.5, -0.5), float2(0.5, 0.5), float2(-0.5, 0.5)
            };

            float Hash(float n) { return frac(sin(n) * 43758.5453); }

            Varyings vert(uint vertexID : SV_VertexID, uint instanceID : SV_InstanceID)
            {
                Glyph g = _Glyphs[instanceID];
                float t = _Time.y;
                float p = g.phase * 6.2832;

                // Slow drift around the home position.
                float3 local = g.position + _Drift * float3(
                    sin(t * 0.13 + p),
                    sin(t * 0.11 + p * 1.7),
                    cos(t * 0.09 + p * 2.3));
                float3 center = mul(_LocalToWorld, float4(local, 1.0)).xyz;

                // Billboard: build the quad from the camera's right/up vectors.
                float2 c = Corners[vertexID];
                float3 right = UNITY_MATRIX_V[0].xyz;
                float3 up = UNITY_MATRIX_V[1].xyz;
                float3 world = center + (right * c.x + up * c.y) * g.size;

                // Occasional bit flip: in some time slots the glyph shows the other digit.
                float slot = floor(t * _FlipRate * (0.5 + g.flicker) + g.phase * 17.0);
                float flipped = step(0.85, Hash(slot + g.phase * 101.0));
                float glyph = abs(g.glyph - flipped);

                // Brightness flicker and depth fade (far glyphs get darker).
                float wave = 0.75 + 0.25 * sin(t * (1.0 + g.flicker * 3.0) + p);
                float dist = distance(GetCameraPositionWS(), center);
                float fade = 1.0 - saturate((dist - _FadeNear) / max(0.001, _FadeFar - _FadeNear));

                Varyings o;
                o.positionCS = TransformWorldToHClip(world);
                o.uv = float2((glyph + c.x + 0.5) * 0.5, c.y + 0.5);
                o.color = _Color.rgb * g.brightness * wave * fade;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half a = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a;
                return half4(i.color * a, a);
            }
            ENDHLSL
        }
    }
}
