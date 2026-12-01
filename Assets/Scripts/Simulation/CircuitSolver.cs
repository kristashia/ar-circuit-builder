using System;
using System.Collections.Generic;

namespace CircuitBuilder.Simulation
{
    public enum ElementKind { Wire, Resistor, Battery, Bulb, Led, Switch }

    /// <summary>A two-terminal element between nodes A and B. For batteries, A is "+" and B is "-".
    /// For LEDs, A is the anode and B the cathode.</summary>
    public sealed class CircuitElement
    {
        public string Id;
        public ElementKind Kind;
        public int NodeA;
        public int NodeB;
        public double Value;          // Ohms for resistor/bulb, Volts for battery, forward voltage for LED
        public bool Closed = true;    // switches only

        public double Current;        // A -> B through the element (for batteries: out of "+" terminal)
        public double Voltage;        // V(A) - V(B)
        public double Power;
        public bool LedOn;

        public CircuitElement(string id, ElementKind kind, int a, int b, double value = 0)
        {
            Id = id; Kind = kind; NodeA = a; NodeB = b; Value = value;
        }
    }

    public sealed class SolveResult
    {
        public bool Success;
        public bool ShortCircuit;
        public double[] NodeVoltages = Array.Empty<double>();
        public string Message = "";
    }

    /// <summary>DC circuit solver using Modified Nodal Analysis with an iterative piecewise-linear LED model.</summary>
    public sealed class CircuitSolver
    {
        public const double WireResistance = 1e-3;
        public const double BatteryInternalResistance = 0.05;
        public const double LedOnResistance = 5.0;
        public const double Gmin = 1e-9;
        public const double ShortCircuitCurrent = 20.0;
        const int MaxLedIterations = 32;

        public SolveResult Solve(IReadOnlyList<CircuitElement> elements, int nodeCount, int groundNode = 0)
        {
            var result = new SolveResult();
            if (nodeCount <= 0) { result.Message = "Empty circuit"; return result; }

            foreach (var e in elements)
            {
                e.Current = e.Voltage = e.Power = 0;
                if (e.Kind == ElementKind.Led) e.LedOn = false;
            }

            for (int iter = 0; iter < MaxLedIterations; iter++)
            {
                if (!SolveLinear(elements, nodeCount, groundNode, result)) return result;

                bool changed = false;
                foreach (var e in elements)
                {
                    if (e.Kind != ElementKind.Led) continue;
                    if (!e.LedOn && e.Voltage > e.Value + 1e-9) { e.LedOn = true; changed = true; }
                    else if (e.LedOn && e.Current < -1e-12) { e.LedOn = false; changed = true; }
                }
                if (!changed) break;
            }

            foreach (var e in elements)
                if (e.Kind == ElementKind.Battery && Math.Abs(e.Current) > ShortCircuitCurrent)
                    result.ShortCircuit = true;

            result.Success = true;
            result.Message = result.ShortCircuit ? "Short circuit!" : "OK";
            return result;
        }

