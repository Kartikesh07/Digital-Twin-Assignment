using System;

namespace FactoryZones
{
    // What-if messages to and from the simulator (Tools/CncSimulator/whatif.js). Field names match the JSON.
#pragma warning disable 0649 // Filled in by JsonUtility.

    [Serializable]
    internal sealed class WhatIfRequest
    {
        public string type = "whatif";
        public int id;
        /// <summary>The minute both runs start from.</summary>
        public int from;
        /// <summary>How far to run ahead; zero for the rest of the shift.</summary>
        public int minutes;
        /// <summary>Numbers of the CNC machines and assembly cells switched off, from 0.</summary>
        public int[] machines;
        public int[] cells;
        public bool compressor;
    }

    [Serializable]
    internal sealed class WhatIfAnswer
    {
        public int id;
        public int from;
        public int minutes;
        public WhatIfFigures @base;
        public WhatIfFigures what;
        /// <summary>Per unit at the end of the run: "OFF", "WAITING" (only because of the switches) or "OK".</summary>
        public string[] machines;
        public string[] cells;
        /// <summary>What goes wrong first, in words, soonest first.</summary>
        public string[] events;
    }

    /// <summary>One run added up over the minutes looked ahead.</summary>
    [Serializable]
    internal sealed class WhatIfFigures
    {
        public float oee;
        public float availability;
        public float performance;
        public float quality;
        public int units;
        public int inspected;
        public int packed;
        public int loaded;
        public int parts;
        public int power;
    }
}
