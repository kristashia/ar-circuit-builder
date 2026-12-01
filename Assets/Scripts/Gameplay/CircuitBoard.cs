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
            var baseBoard = GameObject.CreatePrimitive(PrimitiveType.Cube);
            baseBoard.name = "BoardBase";
            Destroy(baseBoard.GetComponent<Collider>());
            baseBoard.transform.SetParent(transform, false);
            baseBoard.transform.localScale = new Vector3(Cols * Spacing, 0.008f, Rows * Spacing);
            baseBoard.transform.localPosition = new Vector3(0, -0.002f, 0);
            baseBoard.GetComponent<Renderer>().sharedMaterial = Materials.Get(new Color(0.12f, 0.35f, 0.2f));

            for (int n = 0; n < NodeCount; n++)
            {
                var dot = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                dot.name = $"Node{n}";
                Destroy(dot.GetComponent<Collider>());
                dot.transform.SetParent(transform, false);
                dot.transform.localPosition = NodeLocalPosition(n);
                dot.transform.localScale = new Vector3(0.012f, 0.002f, 0.012f);
                dot.GetComponent<Renderer>().sharedMaterial = Materials.Get(new Color(0.85f, 0.75f, 0.4f), 0.8f);
            }

            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Cols; c++)
                {
                    if (c + 1 < Cols) CreateSlot(Node(c, r), Node(c + 1, r));
                    if (r + 1 < Rows) CreateSlot(Node(c, r), Node(c, r + 1));
                }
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
