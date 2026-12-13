using System.Collections.Generic;
using UnityEngine;

namespace FactoryZones
{
    /// <summary>Final inspection and the lab, as received from the data feed.</summary>
    internal sealed class QualityDataSource : ZoneDataBase
    {
        private const int Capacity = 6;
        private const int Cmm = 0;
        private const int Plate = 1;
        private const float FlatnessLimit = 25f;
        private const float LabLow = 19f;
        private const float LabHigh = 21f;

        private static readonly string[] Names = { "CMM", "PLATE", "DESK" };

        public QualityDataSource(TelemetryFeed feed) : base(feed)
        {
        }

        public override int UnitCount => Names.Length;
        public override string UnitName(int index) => Names[index];

        public override UnitVisual Visual(int index)
        {
            if (Dark) return new UnitVisual { Color = ZoneTheme.Grey };
            QualitySection q = Shown.quality;
            if (index == Cmm)
                return new UnitVisual
                {
                    Color = ResultColor(q.cmm.result),
                    Running = true,
                    Blinking = q.cmm.result == "FAIL"
                };
            // A free surface plate is normal; only the desk standing idle is worth noticing.
            if (index == Plate) return new UnitVisual { Color = ZoneTheme.Green, Running = q.plate.state == "RUNNING" };
            return new UnitVisual { Color = StateColor(q.deskState), Running = q.deskState == "RUNNING" };
        }

        public override ZoneSnapshot Zone()
        {
            var snapshot = new ZoneSnapshot
            {
                Title = "Quality & Lab", Icon = IconKind.Inspect, Subtitle = LinkText
            };
            if (FrameCount == 0) return snapshot;

            QualitySection q = Shown.quality;
            AddAlerts(snapshot.Alerts, q);
            snapshot.StatusColor = snapshot.Alerts.Exists(a => a.Color == ZoneTheme.Red) ? ZoneTheme.Red
                : snapshot.Alerts.Count > 0 ? ZoneTheme.Amber : ZoneTheme.Green;
            snapshot.Strip = new[]
            {
                new Stat(IconKind.Inspect, "Stations", Names.Length.ToString(), "", ZoneTheme.Ink),
                new Stat(IconKind.Box, "In queue", q.queue.ToString(), "",
                    q.queue > q.queueWarning ? ZoneTheme.Amber : ZoneTheme.Blue),
                new Stat(IconKind.Fault, "Rejected", q.failed.ToString(), "", ZoneTheme.Red),
                new Stat(IconKind.Play, "Samples", q.cmm.samples.ToString(), "", ZoneTheme.Green),
                new Stat(IconKind.Pause, "Out of tol.", q.cmm.failed.ToString(), "", ZoneTheme.Amber)
            };

            float rate = Rate(End);
            float previous = Rate(End - RateWindow);
            float change = previous > 0f ? (rate - previous) * 100f / previous : 0f;
            snapshot.Headline =
                new Stat(IconKind.Box, "Inspection rate · last 15 min", rate.ToString("N0"), "units/hr", ZoneTheme.Blue);
            snapshot.HeadlineDelta = $"{(change >= 0f ? "▲ +" : "▼ ")}{change:0.0}%";
            snapshot.HeadlineDeltaColor = change >= 0f ? ZoneTheme.Green : ZoneTheme.Red;

            snapshot.Tiles = new[]
            {
                new Stat(IconKind.Inspect, "Pass rate", PassRate(q).ToString("0.0"), "%", ZoneTheme.Teal),
                new Stat(IconKind.Temperature, "Lab temp", q.temperature.ToString("0.0"), "°C",
                    OutsideRange(q.temperature) ? ZoneTheme.Amber : ZoneTheme.Teal),
                new Stat(IconKind.Vibration, "Humidity", q.humidity.ToString("0"), "%", ZoneTheme.Teal)
            };

            int top = 0;
            for (int i = 1; i < q.defects.Length; i++)
                if (q.defects[i] > q.defects[top]) top = i;
            snapshot.ProgressTitle = $"Top defect: {q.defectNames[top]}";
            snapshot.Progress = q.failed > 0 ? (float)q.defects[top] / q.failed : 0f;
            snapshot.ProgressText = $"{q.defects[top]} of {q.failed} rejects";

            Trend output = MakeTrend("Output", "units/hr", Rate);
            snapshot.Trends = new[]
            {
                output,
                MakeTrend("Queue", "units", end => At(end - 1).quality.queue),
                MakeTrend("Temp", "°C", end => At(end - 1).quality.temperature),
                MakeTrend("CMM", "% of tolerance", end => Worst(At(end - 1).quality.cmm))
            };
            snapshot.Spark = output.LastHour.Values.ToArray();
            return snapshot;
        }

        public override UnitSnapshot Unit(int index)
        {
            QualitySection q = Shown.quality;
            UnitSnapshot snapshot = index == Cmm ? CmmView(q) : index == Plate ? PlateView(q) : DeskView(q);
            snapshot.Title = Names[index];
            return snapshot;
        }

