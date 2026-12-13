# Factory digital twin (Unity 6, URP)

A digital twin of a factory in Pune, built from the supplied `factory_.fbx` model.

## Run

1. Start the data simulator (needs [Node.js](https://nodejs.org)): `Tools/CncSimulator/start-simulator.cmd`
2. Open the project in Unity `6000.7.0f1`, open `Assets/Scenes/FactoryRoof.unity` and press Play.

For a web build (using the `DigitalTwin` web template), put the output in `Builds/Web`, run
`python Tools/serve-web.py` and open <http://127.0.0.1:8780>.

The machine, sensor and people figures are simulated, and the clock beside them is the simulated shift time.

## Heatmap

Press **Heatmap** to colour the floor, green through amber to red, by one of three measures:

- **OEE**: each CNC machine and assembly cell, over the shift so far.
- **Temperature**: CNC spindle temperature and the hottest robot motor. Red is at or over the warning limit.
- **People**: each zone by how full it is. The data counts people per zone, not where they stand.

It arrives as a wave from the middle of the floor. Trouble spots ripple and stand under a column of light, and in
**People** each zone fills like a liquid to the share of its capacity. The panel names the worst one and marks where
every machine or zone sits on the scale.

It follows the live data, and the replayed minute inside a zone. Camera views and What-if show the floor without it.

## What-if

Press **What-if** to try things without touching the live view. Switch off CNC machines, assembly cells or the air
compressor, and look 30 minutes, 2 hours or to the end of the shift ahead. The panel shows factory OEE against "no
change", what happens down the line, and what is affected first. Switched-off machines turn grey on the floor and
waiting ones amber. **Reset** starts again from the present minute, **Exit to live** leaves.

The simulator works it out (`Tools/CncSimulator/whatif.js`): two copies of the factory start from the same minute, one
with the switches applied. Its random numbers are seeded, so the difference comes from what was switched. **Restart a
simulator that was already running** so that it can answer.

The results are only as good as the simulation, which is not calibrated against a real factory. OEE here counts good
output in the time looked ahead, so it differs from the shift-to-date figure in the live view.

## Weather

The weather is live, from the free [Open-Meteo](https://open-meteo.com) API (no key needed), and is refreshed every
10 minutes.

**The location is fixed to Pune (18.52 N, 73.86 E)**, where the factory is taken to be. It does not follow the
viewer's location. To move it, change `Place` and the coordinates and time zone in `Url` in
`Assets/FactoryRoof/Zones/WeatherService.cs`.

## CCTV streams

Opening a camera raises `ON_CameraFeed_CLICK` on the web page with `{ zoneId, zoneName, cameraId }`, and leaving it
raises `ON_CameraFeed_CLOSE`. The page then shows the stream listed for that camera id in
`Assets/WebGLTemplates/DigitalTwin/streams.js`.

No real camera addresses were supplied, so **each of the 15 cameras plays a sample clip rendered from the 3D model**
(`Assets/WebGLTemplates/DigitalTwin/streams/`), marked "Sample clip" on the page. These are not real footage, and they
are not in step with the live data. To use real cameras, replace the entries in `streams.js` with a video file, an
HLS address the browser can play, or an embeddable player page. A camera left out of the list opens no panel.

The stream panel is part of the web page, so it appears in the web build only. In the Unity editor the two events are
written to the Console.
