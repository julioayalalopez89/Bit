// Draws 0/1 glyphs as camera-facing quads.
// GlyphRenderer.cs bakes all glyphs into one mesh: 4 vertices per glyph, all at the glyph's center,
// with the glyph's data in the UVs. The vertex shader spreads each quad toward the camera (billboard),
// so it works on every target: PC, WebGL2 and Android (no storage buffers needed).
// Additive blend: glyphs glow on the dark background and need no sorting.
Shader "Bit/Glyph"
{
    Properties
    {
        _MainTex ("Glyph atlas (0 | 1)", 2D) = "white" {}
        _Color ("Color", Color) = (0.322, 0.157, 0.565, 1)
        _HueVariation ("Hue variation", Range(0, 0.5)) = 0.1
        _FadeNear ("Fade near", Float) = 6
        _FadeFar ("Fade far", Float) = 45
        _Drift ("Drift", Float) = 0.2
        _FlipRate ("Flip rate", Float) = 0.4
        _Sphere ("Radius of the wall sphere, 0 = flat", Float) = 0
        _LeastLight ("Light it keeps outside of the flashlight", Range(0, 1)) = 0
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _HueVariation;
                float _FadeNear;
                float _FadeFar;
                float _Drift;
                float _FlipRate;
                float _Sphere;
                float _LeastLight;
            CBUFFER_END

            // The player's character, set by Character.cs for all glyphs, so the rain can react to it.
            float4 _BitCenter;  // position in the world, seconds since its last wave
            float4 _BitTint;    // its color, 1 = there is a character

            // The player sees like with a flashlight, set by DataField.cs: where the light starts to fade, where it is dark
            // (1 = the nearest side of the screen).
            // zw: big digits in front of the wall as near as z keep _LeastLight there, and the ones farther than w keep nothing. x and y 0 = no flashlight.
            float4 _BitBeam;

            // Where that light is, set by DataField.cs. xy: from the middle of the screen, like above. z: size of its bright spot, w: how bright.
            float4 _BitLight;

            // 1 = on the Windows desktop, without a background (see DesktopWindow.cs).
            float _BitDesktop;

            struct Attributes
            {
                float4 positionOS : POSITION;  // glyph center (same for all 4 corners)
                float4 data0 : TEXCOORD0;      // corner.x, corner.y, size, glyph (0/1)
                float4 data1 : TEXCOORD1;      // brightness, phase, flicker, fall (0 = normal, 1..2 = place in a rain column, 3..4 = rain passing through a body)
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 color : TEXCOORD1;
            };

            float Hash(float n) { return frac(sin(n) * 43758.5453); }

            Varyings vert(Attributes v)
            {
                float2 corner = v.data0.xy;
                float size = v.data0.z;
                float baseGlyph = v.data0.w;
                float brightness = v.data1.x;
                float phase = v.data1.y;
                float flicker = v.data1.z;

                float t = _Time.y;
                float p = phase * 6.2832;

                // Slow drift around the home position.
                float3 local = v.positionOS.xyz + _Drift * float3(
                    sin(t * 0.13 + p),
                    sin(t * 0.11 + p * 1.7),
                    cos(t * 0.09 + p * 2.3));

                float3 center = TransformObjectToWorld(local);

                // Bends the flat wall into a sphere around the camera. The same as WallSphere.Bend.
                if (_Sphere > 0.0)
                {
                    float turn = center.x / _Sphere, rise = center.y / _Sphere;
                    center = float3(0.0, 0.0, -_Sphere) + (_Sphere + center.z) * float3(sin(turn) * cos(rise), sin(rise), cos(turn) * cos(rise));
                }

                // Billboard: spread the corner along the camera's right/up vectors.
                float3 right = UNITY_MATRIX_V[0].xyz;
                float3 up = UNITY_MATRIX_V[1].xyz;
                float3 world = center + (right * corner.x + up * corner.y) * size;

                // Occasional bit flip: in some time slots the glyph shows the other digit.
                float slot = floor(t * _FlipRate * (0.5 + flicker) + phase * 17.0);
                float flipped = step(0.85, Hash(slot + phase * 101.0));
                float glyph = abs(baseGlyph - flipped);

                // Brightness flicker and depth fade (far glyphs get darker).
                float wave = 0.75 + 0.25 * sin(t * (1.0 + flicker * 3.0) + p);
                float dist = distance(GetCameraPositionWS(), center);
                float fade = 1.0 - saturate((dist - _FadeNear) / max(0.001, _FadeFar - _FadeNear));

                // Each glyph keeps its own slightly different hue (from its phase, so it never changes).
                float3 hsv = RgbToHsv(_Color.rgb);
                hsv.x = frac(hsv.x + 1.0 + (Hash(phase * 57.0 + 3.0) * 2.0 - 1.0) * _HueVariation);
                float3 tint = HsvToRgb(hsv);

                // Rain: a light falls down the column (flicker = speed) and leaves a trail that fades above it.
                float behind = frac(v.data1.w + t * flicker);
                float rain = step(0.5, v.data1.w) * step(v.data1.w, 2.5);
                float head = exp(-behind * 90.0);
                tint = lerp(tint, tint + head * float3(0.25, 0.25, 0.25), rain);
                brightness *= lerp(1.0, 0.13 + exp(-behind * 6.0), rain);

                // The rain around the character takes its color, and is darker right behind it so it stays easy to see.
                // When it jumps or calls, a wave of its light runs through the rain.
                float3 eye = GetCameraPositionWS();
                float away = acos(clamp(dot(normalize(center - eye), normalize(_BitCenter.xyz - eye)), -1.0, 1.0));
                float near = exp(-away * away * 7.0) * _BitTint.w * rain;
                float age = _BitCenter.w;
                float ring = (away - age * 0.75) * 12.0;
                float wave1 = exp(-ring * ring) * saturate(1.0 - age / 1.4) * _BitTint.w * rain;
                tint = lerp(tint, _BitTint.rgb, saturate(near * 0.6 + wave1));
                float dark = _Sphere > 0.0 ? 0.45 : 0.75; // the big digits are in front of it
                brightness *= 1.0 - dark * exp(-away * away * 30.0) * _BitTint.w * rain;
                brightness += wave1 * 0.12;

                // The same rain falls through a body: a green light goes down each of its columns.
                float through = step(2.5, v.data1.w) * exp(-(v.data1.w - 3.0) * 9.0);
                tint = lerp(tint, float3(0.45, 1.0, 0.6), through * 0.75);
                brightness += through * 0.7 * step(0.01, brightness); // a dark bit, like an eye, stays dark

                // The light of the flashlight is round, whatever the shape of the screen.
                if (_BitBeam.y > 0.0)
                {
                    // Without the projection's sign, because y is upside down on some systems.
                    float3 seen = TransformWorldToView(center);
                    float2 onScreen = seen.xy * abs(float2(UNITY_MATRIX_P[0][0], UNITY_MATRIX_P[1][1])) / max(0.01, -seen.z);
                    float2 fromLight = onScreen * _ScreenParams.xy / min(_ScreenParams.x, _ScreenParams.y) - _BitLight.xy;
                    float light = 1.0 - smoothstep(_BitBeam.x, _BitBeam.y, length(fromLight));
                    float spot = exp(-dot(fromLight, fromLight) / max(0.001, _BitLight.z * _BitLight.z)) * _BitLight.w * step(0.0, -seen.z);
                    brightness += spot * rain * step(0.001, _Sphere); // only the digits of the wall
                    float nearest = saturate((_BitBeam.w - length(v.positionOS.xz)) / max(0.01, _BitBeam.w - _BitBeam.z));
                    brightness *= max(light, _LeastLight * (_Sphere > 0.0 ? 1.0 : nearest));
                }

                Varyings o;
                o.positionCS = TransformWorldToHClip(world);
                o.uv = float2((glyph + corner.x + 0.5) * 0.5, corner.y + 0.5);
                o.color = tint * brightness * wave * fade;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half a = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a;
                if (_BitDesktop < 0.5) return half4(i.color * a, a);

                // Over other programs: a digit as dark as the background of the game is not there at all, and the
                // others get a dark border, so they can be read over a white window too.
                float2 pixel = float2(0.7 / 16.0, 0.7 / 8.0);
                float cell = floor(i.uv.x * 2.0) * 0.5;
                half border = a;
                for (int n = 0; n < 8; n++)
                {
                    float2 way = float2(cos(n * 0.7854), sin(n * 0.7854));
                    float2 uv = i.uv + way * pixel;
                    uv.x = clamp(uv.x, cell + 0.01, cell + 0.49);
                    border = max(border, SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).a * 0.8);
                }
                half shown = saturate(max(i.color.r, max(i.color.g, i.color.b)) * 3.0);
                return half4(i.color * a, border * shown);
            }
            ENDHLSL
        }
    }
}
