using System.Collections.Generic;
using UnityEngine;

namespace CircuitBuilder.Gameplay
{
    /// <summary>Cached runtime materials so procedurally built parts don't need material assets.</summary>
    public static class Materials
    {
        static readonly Dictionary<(Color, float), Material> cache = new();
        static Shader standard;

        public static Material Get(Color color, float metallic = 0f)
        {
            if (cache.TryGetValue((color, metallic), out var m) && m) return m;
            standard ??= Shader.Find("Standard");
            m = new Material(standard) { color = color };
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Glossiness", 0.5f);
            cache[(color, metallic)] = m;
            return m;
        }

        /// <summary>A unique material instance whose emission can be animated.</summary>
        public static Material Emissive(Color color)
        {
            standard ??= Shader.Find("Standard");
            var m = new Material(standard) { color = color };
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", Color.black);
            return m;
        }

        public static Material Transparent(Color color)
        {
            standard ??= Shader.Find("Standard");
            var m = new Material(standard) { color = color };
            m.SetFloat("_Mode", 3);
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_ALPHABLEND_ON");
            m.renderQueue = 3000;
            return m;
        }
    }
}
