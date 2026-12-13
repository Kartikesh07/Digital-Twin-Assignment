using System;

namespace FactoryZones
{
    // The message format of the data feed (Tools/CncSimulator). Field names match the JSON.
#pragma warning disable 0649 // Filled in by JsonUtility.

    [Serializable]
    internal sealed class TelemetryMessage
    {
        /// <summary>"history" replaces everything held; "frame" appends.</summary>
        public string type;
        public TelemetryFrame[] frames;
        /// <summary>Sent only as the reply to a "whatif" request.</summary>
        public WhatIfAnswer whatif;
    }

    /// <summary>The whole cell at one minute.</summary>
    [Serializable]
    internal sealed class TelemetryFrame
    {
        public int minute;
        public int occupancy;
        public int[] entries;
        public MachineSample[] machines;
        public AssemblySection assembly;
        public QualitySection quality;
        public PackagingSection packaging;
        public WarehouseSection warehouse;
        public DispatchSection dispatch;
        public UtilitiesSection utilities;
        public OfficeSection office;
    }

    /// <summary>The office, as counts and room states only.</summary>
    [Serializable]
    internal sealed class OfficeSection
    {
        public int occupancy;
        public int capacity;
        public int[] entries;
        /// <summary>One entry per desk: 1 when in use.</summary>
        public int[] desks;
        public int visitors;
        public int visitorWarning;
        public int signedIn;
        public int waitMinutes;
        public float temperature;
        public int co2;
        public int co2Warning;
        public int lighting;
        public bool boost;
        public float power;
        public MeetingSample meeting;
        public CabinetSample cabinet;
    }

    [Serializable]
    internal sealed class MeetingSample
    {
        public bool busy;
        public string title;
        public int people;
        public int until;
        public string nextTitle;
        public int nextAt;
    }

    [Serializable]
    internal sealed class CabinetSample
    {
        public bool open;
        public int opens;
        public int lastOpened;
        public int minutesOpen;
    }

    /// <summary>Power, compressed air, chilled water and air handling for the whole factory.</summary>
    [Serializable]
    internal sealed class UtilitiesSection
    {
        public int occupancy;
        public int[] entries;
        public float power;
        public float energy;
        public float budget;
        /// <summary>Power per distribution panel in kW.</summary>
        public float[] panels;
        public float pressure;
        public float pressureWarning;
        public TransformerSample transformer;
        public CompressorSample compressor;
        public ChillerSample chiller;
        public HvacSample hvac;
    }

    [Serializable]
    internal sealed class TransformerSample
    {
        public float load;
        public int rating;
        public float winding;
        public int voltage;
        public float powerFactor;
    }

    [Serializable]
    internal sealed class CompressorSample : StationSample
    {
        public float current;
        public float oil;
        public int hours;
        public string maintenance;
    }

    [Serializable]
    internal sealed class ChillerSample : StationSample
    {
        public float supply;
        public float returnTemp;
        public int load;
        public float cop;
        public string maintenance;
    }

    [Serializable]
    internal sealed class HvacSample
    {
        public float indoor;
        public int filter;
        public int filterWarning;
    }

    /// <summary>Dispatch lanes, the dock and the truck being loaded.</summary>
    [Serializable]
    internal sealed class DispatchSection
    {
        public int occupancy;
        public int[] entries;
        public int waiting;
        public int laneSpaces;
        public int lanesWarning;
        public int shipped;
        public int planned;
        public int loaded;
        public int trucksGone;
        public int onTime;
        public int movesNow;
        public TruckSample truck;
        public LevellerSample leveller;
        public ForkliftSample forklift;
    }

    [Serializable]
    internal sealed class TruckSample : StationSample
    {
        public string order;
        public string destination;
        public int onBoard;
        public int capacity;
        public int weight;
        public int minutesAtDock;
        public int lateBy;
    }

    [Serializable]
    internal sealed class LevellerSample : StationSample
    {
        public float pressure;
        public int cycles;
        public string maintenance;
    }

    /// <summary>Staging, the rack rows and the forklifts that work between them.</summary>
    [Serializable]
    internal sealed class WarehouseSection
    {
        public int occupancy;
        public int[] entries;
        public int staging;
        public int stagingSpaces;
        public int stagingWarning;
        public int rowSlots;
        public int picked;
        public int planned;
        public int moves;
        public int movesNow;
        public float temperature;
        public RowSample[] rows;
        public ForkliftSample[] forklifts;
    }

    [Serializable]
    internal sealed class RowSample
    {
        public string name;
        public int stored;
        public string goods;
        public int lastIn;
        public int lastOut;
        public int load;
        /// <summary>Why the row is out of use, or empty.</summary>
        public string flag;
    }

    [Serializable]
    internal sealed class ForkliftSample : StationSample
    {
        /// <summary>PICKUP, TO_RACK, AT_RACK, TO_STAGING or CHARGER: where it is heading.</summary>
        public string phase;
        public bool loaded;
        public string task;
        public int row;
        public int section;
        public float battery;
        public float speed;
        public int load;
        public float hours;
        public int moves;
        public int impacts;
    }

