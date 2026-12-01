using CircuitBuilder.Simulation;

namespace CircuitBuilder.Gameplay
{
    public enum Tool { Wire, Battery, Bulb, Led, Resistor, Switch, Erase }

    public static class PartCatalog
    {
        public static readonly double[] ResistorValues = { 100, 220, 470, 1000, 10 };
        public const double BatteryVolts = 9.0;
        public const double BulbOhms = 30.0;
        public const double LedForwardVolts = 2.0;
        public const double LedMaxCurrent = 0.040;
        public const double BulbLitPower = 0.5;

        public static string Label(Tool t) => t switch
        {
            Tool.Wire => "Wire",
            Tool.Battery => "Battery 9V",
            Tool.Bulb => "Bulb",
            Tool.Led => "LED",
            Tool.Resistor => "Resistor",
            Tool.Switch => "Switch",
            _ => "Erase",
        };

        public static ElementKind Kind(Tool t) => t switch
        {
            Tool.Battery => ElementKind.Battery,
            Tool.Bulb => ElementKind.Bulb,
            Tool.Led => ElementKind.Led,
            Tool.Resistor => ElementKind.Resistor,
            Tool.Switch => ElementKind.Switch,
            _ => ElementKind.Wire,
        };

        public static double DefaultValue(ElementKind k) => k switch
        {
            ElementKind.Battery => BatteryVolts,
            ElementKind.Bulb => BulbOhms,
            ElementKind.Led => LedForwardVolts,
            ElementKind.Resistor => ResistorValues[0],
            _ => 0,
        };

        public static string FormatOhms(double r) => r >= 1000 ? $"{r / 1000:0.#} kΩ" : $"{r:0} Ω";
    }
}
