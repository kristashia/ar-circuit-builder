using System;
using CircuitBuilder.Simulation;

static class Program
{
    static int failures;

    static void Check(string name, bool ok, string detail = "")
    {
        Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  {name} {detail}");
        if (!ok) failures++;
    }

    static bool Near(double a, double b, double tol) => Math.Abs(a - b) <= tol;

    static int Main()
    {
        var solver = new CircuitSolver();

        // 9V battery across 100 ohm resistor -> ~90mA
        var bat = new CircuitElement("b", ElementKind.Battery, 1, 0, 9);
        var r = new CircuitElement("r", ElementKind.Resistor, 1, 0, 100);
        var res = solver.Solve(new[] { bat, r }, 2);
        Check("ohms law", res.Success && Near(r.Current, 9.0 / 100.05, 1e-4), $"I={r.Current:F5}");
        Check("battery current matches", Near(bat.Current, r.Current, 1e-6), $"Ib={bat.Current:F5}");

        // Series resistors: 9V, 100 + 200 -> V across 200 = 6V
        bat = new CircuitElement("b", ElementKind.Battery, 1, 0, 9);
        var r1 = new CircuitElement("r1", ElementKind.Resistor, 1, 2, 100);
        var r2 = new CircuitElement("r2", ElementKind.Resistor, 2, 0, 200);
        solver.Solve(new[] { bat, r1, r2 }, 3);
        Check("voltage divider", Near(r2.Voltage, 6.0, 0.01), $"V2={r2.Voltage:F3}");

        // Parallel resistors: 100 || 100 = 50
        bat = new CircuitElement("b", ElementKind.Battery, 1, 0, 5);
        r1 = new CircuitElement("r1", ElementKind.Resistor, 1, 0, 100);
        r2 = new CircuitElement("r2", ElementKind.Resistor, 1, 0, 100);
        solver.Solve(new[] { bat, r1, r2 }, 2);
        Check("parallel", Near(bat.Current, 5.0 / 50.05, 1e-4), $"I={bat.Current:F5}");

        // Open switch -> no current
        bat = new CircuitElement("b", ElementKind.Battery, 1, 0, 9);
        var sw = new CircuitElement("s", ElementKind.Switch, 1, 2) { Closed = false };
        var bulb = new CircuitElement("l", ElementKind.Bulb, 2, 0, 30);
        solver.Solve(new[] { bat, sw, bulb }, 3);
        Check("open switch", Near(bulb.Current, 0, 1e-6), $"I={bulb.Current:E2}");
        sw.Closed = true;
        solver.Solve(new[] { bat, sw, bulb }, 3);
        Check("closed switch lights bulb", bulb.Power > 2.0, $"P={bulb.Power:F2}W");

        // LED forward biased with 220 ohm resistor: I ~ (9-2)/(225)
        bat = new CircuitElement("b", ElementKind.Battery, 1, 0, 9);
        r = new CircuitElement("r", ElementKind.Resistor, 1, 2, 220);
        var led = new CircuitElement("d", ElementKind.Led, 2, 0, 2.0);
        solver.Solve(new[] { bat, r, led }, 3);
        Check("led forward on", led.LedOn && Near(led.Current, 7.0 / 225.05, 1e-3), $"I={led.Current:F4}");

        // LED reversed -> off
        led = new CircuitElement("d", ElementKind.Led, 0, 2, 2.0);
        solver.Solve(new[] { bat, r, led }, 3);
        Check("led reversed off", !led.LedOn && Math.Abs(r.Current) < 1e-6, $"I={r.Current:E2}");

        // Short circuit
        bat = new CircuitElement("b", ElementKind.Battery, 1, 0, 9);
        var w = new CircuitElement("w", ElementKind.Wire, 1, 0);
        res = solver.Solve(new[] { bat, w }, 2);
        Check("short circuit detected", res.ShortCircuit);

        // Floating component does not crash
        bat = new CircuitElement("b", ElementKind.Battery, 1, 0, 9);
        r = new CircuitElement("r", ElementKind.Resistor, 2, 3, 100);
        res = solver.Solve(new[] { bat, r }, 4);
        Check("floating parts ok", res.Success && Near(r.Current, 0, 1e-9));

        Console.WriteLine(failures == 0 ? "ALL PASSED" : $"{failures} FAILED");
        return failures == 0 ? 0 : 1;
    }
}
