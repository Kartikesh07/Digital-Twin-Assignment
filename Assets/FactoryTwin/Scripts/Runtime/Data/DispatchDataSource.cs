using System.Collections.Generic;
using UnityEngine;

namespace FactoryZones
{
    /// <summary>The loading bay, as received from the data feed. Units are the truck, dock and forklift.</summary>
    internal sealed class DispatchDataSource : ZoneDataBase
    {
        private const int Capacity = 5;
        private const int Truck = 0;
        private const int Dock = 1;
        // Used only to colour readings; the feed decides what is a warning or a stop.
        private const float PressureWarning = 125f;
        private const float PressureFault = 105f;

        private static readonly string[] Names = { "TRUCK", "DOCK", "FLT-03" };

        public DispatchDataSource(TelemetryFeed feed) : base(feed)
        {
        }

        public override int UnitCount => Names.Length;
        public override string UnitName(int index) => Names[index];

        public bool TryGetSection(out DispatchSection section)
        {
            section = FrameCount == 0 ? null : Shown.dispatch;
            return section != null;
        }

        public override UnitVisual Visual(int index)
        {
            if (Dark) return new UnitVisual { Color = ZoneTheme.Grey };
            DispatchSection d = Shown.dispatch;
            if (index == Truck)
                return new UnitVisual
                {
                    Color = d.truck.lateBy > 0 && d.truck.state != "DOCKED" ? ZoneTheme.Amber
                        : d.truck.state == "AWAY" ? ZoneTheme.Grey : ZoneTheme.Green
                };
            if (index == Dock)
                return new UnitVisual
                {
                    Color = d.leveller.state == "STOPPED" ? ZoneTheme.Red
                        : d.leveller.maintenance != "" ? ZoneTheme.Amber : ZoneTheme.Green
                };
            return new UnitVisual { Color = StateColor(d.forklift.state), Running = d.forklift.state == "WORKING" };
        }

        public override ZoneSnapshot Zone()
        {
            var snapshot = new ZoneSnapshot
            {
                Title = "Dispatch", Icon = IconKind.Box, Subtitle = LinkText
            };
            if (FrameCount == 0) return snapshot;

            DispatchSection d = Shown.dispatch;
            AddAlerts(snapshot.Alerts, d);
            snapshot.StatusColor = d.leveller.state == "STOPPED" || d.forklift.state == "STOPPED" ? ZoneTheme.Red
                : snapshot.Alerts.Count > 0 ? ZoneTheme.Amber : ZoneTheme.Green;
            snapshot.Strip = new[]
            {
                new Stat(IconKind.Box, "Waiting", d.waiting.ToString(), "",
                    d.waiting >= d.lanesWarning ? ZoneTheme.Amber : ZoneTheme.Blue),
                new Stat(IconKind.Box, "On truck", d.truck.onBoard.ToString(), "", ZoneTheme.Ink),
                new Stat(IconKind.Play, "Shipped", d.shipped.ToString(), "", ZoneTheme.Green),
                new Stat(IconKind.Box, "Trucks", d.trucksGone.ToString(), "", ZoneTheme.Ink),
                new Stat(IconKind.Fault, "Late", (d.trucksGone - d.onTime).ToString(), "", ZoneTheme.Red)
            };

            float rate = Rate(End);
            float previous = Rate(End - RateWindow);
            float change = previous > 0f ? (rate - previous) * 100f / previous : 0f;
            snapshot.Headline =
                new Stat(IconKind.Box, "Loading rate · last 15 min", rate.ToString("N0"), "pallets/hr", ZoneTheme.Blue);
            snapshot.HeadlineDelta = $"{(change >= 0f ? "▲ +" : "▼ ")}{change:0.0}%";
            snapshot.HeadlineDeltaColor = change >= 0f ? ZoneTheme.Green : ZoneTheme.Red;

            snapshot.Tiles = new[]
            {
                new Stat(IconKind.Box, "Truck fill", (d.truck.onBoard * 100 / d.truck.capacity).ToString(), "%",
                    ZoneTheme.Teal),
                new Stat(IconKind.Vibration, "At dock", d.truck.minutesAtDock.ToString(), "min", ZoneTheme.Teal),
                new Stat(IconKind.Play, "On time", OnTime(d).ToString("0"), "%", ZoneTheme.Teal)
            };

            snapshot.ProgressTitle = "Shift shipments";
            snapshot.Progress = Mathf.Clamp01((float)d.shipped / d.planned);
            snapshot.ProgressText = $"{d.shipped} / {d.planned} pallets ({snapshot.Progress * 100f:0}%)";

            Trend loading = MakeTrend("Loading", "pallets/hr", Rate);
            snapshot.Trends = new[]
            {
                loading,
                MakeTrend("Waiting", "pallets", end => At(end - 1).dispatch.waiting),
                MakeTrend("At dock", "min", end => At(end - 1).dispatch.truck.minutesAtDock),
                MakeTrend("Pressure", "bar", end => At(end - 1).dispatch.leveller.pressure)
            };
            snapshot.Spark = loading.LastHour.Values.ToArray();
            return snapshot;
        }

