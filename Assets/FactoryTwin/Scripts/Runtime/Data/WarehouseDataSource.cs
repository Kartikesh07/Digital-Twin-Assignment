using System.Collections.Generic;
using UnityEngine;

namespace FactoryZones
{
    /// <summary>The warehouse, as received from the data feed. Units are six rack rows, then two forklifts.</summary>
    internal sealed class WarehouseDataSource : ZoneDataBase
    {
        private const int Capacity = 5;
        private const int Rows = 6;
        private const int Trucks = 2;
        private const float BatteryLow = 20f;

        private static readonly string[] RowNames = { "A1", "A2", "B1", "B2", "C1", "C2" };

        public WarehouseDataSource(TelemetryFeed feed) : base(feed)
        {
        }

        public override int UnitCount => Rows + Trucks;

        public override string UnitName(int index)
        {
            if (index >= Rows) return $"FLT-{index - Rows + 1:00}";
            if (FrameCount == 0) return RowNames[index];
            WarehouseSection w = Shown.warehouse;
            return $"{RowNames[index]}  {w.rows[index].stored * 100 / w.rowSlots}%";
        }

        public bool TryGetSection(out WarehouseSection section)
        {
            section = FrameCount == 0 ? null : Shown.warehouse;
            return section != null;
        }

        public override UnitVisual Visual(int index)
        {
            if (Dark) return new UnitVisual { Color = ZoneTheme.Grey };
            WarehouseSection w = Shown.warehouse;
            if (index < Rows)
            {
                RowSample row = w.rows[index];
                return new UnitVisual
                {
                    Color = row.flag != "" ? ZoneTheme.Red : NearlyFull(w, row) ? ZoneTheme.Amber : ZoneTheme.Green,
                    Blinking = row.flag != ""
                };
            }

            ForkliftSample truck = w.forklifts[index - Rows];
            return new UnitVisual { Color = StateColor(truck), Running = truck.state == "WORKING" };
        }

        public override ZoneSnapshot Zone()
        {
            var snapshot = new ZoneSnapshot { Title = "Warehouse", Icon = IconKind.Box, Subtitle = LinkText };
            if (FrameCount == 0) return snapshot;

            WarehouseSection w = Shown.warehouse;
            int stored = Stored(w);
            int working = 0, charging = 0, stopped = 0;
            foreach (ForkliftSample truck in w.forklifts)
            {
                if (truck.state == "WORKING") working++;
                else if (truck.state == "CHARGING") charging++;
                else if (truck.state == "STOPPED") stopped++;
            }

            for (int i = 0; i < Rows; i++) AddRowAlerts(snapshot.Alerts, w, i, $"Row {RowNames[i]}: ");
            for (int i = 0; i < Trucks; i++) AddTruckAlerts(snapshot.Alerts, w.forklifts[i], UnitName(Rows + i) + ": ");
            if (w.staging >= w.stagingWarning)
                AddAfterFaults(snapshot.Alerts,
                    MakeAlert($"Staging backing up, {w.staging} pallets", "", ZoneTheme.Amber));

            snapshot.StatusColor = snapshot.Alerts.Exists(a => a.Color == ZoneTheme.Red) ? ZoneTheme.Red
                : snapshot.Alerts.Count > 0 ? ZoneTheme.Amber : ZoneTheme.Green;
            snapshot.Strip = new[]
            {
                new Stat(IconKind.Box, "Stored", stored.ToString(), "", ZoneTheme.Ink),
                new Stat(IconKind.Box, "Staging", w.staging.ToString(), "",
                    w.staging >= w.stagingWarning ? ZoneTheme.Amber : ZoneTheme.Blue),
                new Stat(IconKind.Play, "Working", working.ToString(), "", ZoneTheme.Green),
                new Stat(IconKind.Bolt, "Charging", charging.ToString(), "", ZoneTheme.Amber),
                new Stat(IconKind.Fault, "Stopped", stopped.ToString(), "", ZoneTheme.Red)
            };

            float rate = Rate(End);
            float previous = Rate(End - RateWindow);
            float change = previous > 0f ? (rate - previous) * 100f / previous : 0f;
            snapshot.Headline =
                new Stat(IconKind.Box, "Pallet moves · last 15 min", rate.ToString("N0"), "moves/hr", ZoneTheme.Blue);
            snapshot.HeadlineDelta = $"{(change >= 0f ? "▲ +" : "▼ ")}{change:0.0}%";
            snapshot.HeadlineDeltaColor = change >= 0f ? ZoneTheme.Green : ZoneTheme.Red;

            snapshot.Tiles = new[]
            {
                new Stat(IconKind.Box, "Storage used", UsedPercent(w).ToString("0"), "%", ZoneTheme.Teal),
                new Stat(IconKind.Box, "Free slots", (Rows * w.rowSlots - stored).ToString(), "", ZoneTheme.Teal),
                new Stat(IconKind.Temperature, "Temperature", w.temperature.ToString("0.0"), "°C", ZoneTheme.Teal)
            };

            snapshot.ProgressTitle = "Picked for dispatch";
            snapshot.Progress = Mathf.Clamp01((float)w.picked / w.planned);
            snapshot.ProgressText = $"{w.picked} / {w.planned} pallets ({snapshot.Progress * 100f:0}%)";

            Trend moves = MakeTrend("Moves", "per hour", Rate);
            snapshot.Trends = new[]
            {
                moves,
                MakeTrend("Staging", "pallets", end => At(end - 1).warehouse.staging),
                MakeTrend("Used", "% of slots", end => UsedPercent(At(end - 1).warehouse)),
                MakeTrend("Battery", "%, lowest forklift", end => Mathf.Min(
                    At(end - 1).warehouse.forklifts[0].battery, At(end - 1).warehouse.forklifts[1].battery))
            };
            snapshot.Spark = moves.LastHour.Values.ToArray();
            return snapshot;
        }

