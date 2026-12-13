using System.Collections.Generic;
using UnityEngine;

namespace FactoryZones
{
    /// <summary>The packaging line, as received from the data feed.</summary>
    internal sealed class PackagingDataSource : ZoneDataBase
    {
        private const int Capacity = 8;
        private const int Tables = 4;
        private const int Lines = 2;
        private const int Stations = 8;

        // Used only to colour readings; the feed decides what is a warning or a stop.
        private const float CurrentWarning = 2.6f;
        private const float CurrentFault = 3.4f;
        private const int FilmWarning = 15;
        private const int StockWarning = 20;

        public PackagingDataSource(TelemetryFeed feed) : base(feed)
        {
        }

        public override int UnitCount => Stations;

        // Stations are in the same order as the zone's model objects: tables, conveyors, wrappers.
        public override string UnitName(int index) =>
            index < Tables ? $"TABLE-{index + 1:00}"
            : index < Tables + Lines ? $"LINE-{index - Tables + 1:00}"
            : $"WRAP-{index - Tables - Lines + 1:00}";

        private static StationSample Station(PackagingSection p, int index) =>
            index < Tables ? p.tables[index]
            : index < Tables + Lines ? p.lines[index - Tables]
            : (StationSample)p.wrappers[index - Tables - Lines];

        public override UnitVisual Visual(int index)
        {
            if (Dark) return new UnitVisual { Color = ZoneTheme.Grey };
            PackagingSection p = Shown.packaging;
            StationSample station = Station(p, index);
            bool warning = Warning(p, index) != null;
            return new UnitVisual
            {
                // Building a pallet is normal work for a wrapper, so it is not shown as idle.
                Color = warning && station.state == "RUNNING" ? ZoneTheme.Amber
                    : station.state == "IDLE" ? ZoneTheme.Green : StateColor(station.state),
                Running = station.state == "RUNNING",
                Blinking = station.state == "STOPPED"
            };
        }

        public override ZoneSnapshot Zone()
        {
            var snapshot = new ZoneSnapshot { Title = "Packaging", Icon = IconKind.Box, Subtitle = LinkText };
            if (FrameCount == 0) return snapshot;

            PackagingSection p = Shown.packaging;
            int running = 0, waiting = 0, stopped = 0;
            for (int i = 0; i < Stations; i++)
            {
                StationSample station = Station(p, i);
                if (station.state == "WAITING") waiting++;
                else if (station.state == "STOPPED") stopped++;
                else running++;
                AddAlerts(snapshot.Alerts, p, i, UnitName(i) + ": ");
            }

            snapshot.StatusColor = stopped > 0 ? ZoneTheme.Red
                : snapshot.Alerts.Count > 0 ? ZoneTheme.Amber : ZoneTheme.Green;
            snapshot.Strip = new[]
            {
                new Stat(IconKind.Box, "Stations", Stations.ToString(), "", ZoneTheme.Ink),
                new Stat(IconKind.Play, "Working", running.ToString(), "", ZoneTheme.Green),
                new Stat(IconKind.Pause, "Waiting", waiting.ToString(), "", ZoneTheme.Amber),
                new Stat(IconKind.Fault, "Stopped", stopped.ToString(), "", ZoneTheme.Red),
                new Stat(IconKind.Box, "Pallets", p.pallets.ToString(), "", ZoneTheme.Blue)
            };

            float rate = ZoneRate(End);
            float previous = ZoneRate(End - RateWindow);
            float change = previous > 0f ? (rate - previous) * 100f / previous : 0f;
            snapshot.Headline =
                new Stat(IconKind.Box, "Packing rate · last 15 min", rate.ToString("N0"), "units/hr", ZoneTheme.Blue);
            snapshot.HeadlineDelta = $"{(change >= 0f ? "▲ +" : "▼ ")}{change:0.0}%";
            snapshot.HeadlineDeltaColor = change >= 0f ? ZoneTheme.Green : ZoneTheme.Red;

            int film = Mathf.Min(p.wrappers[0].film, p.wrappers[1].film);
            snapshot.Tiles = new[]
            {
                new Stat(IconKind.Box, "To pack", p.queue.ToString(), "units", ZoneTheme.Teal),
                new Stat(IconKind.Vibration, "Film, lowest", film.ToString(), "%",
                    film < FilmWarning ? ZoneTheme.Amber : ZoneTheme.Teal),
                new Stat(IconKind.Fault, "Weigh rejects", Rejected(p).ToString(), "", ZoneTheme.Red)
            };

            snapshot.ProgressTitle = "Shift target";
            snapshot.Progress = Mathf.Clamp01((float)p.pallets / p.palletTarget);
            snapshot.ProgressText = $"{p.pallets} / {p.palletTarget} pallets ({snapshot.Progress * 100f:0}%)";

            Trend output = MakeTrend("Output", "units/hr", ZoneRate);
            snapshot.Trends = new[]
            {
                output,
                MakeTrend("Queue", "units to pack", end => At(end - 1).packaging.queue),
                MakeTrend("Pallets", "this shift", end => At(end - 1).packaging.pallets),
                MakeTrend("Current", "A, highest conveyor", end => Mathf.Max(
                    At(end - 1).packaging.lines[0].current, At(end - 1).packaging.lines[1].current))
            };
            snapshot.Spark = output.LastHour.Values.ToArray();
            return snapshot;
        }

