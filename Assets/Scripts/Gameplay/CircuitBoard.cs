using System;
using System.Collections.Generic;
using System.Linq;
using CircuitBuilder.Simulation;
using UnityEngine;

namespace CircuitBuilder.Gameplay
{
    /// <summary>A breadboard-like grid. Parts sit on edges between neighbouring grid nodes; the grid nodes are circuit nodes.</summary>
    public sealed class CircuitBoard : MonoBehaviour
    {
        public const int Cols = 5;
        public const int Rows = 4;
        public const float Spacing = 0.07f;

        public event Action Changed;
        public SolveResult LastResult { get; private set; } = new SolveResult();

        readonly Dictionary<(int, int), PartView> parts = new();
        readonly CircuitSolver solver = new();

        public IEnumerable<PartView> Parts => parts.Values;
        public int NodeCount => Cols * Rows;

        public static int Node(int col, int row) => row * Cols + col;

        public Vector3 NodeLocalPosition(int node)
        {
            int c = node % Cols, r = node / Cols;
            return new Vector3((c - (Cols - 1) * 0.5f) * Spacing, 0.006f, (r - (Rows - 1) * 0.5f) * Spacing);
        }

        public void Build()
        {
            float w = Cols * Spacing, d = Rows * Spacing;
            Box("BoardFrame", new Vector3(0, -0.006f, 0), new Vector3(w + 0.02f, 0.008f, d + 0.02f), Materials.Get(new Color(0.16f, 0.18f, 0.22f), 0.3f));
            Box("BoardBase", new Vector3(0, -0.0005f, 0), new Vector3(w, 0.006f, d), Materials.Textured(BreadboardTexture(), 0.25f));

            var trace = Materials.Get(new Color(0.85f, 0.6f, 0.3f), 0.8f);
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Cols; c++)
                {
                    var p = NodeLocalPosition(Node(c, r));
                    if (c + 1 < Cols) Box("Trace", new Vector3(p.x + Spacing * 0.5f, 0.0026f, p.z), new Vector3(Spacing * 0.7f, 0.0004f, 0.0016f), trace);
                    if (r + 1 < Rows) Box("Trace", new Vector3(p.x, 0.0026f, p.z + Spacing * 0.5f), new Vector3(0.0016f, 0.0004f, Spacing * 0.7f), trace);
                }

