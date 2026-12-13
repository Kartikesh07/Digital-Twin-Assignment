using System;
using UnityEngine;

namespace FactoryZones
{
    /// <summary>What differs between zones. Adding a zone means adding one of these and a data source.</summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    internal sealed class ZoneDefinition
    {
        public string Id;
        public string Name;
        /// <summary>Model objects that can be clicked for their own view, in data source order.</summary>
        public string[] Units;
        /// <summary>Other model objects that belong to the zone's floor area.</summary>
        public string[] Props;
        /// <summary>The CCTV points that watch this zone.</summary>
        public ZoneCameraAngle[] Cameras = Array.Empty<ZoneCameraAngle>();
        /// <summary>Pitch of the normal zone view; steeper where walls stand close to the equipment.</summary>
        public float FocusPitch = 64f;
        public Func<TelemetryFeed, IZoneDataSource> CreateData;
        /// <summary>Units that carry cartons, which move while the unit runs.</summary>
        public string[] Conveyors = Array.Empty<string>();
        /// <summary>How many of the units, from the first, get a stack light; -1 for all.</summary>
        public int LitUnits = -1;
        /// <summary>Where each unit's label sits relative to its centre, to keep close labels apart.</summary>
        public Vector3[] LabelOffsets;
        /// <summary>Screen shift of the zone's own label, where it would cover a neighbour's.</summary>
        public Vector2 MarkerShift;
        /// <summary>Builds the zone's own moving parts. Runs before the zone is measured.</summary>
        public Func<Transform, IZoneModel> CreateModel;

        public static readonly ZoneDefinition[] All =
        {
            new ZoneDefinition
            {
                Id = "cnc-machining",
                Name = "CNC Machining",
                Units = Numbered("CNC_", 8),
                Props = Concat(Numbered("PartsPallet_", 8), Numbered("ToolCabinet_", 8)),
                Cameras = new[]
                {
                    new ZoneCameraAngle("CNC-A", -13.5f, 5.6f, 6.5f, 38f, 134f, 67f),
                    new ZoneCameraAngle("CNC-B", 12f, 5.6f, -10f, 39f, 314f, 69f)
                },
                CreateData = feed => new CncDataSource(feed)
            },
            new ZoneDefinition
            {
                Id = "robotic-assembly",
                Name = "Robotic Assembly",
                Units = Numbered("AssemblyCell_", 4),
                Props = Array.Empty<string>(),
                Cameras = new[]
                {
                    new ZoneCameraAngle("ASM-A", -13.2f, 5.2f, 11f, 41f, 81f, 71f),
                    new ZoneCameraAngle("ASM-B", 12f, 5f, 7.2f, 37f, 308f, 62f)
                },
                CreateData = feed => new AssemblyDataSource(feed)
            },
            new ZoneDefinition
            {
                Id = "quality-inspection",
                Name = "Quality Inspection & Lab",
                Units = new[] { "CMM_01", "SurfacePlate_01", "QC_Desk_01" },
                Props = Concat(Numbered("LabBench_", 3), Numbered("QC_Cabinet_", 3)),
                // The lab is a partitioned room, so both views look down over its walls.
                FocusPitch = 76f,
                Cameras = new[]
                {
                    new ZoneCameraAngle("QC-A", 5.8f, 5.8f, -9.6f, 52f, 223f, 75f)
                },
                CreateData = feed => new QualityDataSource(feed)
            },
            new ZoneDefinition
            {
                Id = "packaging",
                Name = "Packaging",
                Units = Concat(Numbered("PackingTable_", 4),
                    Concat(Numbered("RollerConveyor_", 2), Numbered("StretchWrapper_", 2))),
                Props = Numbered("Packing_Pallet_", 6),
                Conveyors = Numbered("RollerConveyor_", 2),
                Cameras = new[]
                {
                    new ZoneCameraAngle("PCK-A", 12f, 5.4f, 6.6f, 41f, 45f, 65f),
                    new ZoneCameraAngle("PCK-B", 27.4f, 5.4f, 7f, 44f, 315f, 69f)
                },
                CreateData = feed => new PackagingDataSource(feed)
            },
            new ZoneDefinition
            {
                Id = "warehouse",
                Name = "Warehouse",
                // A unit name without its own object stands for every object numbered under it.
                Units = new[]
                {
                    "Rack_A1", "Rack_A2", "Rack_B1", "Rack_B2", "Rack_C1", "Rack_C2", "Forklift_01", "Forklift_02"
                },
                Props = Numbered("Staging_Pallet_", 15),
                LitUnits = 6,
                LabelOffsets = new[]
                {
                    new Vector3(0f, 0f, 6f), new Vector3(0f, 0f, -4f), new Vector3(0f, 0f, 6f),
                    new Vector3(0f, 0f, -4f), new Vector3(0f, 0f, 6f), new Vector3(0f, 0f, -4f),
                    Vector3.zero, Vector3.zero
                },
                Cameras = new[]
                {
                    new ZoneCameraAngle("WH-A", 27.4f, 6f, 9f, 37f, 221f, 70f),
                    new ZoneCameraAngle("WH-B", 13f, 6f, -17.8f, 43f, 44f, 78f)
                },
                CreateModel = factory => new WarehouseModel(factory),
                CreateData = feed => new WarehouseDataSource(feed)
            },
            new ZoneDefinition
            {
                Id = "dispatch",
                Name = "Dispatch & Loading Bay",
                // The dock forklift is a copy made by the zone's model; the warehouse keeps both originals.
                Units = new[] { "Box_Truck", "Dock_Leveller", DispatchModel.ForkliftName },
                Props = Concat(Numbered("Dispatch_Pallet_", 18), Numbered("Dock_Pallet_", 2)),
                // A light on the dock would stand in the forklift's way.
                LitUnits = 0,
                // Steep, because the walls of the loading bay are tall.
                FocusPitch = 76f,
                Cameras = new[]
                {
                    new ZoneCameraAngle("DSP-A", -23.8f, 6.6f, -0.6f, 41f, 348f, 66f),
                    new ZoneCameraAngle("DSP-B", -15f, 6.2f, 14.5f, 38f, 210f, 74f),
                    new ZoneCameraAngle("DSP-C", -23f, 6.5f, 19f, 29f, 194f, 62f)
                },
                CreateModel = factory => new DispatchModel(factory),
                CreateData = feed => new DispatchDataSource(feed)
            },
            new ZoneDefinition
            {
                Id = "utilities",
                Name = "Utilities & Building Services",
                MarkerShift = new Vector2(-60f, 30f),
                Units = new[]
                    { "Transformer_01", "ElectricalPanel", "AirCompressor_01", "AirReceiver", "Chiller_01" },
                Props = new[] { "Utility_Piping" },
                // The panels stand on two walls, so their label sits over one row of them.
                LabelOffsets = new[]
                    { Vector3.zero, new Vector3(-2.2f, 0f, 0f), Vector3.zero, Vector3.zero, Vector3.zero },
                // Partitioned plant rooms, so both views look down over the walls.
                FocusPitch = 76f,
                Cameras = new[]
                {
                    new ZoneCameraAngle("UTL-A", -3.9f, 5.8f, -9.9f, 50f, 223f, 76f)
                },
                CreateData = feed => new UtilitiesDataSource(feed)
            },
            new ZoneDefinition
            {
                Id = "office",
                Name = "Office & Administration",
                Units = new[] { "Desk", "MeetingTable_01", "Sofa_01", "FileCabinet" },
                LabelOffsets = new[] { Vector3.zero, Vector3.zero, Vector3.zero, new Vector3(0f, 0f, -4f) },
                Props = Numbered("Plant_", 4),
                LitUnits = 0,
                // Partitioned rooms, so both views look down over the walls.
                FocusPitch = 76f,
                Cameras = new[]
                {
                    new ZoneCameraAngle("OFF-A", -13.9f, 6f, 0.2f, 49f, 222f, 78f),
                    new ZoneCameraAngle("OFF-B", -27.8f, 6f, -17.8f, 55f, 44f, 78f)
                },
                CreateModel = factory => new OfficeModel(factory),
                CreateData = feed => new OfficeDataSource(feed)
            }
        };

        private static string[] Numbered(string prefix, int count)
        {
            var names = new string[count];
            for (int i = 0; i < count; i++) names[i] = $"{prefix}{i + 1:00}";
            return names;
        }

        private static string[] Concat(string[] first, string[] second)
        {
            var names = new string[first.Length + second.Length];
            first.CopyTo(names, 0);
            second.CopyTo(names, first.Length);
            return names;
        }
    }
}