        public override UnitSnapshot Unit(int index)
        {
            PackagingSection p = Shown.packaging;
            UnitSnapshot snapshot = index < Tables ? TableView(p, index)
                : index < Tables + Lines ? LineView(p, index - Tables)
                : WrapperView(p, index - Tables - Lines);
            StationSample station = Station(p, index);
            snapshot.Title = UnitName(index);
            snapshot.State = station.state;
            snapshot.StateColor = station.state == "IDLE" ? ZoneTheme.Green : StateColor(station.state);
            AddAlerts(snapshot.Alerts, p, index, "");
            return snapshot;
        }

        public override PeopleSnapshot People() =>
            MakePeople(Capacity, frame => frame.packaging.occupancy, frame => frame.packaging.entries);

        private UnitSnapshot TableView(PackagingSection p, int index)
        {
            TableSample t = p.tables[index];
            bool ok = t.lastResult == "OK";
            return new UnitSnapshot
            {
                JobName = "Packing cartons",
                JobDetail = t.reason != "" ? t.reason : $"Feeds conveyor {index / 2 + 1}",
                JobRemaining = t.state == "RUNNING" ? $"{t.packSeconds} s per carton" : "Paused",
                // Pace against the most a table can pack in a minute.
                JobProgress = Mathf.Clamp01(t.output / 2.75f),
                PageNames = new[] { "Live", "Supply", "Shift" },
                Pages = new[]
                {
                    Page(
                        ("Last carton", new[]
                        {
                            Value("Weight", t.weight.ToString("0.00"), "kg", ok ? ZoneTheme.Ink : ZoneTheme.Red),
                            Value("Expected", t.expectedWeight.ToString("0.00"), "kg"),
                            Value("Result", ok ? "OK" : "LIGHT", "", ok ? ZoneTheme.Green : ZoneTheme.Red)
                        }),
                        ("Pace", new[]
                        {
                            Value("Pack time", t.packSeconds.ToString(), "s"),
                            Value("Rate", Rate(index, End).ToString("N0"), "units/hr")
                        }),
                        ("", new Stat[0])),
                    Page(
                        ("Supply", new[]
                        {
                            Value("Empty cartons", t.stock.ToString(), "",
                                t.stock < StockWarning ? ZoneTheme.Amber : ZoneTheme.Ink),
                            Value("Units to pack", p.queue.ToString(), "")
                        }),
                        ("", new Stat[0]), ("", new Stat[0])),
                    Page(
                        ("This shift", new[]
                        {
                            Value("Cartons", t.cartons.ToString("N0"), ""),
                            Value("Weigh rejects", t.rejected.ToString(), "")
                        }),
                        ("", new Stat[0]), ("", new Stat[0]))
                },
                Trends = new[] { MakeTrend("Output", "units/hr", end => Rate(index, end)) }
            };
        }

        private UnitSnapshot LineView(PackagingSection p, int index)
        {
            LineSample l = p.lines[index];
            return new UnitSnapshot
            {
                JobName = "Cartons to the wrapper",
                JobDetail = l.reason != "" ? l.reason : $"Carries tables {index * 2 + 1} and {index * 2 + 2}",
                JobRemaining = l.state == "RUNNING" ? $"{l.speed:0.00} m/s" : "Stopped",
                JobProgress = Mathf.Clamp01(l.current / CurrentFault),
                PageNames = new[] { "Live", "Motor", "Shift" },
                Pages = new[]
                {
                    Page(
                        ("Belt", new[]
                        {
                            Value("Speed", l.speed.ToString("0.00"), "m/s"),
                            Value("On the line", l.onLine.ToString(), "cartons")
                        }),
                        ("", new Stat[0]), ("", new Stat[0])),
                    Page(
                        ("Drive motor", new[]
                        {
                            Value("Current", l.current.ToString("0.00"), "A",
                                l.current >= CurrentFault ? ZoneTheme.Red
                                : l.current >= CurrentWarning ? ZoneTheme.Amber : ZoneTheme.Ink),
                            Value("Warning at", CurrentWarning.ToString("0.0"), "A"),
                            Value("Stops at", CurrentFault.ToString("0.0"), "A")
                        }),
                        ("", new Stat[0]), ("", new Stat[0])),
                    Page(
                        ("This shift", new[]
                        {
                            Value("Cartons carried", l.cartons.ToString("N0"), ""),
                            Value("Jams", l.jams.ToString(), "")
                        }),
                        ("", new Stat[0]), ("", new Stat[0]))
                },
                Trends = new[] { MakeTrend("Current", "A", end => At(end - 1).packaging.lines[index].current) }
            };
        }

