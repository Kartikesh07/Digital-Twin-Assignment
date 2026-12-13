# Technical design

How the factory digital twin is put together, what each script does, and why it was built this way. For setup and a
tour of the features, see the [README](../README.md).

## 1. Overview

The twin shows a factory model in Unity 6 (URP) and keeps it in step with two outside sources:

- **Weather**, real and current, from the Open-Meteo HTTP API.
- **Factory data** (machines, sensors, people), from a small Node.js server that simulates a plant.

```mermaid
flowchart LR
    W[Open-Meteo API] -- HTTP --> WS[WeatherService]
    S[Simulator<br/>Node.js] <-- WebSocket --> TF[TelemetryFeed]
    TF --> DS[Zone data sources]
    DS --> C[ZoneController]
    WS --> C
    C --> UI[Cards and panels]
    C --> M[3D model<br/>lights, props, heatmap]
    C -- ON_CameraFeed_CLICK --> P[Web page<br/>stream panel]
```

The guiding rule is that **the Unity app displays and the server decides**. OEE factors, alarms, machine states,
predictions and what-if results arrive ready-made. Unity keeps the history, adds up factory totals and draws.

## 2. How the app starts

The scene `FactoryTwin.unity` is deliberately small: the factory model, a camera and the daylight. Everything else is
built from code.

1. `OpenFactoryRoofOnClick`, on the factory root, prepares the roof timeline.
2. In `Start` it creates a `ZoneController` on the same object.
3. `ZoneController` creates the data feed and weather service, builds a `ZoneView` for each `ZoneDefinition`, mounts
   the CCTV cameras and builds the interface.
4. Each frame it takes in new messages, moves the camera and animations, and handles the pointer.

## 3. Design decisions

### A thin client over a live feed

*What:* the simulator sends the shift so far when a client connects, then one message per simulated minute.

*Why:* a digital twin should show what a plant system reports, not invent it. Keeping the logic on the server means a
real system sending the same JSON could replace the simulator without changing Unity. Holding the whole shift in memory
gives replay and trend charts without further requests.

*Cost:* the factory figures are blank unless the server is running, and the history lives only as long as the app.

### Two WebSocket implementations behind one class

*What:* `TelemetrySocket` uses .NET's `ClientWebSocket` in the Editor and desktop builds, and the browser's own
`WebSocket` (through `ZoneSocket.jslib`) in web builds.

*Why:* browsers do not allow .NET sockets. In the .NET version, receiving runs on a background thread and hands
messages to the main thread through a queue, so Unity objects are only touched from the main thread. Both reconnect on
their own.

### Zones described as data, with their own data source

*What:* a `ZoneDefinition` lists a zone's model objects, cameras and options. Its `IZoneDataSource` turns telemetry
into what the card shows, and an optional `IZoneModel` adds moving parts.

*Why:* all eight zones share one controller, one card and one set of behaviour, and differ only where the factory does.

*Cost:* the model's object names are part of the contract (`CNC_01`, `AssemblyCell_01`, `Floor_Slab` and so on), so a
renamed object in the model must be renamed in `ZoneDefinition`. Adding a zone also touches the factory totals
(`OverviewData`), the head-count lookup in `ZoneController` and the zone limit in `Heatmap`.

### Interface built in code

*What:* panels are uGUI objects created by C#, using a shared theme (`ZoneTheme`) and mesh-drawn shapes, icons and
charts.

*Why:* one place defines colours and spacing, charts need no third-party package or image assets, and changes show up
as readable diffs instead of prefab edits.

*Cost:* layout cannot be adjusted visually in the Editor.

### Roof lift driven by Timeline

*What:* the roof animation that came with the model is placed on a Timeline. A `PlayableDirector` in manual mode is
evaluated at a time the script chooses.

*Why:* this meets the timeline requirement while letting one asset play forwards, backwards and part-way (the small
lift on hover), with easing. `RoofFader` swaps in transparent copies of the roof materials only while it fades, so the
closed building renders normally.

### Camera moves that orbit their subject

*What:* `CameraFlight` eases the point looked at, heading, tilt and distance separately.

*Why:* a straight line between two poses can pass through walls and swing the view abruptly. `FactoryOrbitCamera` is
switched off during flights and picks up from the new position afterwards.

### Heatmap as one sheet with a shader

*What:* a single quad over the floor, coloured by a shader that receives up to 12 machine spots and 8 zone rectangles.
Bad machines also get a light column, and units are tinted through material property blocks.

*Why:* colours blend smoothly, animation costs nothing on the CPU beyond updating a few arrays, and the original
materials are never edited.

*Cost:* the array sizes are fixed in both `Heatmap.cs` and `HeatField.shader`.

### What-if computed on the server

*What:* `WhatIfMode` sends the switches. `whatif.js` runs two copies of the factory from the same minute, one with the
switches applied, and returns both outcomes.

*Why:* the production rules stay in one place, and because the simulation is seeded, any difference comes from what was
switched. Requests are numbered so that an answer to outdated switches is ignored.

### Events for the web page

*What:* opening a camera raises `ON_CameraFeed_CLICK` with the zone and camera ids, as a browser event and as a
`postMessage` to a framing page. In the Editor it is logged to the Console.

*Why:* the page, not Unity, plays the stream, so any player or camera system can be used by editing `streams.js`.