        public override UnitSnapshot Unit(int index)
        {
            WarehouseSection w = Shown.warehouse;
            return index < Rows ? RowView(w, index) : TruckView(w, index - Rows);
        }

        public override PeopleSnapshot People() =>
            MakePeople(Capacity, frame => frame.warehouse.occupancy, frame => frame.warehouse.entries);

        private UnitSnapshot RowView(WarehouseSection w, int index)
        {
            RowSample row = w.rows[index];
            bool flagged = row.flag != "";
            var snapshot = new UnitSnapshot
            {
                Title = "Row " + RowNames[index],
                State = flagged ? "CHECK" : NearlyFull(w, row) ? "NEARLY FULL" : "IN USE",
                StateColor = Visual(index).Color,
                JobHeading = "Stored goods",
                JobName = row.goods,
                JobDetail = flagged ? row.flag : "Six bays of pallet racking",
                JobRemaining = $"{row.stored} / {w.rowSlots} slots",
                JobProgress = (float)row.stored / w.rowSlots,
                PageNames = new[] { "Stock", "Movement", "Safety" },
                Pages = new[]
                {
                    Page(
                        ("Stock", new[]
                        {
                            Value("Stored", row.stored.ToString(), "pallets"),
                            Value("Free", (w.rowSlots - row.stored).ToString(), "slots"),
                            Value("Filled", (row.stored * 100 / w.rowSlots).ToString(), "%")
                        }),
                        ("", new Stat[0]), ("", new Stat[0])),
                    Page(
                        ("Latest movement", new[]
                        {
                            Value("Last pallet in", Clock(row.lastIn), ""),
                            Value("Last pallet out", Clock(row.lastOut), "")
                        }),
                        ("", new Stat[0]), ("", new Stat[0])),
                    Page(
                        ("Structure", new[]
                        {
                            Value("Heaviest shelf", row.load.ToString("N0"), "kg"),
                            Value("Upright", flagged ? "Inspect" : "OK", "", flagged ? ZoneTheme.Red : ZoneTheme.Green)
                        }),
                        ("", new Stat[0]), ("", new Stat[0]))
                },
                Trends = new[] { MakeTrend("Stored", "pallets", end => At(end - 1).warehouse.rows[index].stored) }
            };
            AddRowAlerts(snapshot.Alerts, w, index, "");
            return snapshot;
        }