            var pad = Materials.Get(new Color(0.95f, 0.78f, 0.38f), 1f);
            var hole = Materials.Get(new Color(0.08f, 0.08f, 0.09f));
            for (int n = 0; n < NodeCount; n++)
            {
                var p = NodeLocalPosition(n);
                Cylinder($"Node{n}", new Vector3(p.x, 0.0028f, p.z), new Vector3(0.014f, 0.0008f, 0.014f), pad);
                Cylinder("Hole", new Vector3(p.x, 0.0034f, p.z), new Vector3(0.005f, 0.0004f, 0.005f), hole);
            }

            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Cols; c++)
                {
                    if (c + 1 < Cols) CreateSlot(Node(c, r), Node(c + 1, r));
                    if (r + 1 < Rows) CreateSlot(Node(c, r), Node(c, r + 1));
                }
        }

        GameObject Box(string name, Vector3 pos, Vector3 scale, Material m) => Prim(PrimitiveType.Cube, name, pos, scale, m);
        GameObject Cylinder(string name, Vector3 pos, Vector3 scale, Material m) => Prim(PrimitiveType.Cylinder, name, pos, scale, m);

        GameObject Prim(PrimitiveType type, string name, Vector3 pos, Vector3 scale, Material m)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = m;
            return go;
        }

        /// <summary>Off-white breadboard plastic with tie-point holes and red/blue power rails.</summary>
        static Texture2D BreadboardTexture()
        {
            const int w = 1024; int h = w * Rows / Cols;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            var px = new Color32[w * h];
            float pitch = w / (Cols * 6f);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float n = Mathf.PerlinNoise(x * 0.05f, y * 0.05f) * 0.04f;
                    var c = new Color(0.93f - n, 0.92f - n, 0.88f - n);
                    float fx = Mathf.Repeat(x + pitch * 0.5f, pitch) - pitch * 0.5f, fy = Mathf.Repeat(y + pitch * 0.5f, pitch) - pitch * 0.5f;
                    bool rail = y < h * 0.06f || y > h * 0.94f;
                    if (Mathf.Abs(fx) < 2.5f && Mathf.Abs(fy) < 2.5f && !rail) c = new Color(0.25f, 0.25f, 0.27f);
                    else if (Mathf.Abs(fx) < 4f && Mathf.Abs(fy) < 4f && !rail) c *= 0.85f;
                    if (Mathf.Abs(y - h * 0.035f) < 3f) c = new Color(0.2f, 0.4f, 0.9f);
                    if (Mathf.Abs(y - h * 0.965f) < 3f) c = new Color(0.9f, 0.2f, 0.2f);
                    if (x < 6 || x > w - 7 || y < 6 || y > h - 7) c *= 0.8f;
                    px[y * w + x] = c;
                }
            tex.SetPixels32(px); tex.Apply(true);
            return tex;
        }

        void CreateSlot(int a, int b)
        {
            var go = new GameObject($"Slot{a}_{b}");
            go.transform.SetParent(transform, false);
            Vector3 pa = NodeLocalPosition(a), pb = NodeLocalPosition(b);
            go.transform.localPosition = (pa + pb) * 0.5f;
            go.transform.localRotation = Quaternion.LookRotation(pb - pa, Vector3.up);
            var col = go.AddComponent<BoxCollider>();
            col.size = new Vector3(Spacing * 0.45f, 0.03f, Spacing * 0.8f);
            col.center = new Vector3(0, 0.01f, 0);
            var slot = go.AddComponent<EdgeSlot>();
            slot.NodeA = a; slot.NodeB = b;
        }

        public PartView GetPart(EdgeSlot slot) => parts.TryGetValue(Key(slot.NodeA, slot.NodeB), out var p) ? p : null;

        static (int, int) Key(int a, int b) => a < b ? (a, b) : (b, a);

        public PartView Place(EdgeSlot slot, ElementKind kind)
        {
            Remove(slot, false);
            var element = new CircuitElement(Guid.NewGuid().ToString("N").Substring(0, 6), kind, slot.NodeA, slot.NodeB,
                PartCatalog.DefaultValue(kind));
            var go = new GameObject($"{kind}_{element.Id}");
            go.transform.SetParent(transform, false);
            var view = go.AddComponent<PartView>();
            view.Init(this, element);
            parts[Key(slot.NodeA, slot.NodeB)] = view;
            Resolve();
            return view;
        }

        public void Remove(EdgeSlot slot, bool resolve = true)
        {
            var key = Key(slot.NodeA, slot.NodeB);
            if (!parts.TryGetValue(key, out var view)) return;
            parts.Remove(key);
            Destroy(view.gameObject);
            if (resolve) Resolve();
        }

        public void Clear()
        {
            foreach (var p in parts.Values) Destroy(p.gameObject);
            parts.Clear();
            Resolve();
        }

        /// <summary>Re-solves the circuit. LEDs pushed past their rated current burn out and stop conducting.</summary>
        public void Resolve()
        {
            for (int guard = 0; guard < 8; guard++)
            {
                LastResult = SolveActive();
                bool burned = false;
                foreach (var p in parts.Values)
                    if (p.Element.Kind == ElementKind.Led && !p.Burnt && p.Element.Current > PartCatalog.LedMaxCurrent)
                    { p.Burnt = true; burned = true; }
                if (!burned) break;
            }
            foreach (var p in parts.Values) p.Refresh();
            Changed?.Invoke();
        }

        /// <summary>Solves a what-if copy of the circuit with every switch forced to the given state. Live parts are not modified.</summary>
        public List<CircuitElement> SimulateWithSwitches(bool closed)
        {
            var copies = parts.Values.Where(p => !p.Burnt).Select(p => new CircuitElement(p.Element.Id, p.Element.Kind,
                p.Element.NodeA, p.Element.NodeB, p.Element.Value) { Closed = p.Element.Kind == ElementKind.Switch ? closed : p.Element.Closed }).ToList();
            if (copies.Any(e => e.Kind == ElementKind.Battery)) solver.Solve(copies, NodeCount, GroundNode(copies));
            return copies;
        }

        SolveResult SolveActive()
        {
            var active = parts.Values.Where(p => !p.Burnt).Select(p => p.Element).ToList();
            foreach (var p in parts.Values.Where(p => p.Burnt)) { p.Element.Current = 0; p.Element.Voltage = 0; p.Element.Power = 0; p.Element.LedOn = false; }
            if (!active.Any(e => e.Kind == ElementKind.Battery))
            {
                foreach (var e in active) { e.Current = e.Voltage = e.Power = 0; e.LedOn = false; }
                return new SolveResult { Success = true, Message = "Add a battery to power the circuit" };
            }
            return solver.Solve(active, NodeCount, GroundNode(active));
        }

        static int GroundNode(List<CircuitElement> elements) => elements.First(e => e.Kind == ElementKind.Battery).NodeB;
    }
}
