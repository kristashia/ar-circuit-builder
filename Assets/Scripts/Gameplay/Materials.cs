using System.Collections.Generic;
using UnityEngine;

namespace CircuitBuilder.Gameplay
{
    /// <summary>Cached runtime URP materials so procedurally built parts don't need material assets.</summary>
    public static class Materials
    {
        static readonly Dictionary<(Color, float), Material> cache = new();
        static Shader stylized, glass, glow;
        static Shader Stylized => stylized ??= Shader.Find("CB/Stylized");
        static Shader Glass => glass ??= Shader.Find("CB/Glass");
        static Shader GlowShader => glow ??= Shader.Find("CB/Glow");

        /// <summary>Lit material. Metallic parts get a tighter, brighter highlight.</summary>
        public static Material Get(Color color, float metallic = 0f)
        {
            if (cache.TryGetValue((color, metallic), out var m) && m) return m;
            m = new Material(Stylized) { color = color };
            m.SetFloat("_Gloss", Mathf.Lerp(0.3f, 0.9f, metallic));
            m.SetFloat("_Rim", Mathf.Lerp(0.2f, 0.45f, metallic));
            cache[(color, metallic)] = m;
            return m;
        }

        public static Material VertexLit(float gloss = 0.3f)
        {
            var m = new Material(Stylized);
            m.SetFloat("_UseVertexColor", 1);
            m.SetFloat("_Gloss", gloss);
            return m;
        }

        public static Material Textured(Texture2D tex, float gloss = 0.3f)
        {
            var m = new Material(Stylized) { mainTexture = tex };
            m.SetFloat("_Gloss", gloss);
            return m;
        }

        /// <summary>A unique material instance whose emission can be animated.</summary>
        public static Material Emissive(Color color)
        {
            var m = new Material(Stylized) { color = color };
            m.SetColor("_EmissionColor", Color.black);
            m.SetFloat("_Gloss", 0.6f);
            return m;
        }

        /// <summary>Unique glass material; its _EmissionColor can be animated for glowing parts.</summary>
        public static Material Transparent(Color color)
        {
            var m = new Material(Glass) { color = color };
            m.SetColor("_EmissionColor", Color.black);
            return m;
        }

        /// <summary>Additive glow. Shape: 0 plain, 1 ring, 2 beam, 3 soft dot.</summary>
        public static Material Glow(Color color, float shape = 3)
        {
            var m = new Material(GlowShader);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Shape", shape);
            return m;
        }
    }
}