        private UnitSnapshot WrapperView(PackagingSection p, int index)
        {
            WrapperSample w = p.wrappers[index];
            return new UnitSnapshot
            {
                JobName = "Pallet wrapping",
                JobDetail = w.reason != "" ? w.reason : $"Wrapping pallet {w.pallets + 1}",
                JobRemaining = $"{w.onPallet} / {p.palletCartons} cartons",
                JobProgress = (float)w.onPallet / p.palletCartons,
                PageNames = new[] { "Live", "Film", "Shift" },
                Pages = new[]
                {
                    Page(
                        ("Current pallet", new[]
                        {
                            Value("Cartons", w.onPallet.ToString(), $"/ {p.palletCartons}"),
                            Value("Film tension", w.tension.ToString("0.0"), "N")
                        }),
                        ("", new Stat[0]), ("", new Stat[0])),
                    Page(
                        ("Stretch film", new[]
                        {
                            Value("Left on roll", w.film.ToString(), "%",
                                w.film < FilmWarning ? ZoneTheme.Amber : ZoneTheme.Ink),
                            Value("Pallets on roll", (w.film / 4).ToString(), "")
                        }),
                        ("", new Stat[0]), ("", new Stat[0])),
                    Page(
                        ("This shift", new[] { Value("Pallets wrapped", w.pallets.ToString(), "") }),
                        ("", new Stat[0]), ("", new Stat[0]))
                },
                Trends = new[]
                {
                    MakeTrend("Pallets", "this shift", end => At(end - 1).packaging.wrappers[index].pallets),
                    MakeTrend("Film", "%", end => At(end - 1).packaging.wrappers[index].film)
                }
            };
        }

        private float Rate(int table, int end) => HourlyRate(end, frame => frame.packaging.tables[table].output);

        private float ZoneRate(int end)
        {
            float total = 0f;
            for (int i = 0; i < Tables; i++) total += Rate(i, end);
            return total;
        }

        private static int Rejected(PackagingSection p)
        {
            int total = 0;
            foreach (TableSample table in p.tables) total += table.rejected;
            return total;
        }

        /// <summary>A reading that wants attention before it stops the station, or null.</summary>
        private static string Warning(PackagingSection p, int index)
        {
            if (index < Tables)
            {
                TableSample t = p.tables[index];
                if (t.lastResult != "OK") return "Light carton, check assembly";
                return t.stock < StockWarning ? $"Cartons low, {t.stock} left" : null;
            }

            if (index < Tables + Lines)
            {
                LineSample l = p.lines[index - Tables];
                return l.maintenance != "" ? $"Check {l.maintenance}" : null;
            }

            WrapperSample w = p.wrappers[index - Tables - Lines];
            return w.film > 0 && w.film < FilmWarning ? $"Film low, {w.film}%" : null;
        }

        private static void AddAlerts(List<Alert> alerts, PackagingSection p, int index, string prefix)
        {
            StationSample station = Station(p, index);
            if (station.state == "STOPPED")
            {
                alerts.Insert(0, MakeAlert(prefix + station.reason, Clock(station.since), ZoneTheme.Red));
                return;
            }

            string warning = Warning(p, index);
            if (warning != null) AddAfterFaults(alerts, MakeAlert(prefix + warning, "", ZoneTheme.Amber));
            if (station.state == "WAITING")
                alerts.Add(MakeAlert(prefix + station.reason, Clock(station.since), ZoneTheme.Amber));
        }

        private static Color StateColor(string state) => state switch
        {
            "RUNNING" => ZoneTheme.Green,
            "STOPPED" => ZoneTheme.Red,
            _ => ZoneTheme.Amber
        };
    }
}
