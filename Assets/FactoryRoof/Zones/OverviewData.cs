using System;
using System.Collections.Generic;

namespace FactoryZones
{
    /// <summary>Factory-wide figures, added up from the latest minute of the data feed.</summary>
    internal sealed class OverviewData
    {
        public const int UnitTarget = 3600;
        // The zones' own capacities added together.
        public const int Capacity = 77;
        private const int RateWindow = 15;

        public static readonly string[] OutputZones = { "CNC", "Assembly", "Inspect", "Packing", "Store" };

        public string Clock;
        public float IndoorTemperature;
        public int Co2;
        public float LabTemperature;
        public float Humidity;
        public int People;
        public int Footfall;
        public readonly int[] FootfallByHour = new int[8];
        public int CurrentHour;
        public int Units;
        public Effectiveness Oee;
        public float Power;
        public int Running;
        public int Idle;
        public int Fault;
        public int Offline;
        public readonly float[] Output = new float[5];

        public static OverviewData From(IReadOnlyList<TelemetryFrame> frames)
        {
            TelemetryFrame f = frames[frames.Count - 1];
            var data = new OverviewData
            {
                Clock = $"{f.minute / 60:00}:{f.minute % 60:00}",
                IndoorTemperature = f.utilities.hvac.indoor,
                Co2 = f.office.co2,
                LabTemperature = f.quality.temperature,
                Humidity = f.quality.humidity,
                Power = f.utilities.power,
                CurrentHour = Math.Max(0, Math.Min(7, (f.minute - 14 * 60) / 60)),
                People = f.occupancy + f.assembly.occupancy + f.quality.occupancy + f.packaging.occupancy
                         + f.warehouse.occupancy + f.dispatch.occupancy + f.utilities.occupancy + f.office.occupancy
            };

            int[][] entries =
            {
                f.entries, f.assembly.entries, f.quality.entries, f.packaging.entries, f.warehouse.entries,
                f.dispatch.entries, f.utilities.entries, f.office.entries
            };
            foreach (int[] zone in entries)
                for (int hour = 0; hour < data.FootfallByHour.Length && hour < zone.Length; hour++)
                {
                    data.FootfallByHour[hour] += zone[hour];
                    data.Footfall += zone[hour];
                }

            foreach (MachineSample m in f.machines)
            {
                data.Oee.Add(m.availability, m.performance, m.quality);
                if (m.state == "RUNNING") data.Running++;
                else if (m.state == "IDLE") data.Idle++;
                else if (m.state == "FAULT") data.Fault++;
                else data.Offline++;
            }

            foreach (CellSample c in f.assembly.cells)
            {
                data.Oee.Add(c.availability, c.performance, c.quality);
                data.Units += c.good;
                if (c.state == "RUNNING") data.Running++;
                else if (c.state == "WAITING") data.Idle++;
                else data.Fault++;
            }

            // Output per hour over the last quarter of an hour, one figure per producing zone.
            int from = Math.Max(0, frames.Count - RateWindow);
            for (int i = from; i < frames.Count; i++)
            {
                TelemetryFrame minute = frames[i];
                foreach (MachineSample m in minute.machines) data.Output[0] += m.output;
                foreach (CellSample c in minute.assembly.cells) data.Output[1] += c.output;
                data.Output[2] += minute.quality.checkedNow;
                foreach (TableSample t in minute.packaging.tables) data.Output[3] += t.output;
                data.Output[4] += minute.warehouse.movesNow;
            }

            for (int i = 0; i < data.Output.Length; i++) data.Output[i] *= 60f / (frames.Count - from);
            return data;
        }
    }
}