        public override UnitSnapshot Unit(int index)
        {
            DispatchSection d = Shown.dispatch;
            UnitSnapshot snapshot = index == Truck ? TruckView(d) : index == Dock ? DockView(d) : ForkliftView(d);
            snapshot.Title = Names[index];
            return snapshot;
        }

        public override PeopleSnapshot People() =>
            MakePeople(Capacity, frame => frame.dispatch.occupancy, frame => frame.dispatch.entries);

        private UnitSnapshot TruckView(DispatchSection d)
        {
            TruckSample t = d.truck;
            var snapshot = new UnitSnapshot
            {
                State = t.state,
                StateColor = Visual(Truck).Color,
                JobHeading = "Current order",
                JobName = $"{t.order} to {t.destination}",
                JobDetail = t.reason != "" ? t.reason : "Loading at dock 1",
                JobRemaining = $"{t.onBoard} / {t.capacity} pallets",
                JobProgress = (float)t.onBoard / t.capacity,
                PageNames = new[] { "Load", "Timing", "Shift" },
                Pages = new[]
                {
                    Page(
                        ("Load", new[]
                        {
                            Value("Pallets", t.onBoard.ToString(), $"/ {t.capacity}"),
                            Value("Weight", t.weight.ToString("N0"), "kg"),
                            Value("Space left", (t.capacity - t.onBoard).ToString(), "")
                        }),
                        ("", new Stat[0]), ("", new Stat[0])),
                    Page(
                        ("Timing", new[]
                        {
                            Value("At dock", t.minutesAtDock.ToString(), "min"),
                            Value("Running late", t.lateBy.ToString(), "min",
                                t.lateBy > 0 ? ZoneTheme.Amber : ZoneTheme.Ink)
                        }),
                        ("", new Stat[0]), ("", new Stat[0])),
                    Page(
                        ("This shift", new[]
                        {
                            Value("Trucks gone", d.trucksGone.ToString(), ""),
                            Value("On time", OnTime(d).ToString("0"), "%"),
                            Value("Pallets", d.shipped.ToString(), "")
                        }),
                        ("", new Stat[0]), ("", new Stat[0]))
                },
                Trends = new[] { MakeTrend("Load", "pallets", end => At(end - 1).dispatch.truck.onBoard) }
            };
            if (t.lateBy > 0 && t.state != "DOCKED")
                snapshot.Alerts.Add(MakeAlert($"Truck {t.lateBy} min late", Clock(t.since), ZoneTheme.Amber));
            return snapshot;
        }