    /// <summary>Packing tables, roller conveyors and stretch wrappers.</summary>
    [Serializable]
    internal sealed class PackagingSection
    {
        public int occupancy;
        public int[] entries;
        public int queue;
        public int pallets;
        public int palletTarget;
        public int palletCartons;
        public TableSample[] tables;
        public LineSample[] lines;
        public WrapperSample[] wrappers;
    }

    [Serializable]
    internal class StationSample
    {
        public string state;
        public string reason;
        public int since;
    }

    [Serializable]
    internal sealed class TableSample : StationSample
    {
        public int cartons;
        public int rejected;
        /// <summary>Units packed during this minute.</summary>
        public float output;
        public int packSeconds;
        public float weight;
        public float expectedWeight;
        public string lastResult;
        public int stock;
    }

    [Serializable]
    internal sealed class LineSample : StationSample
    {
        public float speed;
        public float current;
        public int onLine;
        public int cartons;
        public int jams;
        public string maintenance;
    }

    [Serializable]
    internal sealed class WrapperSample : StationSample
    {
        public int onPallet;
        public float tension;
        public int film;
        public int pallets;
    }

    /// <summary>Final inspection, the coordinate measuring machine and the lab's surroundings.</summary>
    [Serializable]
    internal sealed class QualitySection
    {
        public int occupancy;
        public int[] entries;
        public int queue;
        public int queueWarning;
        public int assembled;
        public int inspected;
        public int passed;
        public int failed;
        public int checkedNow;
        public string[] defectNames;
        public int[] defects;
        public float temperature;
        public float humidity;
        public string deskState;
        public string deskReason;
        public PlateSample plate;
        public CmmSample cmm;
    }

    [Serializable]
    internal sealed class PlateSample
    {
        public string state;
        public int checks;
        public int failed;
        public float flatness;
        public int measuredAt;
    }

    /// <summary>The latest CNC part measured, and how each CNC machine's last sample came out.</summary>
    [Serializable]
    internal sealed class CmmSample
    {
        public string state;
        /// <summary>Number of the CNC machine the part came from.</summary>
        public int machine;
        public string job;
        public int measuredAt;
        public int toolLife;
        public string result;
        public FeatureSample[] features;
        public int samples;
        public int failed;
        public float progress;
        /// <summary>Largest deviation of each machine's last sample, in percent of tolerance; -1 if none.</summary>
        public int[] worstByMachine;
        public int calibrationDays;
    }

    [Serializable]
    internal sealed class FeatureSample
    {
        public string name;
        public float deviation;
        public float tolerance;
    }

    /// <summary>The assembly cells and the stock of CNC parts they draw from.</summary>
    [Serializable]
    internal sealed class AssemblySection
    {
        public int occupancy;
        public int[] entries;
        public int stock;
        public int stockCapacity;
        public int stockWarning;
        public CellSample[] cells;
    }

    /// <summary>One robotic cell at one minute.</summary>
    [Serializable]
    internal sealed class CellSample
    {
        public string state;
        public string mode;
        public string program;
        public float speedOverride;
        public float toolSpeed;
        public float payload;
        public float[] jointLoads;
        public float[] motorTemperatures;
        /// <summary>Gripper vacuum below atmosphere, in kPa.</summary>
        public float vacuum;
        public float pickSuccess;
        public int serviceHours;
        public int serviceInterval;
        public float cycleTime;
        public float targetCycle;
        public int feeder;
        public float power;
        public float energy;
        public int good;
        public int rejected;
        public int screwPass;
        public int screwFail;
        /// <summary>Units built during this minute.</summary>
        public float output;
        public float availability;
        public float performance;
        public float quality;
        public string alarm;
        public int since;
        public string maintenance;
    }

    /// <summary>One machine at one minute, as its controller, sensors and server report it.</summary>
    [Serializable]
    internal sealed class MachineSample
    {
        public string state;
        public string mode;
        public string job;
        public string program;
        public int block;
        public int tool;
        public float spindleSpeed;
        public float spindleOverride;
        public float spindleLoad;
        public float feedRate;
        public float feedOverride;
        public float loadX;
        public float loadY;
        public float loadZ;
        public float temperature;
        public float vibration;
        public float coolant;
        public float toolLife;
        public float power;
        public float energy;
        public float cycleProgress;
        public int cycleMinutes;
        public int partTarget;
        public int good;
        public int rejected;
        /// <summary>Production rate during this minute, in parts per minute.</summary>
        public float output;
        public int runMinutes;
        public int cuttingMinutes;
        public float availability;
        public float performance;
        public float quality;
        public string alarmCode;
        public string alarm;
        public int since;
        public string maintenance;
        /// <summary>Estimated minutes until a fault limit is reached, or -1.</summary>
        public int minutesToTempLimit;
        public int minutesToVibrationLimit;
    }
}
