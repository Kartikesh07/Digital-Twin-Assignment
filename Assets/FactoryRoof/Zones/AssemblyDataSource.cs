using System.Collections.Generic;
using UnityEngine;

namespace FactoryZones
{
    /// <summary>The robotic assembly cells and their CNC parts buffer, as received from the data feed.</summary>
    internal sealed class AssemblyDataSource : ZoneDataBase
    {
        private const int Cells = 4;
        private const int Capacity = 8;
        private const int ShiftTarget = 3600;

        // Used only to colour readings; the feed decides what is a warning or a stop.
        private const float VacuumWarning = 55f;
        private const float VacuumFault = 45f;
        private const float MotorWarning = 70f;
        private const int FeederWarning = 15;

        public AssemblyDataSource(TelemetryFeed feed) : base(feed)
        {
        }

        public override int UnitCount => Cells;
        public override string UnitName(int index) => $"CELL-{index + 1:00}";

        public override UnitVisual Visual(int index)
        {
            if (Dark) return new UnitVisual { Color = ZoneTheme.Grey };
            CellSample cell = Shown.assembly.cells[index];
            return new UnitVisual
            {
                Color = cell.state == "RUNNING" && cell.maintenance != "" ? ZoneTheme.Amber : StateColor(cell.state),
                Running = cell.state == "RUNNING",
                Blinking = cell.state == "STOPPED"
            };
        }

        public override ZoneSnapshot Zone()
        {
            var snapshot = new ZoneSnapshot { Title = "Robotic Assembly", Icon = IconKind.Robot, Subtitle = LinkText };
            if (FrameCount == 0) return snapshot;

            AssemblySection section = Shown.assembly;
            int running = 0, waiting = 0, stopped = 0, good = 0, total = 0;
            float cycle = 0f, power = 0f;
            for (int i = 0; i < section.cells.Length; i++)
            {
                CellSample cell = section.cells[i];
                if (cell.state == "RUNNING")
                {
                    running++;
                    cycle += cell.cycleTime;
                }
                else if (cell.state == "WAITING") waiting++;
                else stopped++;

                power += cell.power;
                good += cell.good;
                total += cell.good + cell.rejected;
                AddAlerts(snapshot.Alerts, cell, UnitName(i) + ": ");
            }

            if (section.stock < section.stockWarning)
                AddAfterFaults(snapshot.Alerts,
                    MakeAlert($"CNC parts buffer low, {section.stock} left", "", ZoneTheme.Amber));

            snapshot.StatusColor = stopped > 0 ? ZoneTheme.Red
                : snapshot.Alerts.Count > 0 ? ZoneTheme.Amber : ZoneTheme.Green;
            snapshot.Strip = new[]
            {
                new Stat(IconKind.Robot, "Cells", Cells.ToString(), "", ZoneTheme.Ink),
                new Stat(IconKind.Play, "Running", running.ToString(), "", ZoneTheme.Green),
                new Stat(IconKind.Pause, "Waiting", waiting.ToString(), "", ZoneTheme.Amber),
                new Stat(IconKind.Fault, "Stopped", stopped.ToString(), "", ZoneTheme.Red),
                // The link to the CNC cell: what it has machined and assembly has not used yet.
                new Stat(IconKind.Box, "CNC parts", section.stock.ToString(), "",
                    section.stock < section.stockWarning ? ZoneTheme.Amber : ZoneTheme.Blue)
            };

            float rate = ZoneRate(End);
            float previous = ZoneRate(End - RateWindow);
            float change = previous > 0f ? (rate - previous) * 100f / previous : 0f;
            snapshot.Headline =
                new Stat(IconKind.Box, "Assembly rate · last 15 min", rate.ToString("N0"), "units/hr", ZoneTheme.Blue);
            snapshot.HeadlineDelta = $"{(change >= 0f ? "▲ +" : "▼ ")}{change:0.0}%";
            snapshot.HeadlineDeltaColor = change >= 0f ? ZoneTheme.Green : ZoneTheme.Red;

            float firstPass = total > 0 ? good * 100f / total : 0f;
            snapshot.Tiles = new[]
            {
                new Stat(IconKind.Vibration, "Cycle time", running > 0 ? (cycle / running).ToString("0.0") : "–",
                    "s", ZoneTheme.Teal),
                new Stat(IconKind.Robot, "First pass", firstPass.ToString("0.0"), "%", ZoneTheme.Teal),
                new Stat(IconKind.Bolt, "Power", power.ToString("0.0"), "kW", ZoneTheme.Green)
            };

            snapshot.ProgressTitle = "Shift target";
            snapshot.Oee = ZoneEffectiveness(section);
            snapshot.OeeChange = snapshot.Oee.Value.Oee -
                ZoneEffectiveness(At(Mathf.Max(1, End - RateWindow) - 1).assembly).Oee;
            snapshot.Progress = Mathf.Clamp01((float)good / ShiftTarget);
            snapshot.ProgressText = $"{good:N0} / {ShiftTarget:N0} units ({snapshot.Progress * 100f:0}%)";

            Trend output = MakeTrend("Output", "units/hr", ZoneRate);
            snapshot.Trends = new[]
            {
                MakeTrend("OEE", "%", end => ZoneEffectiveness(At(end - 1).assembly).Oee),
                output,
                MakeTrend("Cycle", "s", AverageCycle),
                MakeTrend("Yield", "%", FirstPassYield),
                MakeTrend("Parts", "in buffer", end => At(end - 1).assembly.stock)
            };
            snapshot.Spark = output.LastHour.Values.ToArray();
            return snapshot;
        }