        private UnitSnapshot DockView(DispatchSection d)
        {
            LevellerSample l = d.leveller;
            var snapshot = new UnitSnapshot
            {
                State = l.state,
                StateColor = Visual(Dock).Color,
                JobHeading = "Dock leveller",
                JobName = "Dock 1",
                JobDetail = l.reason != "" ? l.reason : "Bridging the floor and the truck bed",
                JobRemaining = $"{l.pressure:0} bar",
                JobColor = PressureColor(l.pressure),
                JobProgress = Mathf.Clamp01(l.pressure / 160f),
                PageNames = new[] { "Hydraulics", "Position", "Shift" },
                Pages = new[]
                {
                    Page(
                        ("Hydraulic pressure", new[]
                        {
                            Value("Now", l.pressure.ToString("0"), "bar", PressureColor(l.pressure)),
                            Value("Warning at", PressureWarning.ToString("0"), "bar"),
                            Value("Stops at", PressureFault.ToString("0"), "bar")
                        }),
                        ("", new Stat[0]), ("", new Stat[0])),
                    Page(
                        ("Position", new[]
                        {
                            Value("Platform", l.state == "IDLE" ? "Stowed" : "On truck", ""),
                        }),
                        ("", new Stat[0]), ("", new Stat[0])),
                    Page(
                        ("This shift", new[] { Value("Docking cycles", l.cycles.ToString(), "") }),
                        ("", new Stat[0]), ("", new Stat[0]))
                },
                Trends = new[] { MakeTrend("Pressure", "bar", end => At(end - 1).dispatch.leveller.pressure) }
            };
            if (l.state == "STOPPED") snapshot.Alerts.Add(MakeAlert(l.reason, Clock(l.since), ZoneTheme.Red));
            else if (l.maintenance != "")
                snapshot.Alerts.Add(MakeAlert($"Check {l.maintenance}", "", ZoneTheme.Amber));
            return snapshot;
        }

        private UnitSnapshot ForkliftView(DispatchSection d)
        {
            ForkliftSample f = d.forklift;
            var snapshot = new UnitSnapshot
            {
                State = f.state,
                StateColor = StateColor(f.state),
                JobName = f.task != "" ? f.task : "Waiting",
                JobDetail = f.reason != "" ? f.reason : "Dispatch lanes to dock 1",
                JobRemaining = $"Battery {f.battery:0}%",
                JobProgress = f.battery / 100f,
                PageNames = new[] { "Live", "Battery", "Shift" },
                Pages = new[]
                {
                    Page(
                        ("Now", new[]
                        {
                            Value("Speed", f.speed.ToString("0.0"), "m/s"),
                            Value("Load", f.load.ToString("N0"), "kg")
                        }),
                        ("", new Stat[0]), ("", new Stat[0])),
                    Page(
                        ("Battery", new[] { Value("Charge", f.battery.ToString("0"), "%") }),
                        ("", new Stat[0]), ("", new Stat[0])),
                    Page(
                        ("This shift", new[]
                        {
                            Value("Pallets loaded", f.moves.ToString(), ""),
                            Value("Hours", f.hours.ToString("N1"), "h")
                        }),
                        ("", new Stat[0]), ("", new Stat[0]))
                },
                Trends = new[] { MakeTrend("Battery", "%", end => At(end - 1).dispatch.forklift.battery) }
            };
            if (f.state == "STOPPED") snapshot.Alerts.Add(MakeAlert(f.reason, Clock(f.since), ZoneTheme.Red));
            return snapshot;
        }

        private float Rate(int end) => HourlyRate(end, frame => frame.dispatch.movesNow);

        private static float OnTime(DispatchSection d) =>
            d.trucksGone > 0 ? d.onTime * 100f / d.trucksGone : 100f;

        private static void AddAlerts(List<Alert> alerts, DispatchSection d)
        {
            if (d.leveller.state == "STOPPED")
                alerts.Add(MakeAlert("Dock: " + d.leveller.reason, Clock(d.leveller.since), ZoneTheme.Red));
            if (d.forklift.state == "STOPPED")
                alerts.Add(MakeAlert(d.forklift.reason, Clock(d.forklift.since), ZoneTheme.Red));
            if (d.leveller.state != "STOPPED" && d.leveller.maintenance != "")
                alerts.Add(MakeAlert($"Dock: check {d.leveller.maintenance}", "", ZoneTheme.Amber));
            if (d.truck.lateBy > 0 && d.truck.state != "DOCKED")
                alerts.Add(MakeAlert($"Truck {d.truck.order} is {d.truck.lateBy} min late", "", ZoneTheme.Amber));
            if (d.waiting >= d.lanesWarning)
                alerts.Add(MakeAlert($"Dispatch lanes filling, {d.waiting} pallets", "", ZoneTheme.Amber));
        }

        private static Color PressureColor(float pressure) =>
            pressure <= PressureFault ? ZoneTheme.Red
            : pressure <= PressureWarning ? ZoneTheme.Amber : ZoneTheme.Ink;

        private static Color StateColor(string state) =>
            state == "WORKING" ? ZoneTheme.Green : state == "STOPPED" ? ZoneTheme.Red : ZoneTheme.Grey;
    }
}