        private UnitSnapshot TruckView(WarehouseSection w, int index)
        {
            ForkliftSample t = w.forklifts[index];
            string place = t.row >= 0 ? $"Row {RowNames[t.row]}, bay {t.section + 1}"
                : t.state == "CHARGING" ? "At its charger" : "In its aisle";
            var snapshot = new UnitSnapshot
            {
                Title = UnitName(Rows + index),
                State = t.state,
                StateColor = StateColor(t),
                JobName = t.task != "" ? t.task : t.state == "CHARGING" ? "Charging" : "Waiting for a job",
                JobDetail = t.reason != "" ? t.reason : place,
                JobRemaining = $"Battery {t.battery:0}%",
                JobColor = t.battery <= BatteryLow ? ZoneTheme.Amber : ZoneTheme.Blue,
                JobProgress = t.battery / 100f,
                PageNames = new[] { "Live", "Battery", "Shift" },
                Pages = new[]
                {
                    Page(
                        ("Now", new[]
                        {
                            Value("Location", t.row >= 0 ? $"{RowNames[t.row]}-{t.section + 1}" : "–", ""),
                            Value("Speed", t.speed.ToString("0.0"), "m/s"),
                            Value("Load", t.load.ToString("N0"), "kg")
                        }),
                        ("", new Stat[0]), ("", new Stat[0])),
                    Page(
                        ("Battery", new[]
                        {
                            Value("Charge", t.battery.ToString("0"), "%",
                                t.battery <= BatteryLow ? ZoneTheme.Amber : ZoneTheme.Ink),
                            Value("Warning at", BatteryLow.ToString("0"), "%")
                        }),
                        ("", new Stat[0]), ("", new Stat[0])),
                    Page(
                        ("This shift", new[]
                        {
                            Value("Pallet moves", t.moves.ToString(), ""),
                            Value("Impacts", t.impacts.ToString(), "",
                                t.impacts > 0 ? ZoneTheme.Red : ZoneTheme.Ink)
                        }),
                        ("Service meter", new[] { Value("Hours", t.hours.ToString("N1"), "h") }),
                        ("", new Stat[0]))
                },
                Trends = new[] { MakeTrend("Battery", "%", end => At(end - 1).warehouse.forklifts[index].battery) }
            };
            AddTruckAlerts(snapshot.Alerts, t, "");
            return snapshot;
        }

        private float Rate(int end) => HourlyRate(end, frame => frame.warehouse.movesNow);

        private static int Stored(WarehouseSection w)
        {
            int total = 0;
            foreach (RowSample row in w.rows) total += row.stored;
            return total;
        }

        private static float UsedPercent(WarehouseSection w) => Stored(w) * 100f / (w.rows.Length * w.rowSlots);

        private static bool NearlyFull(WarehouseSection w, RowSample row) => row.stored >= w.rowSlots - 2;

        private static void AddRowAlerts(List<Alert> alerts, WarehouseSection w, int index, string prefix)
        {
            RowSample row = w.rows[index];
            if (row.flag != "") alerts.Insert(0, MakeAlert(prefix + row.flag, "", ZoneTheme.Red));
            else if (NearlyFull(w, row))
                alerts.Add(MakeAlert($"{prefix}Nearly full, {w.rowSlots - row.stored} slots free", "", ZoneTheme.Amber));
        }

        private static void AddTruckAlerts(List<Alert> alerts, ForkliftSample truck, string prefix)
        {
            if (truck.state == "STOPPED")
                alerts.Insert(0, MakeAlert(prefix + truck.reason, Clock(truck.since), ZoneTheme.Red));
            else if (truck.state == "CHARGING")
                AddAfterFaults(alerts,
                    MakeAlert($"{prefix}Charging, {truck.battery:0}%", Clock(truck.since), ZoneTheme.Amber));
            else if (truck.battery <= BatteryLow)
                AddAfterFaults(alerts, MakeAlert($"{prefix}Battery low, {truck.battery:0}%", "", ZoneTheme.Amber));
        }

        private static Color StateColor(ForkliftSample truck) => truck.state switch
        {
            "WORKING" => truck.battery <= BatteryLow ? ZoneTheme.Amber : ZoneTheme.Green,
            "STOPPED" => ZoneTheme.Red,
            "CHARGING" => ZoneTheme.Amber,
            _ => ZoneTheme.Grey
        };
    }
}
