# Factory digital twin (Unity 6, URP)

A digital twin of a factory in Pune, built from the supplied `factory_.fbx` model with Unity `6000.7.0f1` (LTS) and the
Universal Render Pipeline. The model provided is a factory, so the zones are factory areas (machining, assembly,
warehouse, loading bay and so on).

![Overview: the factory with its roof on](docs/screenshots/01-overview.png)

## Setup

You need:

- Unity `6000.7.0f1`
- [Node.js](https://nodejs.org), for the data simulator (no packages to install)
- [Git LFS](https://git-lfs.com), because the model and videos are stored with it

Clone with Git LFS installed. GitHub's **Download ZIP** leaves the large files out.

```
git lfs install
git clone https://github.com/Kartikesh07/Digital-Twin-Assignment.git
```

## Run

1. **Start the data simulator and leave its window open:** run `Tools/CncSimulator/start-simulator.cmd`
   (or `node Tools/CncSimulator/server.js`).
2. Open the project in Unity and open `Assets/FactoryTwin/Scenes/FactoryTwin.unity`.
3. Press **Play**.

The header of the overview card reads **Live** once the data is arriving. **The simulator is required:** without it the
factory figures stay blank and the card says "Waiting for data". The weather still loads.

## Where the data comes from

| Data | Source | How it arrives |
| --- | --- | --- |
| Weather | [Open-Meteo](https://open-meteo.com) public API, real and current | HTTP with `UnityWebRequest`, every 10 minutes |
| Machines, sensors, people | The included simulator, standing in for a plant server | WebSocket on `ws://127.0.0.1:8765`, one simulated minute every 1.5 s |

The Unity app only receives and displays the factory data, so a real server sending the same messages could replace the
simulator. The message format is described in [Tools/CncSimulator/README.md](Tools/CncSimulator/README.md).

## Walkthrough

Controls: **left click** to select, **right drag** to orbit, **scroll** to zoom, **Esc** to step back, **arrow keys** to move between zones or cameras, **Home** to go back outside.

### 1. Home view

The building with its roof on. The overview card shows factory OEE, the live weather, indoor sensors, people on site and
footfall by hour. Its **Production** tab shows units made, power and machine status.

### 2. Roof-lift view

Click the building. A timeline animation lifts the roof off, the interior lights come on and the interior panel appears,
with the light switch and every zone. **Home** plays the animation backwards.

![Interior with the roof lifted](docs/screenshots/02-interior.png)

### 3. Zone views

Click a zone on the floor, its label or its row in the interior panel. The camera flies to it and its card opens. Click
a machine for its own figures, and drag **Replay shift** to look back.

![CNC Machining zone](docs/screenshots/03-zone.png)

The **People** tab shows occupancy against capacity, peak hour, footfall by hour and the occupancy trend.

![People tab of a zone](docs/screenshots/04-zone-people.png)

### 4. CCTV viewpoints

Press the camera icon on the interior panel or on a zone's card. There are 15 viewpoints, each with its own position,
pitch, yaw and lens. In the web build, the stream panel opens beside the view.

![Camera view with its stream panel](docs/screenshots/05-camera.jpg)

### 5. Heatmap

Press **Heatmap** to colour the floor, green through amber to red:

- **OEE**: each CNC machine and assembly cell, over the shift so far.
- **Temperature**: CNC spindle temperature and the hottest robot motor. Red is at or over the warning limit.
- **People**: each zone by how full it is. The data counts people per zone, not where they stand.

![OEE heatmap](docs/screenshots/06-heatmap-oee.png)

![People heatmap](docs/screenshots/07-heatmap-people.png)

### 6. What-if

Press **What-if** to try things without touching the live view. Switch off CNC machines, assembly cells or the air
compressor, and look 30 minutes, 2 hours or to the end of the shift ahead. The panel compares factory OEE with "no
change", shows what happens down the line and what is affected first.

![What-if with three CNC machines off](docs/screenshots/08-what-if.png)

The simulator works it out (`Tools/CncSimulator/whatif.js`) from two copies of the factory that start at the same minute,
one with the switches applied. The results are only as good as the simulation, which is not calibrated against a real
factory. OEE here counts good output in the time looked ahead, so it differs from the shift-to-date figure.

## Requirements and where they are

Paths are under `Assets/FactoryTwin/`. How it all fits together is in the [technical design](docs/TECHNICAL_DESIGN.md).

| Requirement | Where to see it | Main code |
| --- | --- | --- |
| 1. Home view: roof on, footfall, occupancy, sensors | Press Play | `Scripts/Runtime/UI/Panels/OverviewCard.cs`, `Scripts/Runtime/Data/OverviewData.cs` |
| 2. Roof lift by timeline, interior lighting and panel, reversible | Click the building, then **Home** | `Scripts/Runtime/Building/OpenFactoryRoofOnClick.cs`, `Resources/Timelines/RoofLift.playable`, `Scripts/Runtime/Building/InteriorLighting.cs` |
| 3. Zone views: occupancy, peak hours, graphs | Click a zone, then **People** | `Scripts/Runtime/Zones/ZoneController.cs`, `Scripts/Runtime/UI/Panels/ZoneCard.cs`, `Scripts/Runtime/Zones/ZoneDefinition.cs` |
| 4. CCTV viewpoints and `ON_CameraFeed_CLICK` | Camera icon | `Scripts/Runtime/Cameras/ZoneCameraAngle.cs`, `Scripts/Runtime/Zones/ZoneEvents.cs`, `Plugins/WebGL/CameraFeed.jslib` |
| 5. Live weather on the overview | Overview card, **Site** tab | `Scripts/Runtime/Data/WeatherService.cs` |

## CCTV streams

Opening a camera raises `ON_CameraFeed_CLICK` on the web page with `{ zoneId, zoneName, cameraId }`, and leaving it
raises `ON_CameraFeed_CLOSE`. The page then shows the stream listed for that camera id in
`Assets/WebGLTemplates/DigitalTwin/streams.js`.

No real camera addresses were supplied, so **each camera plays a sample clip rendered from the 3D model**, marked
"Sample clip" on the page. These are not real footage and are not in step with the live data. To use real cameras,
replace the entries in `streams.js` with a video file, an HLS address the browser can play, or an embeddable player page.

The stream panel is part of the web page, so it appears in the web build only. In the Unity editor the two events are
written to the Console.

## Weather location

**The location is fixed to Pune (18.52 N, 73.86 E)**, where the factory is taken to be. It does not follow the viewer's
location. To move it, change `Place` and the coordinates and time zone in `Url` in
`Assets/FactoryTwin/Scripts/Runtime/Data/WeatherService.cs`.

## Web build

Needs the Web Build Support module and [Python](https://www.python.org).

1. In Unity, build for **Web** into `Builds/Web`. The project uses its own `DigitalTwin` web template.
2. Start the simulator.
3. Run `python Tools/serve-web.py` and open <http://127.0.0.1:8780>.
