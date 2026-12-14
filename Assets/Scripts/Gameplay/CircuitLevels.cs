using System;
using System.Linq;
using CircuitBuilder.Simulation;

namespace CircuitBuilder.Gameplay
{
    public sealed class CircuitLevel
    {
        public string Title;
        public string Goal;
        public string Lesson;      // concept explained when the level is completed
        public Tool[] Palette;
        public Func<CircuitBoard, bool> IsComplete;
    }

    public static class CircuitLevels
    {
        static bool BulbLit(CircuitElement e) => e.Kind == ElementKind.Bulb && e.Power > PartCatalog.BulbLitPower;

        public static readonly CircuitLevel[] All =
        {
            new CircuitLevel
            {
                Title = "1. First Light",
                Goal = "Connect a battery and a bulb in a closed loop so the bulb lights up.",
                Lesson = "Current only flows around a CLOSED loop. It leaves the + terminal, does work in the bulb, and returns to the - terminal.",
                Palette = new[] { Tool.Battery, Tool.Wire, Tool.Bulb, Tool.Erase },
                IsComplete = b => b.Parts.Any(p => BulbLit(p.Element)),
            },
            new CircuitLevel
            {
                Title = "2. In Control",
                Goal = "Add a switch so the bulb is ON when the switch is closed and OFF when it is open. Tap a switch to toggle it.",
                Lesson = "A switch is a deliberate break in the loop. Open = infinite resistance, so no current can flow anywhere in series with it.",
                Palette = new[] { Tool.Battery, Tool.Wire, Tool.Bulb, Tool.Switch, Tool.Erase },
                IsComplete = b =>
                    b.Parts.Any(p => p.Element.Kind == ElementKind.Switch) &&
                    b.SimulateWithSwitches(true).Any(BulbLit) &&
                    !b.SimulateWithSwitches(false).Any(BulbLit),
            },
            new CircuitLevel
            {
                Title = "3. Protect the LED",
                Goal = "Light an LED without burning it out (keep it under 40 mA). Tap a resistor to change its value; tap an LED to flip it.",
                Lesson = "Ohm's law: I = (V_battery - V_LED) / R. With 9V and a 2V LED, 220 ohms gives about 32 mA. An LED only conducts one way (from anode to cathode).",
                Palette = new[] { Tool.Battery, Tool.Wire, Tool.Led, Tool.Resistor, Tool.Erase },
                IsComplete = b => b.Parts.Any(p => p.Element.Kind == ElementKind.Led && !p.Burnt && p.Element.LedOn &&
                                                   p.Element.Current > 0.005 && p.Element.Current <= PartCatalog.LedMaxCurrent),
            },
            new CircuitLevel
            {
                Title = "4. Parallel Power",
                Goal = "Light TWO bulbs at full brightness (over 1.5 W each) from one battery.",
                Lesson = "In series the battery voltage is shared, so each bulb is dim. In parallel every branch gets the full voltage, but the battery supplies more total current.",
                Palette = new[] { Tool.Battery, Tool.Wire, Tool.Bulb, Tool.Erase },
                IsComplete = b => b.Parts.Count(p => p.Element.Kind == ElementKind.Bulb && p.Element.Power > 1.5) >= 2,
            },
            new CircuitLevel
            {
                Title = "5. Voltage Divider",
                Goal = "Use two resistors in series so one of them has between 2.5 V and 3.5 V across it.",
                Lesson = "Series resistors split the voltage in proportion to their resistance: V1 = V × R1 / (R1 + R2). This is how sensors and volume knobs work.",
                Palette = new[] { Tool.Battery, Tool.Wire, Tool.Resistor, Tool.Erase },
                IsComplete = b =>
                {
                    var res = b.Parts.Where(p => p.Element.Kind == ElementKind.Resistor).ToList();
                    return res.Count >= 2 && res.Any(p => Math.Abs(p.Element.Voltage) >= 2.5 && Math.Abs(p.Element.Voltage) <= 3.5) &&
                           res.All(p => Math.Abs(p.Element.Current) > 1e-4);
                },
            },
            new CircuitLevel
            {
                Title = "Sandbox",
                Goal = "Free build! Tap any part to see its voltage, current and power.",
                Lesson = "",
                Palette = new[] { Tool.Battery, Tool.Wire, Tool.Bulb, Tool.Led, Tool.Resistor, Tool.Switch, Tool.Erase },
                IsComplete = _ => false,
            },
        };
    }
}
