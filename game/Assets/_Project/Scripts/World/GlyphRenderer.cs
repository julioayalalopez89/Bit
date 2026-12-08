using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace Bit.World
{
    // One glyph to draw. Layout must match struct Glyph in Glyph.shader.
    [StructLayout(LayoutKind.Sequential)]
    public struct GlyphInstance
    {
        public Vector3 position;   // local to the GlyphRenderer's transform
        public float size;
        public float glyph;        // 0 or 1
        public float brightness;
        public float phase;        // 0..1
        public float flicker;      // 0..1

        public const int Stride = 8 * sizeof(float);
    }

    // Draws many 0/1 glyphs in one GPU-instanced call (no GameObject per glyph).
    // Other scripts (DataField now, Bit's body later) fill it with SetGlyphs().
    public class GlyphRenderer : MonoBehaviour
    {
        [SerializeField] Shader shader;
        [SerializeField] Color color = new Color32(0x1D, 0x4A, 0x2C, 0xFF);
        [Tooltip("Glyphs closer than this keep full brightness.")]
        [SerializeField] float fadeNear = 6f;
        [Tooltip("Glyphs this far from the camera fade to black.")]
        [SerializeField] float fadeFar = 45f;
        [Tooltip("How far a glyph wanders from its home position.")]
        [SerializeField] float drift = 0.2f;
        [Tooltip("How often glyphs flip between 0 and 1.")]
        [SerializeField] float flipRate = 0.4f;
        [Tooltip("Size of the culling box around this object. Must contain every glyph.")]
        [SerializeField] float boundsSize = 200f;

        static readonly int GlyphsId = Shader.PropertyToID("_Glyphs");
        static readonly int LocalToWorldId = Shader.PropertyToID("_LocalToWorld");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int FadeNearId = Shader.PropertyToID("_FadeNear");
        static readonly int FadeFarId = Shader.PropertyToID("_FadeFar");
        static readonly int DriftId = Shader.PropertyToID("_Drift");
        static readonly int FlipRateId = Shader.PropertyToID("_FlipRate");
        static readonly int MainTexId = Shader.PropertyToID("_MainTex");

        GraphicsBuffer buffer;
        Material material;
        Texture2D atlas;
        int count;

        public int Count => count;

        // Runs when the component is added in the editor: keeps a reference so builds include the shader.
        void Reset()
        {
            shader = Shader.Find("Bit/Glyph");
        }

        public void SetGlyphs(GlyphInstance[] glyphs)
        {
            count = glyphs == null ? 0 : glyphs.Length;
            if (count == 0) return;

            if (buffer == null || buffer.count < count)
            {
                if (buffer != null) buffer.Release();
                buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, count, GlyphInstance.Stride);
            }
            buffer.SetData(glyphs, 0, 0, count);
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
            atlas = GlyphAtlas.Create();
            material = new Material(shader) { name = "Glyphs (runtime)" };
            material.SetTexture(MainTexId, atlas);
            return true;
        }

        void LateUpdate()
        {
            if (count == 0 || buffer == null || !EnsureMaterial()) return;

            material.SetBuffer(GlyphsId, buffer);
            material.SetMatrix(LocalToWorldId, transform.localToWorldMatrix);
            material.SetColor(ColorId, color);
            material.SetFloat(FadeNearId, fadeNear);
            material.SetFloat(FadeFarId, fadeFar);
            material.SetFloat(DriftId, drift);
            material.SetFloat(FlipRateId, flipRate);

            var rp = new RenderParams(material)
            {
                worldBounds = new Bounds(transform.position, Vector3.one * boundsSize),
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
            };
            Graphics.RenderPrimitives(rp, MeshTopology.Triangles, 6, count);
        }

        void OnDestroy()
        {
            if (buffer != null) buffer.Release();
            buffer = null;
            if (material != null) Destroy(material);
            if (atlas != null) Destroy(atlas);
        }
    }
}