        public override UnitSnapshot Unit(int index)
        {
            AssemblySection section = Shown.assembly;
            CellSample cell = section.cells[index];
            bool running = cell.state == "RUNNING";

            var snapshot = new UnitSnapshot
            {
                Title = UnitName(index),
                State = cell.state,
                StateColor = StateColor(cell.state),
                JobName = cell.program,
                JobDetail = $"Robot mode: {cell.mode}",
                JobRemaining = running ? $"{cell.cycleTime:0.0} s cycle" : "Paused",
                // How close the cycle is to its target pace.
                JobProgress = running && cell.cycleTime > 0f ? Mathf.Clamp01(cell.targetCycle / cell.cycleTime) : 0f,
                Oee = Effectiveness.Of(cell.availability, cell.performance, cell.quality),
                Pages = new[] { LivePage(cell), HealthPage(cell), ProductionPage(cell, section) },
                Trends = new[]
                {
                    MakeTrend("OEE", "%", end => Oee(At(end - 1).assembly.cells[index])),
                    MakeTrend("Output", "units/hr", end => Rate(index, end)),
                    MakeTrend("Cycle", "s", end => At(end - 1).assembly.cells[index].cycleTime),
                    MakeTrend("Vacuum", "kPa", end => At(end - 1).assembly.cells[index].vacuum),
                    MakeTrend("Feeder", "%", end => At(end - 1).assembly.cells[index].feeder)
                }
            };
            AddAlerts(snapshot.Alerts, cell, "");
            return snapshot;
        }

        public override PeopleSnapshot People() =>
            MakePeople(Capacity, frame => frame.assembly.occupancy, frame => frame.assembly.entries);

        private static UnitPage LivePage(CellSample c) => new UnitPage
        {
            RowTitles = new[] { "Robot", "Joint load, base to elbow", "Joint load, wrist" },
            Rows = new[]
            {
                new[]
                {
                    Value("Speed override", c.speedOverride.ToString("0"), "%"),
                    Value("Tool speed", c.toolSpeed.ToString("N0"), "mm/s"),
                    Value("Payload", c.payload.ToString("0.0"), "kg")
                },
                Joints(c.jointLoads, 0, "%", float.MaxValue),
                Joints(c.jointLoads, 3, "%", float.MaxValue)
            }
        };

        private static UnitPage HealthPage(CellSample c) => new UnitPage
        {
            RowTitles = new[] { "Motor temperature, base to elbow", "Motor temperature, wrist", "Gripper and service" },
            Rows = new[]
            {
                Joints(c.motorTemperatures, 0, "°C", MotorWarning),
                Joints(c.motorTemperatures, 3, "°C", MotorWarning),
                new[]
                {
                    Value("Vacuum", c.vacuum.ToString("0"), "kPa",
                        c.vacuum <= VacuumFault ? ZoneTheme.Red
                        : c.vacuum <= VacuumWarning ? ZoneTheme.Amber : ZoneTheme.Ink),
                    Value("Pick success", c.pickSuccess.ToString("0.0"), "%",
                        c.pickSuccess < 95f ? ZoneTheme.Amber : ZoneTheme.Ink),
                    Value("Service in", c.serviceHours.ToString(), "h")
                }
            }
        };

