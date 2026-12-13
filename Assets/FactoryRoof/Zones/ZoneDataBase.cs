using System;
using System.Collections.Generic;
using UnityEngine;

namespace FactoryZones
{
    /// <summary>What every zone does with the shared history: replay, trends, people and alerts.</summary>
    internal abstract class ZoneDataBase : IZoneDataSource
    {
        protected const int ShiftStart = 14 * 60;
        protected const int RateWindow = 15;

        private readonly TelemetryFeed feed;
        private int replay = -1;

        protected ZoneDataBase(TelemetryFeed feed) => this.feed = feed;

        public abstract int UnitCount { get; }
        public abstract string UnitName(int index);
        public abstract UnitVisual Visual(int index);
        public abstract ZoneSnapshot Zone();
        public abstract UnitSnapshot Unit(int index);
        public abstract PeopleSnapshot People();

        public int FrameCount => feed.Frames.Count;
        public LinkState Link => feed.Link;

        public int ReplayFrame
        {
            // A new history can be shorter than the one being replayed.
            get => replay < FrameCount ? replay : -1;
            set => replay = value < 0 || FrameCount == 0 ? -1 : Mathf.Min(value, FrameCount - 1);
        }

        /// <summary>Number of frames up to and including the one being shown.</summary>
        protected int End => ReplayFrame < 0 ? FrameCount : ReplayFrame + 1;
        protected TelemetryFrame Shown => feed.Frames[End - 1];
        protected TelemetryFrame At(int index) => feed.Frames[index];

        public string ShownClock => FrameCount == 0 ? "--:--" : Clock(Shown.minute);

        public string LinkText
        {
            get
            {
                if (FrameCount == 0) return "Waiting for data  ·  start the simulator";
                if (Link == LinkState.NoSignal) return $"No signal  ·  last data {Clock(At(FrameCount - 1).minute)}";
                return $"{(ReplayFrame < 0 ? "Live" : "Replay")} {ShownClock}  ·  Simulated feed";
            }
        }

        /// <summary>True when there is nothing current to show on the 3D model.</summary>
        protected bool Dark => FrameCount == 0 || Link == LinkState.NoSignal && ReplayFrame < 0;

        // "end" is a count of frames, so frame end - 1 is the latest one included.
        protected Trend MakeTrend(string name, string unit, Func<int, float> sample)
        {
            int last = End;
            var hour = new Series { Name = name, Unit = unit };
            for (int end = last - 60; end <= last; end += 5) Add(hour, Mathf.Max(1, end), sample);

            var shift = new Series { Name = name, Unit = unit };
            for (int end = 15; end < last; end += 15) Add(shift, end, sample);
            Add(shift, last, sample);
            return new Trend { LastHour = hour, Shift = shift };
        }

        private void Add(Series series, int end, Func<int, float> sample)
        {
            end = Mathf.Min(end, FrameCount);
            series.Values.Add(sample(end));
            series.Labels.Add(Clock(At(end - 1).minute));
        }

        /// <summary>Per hour, from a per-minute amount averaged over the preceding window.</summary>
        protected float HourlyRate(int end, Func<TelemetryFrame, float> perMinute)
        {
            int from = Mathf.Max(0, end - RateWindow);
            float total = 0f;
            for (int i = from; i < end; i++) total += perMinute(At(i));
            return end > from ? total * 60f / (end - from) : 0f;
        }

        protected PeopleSnapshot MakePeople(int capacity, Func<TelemetryFrame, int> occupancy,
            Func<TelemetryFrame, int[]> entries)
        {
            TelemetryFrame frame = Shown;
            int[] byHourCounts = entries(frame);
            var byHour = new Series { Name = "Entries", Unit = "people" };
            int total = 0, peak = 0;
            for (int i = 0; i < byHourCounts.Length; i++)
            {
                byHour.Values.Add(byHourCounts[i]);
                byHour.Labels.Add($"{14 + i:00}");
                total += byHourCounts[i];
                if (byHourCounts[i] > byHourCounts[peak]) peak = i;
            }

            int highest = 0;
            for (int i = 0; i < End; i++) highest = Mathf.Max(highest, occupancy(At(i)));

            return new PeopleSnapshot
            {
                Occupancy = occupancy(frame),
                Capacity = capacity,
                ShiftEntries = total,
                PeakOccupancy = highest,
                PeakHour = $"{14 + peak:00}:00–{15 + peak:00}:00",
                EntriesByHour = byHour,
                CurrentHourIndex = Mathf.Clamp((frame.minute - ShiftStart) / 60, 0, byHourCounts.Length - 1),
                Occupancies = MakeTrend("Occupancy", "people", end => occupancy(At(end - 1)))
            };
        }

        protected static UnitPage Page(params (string title, Stat[] values)[] rows)
        {
            var page = new UnitPage { RowTitles = new string[rows.Length], Rows = new Stat[rows.Length][] };
            for (int i = 0; i < rows.Length; i++)
            {
                page.RowTitles[i] = rows[i].title;
                page.Rows[i] = rows[i].values;
            }

            return page;
        }

        protected static Alert MakeAlert(string text, string since, Color color) =>
            new Alert { Text = text, Since = since, Color = color };

        /// <summary>Alerts are ordered by urgency, because the card only has room for the first two.</summary>
        protected static void AddAfterFaults(List<Alert> alerts, Alert alert)
        {
            int after = alerts.FindLastIndex(item => item.Color == ZoneTheme.Red) + 1;
            alerts.Insert(after, alert);
        }

        protected static Stat Value(string label, string value, string unit) =>
            Value(label, value, unit, ZoneTheme.Ink);

        protected static Stat Value(string label, string value, string unit, Color color) =>
            new Stat(IconKind.Machine, label, value, unit, color);

        protected static string Duration(int minutes) =>
            minutes < 60 ? $"{minutes} min" : $"{minutes / 60} h {minutes % 60:00}";

        protected static string Clock(int minutes) => $"{minutes / 60:00}:{minutes % 60:00}";
    }
}
