using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Bit.World
{
    // One glyph to draw.
    public struct GlyphInstance
    {
        public Vector3 position;   // local to the GlyphRenderer's transform
        public float size;
        public float glyph;        // 0 or 1
        public float brightness;
        public float phase;        // 0..1
        public float flicker;      // 0..1
        public float fall;         // 0 = normal. 1..2 = part of a rain column: its place in it, and flicker is the speed (rounds per second).
                                   // 3..4 = the rain passes through it now: 3 = the light is here, then it fades
                                   // 5..6 = the glyph itself falls (big digits far away): its place in the round, and flicker is the speed
    }

    // Draws many 0/1 glyphs in one draw call (no GameObject per glyph).
    // All glyphs are baked into one mesh (4 vertices each); Glyph.shader turns each one toward the camera
    // and animates it. Works on PC, WebGL2 and Android.
    // Other scripts (DataField now, Bit's body later) fill it with SetGlyphs().
    public class GlyphRenderer : MonoBehaviour
    {
        [SerializeField] Shader shader;
        [SerializeField] Color color = new Color32(0x52, 0x28, 0x90, 0xFF);
        [Tooltip("Random hue shift per glyph around the color. 0 = all the same, 0.5 = any hue.")]
        [SerializeField, Range(0f, 0.5f)] float hueVariation = 0.1f;
        [Tooltip("Glyphs closer than this keep full brightness.")]
        [SerializeField] float fadeNear = 6f;
        [Tooltip("Glyphs this far from the camera fade to black.")]
        [SerializeField] float fadeFar = 45f;
        [Tooltip("How far a glyph wanders from its home position.")]
        [SerializeField] float drift = 0.2f;
        [Tooltip("How often glyphs flip between 0 and 1.")]
        [SerializeField] float flipRate = 0.4f;

        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int HueVariationId = Shader.PropertyToID("_HueVariation");
        static readonly int FadeNearId = Shader.PropertyToID("_FadeNear");
        static readonly int FadeFarId = Shader.PropertyToID("_FadeFar");
        static readonly int DriftId = Shader.PropertyToID("_Drift");
        static readonly int FlipRateId = Shader.PropertyToID("_FlipRate");
        static readonly int SphereId = Shader.PropertyToID("_Sphere");
        static readonly int LeastLightId = Shader.PropertyToID("_LeastLight");
        static readonly int MainTexId = Shader.PropertyToID("_MainTex");

        static readonly Vector2[] Corners =
        {
            new Vector2(-0.5f, -0.5f), new Vector2(0.5f, -0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(-0.5f, 0.5f),
        };

        Mesh mesh;
        Material material;
        static Texture2D atlas; // the same for all
        int count;

        public int Count => count;

        // Multiplies the brightness of all glyphs. For blinking and pulsing.
        public float Intensity { get; set; } = 1f;

        // The part of its light that it keeps outside of the flashlight (see DataField). 0 = the dark covers it.
        public float LeastLight { get; set; }

        // Its glyphs are part of the wall, which is bent into a sphere (see WallSphere). Set it before SetGlyphs.
        public bool OnSphere { get; set; }

        // Sets the look from code, for objects created while the game runs.
        public void SetLook(Color color, float hueVariation, float fadeNear, float fadeFar, float drift, float flipRate)
        {
            this.color = color;
            this.hueVariation = hueVariation;
            this.fadeNear = fadeNear;
            this.fadeFar = fadeFar;
            this.drift = drift;
            this.flipRate = flipRate;
        }

        // Runs when the component is added in the editor: keeps a reference so builds include the shader.
        void Reset()
        {
            shader = Shader.Find("Bit/Glyph");
        }

        public void SetGlyphs(GlyphInstance[] glyphs)
        {
            count = glyphs == null ? 0 : glyphs.Length;
            if (mesh == null)
            {
                mesh = new Mesh { name = "Glyphs (runtime)" };
                mesh.MarkDynamic();
            }
            mesh.Clear();
            if (count == 0) return;

            int vertexCount = count * 4;
            var positions = new List<Vector3>(vertexCount);
            var data0 = new List<Vector4>(vertexCount);
            var data1 = new List<Vector4>(vertexCount);
            var indices = new int[count * 6];
            float maxReach = 0f;
            Vector3 low = Vector3.positiveInfinity, high = Vector3.negativeInfinity;
            Vector3 origin = transform.position;

            for (int i = 0; i < count; i++)
            {
                var g = glyphs[i];
                for (int c = 0; c < 4; c++)
                {
                    positions.Add(g.position);
                    data0.Add(new Vector4(Corners[c].x, Corners[c].y, g.size, g.glyph));
                    data1.Add(new Vector4(g.brightness, g.phase, g.flicker, g.fall));
                }
                int v = i * 4, t = i * 6;
                indices[t] = v; indices[t + 1] = v + 1; indices[t + 2] = v + 2;
                indices[t + 3] = v; indices[t + 4] = v + 2; indices[t + 5] = v + 3;
                maxReach = Mathf.Max(maxReach, g.position.magnitude + g.size);
                if (!OnSphere) continue;
                Vector3 bent = WallSphere.Bend(origin + g.position) - origin;
                low = Vector3.Min(low, bent);
                high = Vector3.Max(high, bent);
            }

            mesh.indexFormat = vertexCount > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(positions);
            mesh.SetUVs(0, data0);
            mesh.SetUVs(1, data1);
            mesh.SetIndices(indices, MeshTopology.Triangles, 0, false);
            // The shader moves vertices (billboard + drift), so give the bounds some margin.
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2f * (maxReach + drift + 1f));
            if (OnSphere) mesh.bounds = new Bounds((low + high) * 0.5f, high - low + Vector3.one * 2f * (drift + 1f));
        }

        bool EnsureMaterial()
        {
            if (material != null) return true;
            if (shader == null) shader = Shader.Find("Bit/Glyph");
            if (shader == null || !shader.isSupported)
            {
                Debug.LogError("[Glyphs] Shader 'Bit/Glyph' not found or not supported.");
                enabled = false;
                return false;
            }
            if (atlas == null) atlas = GlyphAtlas.Create();
            material = new Material(shader) { name = "Glyphs (runtime)" };
            material.SetTexture(MainTexId, atlas);
            return true;
        }

        void LateUpdate()
        {
            if (count == 0 || mesh == null || !EnsureMaterial()) return;

            material.SetColor(ColorId, color * Intensity);
            material.SetFloat(HueVariationId, hueVariation);
            material.SetFloat(FadeNearId, fadeNear);
            material.SetFloat(FadeFarId, fadeFar);
            material.SetFloat(DriftId, drift);
            material.SetFloat(FlipRateId, flipRate);
            material.SetFloat(LeastLightId, LeastLight);
            material.SetFloat(SphereId, OnSphere ? WallSphere.Radius : 0f);

            var rp = new RenderParams(material)
            {
                layer = gameObject.layer,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
            };
            Graphics.RenderMesh(rp, mesh, 0, transform.localToWorldMatrix);
        }

        void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
            if (material != null) Destroy(material);
        }
    }
}
