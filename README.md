# AR Circuit Builder

An augmented reality learning game for Android and iPhone. Place a circuit board on a real table, wire up batteries, bulbs, LEDs, resistors and switches, and watch a live circuit simulation light everything up.

## Features

- Board placement on any detected table or floor (AR Foundation: ARCore on Android, ARKit on iOS)
- Live circuit solver (Modified Nodal Analysis) with voltage, current and power readouts for every part
- Animated current flow, glowing bulbs and LEDs, short-circuit detection and LED burnout
- Six levels: First Light, In Control, Protect the LED, Parallel Power, Voltage Divider, Sandbox

## How to play

1. Point the camera at a table until the surface is highlighted, then tap to place the board.
2. Pick a part in the bottom bar and tap a slot between two dots to place it.
3. Tap a placed part to use it: toggle a switch, flip a battery or LED, or change a resistor value. Its voltage, current and power appear in the readout.
4. Use the eraser to remove parts. Complete each level's goal to unlock the next one.

## Requirements

- Unity 6 (6000.3 LTS) with Android Build Support and/or iOS Build Support
- An ARCore-supported Android phone (Android 10+) or an ARKit-capable iPhone (iOS 15+)

## Setup and build

1. Open the project folder in Unity Hub.
2. Run **Circuit Builder → Configure Project And Scene**. This creates the scene and sets up player and AR settings.
3. Build:
   - **Android:** **Circuit Builder → Build Android APK** creates `Builds/Android/ARCircuitBuilder.apk`. Copy it to your phone and open it to install.
   - **iOS:** **Circuit Builder → Build iOS Xcode Project** creates `Builds/iOS`. Open it in Xcode on a Mac, pick your Apple ID team under Signing, connect your iPhone and press Run.

Command line:

```bash
Unity -batchmode -quit -projectPath . -executeMethod ProjectSetup.Configure
Unity -batchmode -quit -projectPath . -executeMethod ProjectSetup.BuildAndroid
Unity -batchmode -quit -projectPath . -executeMethod ProjectSetup.BuildIos
```

## Tests

The circuit solver has a standalone test suite that runs without Unity:

```bash
dotnet run --project Tests/CircuitSolverTests
```

## Project layout

| Path | Contents |
|---|---|
| `Assets/Scripts/Simulation` | Circuit solver |
| `Assets/Scripts/Gameplay` | Board, parts, levels and app flow |
| `Assets/Editor` | Project setup and build menu |
| `Tests/CircuitSolverTests` | Solver tests |

## Play in a web browser

The web version runs the desktop preview (a virtual desk instead of the camera), since browsers can't do AR here. Use the phone apps for real AR.

1. In Unity Hub, add the **Web Build Support** module to this Unity version (Installs, the gear icon, Add modules).
2. Open the project and choose **Circuit Builder > Build Web (browser)**. The build goes to `Builds/Web/ARCircuitBuilder`.
3. Upload that folder to any static host: GitHub Pages, itch.io (zip the folder and mark it as playable in the browser) or a plain web server. Open `index.html` through the host, not from your computer, because browsers block the game files when opened as a local file.
