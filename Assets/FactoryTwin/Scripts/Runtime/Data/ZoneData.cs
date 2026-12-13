using System.Collections.Generic;
using UnityEngine;

namespace FactoryZones
{
    internal enum IconKind
    {
        Machine, Play, Pause, Fault, Offline, Temperature, Vibration, Bolt, Box, Camera, Close, Back, People, Robot, Inspect, Home, Sun, Moon, Cloud, Rain, Storm, Fog
    }

    internal enum LinkState
    {
        Waiting, Live, NoSignal
    }

    internal struct Stat
    {
        public IconKind Icon;
        public string Label;
        public string Value;
        public string Unit;
        public Color Color;

        public Stat(IconKind icon, string label, string value, string unit, Color color)
        {
            Icon = icon;
            Label = label;
            Value = value;
            Unit = unit;
            Color = color;
        }
    }

    /// <summary>Overall equipment effectiveness and the three shares it is the product of, in percent.</summary>
    internal struct Effectiveness
    {
        public float Oee;
        public float Availability;
        public float Performance;
        public float Quality;

        private int units;

        /// <summary>Adds one machine, given as shares from 0 to 1.</summary>
        public void Add(float availability, float performance, float quality)
        {
            units++;
            Blend(ref Availability, availability);
            Blend(ref Performance, performance);
            Blend(ref Quality, quality);
            Blend(ref Oee, availability * performance * quality);
        }

        // Keeps a running mean in percent.
        private void Blend(ref float mean, float share) => mean += (share * 100f - mean) / units;

        public static Effectiveness Of(float availability, float performance, float quality)
        {
            var one = new Effectiveness();
            one.Add(availability, performance, quality);
            return one;
        }
    }

    internal struct Alert
    {
        public string Text;
        public string Since;
        public Color Color;
    }

    internal sealed class Series
    {
        public string Name;
        public string Unit;
        public readonly List<float> Values = new List<float>();
        public readonly List<string> Labels = new List<string>();
    }

    internal sealed class Trend
    {
        public Series LastHour;
        public Series Shift;
    }

    /// <summary>Everything the card needs for the whole zone.</summary>
    internal sealed class ZoneSnapshot
    {
        public string Title;
        public IconKind Icon;
        public Color StatusColor;
        public string Subtitle;
        public Stat[] Strip;
        /// <summary>Set for zones that make things; it then leads the card.</summary>
        public Effectiveness? Oee;
        /// <summary>Points gained or lost over the last quarter of an hour.</summary>
        public float OeeChange;
        public Stat Headline;
        public string HeadlineDelta;
        public Color HeadlineDeltaColor;
        public Stat[] Tiles;
        public float[] Spark;
        public string ProgressTitle;
        public string ProgressText;
        public float Progress;
        public readonly List<Alert> Alerts = new List<Alert>();
        public Trend[] Trends;
    }

    /// <summary>One sub-tab of the machine view: three titled rows of up to four values.</summary>
    internal sealed class UnitPage
    {
        public string[] RowTitles;
        public Stat[][] Rows;
    }

    /// <summary>Everything the card needs for one selected machine or asset.</summary>
    internal sealed class UnitSnapshot
    {
        public string Title;
        public string State;
        public Color StateColor;
        public string JobHeading = "Current job";
        public string JobName;
        public string JobDetail;
        public string JobRemaining;
        public Color JobColor = ZoneTheme.Blue;
        public float JobProgress;
        public Effectiveness? Oee;
        public UnitPage[] Pages;
        public string[] PageNames = { "Live", "Health", "Production" };
        public readonly List<Alert> Alerts = new List<Alert>();
        public Trend[] Trends;
    }

    internal sealed class PeopleSnapshot
    {
        public int Occupancy;
        public int Capacity;
        public int ShiftEntries;
        public int PeakOccupancy;
        public string PeakHour;
        public Series EntriesByHour;
        public int CurrentHourIndex;
        public Trend Occupancies;
    }

    /// <summary>How a unit should look in the 3D model.</summary>
    internal struct UnitVisual
    {
        public Color Color;
        public bool Running;
        public bool Blinking;
    }

    /// <summary>Extra moving or changing things a zone adds to the 3D model.</summary>
    internal interface IZoneModel
    {
        void Show(IZoneDataSource data, float seconds);
        void SetVisible(bool visible);
        void Destroy();
    }

    /// <summary>
    /// A zone supplies its own numbers; the card and controller are shared by all zones.
    /// Snapshots describe the replayed minute when one is chosen, otherwise the latest.
    /// </summary>
    internal interface IZoneDataSource
    {
        int UnitCount { get; }
        string UnitName(int index);
        UnitVisual Visual(int index);

        LinkState Link { get; }
        /// <summary>One line saying where the values come from and how fresh they are.</summary>
        string LinkText { get; }

        /// <summary>Number of minutes held; zero until data has arrived.</summary>
        int FrameCount { get; }
        /// <summary>Minute being replayed, or -1 to follow the live data.</summary>
        int ReplayFrame { get; set; }
        string ShownClock { get; }

        ZoneSnapshot Zone();
        UnitSnapshot Unit(int index);
        PeopleSnapshot People();
    }
}