## 4. Folder layout

```
Assets/
  FactoryTwin/
    Models/          the factory model
    Plugins/WebGL/   JavaScript bridges for web builds
    Resources/       fonts, shaders and the roof timeline, loaded by name
    Scenes/          FactoryTwin.unity
    Scripts/
      Editor/        editor-only tool
      Runtime/       Building, Cameras, Data, Heatmap, SceneParts, UI, WhatIf, Zones
    link.xml         keeps engine types that code stripping would remove
  Settings/          Input and Rendering settings
  TextMesh Pro/      Unity's text package resources
  WebGLTemplates/    the web page, stream panel and sample clips
Tools/
  CncSimulator/      the data server
  serve-web.py       local server for a web build
```

`TextMesh Pro` and `WebGLTemplates` sit at the root of `Assets` because Unity expects them there.

## 5. Script reference

Paths are under `Assets/FactoryTwin/Scripts/`.

### Zones

| Script | What it does |
| --- | --- |
| `ZoneController` | Runs the app: builds everything, switches views, moves the camera, handles the pointer and keys, refreshes panels |
| `ZoneView` | One zone in the scene: floor area, outlines, clickable units, tinting |
| `ZoneDefinition` | The list of zones with their model objects, cameras and options |
| `ZoneEvents` | Raises the camera feed events for the web page |

### Building

| Script | What it does |
| --- | --- |
| `OpenFactoryRoofOnClick` | Opens and closes the roof with the timeline; starts the app |
| `RoofFader` | Fades the roof as it leaves and returns |
| `InteriorLighting` | Dims daylight and lights the ceiling lamps when the roof is off; serves the light switch |

### Cameras

| Script | What it does |
| --- | --- |
| `FactoryOrbitCamera` | Right-drag to orbit, scroll to zoom |
| `CameraFlight` | Smooth moves between views |
| `CctvCamera` | A mounted camera in the model, with its view area |
| `ZoneCameraAngle` | Position, pitch, yaw and lens of a viewpoint |

### Data

| Script | What it does |
| --- | --- |
| `TelemetrySocket` | WebSocket connection with reconnect |
| `TelemetryFeed` | Parses messages, keeps the shift history, tracks whether the link is live |
| `TelemetryFrame` | The message format as C# classes |
| `ZoneData` | Types passed to the interface, including `IZoneDataSource` and `Effectiveness` (OEE) |
| `ZoneDataBase` | Shared replay, trends, people figures and alerts |
| `CncDataSource`, `AssemblyDataSource`, `QualityDataSource`, `PackagingDataSource`, `WarehouseDataSource`, `DispatchDataSource`, `UtilitiesDataSource`, `OfficeDataSource` | Turn telemetry into one zone's figures, alerts and unit states |
| `OverviewData` | Adds up factory-wide figures |
| `WeatherService` | Fetches Open-Meteo every 10 minutes, retries after 30 seconds, drops readings older than 30 minutes |

### Scene parts

| Script | What it does |
| --- | --- |
| `StackLight` | State light on a machine |
| `ConveyorCartons` | Cartons moving while a line runs |
| `WarehouseModel` | Forklifts and staging pallets |
| `DispatchModel` | Truck, dock forklift and waiting pallets |
| `OfficeModel` | Glow over desks in use |

### Interface

| Script | What it does |
| --- | --- |
| `UI/Panels/OverviewCard` | Factory overview: Site and Production tabs |
| `UI/Panels/ZoneCard` | Zone and machine card: Overview and People tabs |
| `UI/Panels/InteriorPanel` | Light switch and zone list |
| `UI/Panels/CctvOverlay` | Camera name, time and controls |
| `UI/Panels/ReplayBar` | Slider for going back through the shift |
| `UI/Panels/TrendPanel` | Trend chart with metric and range choices |
| `UI/Panels/ZoneMarker` | Floating labels over zones and machines |
| `UI/Widgets/ZoneTheme` | Colours, fonts and building blocks |
| `UI/Widgets/VectorGraphic` | Base class for anti-aliased mesh drawing |
| `UI/Widgets/RoundedBox`, `LineGraph`, `DonutGraph`, `ZoneIcon` | Boxes, charts and icons drawn as meshes |
| `UI/Widgets/UiMotion` | Slides and fades panels |

### Heatmap, What-if and editor tool

| Script | What it does |
| --- | --- |
| `Heatmap/Heatmap` | The OEE, temperature and people layers, their animation and legend |
| `WhatIf/WhatIfMode` | Keeps the switches, asks the server, shows the outcome on the floor |
| `WhatIf/WhatIfPanel` | The What-if screen |
| `WhatIf/WhatIfData` | Request and answer messages |
| `Editor/RoofTimelineBuilder` | Menu **Tools > Factory > Create Roof Timeline**, rebuilds the timeline from the model |

Shaders are in `Resources/Shaders`: `RoofFade` for the lifting roof, `HeatField` for the heatmap floor and `HeatBeam`
for the light columns.

## 6. Limits and what would come next

- **The factory data is simulated**, and its warning and fault limits are example values.
- **The server address is fixed for web builds** (`ws://127.0.0.1:8765`). The Editor can override it with the
  `FACTORY_FEED_URL` environment variable.
- **The weather location is fixed** to Pune.
- **CCTV streams are sample clips** rendered from the model.