        private static UnitPage ProductionPage(CellSample c, AssemblySection section) => new UnitPage
        {
            RowTitles = new[] { "Units this shift", "Supply and pace", "Screwdriving" },
            Rows = new[]
            {
                new[]
                {
                    Value("Good", c.good.ToString("N0"), ""),
                    Value("Rejected", c.rejected.ToString("N0"), ""),
                    Value("Total", (c.good + c.rejected).ToString("N0"), "")
                },
                new[]
                {
                    Value("Target cycle", c.targetCycle.ToString("0"), "s"),
                    Value("Feeder", c.feeder.ToString(), "%",
                        c.feeder < FeederWarning ? ZoneTheme.Amber : ZoneTheme.Ink),
                    Value("CNC parts", section.stock.ToString(), $"/ {section.stockCapacity}",
                        section.stock < section.stockWarning ? ZoneTheme.Amber : ZoneTheme.Ink)
                },
                new[]
                {
                    Value("Screws OK", c.screwPass.ToString("N0"), ""),
                    Value("Failed", c.screwFail.ToString("N0"), "")
                }
            }
        };

        private static Stat[] Joints(float[] readings, int first, string unit, float warning)
        {
            var values = new Stat[3];
            for (int i = 0; i < values.Length; i++)
            {
                float reading = readings[first + i];
                values[i] = Value($"J{first + i + 1}", reading.ToString("0"), unit,
                    reading >= warning ? ZoneTheme.Amber : ZoneTheme.Ink);
            }

            return values;
        }

        private float Rate(int cell, int end) => HourlyRate(end, frame => frame.assembly.cells[cell].output);

        private float ZoneRate(int end)
        {
            float total = 0f;
            for (int i = 0; i < Cells; i++) total += Rate(i, end);
            return total;
        }

        // Average over the cells that were running; a stopped cell has no cycle time.
        private float AverageCycle(int end)
        {
            float total = 0f;
            int running = 0;
            foreach (CellSample cell in At(end - 1).assembly.cells)
            {
                if (cell.cycleTime <= 0f) continue;
                total += cell.cycleTime;
                running++;
            }

            return running > 0 ? total / running : 0f;
        }

        private float FirstPassYield(int end)
        {
            int good = 0, total = 0;
            foreach (CellSample cell in At(end - 1).assembly.cells)
            {
                good += cell.good;
                total += cell.good + cell.rejected;
            }

            return total > 0 ? good * 100f / total : 0f;
        }

        private static void AddAlerts(List<Alert> alerts, CellSample cell, string prefix)
        {
            if (cell.state == "STOPPED")
            {
                alerts.Insert(0, MakeAlert(prefix + cell.alarm, Clock(cell.since), ZoneTheme.Red));
                return;
            }

            if (cell.maintenance != "")
                AddAfterFaults(alerts, MakeAlert($"{prefix}Check {cell.maintenance}", "", ZoneTheme.Amber));

            if (cell.state == "WAITING")
                alerts.Add(MakeAlert(prefix + cell.alarm, Clock(cell.since), ZoneTheme.Amber));
            else if (cell.feeder < FeederWarning)
                alerts.Add(MakeAlert($"{prefix}Feeder low, {cell.feeder}%", "", ZoneTheme.Amber));
        }

        private static float Oee(CellSample c) => c.availability * c.performance * c.quality * 100f;

        private static Effectiveness ZoneEffectiveness(AssemblySection section)
        {
            var zone = new Effectiveness();
            foreach (CellSample c in section.cells) zone.Add(c.availability, c.performance, c.quality);
            return zone;
        }

        private static Color StateColor(string state) => state switch
        {
            "RUNNING" => ZoneTheme.Green,
            "WAITING" => ZoneTheme.Amber,
            "STOPPED" => ZoneTheme.Red,
            _ => ZoneTheme.Grey
        };
    }
}
