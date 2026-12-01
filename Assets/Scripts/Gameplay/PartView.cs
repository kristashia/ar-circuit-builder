using System.Collections.Generic;
using CircuitBuilder.Simulation;
using UnityEngine;

namespace CircuitBuilder.Gameplay
{
    /// <summary>Procedural 3D visual for one circuit element, including animated current-flow dots.</summary>
    public sealed class PartView : MonoBehaviour
    {
        public CircuitElement Element { get; private set; }
        public bool Burnt;

        CircuitBoard board;
        Material glowMat, coreMat;
        Renderer halo;
        readonly List<Transform> labels = new();
        Camera cam;
        Light glowLight;
        Transform lever;
        Renderer bodyRenderer;
        Color baseBodyColor;
        readonly List<Transform> flowDots = new();
        float flowPhase;
        float length;

        public void Init(CircuitBoard owner, CircuitElement element)
        {
            board = owner;
            Element = element;
            Rebuild();
        }

        void Rebuild()
        {
            for (int i = transform.childCount - 1; i >= 0; i--) Destroy(transform.GetChild(i).gameObject);
            flowDots.Clear();
            labels.Clear();
            glowLight = null; lever = null; glowMat = null; coreMat = null; bodyRenderer = null; halo = null;

            Vector3 pa = board.NodeLocalPosition(Element.NodeA), pb = board.NodeLocalPosition(Element.NodeB);
            length = Vector3.Distance(pa, pb);
            transform.localPosition = (pa + pb) * 0.5f;
            transform.localRotation = Quaternion.LookRotation(pb - pa, Vector3.up);
            float half = length * 0.5f;

            switch (Element.Kind)
            {
                case ElementKind.Wire:
                {
                    var insulation = WireColors[Mathf.Abs(Element.Id.GetHashCode()) % WireColors.Length];
                    bodyRenderer = Part("Wire", MeshKit.Loft(32, 10, t => Mathf.Lerp(-half, half, t),
                        (t, a) => { float r = Tip(t) ? 0.0012f : 0.0022f; return new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r + 0.002f + Mathf.Sin(Mathf.PI * t) * 0.012f); },
                        (t, a, p) => Tip(t) ? Silver : MeshKit.Shade(insulation, 0.85f + 0.3f * Mathf.Sin(a))), Materials.VertexLit(0.6f));
                    break;
                }
                case ElementKind.Resistor:
                {
                    Lead(-half, half, 0.006f);
                    float body = length * 0.42f, r0 = 0.0042f;
                    var bands = BandColors(Element.Value);
                    bodyRenderer = Part("Resistor", MeshKit.Loft(48, 16, t => Mathf.Lerp(-body * 0.5f, body * 0.5f, t),
                        (t, a) =>
                        {
                            float bulge = Mathf.Exp(-Mathf.Pow((t - 0.1f) / 0.08f, 2)) + Mathf.Exp(-Mathf.Pow((t - 0.9f) / 0.08f, 2));
                            float r = r0 * (0.82f + 0.3f * bulge) * Mathf.Min(1f, Mathf.Min(t, 1 - t) * 30f + 0.3f);
                            return new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r + 0.006f);
                        },
                        (t, a, p) =>
                        {
                            float[] at = { 0.24f, 0.36f, 0.48f, 0.78f };
                            for (int i = 0; i < 4; i++) if (Mathf.Abs(t - at[i]) < 0.04f) return bands[i];
                            return MeshKit.Shade(new Color(0.86f, 0.76f, 0.56f), 0.9f + 0.15f * Mathf.Sin(a));
                        }), Materials.VertexLit(0.45f));
                    break;
                }
                case ElementKind.Bulb:
                {
                    Lead(-half, half, 0.003f);
                    Part("Socket", Upright(MeshKit.Loft(24, 18, t => t * 0.016f,
                        (t, a) => { float r = 0.0085f + Mathf.Sin(t * Mathf.PI * 10f) * 0.0008f; return new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r); },
                        (t, a, p) => t < 0.12f ? new Color(0.15f, 0.15f, 0.15f) : MeshKit.Shade(Silver, 0.8f + 0.4f * Mathf.Sin(t * Mathf.PI * 10f)))), Materials.VertexLit(0.9f));
                    glowMat = Materials.Transparent(new Color(0.9f, 0.95f, 1f, 0.3f));
                    bodyRenderer = Part("Glass", Upright(MeshKit.Loft(28, 24, t => 0.015f + t * 0.04f,
                        (t, a) => { float r = Mathf.Lerp(0.007f, 0.019f, Mathf.SmoothStep(0, 1, t * 2.2f)) * Mathf.Sqrt(Mathf.Clamp01((1 - t) * 1.6f)) + 0.0001f; return new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r); },
                        (t, a, p) => Color.white)), glowMat);
                    coreMat = Materials.Emissive(new Color(0.35f, 0.3f, 0.25f));
                    for (int side = -1; side <= 1; side += 2)
                        Part("Support", Upright(MeshKit.Loft(2, 6, t => 0.015f + t * 0.019f, (t, a) => new Vector2(Mathf.Cos(a) * 0.0004f + side * 0.0045f, Mathf.Sin(a) * 0.0004f), (t, a, p) => Silver)), Materials.VertexLit(0.8f));
                    var filament = Part("Filament", MeshKit.Loft(60, 6, t => Mathf.Lerp(-0.0045f, 0.0045f, t),
                        (t, a) => new Vector2(Mathf.Cos(a) * 0.0005f + Mathf.Cos(t * Mathf.PI * 16f) * 0.0012f, Mathf.Sin(a) * 0.0005f + Mathf.Sin(t * Mathf.PI * 16f) * 0.0012f + 0.034f),
                        (t, a, p) => Color.white), coreMat);
                    filament.transform.localRotation = Quaternion.Euler(0, 90, 0);
                    halo = Halo(new Vector3(0, 0.035f, 0), 0.14f, new Color(1f, 0.8f, 0.45f, 0f));
                    var lightGo = new GameObject("Glow");
                    lightGo.transform.SetParent(transform, false);
                    lightGo.transform.localPosition = new Vector3(0, 0.035f, 0);
                    glowLight = lightGo.AddComponent<Light>();
                    glowLight.type = LightType.Point;
                    glowLight.range = 0.3f;
                    glowLight.color = new Color(1f, 0.82f, 0.5f);
                    glowLight.intensity = 0;
                    break;
                }
                case ElementKind.Led:
                {
                    Lead(-half, half, 0.003f);
                    Part("Rim", Upright(MeshKit.Loft(2, 20, t => 0.003f + t * 0.002f, (t, a) => new Vector2(Mathf.Cos(a) * 0.0068f, Mathf.Sin(a) * 0.0068f), (t, a, p) => new Color(0.75f, 0.12f, 0.1f))), Materials.VertexLit(0.7f));
                    coreMat = Materials.Emissive(new Color(0.25f, 0.05f, 0.05f));
                    Box(new Vector3(0, 0.009f, 0), new Vector3(0.0025f, 0.0015f, 0.0025f), coreMat);
                    glowMat = Materials.Transparent(new Color(1f, 0.15f, 0.12f, 0.45f));
                    bodyRenderer = Part("Dome", Upright(MeshKit.Loft(20, 20, t => 0.005f + t * 0.012f,
                        (t, a) => { float r = 0.0056f * (t < 0.6f ? 1f : Mathf.Sqrt(Mathf.Max(0.0001f, 1 - Mathf.Pow((t - 0.6f) / 0.4f, 2)))); return new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r); },
                        (t, a, p) => Color.white)), glowMat);
                    Box(new Vector3(0, 0.0035f, half * 0.55f), new Vector3(0.007f, 0.0015f, 0.0025f), Materials.Get(new Color(0.1f, 0.1f, 0.1f))); // cathode side
                    halo = Halo(new Vector3(0, 0.014f, 0), 0.09f, new Color(1f, 0.15f, 0.08f, 0f));
                    break;
                }
                case ElementKind.Battery:
                {
                    float body = length * 0.78f, r = 0.0125f;
                    bodyRenderer = Part("Cell", MeshKit.Loft(40, 24, t => Mathf.Lerp(-body * 0.5f, body * 0.5f, t),
                        (t, a) => { float e = Mathf.Min(1f, Mathf.Min(t, 1 - t) * 25f + 0.85f); return new Vector2(Mathf.Cos(a) * r * e, Mathf.Sin(a) * r * e + r + 0.001f); },
                        (t, a, p) =>
                        {
                            float shade = 0.85f + 0.25f * Mathf.Sin(a);
                            if (t < 0.03f || t > 0.97f) return MeshKit.Shade(Silver, shade);
                            if (t < 0.32f) return MeshKit.Shade(new Color(0.9f, 0.55f, 0.12f), shade); // + end
                            return MeshKit.Shade(new Color(0.08f, 0.08f, 0.09f), shade);
                        }), Materials.VertexLit(0.6f));
                    Part("Terminal", MeshKit.Loft(2, 14, t => -body * 0.5f - t * 0.004f, (t, a) => new Vector2(Mathf.Cos(a) * 0.004f, Mathf.Sin(a) * 0.004f + r + 0.001f), (t, a, p) => Silver), Materials.VertexLit(0.9f));
                    Lead(-half, -body * 0.5f, 0.003f);
                    Lead(body * 0.5f, half, 0.003f);
                    Label("+", new Vector3(0, 2 * r + 0.0025f, -body * 0.36f), new Color(1f, 0.95f, 0.85f), 0.0018f);
                    Label($"{Element.Value:0}V", new Vector3(0, 2 * r + 0.0025f, body * 0.08f), new Color(1f, 0.75f, 0.2f), 0.0016f);
                    Label("−", new Vector3(0, 2 * r + 0.0025f, body * 0.4f), new Color(0.7f, 0.85f, 1f), 0.0018f);
                    break;
                }
                case ElementKind.Switch:
                {
                    Lead(-half, -length * 0.22f, 0.003f);
                    Lead(length * 0.22f, half, 0.003f);
                    bodyRenderer = Box(new Vector3(0, 0.003f, 0), new Vector3(0.018f, 0.005f, length * 0.5f), Materials.Get(new Color(0.18f, 0.2f, 0.24f)));
                    foreach (float z in new[] { -length * 0.2f, length * 0.2f })
                        Part("Post", Upright(MeshKit.Loft(4, 12, t => 0.005f + t * 0.006f, (t, a) => new Vector2(Mathf.Cos(a) * 0.0025f, Mathf.Sin(a) * 0.0025f + z), (t, a, p) => new Color(0.85f, 0.65f, 0.3f))), Materials.VertexLit(0.9f));
                    var pivot = new GameObject("LeverPivot").transform;
                    pivot.SetParent(transform, false);
                    pivot.localPosition = new Vector3(0, 0.011f, -length * 0.2f);
                    var arm = Box(new Vector3(0, 0, length * 0.2f), new Vector3(0.004f, 0.0025f, length * 0.42f), Materials.Get(Silver, 1f));
                    arm.transform.SetParent(pivot, false);
                    var knob = Sphere(new Vector3(0, 0.002f, length * 0.25f), 0.009f, Materials.Get(new Color(0.9f, 0.15f, 0.15f), 0.3f));
                    knob.transform.SetParent(pivot, false);
                    lever = pivot;
                    break;
                }
            }
            if (bodyRenderer) baseBodyColor = bodyRenderer.sharedMaterial.color;

            var dotColor = Element.Kind == ElementKind.Led ? new Color(1f, 0.5f, 0.3f) : new Color(1f, 0.85f, 0.3f);
            for (int i = 0; i < 4; i++)
            {
                var dot = Halo(Vector3.zero, 0.014f, new Color(dotColor.r * 2.5f, dotColor.g * 2.5f, dotColor.b * 2.5f, 1f)).transform;
                dot.name = "Flow";
                Sphere(Vector3.zero, 0.25f, Materials.Get(Color.white)).transform.SetParent(dot, false);
                dot.gameObject.SetActive(false);
                flowDots.Add(dot);
            }
        }

        static readonly Color Silver = new(0.78f, 0.8f, 0.83f);
        static readonly Color[] WireColors = { new(0.9f, 0.2f, 0.18f), new(0.15f, 0.45f, 0.95f), new(0.15f, 0.75f, 0.35f), new(0.98f, 0.8f, 0.15f), new(1f, 0.5f, 0.1f), new(0.6f, 0.3f, 0.9f) };
        static readonly Color[] CodeColors = { new(0.05f, 0.05f, 0.05f), new(0.45f, 0.22f, 0.08f), new(0.85f, 0.1f, 0.1f), new(1f, 0.5f, 0.05f), new(1f, 0.9f, 0.1f),
                                               new(0.1f, 0.65f, 0.2f), new(0.1f, 0.3f, 0.9f), new(0.55f, 0.2f, 0.8f), new(0.5f, 0.5f, 0.5f), new(0.95f, 0.95f, 0.95f) };

        static bool Tip(float t) => t < 0.06f || t > 0.94f;

        /// <summary>Standard 4-band resistor colour code: two digits, multiplier, gold tolerance.</summary>
        static Color[] BandColors(double ohms)
        {
            int exp = Mathf.Max(0, Mathf.FloorToInt(Mathf.Log10((float)ohms)) - 1);
            int digits = Mathf.RoundToInt((float)(ohms / System.Math.Pow(10, exp)));
            return new[] { CodeColors[digits / 10 % 10], CodeColors[digits % 10], CodeColors[Mathf.Min(exp, 9)], new Color(0.85f, 0.65f, 0.2f) };
        }

        static Mesh Upright(Mesh m)
        {
            var v = m.vertices;
            for (int i = 0; i < v.Length; i++) v[i] = new Vector3(v[i].x, v[i].z, -v[i].y);
            m.vertices = v;
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        /// <summary>Tap on an existing part: toggle switches, flip polarity, or cycle resistor values.</summary>
        public void Interact()
        {
            switch (Element.Kind)
            {
                case ElementKind.Switch: Element.Closed = !Element.Closed; break;
                case ElementKind.Battery:
                case ElementKind.Led:
                    (Element.NodeA, Element.NodeB) = (Element.NodeB, Element.NodeA);
                    Burnt = false;
                    Rebuild();
                    break;
                case ElementKind.Resistor:
                    int idx = System.Array.IndexOf(PartCatalog.ResistorValues, Element.Value);
                    Element.Value = PartCatalog.ResistorValues[(idx + 1) % PartCatalog.ResistorValues.Length];
                    Rebuild();
                    break;
                default: return;
            }
            board.Resolve();
        }

        public string Describe()
        {
            var e = Element;
            string name = e.Kind switch
            {
                ElementKind.Resistor => $"Resistor {PartCatalog.FormatOhms(e.Value)}",
                ElementKind.Battery => $"Battery {e.Value:0}V",
                ElementKind.Bulb => $"Bulb {PartCatalog.FormatOhms(e.Value)}",
                ElementKind.Led => Burnt ? "LED (burnt out!)" : $"LED Vf={e.Value:0.0}V",
                ElementKind.Switch => e.Closed ? "Switch (closed)" : "Switch (open)",
                _ => "Wire",
            };
            return $"{name}\nV = {System.Math.Abs(e.Voltage):0.00} V\nI = {System.Math.Abs(e.Current) * 1000:0.0} mA\nP = {e.Power:0.000} W";
        }

        public void Refresh()
        {
            var e = Element;
            if (glowMat)
            {
                bool bulb = e.Kind == ElementKind.Bulb;
                float t = bulb ? Mathf.Clamp01((float)e.Power / 2.7f) : (e.LedOn && !Burnt ? Mathf.Clamp01((float)e.Current / 0.02f) : 0f);
                var glow = bulb ? new Color(1f, 0.78f, 0.42f) : new Color(1f, 0.12f, 0.06f);
                glowMat.SetColor("_EmissionColor", glow * (t * (bulb ? 1.1f : 2f)));
                if (coreMat) coreMat.SetColor("_EmissionColor", glow * (t * 5f));
                if (halo) halo.material.SetColor("_BaseColor", new Color(glow.r * 1.3f, glow.g * 1.3f, glow.b * 1.3f, t * (bulb ? 0.35f : 0.8f)));
                if (Burnt) { glowMat.color = new Color(0.2f, 0.12f, 0.1f, 0.85f); if (halo) halo.enabled = false; }
                if (glowLight) glowLight.intensity = t * 1.2f;
            }
            if (lever) lever.localRotation = Quaternion.Euler(e.Closed ? 0f : -35f, 0, 0);
            if (bodyRenderer && e.Kind == ElementKind.Battery)
                bodyRenderer.material.color = System.Math.Abs(e.Current) > CircuitSolver.ShortCircuitCurrent ? new Color(1f, 0.25f, 0.2f) : baseBodyColor;
        }

        void Update()
        {
            cam ??= Camera.main;
            if (halo && cam) halo.transform.rotation = cam.transform.rotation;
            if (cam && labels.Count > 0)
            {
                var up = transform.up;
                var away = Vector3.ProjectOnPlane(cam.transform.forward, up);
                if (away.sqrMagnitude < 1e-6f) away = Vector3.ProjectOnPlane(cam.transform.up, up);
                var rot = Quaternion.LookRotation(-up, away.normalized);
                foreach (var l in labels) l.rotation = rot;
            }
            double current = Element.Current;
            bool flowing = System.Math.Abs(current) > 1e-4 && !Burnt;
            float speed = Mathf.Clamp((float)System.Math.Abs(current) * 2f, 0.05f, 1.2f) * Mathf.Sign((float)current);
            flowPhase = Mathf.Repeat(flowPhase + speed * Time.deltaTime / Mathf.Max(length, 0.01f), 1f);
            float lift = Element.Kind switch { ElementKind.Battery => 0.029f, ElementKind.Bulb => 0.012f, ElementKind.Wire => 0.006f, _ => 0.014f };
            for (int i = 0; i < flowDots.Count; i++)
            {
                flowDots[i].gameObject.SetActive(flowing);
                if (!flowing) continue;
                float u = Mathf.Repeat(flowPhase + i / (float)flowDots.Count, 1f);
                float arch = Element.Kind == ElementKind.Wire ? Mathf.Sin(Mathf.PI * u) * 0.012f : 0f;
                flowDots[i].localPosition = new Vector3(0, lift + arch, Mathf.Lerp(-length * 0.5f, length * 0.5f, u));
                if (cam) flowDots[i].rotation = cam.transform.rotation;
                flowDots[i].localScale = Vector3.one * (0.014f * (0.8f + 0.25f * Mathf.Sin(Time.time * 9f + i)));
            }
        }

        Renderer Part(string name, Mesh mesh, Material m)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            return r;
        }

        void Lead(float z0, float z1, float y) =>
            Part("Lead", MeshKit.Loft(2, 8, t => Mathf.Lerp(z0, z1, t), (t, a) => new Vector2(Mathf.Cos(a) * 0.0008f, Mathf.Sin(a) * 0.0008f + y), (t, a, p) => Silver), Materials.VertexLit(0.9f));

        Renderer Halo(Vector3 pos, float size, Color c)
        {
            var r = Prim(PrimitiveType.Quad, pos, Vector3.one * size, Quaternion.identity, Materials.Glow(c));
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }

        Renderer Box(Vector3 pos, Vector3 scale, Material m) => Prim(PrimitiveType.Cube, pos, scale, Quaternion.identity, m);

        Renderer Sphere(Vector3 pos, float diameter, Material m) => Prim(PrimitiveType.Sphere, pos, Vector3.one * diameter, Quaternion.identity, m);

        Renderer Prim(PrimitiveType type, Vector3 pos, Vector3 scale, Quaternion rot, Material m)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = m;
            return r;
        }

        void Label(string text, Vector3 pos, Color color, float size)
        {
            var go = new GameObject("Label");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = pos;
            labels.Add(go.transform);
            var tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.characterSize = size;
            tm.fontSize = 64;
            tm.fontStyle = FontStyle.Bold;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
            tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            go.GetComponent<MeshRenderer>().sharedMaterial = tm.font.material;
        }
    }
}