        public override PeopleSnapshot People() =>
            MakePeople(Capacity, frame => frame.quality.occupancy, frame => frame.quality.entries);

        private UnitSnapshot CmmView(QualitySection q)
        {
            CmmSample cmm = q.cmm;
            var snapshot = new UnitSnapshot
            {
                State = "MEASURING",
                StateColor = ResultColor(cmm.result),
                JobName = $"{cmm.job} from CNC-{cmm.machine:00}",
                JobDetail = $"Measured {Clock(cmm.measuredAt)}  ·  cutting tool life {cmm.toolLife}%",
                JobRemaining = cmm.result,
                JobColor = ResultColor(cmm.result),
                JobProgress = cmm.progress,
                PageNames = new[] { "Result", "By machine", "Lab" },
                Pages = new[]
                {
                    Page(
                        ("Size deviation, µm", new[] { Feature(cmm.features[0]), Feature(cmm.features[1]) }),
                        ("Position and form, µm", new[] { Feature(cmm.features[2]), Feature(cmm.features[3]) }),
                        ("Verdict", new[]
                        {
                            Value("Result", cmm.result, "", ResultColor(cmm.result)),
                            Value("Tolerance used", Worst(cmm).ToString("0"), "%"),
                            Value("Source", $"CNC-{cmm.machine:00}", "")
                        })),
                    Page(
                        ("Last sample, % of tolerance", Machines(cmm, 0)),
                        ("", Machines(cmm, 4)),
                        ("This shift", new[]
                        {
                            Value("Samples", cmm.samples.ToString(), ""),
                            Value("Out of tolerance", cmm.failed.ToString(), "")
                        })),
                    Page(
                        ("Surroundings", new[] { Temperature(q), Value("Humidity", q.humidity.ToString("0"), "%") }),
                        ("Specified", new[] { Value("Measuring temperature", "20 ± 1", "°C") }),
                        ("Calibration", new[] { Value("Due in", cmm.calibrationDays.ToString(), "days") }))
                },
                Trends = new[]
                {
                    MakeTrend("Deviation", "% of tolerance", end => Worst(At(end - 1).quality.cmm)),
                    MakeTrend("Temp", "°C", end => At(end - 1).quality.temperature)
                }
            };

            if (cmm.result != "PASS")
                snapshot.Alerts.Add(MakeAlert(
                    $"CNC-{cmm.machine:00} parts {(cmm.result == "FAIL" ? "out of tolerance" : "near the limit")}",
                    Clock(cmm.measuredAt), ResultColor(cmm.result)));
            return snapshot;
        }

        private UnitSnapshot PlateView(QualitySection q)
        {
            PlateSample plate = q.plate;
            bool ok = plate.flatness <= FlatnessLimit;
            return new UnitSnapshot
            {
                State = plate.state,
                StateColor = ZoneTheme.Green,
                JobName = "Flatness check",
                JobDetail = "Hand check on the granite surface plate",
                JobRemaining = plate.state == "RUNNING" ? "In use" : "Free",
                JobProgress = Mathf.Clamp01(plate.flatness / FlatnessLimit),
                PageNames = new[] { "Result", "Shift", "Plate" },
                Pages = new[]
                {
                    Page(
                        ("Last check", new[]
                        {
                            Value("Flatness", plate.flatness.ToString("0.0"), "µm"),
                            Value("Limit", FlatnessLimit.ToString("0"), "µm"),
                            Value("Result", ok ? "PASS" : "FAIL", "", ok ? ZoneTheme.Green : ZoneTheme.Red)
                        }),
                        ("", new[] { Value("Measured at", Clock(plate.measuredAt), "") }),
                        ("", new Stat[0])),
                    Page(
                        ("This shift", new[]
                        {
                            Value("Checks", plate.checks.ToString(), ""),
                            Value("Failed", plate.failed.ToString(), "")
                        }),
                        ("", new Stat[0]), ("", new Stat[0])),
                    Page(
                        ("Surroundings", new[] { Temperature(q), Value("Humidity", q.humidity.ToString("0"), "%") }),
                        ("", new Stat[0]), ("", new Stat[0]))
                },
                Trends = new[] { MakeTrend("Flatness", "µm", end => At(end - 1).quality.plate.flatness) }
            };
        }

