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
        Material glowMat;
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
            glowLight = null; lever = null; glowMat = null; bodyRenderer = null;

            Vector3 pa = board.NodeLocalPosition(Element.NodeA), pb = board.NodeLocalPosition(Element.NodeB);
            length = Vector3.Distance(pa, pb);
            transform.localPosition = (pa + pb) * 0.5f;
            transform.localRotation = Quaternion.LookRotation(pb - pa, Vector3.up);

            var copper = new Color(0.8f, 0.5f, 0.25f);
            switch (Element.Kind)
            {
                case ElementKind.Wire:
                    bodyRenderer = Bar(length, 0.004f, new Color(0.2f, 0.45f, 0.9f));
                    break;
                case ElementKind.Resistor:
                    Bar(length, 0.002f, Color.gray);
                    bodyRenderer = Capsule(new Vector3(0, 0.008f, 0), length * 0.45f, 0.011f, new Color(0.85f, 0.75f, 0.55f));
                    for (int i = 0; i < 3; i++)
                        Box(new Vector3(0, 0.008f, (i - 1) * length * 0.1f), new Vector3(0.0125f, 0.0125f, 0.003f), BandColor(i));
                    break;
                case ElementKind.Bulb:
                    Bar(length, 0.002f, Color.gray);
                    Box(new Vector3(0, 0.006f, 0), new Vector3(0.016f, 0.012f, 0.016f), new Color(0.6f, 0.6f, 0.62f), 0.7f);
                    glowMat = Materials.Emissive(new Color(1f, 0.95f, 0.8f, 1f));
                    bodyRenderer = Sphere(new Vector3(0, 0.022f, 0), 0.024f, glowMat);
                    var lightGo = new GameObject("Glow");
                    lightGo.transform.SetParent(transform, false);
                    lightGo.transform.localPosition = new Vector3(0, 0.03f, 0);
                    glowLight = lightGo.AddComponent<Light>();
                    glowLight.type = LightType.Point;
                    glowLight.range = 0.25f;
                    glowLight.color = new Color(1f, 0.85f, 0.55f);
                    glowLight.intensity = 0;
                    break;
                case ElementKind.Led:
                    Bar(length, 0.002f, Color.gray);
                    glowMat = Materials.Emissive(new Color(0.8f, 0.1f, 0.1f));
                    bodyRenderer = Cylinder(new Vector3(0, 0.01f, 0), 0.012f, 0.008f, glowMat);
                    Sphere(new Vector3(0, 0.018f, 0), 0.012f, glowMat);
                    Box(new Vector3(0, 0.003f, length * 0.25f), new Vector3(0.014f, 0.004f, 0.003f), Color.black); // cathode band
                    break;
                case ElementKind.Battery:
                    bodyRenderer = Capsule(new Vector3(0, 0.014f, 0), length * 0.75f, 0.024f, new Color(0.12f, 0.12f, 0.12f));
                    Box(new Vector3(0, 0.014f, -length * 0.3f), new Vector3(0.026f, 0.026f, length * 0.12f), copper, 0.8f); // + end at NodeA
                    Label("+", new Vector3(0, 0.03f, -length * 0.3f), new Color(1f, 0.3f, 0.3f));
                    Label("−", new Vector3(0, 0.03f, length * 0.3f), new Color(0.6f, 0.8f, 1f));
                    break;
                case ElementKind.Switch:
                    Bar(length * 0.3f, 0.003f, Color.gray, -length * 0.35f);
                    Bar(length * 0.3f, 0.003f, Color.gray, length * 0.35f);
                    bodyRenderer = Box(new Vector3(0, 0.004f, 0), new Vector3(0.02f, 0.006f, length * 0.4f), new Color(0.3f, 0.3f, 0.35f));
                    var pivot = new GameObject("LeverPivot").transform;
                    pivot.SetParent(transform, false);
                    pivot.localPosition = new Vector3(0, 0.009f, -length * 0.2f);
                    var arm = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(arm.GetComponent<Collider>());
                    arm.transform.SetParent(pivot, false);
                    arm.transform.localScale = new Vector3(0.006f, 0.004f, length * 0.42f);
                    arm.transform.localPosition = new Vector3(0, 0, length * 0.21f);
                    arm.GetComponent<Renderer>().sharedMaterial = Materials.Get(new Color(0.85f, 0.2f, 0.2f), 0.5f);
                    lever = pivot;
                    break;
            }
            if (bodyRenderer) baseBodyColor = bodyRenderer.sharedMaterial.color;

            for (int i = 0; i < 3; i++)
            {
                var dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(dot.GetComponent<Collider>());
                dot.name = "Flow";
                dot.transform.SetParent(transform, false);
                dot.transform.localScale = Vector3.one * 0.006f;
                dot.GetComponent<Renderer>().sharedMaterial = Materials.Get(new Color(1f, 0.9f, 0.2f));
                dot.SetActive(false);
                flowDots.Add(dot.transform);
            }
        }

        static Color BandColor(int i) => i switch { 0 => new Color(0.5f, 0.25f, 0.1f), 1 => Color.black, _ => new Color(0.8f, 0.1f, 0.1f) };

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
                float t = e.Kind == ElementKind.Bulb ? Mathf.Clamp01((float)e.Power / 2.7f)
                                                     : (e.LedOn && !Burnt ? Mathf.Clamp01((float)e.Current / 0.02f) : 0f);
                var glowColor = e.Kind == ElementKind.Bulb ? new Color(1f, 0.85f, 0.5f) : new Color(1f, 0.1f, 0.05f);
                glowMat.SetColor("_EmissionColor", glowColor * (t * 3f));
                glowMat.color = Burnt ? new Color(0.15f, 0.1f, 0.1f) : glowMat.color;
                if (glowLight) glowLight.intensity = t * 1.5f;
            }
            if (lever) lever.localRotation = Quaternion.Euler(e.Closed ? 0f : -35f, 0, 0);
            if (bodyRenderer && e.Kind == ElementKind.Battery)
                bodyRenderer.material.color = System.Math.Abs(e.Current) > CircuitSolver.ShortCircuitCurrent ? Color.red : baseBodyColor;
        }

        void Update()
        {
            double current = Element.Current;
            bool flowing = System.Math.Abs(current) > 1e-4 && !Burnt;
            float speed = Mathf.Clamp((float)System.Math.Abs(current) * 2f, 0.05f, 1.2f) * Mathf.Sign((float)current);
            flowPhase = Mathf.Repeat(flowPhase + speed * Time.deltaTime / Mathf.Max(length, 0.01f), 1f);
            for (int i = 0; i < flowDots.Count; i++)
            {
                flowDots[i].gameObject.SetActive(flowing);
                if (!flowing) continue;
                float u = Mathf.Repeat(flowPhase + i / (float)flowDots.Count, 1f);
                flowDots[i].localPosition = new Vector3(0, 0.03f, Mathf.Lerp(-length * 0.5f, length * 0.5f, u));
            }
        }

        Renderer Bar(float len, float thickness, Color c, float zOffset = 0)
        {
            var r = Box(new Vector3(0, 0.004f, zOffset), new Vector3(thickness, thickness, len), c, 0.6f);
            return r;
        }

        Renderer Box(Vector3 pos, Vector3 scale, Color c, float metallic = 0f) => Prim(PrimitiveType.Cube, pos, scale, Quaternion.identity, Materials.Get(c, metallic));

        Renderer Capsule(Vector3 pos, float len, float diameter, Color c) =>
            Prim(PrimitiveType.Capsule, pos, new Vector3(diameter, len * 0.5f, diameter), Quaternion.Euler(90, 0, 0), Materials.Get(c));

        Renderer Cylinder(Vector3 pos, float diameter, float height, Material m) =>
            Prim(PrimitiveType.Cylinder, pos, new Vector3(diameter, height * 0.5f, diameter), Quaternion.identity, m);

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

        void Label(string text, Vector3 pos, Color color)
        {
            var go = new GameObject("Label");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(90, 0, 0);
            var tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.characterSize = 0.004f;
            tm.fontSize = 64;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
            tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            go.GetComponent<MeshRenderer>().sharedMaterial = tm.font.material;
        }
    }
}