        bool SolveLinear(IReadOnlyList<CircuitElement> elements, int nodeCount, int ground, SolveResult result)
        {
            // Unknowns: node voltages (excluding ground) + one current per voltage source (batteries, conducting LEDs).
            var nodeIndex = new int[nodeCount];
            int n = 0;
            for (int i = 0; i < nodeCount; i++) nodeIndex[i] = i == ground ? -1 : n++;

            var sources = new List<CircuitElement>();
            foreach (var e in elements)
                if (e.Kind == ElementKind.Battery || (e.Kind == ElementKind.Led && e.LedOn)) sources.Add(e);

            int size = n + sources.Count;
            var G = new double[size, size];
            var I = new double[size];

            for (int i = 0; i < n; i++) G[i, i] += Gmin;

            int s = 0;
            foreach (var e in elements)
            {
                switch (e.Kind)
                {
                    case ElementKind.Wire: StampConductance(G, nodeIndex, e.NodeA, e.NodeB, 1.0 / WireResistance); break;
                    case ElementKind.Resistor:
                    case ElementKind.Bulb: StampConductance(G, nodeIndex, e.NodeA, e.NodeB, 1.0 / Math.Max(e.Value, 1e-6)); break;
                    case ElementKind.Switch:
                        if (e.Closed) StampConductance(G, nodeIndex, e.NodeA, e.NodeB, 1.0 / WireResistance);
                        break;
                    case ElementKind.Led:
                        if (e.LedOn) { StampSeriesSource(G, I, nodeIndex, n + s, e.NodeA, e.NodeB, e.Value, LedOnResistance); s++; }
                        break;
                    case ElementKind.Battery:
                        StampSeriesSource(G, I, nodeIndex, n + s, e.NodeA, e.NodeB, e.Value, BatteryInternalResistance); s++;
                        break;
                }
            }

            var x = GaussianSolve(G, I, size);
            if (x == null) { result.Message = "Circuit could not be solved"; return false; }

            var v = new double[nodeCount];
            for (int i = 0; i < nodeCount; i++) v[i] = nodeIndex[i] < 0 ? 0 : x[nodeIndex[i]];
            result.NodeVoltages = v;

            s = 0;
            foreach (var e in elements)
            {
                e.Voltage = v[e.NodeA] - v[e.NodeB];
                switch (e.Kind)
                {
                    case ElementKind.Wire: e.Current = e.Voltage / WireResistance; break;
                    case ElementKind.Resistor:
                    case ElementKind.Bulb: e.Current = e.Voltage / Math.Max(e.Value, 1e-6); break;
                    case ElementKind.Switch: e.Current = e.Closed ? e.Voltage / WireResistance : 0; break;
                    case ElementKind.Led: e.Current = e.LedOn ? x[n + s++] : 0; break;
                    case ElementKind.Battery: e.Current = -x[n + s++]; break;
                }
                e.Power = Math.Abs(e.Voltage * e.Current);
            }
            return true;
        }

        static void StampConductance(double[,] G, int[] idx, int a, int b, double g)
        {
            int ia = idx[a], ib = idx[b];
            if (ia >= 0) G[ia, ia] += g;
            if (ib >= 0) G[ib, ib] += g;
            if (ia >= 0 && ib >= 0) { G[ia, ib] -= g; G[ib, ia] -= g; }
        }

        /// <summary>Branch equation: V(a) - V(b) - R*i = E, where i flows from a to b through the element.</summary>
        static void StampSeriesSource(double[,] G, double[] I, int[] idx, int row, int a, int b, double emf, double r)
        {
            int ia = idx[a], ib = idx[b];
            if (ia >= 0) { G[ia, row] += 1; G[row, ia] += 1; }
            if (ib >= 0) { G[ib, row] -= 1; G[row, ib] -= 1; }
            G[row, row] -= r;
            I[row] = emf;
        }

        static double[] GaussianSolve(double[,] A, double[] b, int n)
        {
            var m = (double[,])A.Clone();
            var x = (double[])b.Clone();
            for (int col = 0; col < n; col++)
            {
                int pivot = col;
                for (int r = col + 1; r < n; r++)
                    if (Math.Abs(m[r, col]) > Math.Abs(m[pivot, col])) pivot = r;
                if (Math.Abs(m[pivot, col]) < 1e-15) return null;
                if (pivot != col)
                {
                    for (int c = 0; c < n; c++) (m[col, c], m[pivot, c]) = (m[pivot, c], m[col, c]);
                    (x[col], x[pivot]) = (x[pivot], x[col]);
                }
                for (int r = col + 1; r < n; r++)
                {
                    double f = m[r, col] / m[col, col];
                    if (f == 0) continue;
                    for (int c = col; c < n; c++) m[r, c] -= f * m[col, c];
                    x[r] -= f * x[col];
                }
            }
            for (int r = n - 1; r >= 0; r--)
            {
                double sum = x[r];
                for (int c = r + 1; c < n; c++) sum -= m[r, c] * x[c];
                x[r] = sum / m[r, r];
            }
            return x;
        }
    }
}
