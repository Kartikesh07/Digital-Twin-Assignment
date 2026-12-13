# Factory simulator

Stands in for the CNC machines, robotic assembly cells, quality lab, packaging line, warehouse, loading bay, plant rooms and office, their sensors and the server behind them. The Unity twin only
receives and displays what this sends, so real machines could replace it by sending the same messages.

The two are linked: assembly uses the parts the CNC cell makes, through a stock buffer, so a CNC
shortfall eventually leaves the robots waiting. Finished units queue for inspection, and the CMM
samples CNC parts, so a worn tool shows up there and on the CNC card. Units that pass are packed,
palletised and wrapped. The forklifts put those pallets into the racks, and picked pallets are loaded onto trucks. Factory power is added
up from the zones, and compressed air and chilled water feed back into assembly and CNC. Restart the simulator after changing its files.

All values are **simulated**. The warning and fault limits are example values.

## Run

Start it before (or after) pressing Play in Unity. Needs [Node.js](https://nodejs.org), no packages.

    start-simulator.cmd

or `node server.js [port] [secondsPerSimulatedMinute]`. It listens on `ws://127.0.0.1:8765`,
which is also set in `Assets/FactoryTwin/Scripts/Runtime/Data/TelemetryFeed.cs`. To point Unity elsewhere, set the
`FACTORY_FEED_URL` environment variable.

## Messages

JSON text over WebSocket. On connecting, a `history` message carries every minute of the shift so far;
after that one `frame` message arrives per simulated minute. When the shift ends it starts over and
sends a new `history`.

    { "type": "frame", "frames": [ { "minute": 1046, "occupancy": 8, "entries": [..], "machines": [..], "assembly": {..}, "quality": {..}, "packaging": {..}, "warehouse": {..}, "dispatch": {..}, "utilities": {..}, "office": {..} } ] }

The machine and cell fields are listed in `Assets/FactoryTwin/Scripts/Runtime/Data/TelemetryFrame.cs`.