        private UnitSnapshot DeskView(QualitySection q)
        {
            float rate = Rate(End);
            var snapshot = new UnitSnapshot
            {
                State = q.deskState,
                StateColor = StateColor(q.deskState),
                JobName = "Final inspection",
                JobDetail = q.deskReason != "" ? q.deskReason : "Assembled units from all four cells",
                JobRemaining = $"{q.queue} waiting",
                JobProgress = q.inspected + q.queue > 0 ? (float)q.inspected / (q.inspected + q.queue) : 0f,
                PageNames = new[] { "Live", "Defects", "Shift" },
                Pages = new[]
                {
                    Page(
                        ("Queue", new[]
                        {
                            Value("In queue", q.queue.ToString(), "",
                                q.queue > q.queueWarning ? ZoneTheme.Amber : ZoneTheme.Ink),
                            Value("Warning above", q.queueWarning.ToString(), ""),
                            Value("Last minute", q.checkedNow.ToString(), "")
                        }),
                        ("Pace", new[] { Value("Rate", rate.ToString("N0"), "units/hr") }),
                        ("Surroundings", new[] { Temperature(q), Value("Humidity", q.humidity.ToString("0"), "%") })),
                    Page(
                        ("Defects found", new[]
                        {
                            Value(q.defectNames[0], q.defects[0].ToString(), ""),
                            Value(q.defectNames[1], q.defects[1].ToString(), "")
                        }),
                        ("", new[]
                        {
                            Value(q.defectNames[2], q.defects[2].ToString(), ""),
                            Value(q.defectNames[3], q.defects[3].ToString(), "")
                        }),
                        ("Total", new[] { Value("Rejected", q.failed.ToString(), "") })),
                    Page(
                        ("This shift", new[]
                        {
                            Value("Checked", q.inspected.ToString("N0"), ""),
                            Value("Passed", q.passed.ToString("N0"), ""),
                            Value("Failed", q.failed.ToString("N0"), "")
                        }),
                        ("Supply", new[] { Value("Built by assembly", q.assembled.ToString("N0"), "") }),
                        ("Quality", new[] { Value("Pass rate", PassRate(q).ToString("0.0"), "%") }))
                },
                Trends = new[]
                {
                    MakeTrend("Output", "units/hr", Rate),
                    MakeTrend("Queue", "units", end => At(end - 1).quality.queue)
                }
            };

            if (q.queue > q.queueWarning)
                snapshot.Alerts.Add(MakeAlert($"Queue at {q.queue} units", "", ZoneTheme.Amber));
            return snapshot;
        }

        private float Rate(int end) => HourlyRate(end, frame => frame.quality.checkedNow);

        private static void AddAlerts(List<Alert> alerts, QualitySection q)
        {
            for (int i = 0; i < q.cmm.worstByMachine.Length; i++)
            {
                int worst = q.cmm.worstByMachine[i];
                if (worst > 100)
                    alerts.Insert(0, MakeAlert($"CNC-{i + 1:00} parts out of tolerance", "", ZoneTheme.Red));
                else if (worst > 75)
                    alerts.Add(MakeAlert($"CNC-{i + 1:00} parts near the limit", "", ZoneTheme.Amber));
            }

            if (OutsideRange(q.temperature))
                AddAfterFaults(alerts, MakeAlert($"Lab temperature {q.temperature:0.0} °C", "", ZoneTheme.Amber));
            if (q.queue > q.queueWarning)
                AddAfterFaults(alerts, MakeAlert($"Inspection queue at {q.queue} units", "", ZoneTheme.Amber));
        }

        private static Stat Feature(FeatureSample f)
        {
            float used = Mathf.Abs(f.deviation) / f.tolerance;
            return Value(f.name, f.deviation.ToString("+0;-0;0"), $"of ±{f.tolerance:0}",
                used > 1f ? ZoneTheme.Red : used > 0.75f ? ZoneTheme.Amber : ZoneTheme.Ink);
        }

        private static Stat[] Machines(CmmSample cmm, int first)
        {
            var values = new Stat[4];
            for (int i = 0; i < values.Length; i++)
            {
                int worst = cmm.worstByMachine[first + i];
                values[i] = Value($"CNC-{first + i + 1:00}", worst < 0 ? "–" : worst.ToString(), worst < 0 ? "" : "%",
                    worst > 100 ? ZoneTheme.Red : worst > 75 ? ZoneTheme.Amber : ZoneTheme.Ink);
            }

            return values;
        }

        private static Stat Temperature(QualitySection q) => Value("Lab temp", q.temperature.ToString("0.0"), "°C",
            OutsideRange(q.temperature) ? ZoneTheme.Amber : ZoneTheme.Ink);

        private static bool OutsideRange(float temperature) => temperature < LabLow || temperature > LabHigh;

        private static float PassRate(QualitySection q) => q.inspected > 0 ? q.passed * 100f / q.inspected : 0f;

        private static float Worst(CmmSample cmm)
        {
            float worst = 0f;
            foreach (FeatureSample f in cmm.features)
                worst = Mathf.Max(worst, Mathf.Abs(f.deviation) / f.tolerance * 100f);
            return worst;
        }

        private static Color ResultColor(string result) =>
            result == "FAIL" ? ZoneTheme.Red : result == "NEAR LIMIT" ? ZoneTheme.Amber : ZoneTheme.Green;

        private static Color StateColor(string state) => state == "RUNNING" ? ZoneTheme.Green : ZoneTheme.Amber;
    }
}
