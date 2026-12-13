using System;
using System.Collections.Generic;
using UnityEngine;

namespace FactoryZones
{
    /// <summary>
    /// The CNC cell as received from its data feed. Machine readings, alarms, OEE and predictions
    /// arrive ready-made; this only keeps the history and arranges it for the card.
    /// </summary>
    internal sealed class CncDataSource : ZoneDataBase
    {
        private const int ShiftTarget = 7200;
        private const int Capacity = 12;
        private const int Machines = 8;

        // Used only to colour readings; the feed decides what is a warning or a fault.
        private const float TemperatureWarning = 70f;
        private const float TemperatureFault = 80f;
        private const float VibrationWarning = 2.5f;
        private const float VibrationFault = 4f;

        public CncDataSource(TelemetryFeed feed) : base(feed)
        {
        }

        public override int UnitCount => Machines;
        public override string UnitName(int index) => $"CNC-{index + 1:00}";

        public override UnitVisual Visual(int index)
        {
            if (Dark)
                return new UnitVisual { Color = ZoneTheme.Grey };
            MachineSample machine = Shown.machines[index];
            return new UnitVisual
            {
                // A running machine that is due for maintenance shows amber.
                Color = machine.state == "RUNNING" && machine.maintenance != ""
                    ? ZoneTheme.Amber
                    : StateColor(machine.state),
                Running = machine.state == "RUNNING",
                Blinking = machine.state == "FAULT"
            };
        }

        public override ZoneSnapshot Zone()
        {
            var snapshot = new ZoneSnapshot { Title = "CNC Machining", Icon = IconKind.Machine, Subtitle = LinkText };
            if (FrameCount == 0) return snapshot;

            TelemetryFrame frame = Shown;
            var count = new Dictionary<string, int> { ["RUNNING"] = 0, ["IDLE"] = 0, ["FAULT"] = 0, ["OFFLINE"] = 0 };
            float temperature = 0f, vibration = 0f, power = 0f;
            int powered = 0, running = 0, good = 0;
            for (int i = 0; i < frame.machines.Length; i++)
            {
                MachineSample machine = frame.machines[i];
                count[machine.state]++;
                power += machine.power;
                good += machine.good;
                if (machine.state != "OFFLINE")
                {
                    temperature += machine.temperature;
                    powered++;
                }

                if (machine.state == "RUNNING")
                {
                    vibration += machine.vibration;
                    running++;
                }

                AddAlerts(snapshot.Alerts, machine, UnitName(i) + ": ");
                AddInspectionAlert(snapshot.Alerts, i, UnitName(i) + ": ");
            }

            snapshot.StatusColor = count["FAULT"] > 0 ? ZoneTheme.Red
                : snapshot.Alerts.Count > 0 ? ZoneTheme.Amber : ZoneTheme.Green;
            snapshot.Strip = new[]
            {
                new Stat(IconKind.Machine, "Machines", Machines.ToString(), "", ZoneTheme.Ink),
                new Stat(IconKind.Play, "Running", count["RUNNING"].ToString(), "", ZoneTheme.Green),
                new Stat(IconKind.Pause, "Idle", count["IDLE"].ToString(), "", ZoneTheme.Amber),
                new Stat(IconKind.Fault, "Fault", count["FAULT"].ToString(), "", ZoneTheme.Red),
                new Stat(IconKind.Offline, "Offline", count["OFFLINE"].ToString(), "", ZoneTheme.Grey)
            };

            float rate = ZoneRate(End);
            float previous = ZoneRate(End - RateWindow);
            float change = previous > 0f ? (rate - previous) * 100f / previous : 0f;
            snapshot.Headline = new Stat(IconKind.Box, "Production rate · last 15 min", rate.ToString("N0"), "pcs/hr", ZoneTheme.Blue);
            snapshot.HeadlineDelta = $"{(change >= 0f ? "▲ +" : "▼ ")}{change:0.0}%";
            snapshot.HeadlineDeltaColor = change >= 0f ? ZoneTheme.Green : ZoneTheme.Red;

            snapshot.Tiles = new[]
            {
                new Stat(IconKind.Temperature, "Spindle temp",
                    (powered > 0 ? temperature / powered : 0f).ToString("0.0"), "°C", ZoneTheme.Teal),
                new Stat(IconKind.Vibration, "Vibration",
                    (running > 0 ? vibration / running : 0f).ToString("0.00"), "mm/s", ZoneTheme.Teal),
                new Stat(IconKind.Bolt, "Power", power.ToString("0.0"), "kW", ZoneTheme.Green)
            };

            snapshot.ProgressTitle = "Shift target";
            snapshot.Oee = ZoneEffectiveness(frame);
            snapshot.OeeChange = snapshot.Oee.Value.Oee - ZoneEffectiveness(At(Mathf.Max(1, End - RateWindow) - 1)).Oee;
            snapshot.Progress = Mathf.Clamp01((float)good / ShiftTarget);
            snapshot.ProgressText = $"{good:N0} / {ShiftTarget:N0} pcs ({snapshot.Progress * 100f:0}%)";

            Trend output = MakeTrend("Output", "pcs/hr", ZoneRate);
            snapshot.Trends = new[]
            {
                MakeTrend("OEE", "%", end => ZoneEffectiveness(At(end - 1)).Oee),
                output,
                MakeTrend("Power", "kW", end => Sum(end, m => m.power)),
                MakeTrend("Temp", "°C", end => Sum(end, m => m.temperature) / Machines)
            };
            snapshot.Spark = output.LastHour.Values.ToArray();
            return snapshot;
        }

        public override UnitSnapshot Unit(int index)
        {
            MachineSample machine = Shown.machines[index];
            bool running = machine.state == "RUNNING";
            int remaining = Mathf.CeilToInt((1f - machine.cycleProgress) * machine.cycleMinutes);

            var snapshot = new UnitSnapshot
            {
                Title = UnitName(index),
                State = machine.state,
                StateColor = StateColor(machine.state),
                JobName = machine.job,
                JobDetail = $"Program {machine.program}  ·  block N{machine.block:0000}  ·  {machine.mode} mode",
                JobRemaining = running ? $"{remaining} min left in cycle" : "Paused",
                JobProgress = machine.cycleProgress,
                Oee = Effectiveness.Of(machine.availability, machine.performance, machine.quality),
                Pages = new[] { LivePage(machine), HealthPage(machine), ProductionPage(machine) },
                Trends = new[]
                {
                    MakeTrend("OEE", "%", end => Oee(At(end - 1).machines[index])),
                    MakeTrend("Output", "pcs/hr", end => Rate(index, end)),
                    MakeTrend("Load", "%", end => At(end - 1).machines[index].spindleLoad),
                    MakeTrend("Temp", "°C", end => At(end - 1).machines[index].temperature),
                    MakeTrend("Vibration", "mm/s", end => At(end - 1).machines[index].vibration)
                }
            };
            AddAlerts(snapshot.Alerts, machine, "");
            AddInspectionAlert(snapshot.Alerts, index, "");
            return snapshot;
        }

        private static UnitPage LivePage(MachineSample m) => new UnitPage
        {
            RowTitles = new[] { "Spindle", "Feed and tool", "Axis load" },
            Rows = new[]
            {
                new[]
                {
                    Value("Speed", m.spindleSpeed.ToString("N0"), "rpm"),
                    Value("Load", m.spindleLoad.ToString("0"), "%"),
                    Value("Override", m.spindleOverride.ToString("0"), "%")
                },
                new[]
                {
                    Value("Feed rate", m.feedRate.ToString("N0"), "mm/min"),
                    Value("Feed override", m.feedOverride.ToString("0"), "%",
                        m.feedOverride < 100f ? ZoneTheme.Amber : ZoneTheme.Ink),
                    Value("Active tool", $"T{m.tool:00}", "")
                },
                new[]
                {
                    Value("X axis", m.loadX.ToString("0"), "%"),
                    Value("Y axis", m.loadY.ToString("0"), "%"),
                    Value("Z axis", m.loadZ.ToString("0"), "%")
                }
            }
        };

        private static UnitPage HealthPage(MachineSample m) => new UnitPage
        {
            RowTitles = new[] { "Condition", "Energy and time", "Estimated time to fault limit" },
            Rows = new[]
            {
                new[]
                {
                    Value("Temp", m.temperature.ToString("0.0"), "°C",
                        Limit(m.temperature, TemperatureWarning, TemperatureFault)),
                    Value("Vibration", m.vibration.ToString("0.00"), "mm/s",
                        Limit(m.vibration, VibrationWarning, VibrationFault)),
                    Value("Coolant", m.coolant.ToString("0"), "%", m.coolant < 45f ? ZoneTheme.Amber : ZoneTheme.Ink),
                    Value("Tool life", m.toolLife.ToString("0"), "%", m.toolLife < 20f ? ZoneTheme.Amber : ZoneTheme.Ink)
                },
                new[]
                {
                    Value("Power", m.power.ToString("0.0"), "kW"),
                    Value("Energy", m.energy.ToString("0"), "kWh"),
                    Value("Run time", Duration(m.runMinutes), ""),
                    Value("Cutting", Duration(m.cuttingMinutes), "")
                },
                new[]
                {
                    Prediction("Temperature limit", m.minutesToTempLimit),
                    Prediction("Vibration limit", m.minutesToVibrationLimit)
                }
            }
        };

        private static UnitPage ProductionPage(MachineSample m) => new UnitPage
        {
            RowTitles = new[] { "Part count this shift", "Cycle", "" },
            Rows = new[]
            {
                new[]
                {
                    Value("Good / target", m.good.ToString("N0"), $"/ {m.partTarget:N0}"),
                    Value("Rejected", m.rejected.ToString("N0"), ""),
                    Value("Total", (m.good + m.rejected).ToString("N0"), "")
                },
                new[]
                {
                    Value("Cycle time", m.cycleMinutes.ToString(), "min"),
                    Value("Parts per cycle", (4 + m.cycleMinutes).ToString(), ""),
                    Value("Progress", (m.cycleProgress * 100f).ToString("0"), "%")
                },
                new Stat[0]
            }
        };

        public override PeopleSnapshot People() => MakePeople(Capacity, frame => frame.occupancy, frame => frame.entries);

        private float Rate(int machine, int end) => HourlyRate(end, frame => frame.machines[machine].output);

        private float ZoneRate(int end)
        {
            float total = 0f;
            for (int i = 0; i < Machines; i++) total += Rate(i, end);
            return total;
        }

        private float Sum(int end, Func<MachineSample, float> reading)
        {
            float total = 0f;
            foreach (MachineSample machine in At(end - 1).machines) total += reading(machine);
            return total;
        }

        // Ordered by urgency, because the card only has room for the first two.
        private static void AddAlerts(List<Alert> alerts, MachineSample machine, string prefix)
        {
            if (machine.state == "FAULT")
            {
                alerts.Insert(0, MakeAlert($"{prefix}{machine.alarm}", Clock(machine.since), ZoneTheme.Red));
                return;
            }

            if (machine.maintenance != "" && machine.state != "OFFLINE")
            {
                AddAfterFaults(alerts, MakeAlert($"{prefix}Maintenance due, {machine.maintenance}", "", ZoneTheme.Amber));
            }

            if (machine.state != "RUNNING")
                alerts.Add(MakeAlert(prefix + machine.alarm, Clock(machine.since), StateColor(machine.state)));
            else if (machine.toolLife < 20f)
                alerts.Add(MakeAlert(prefix + "Tool near end of life", "", ZoneTheme.Amber));
        }

        private void AddInspectionAlert(List<Alert> alerts, int machine, string prefix)
        {
            if (Shown.quality.cmm.worstByMachine[machine] > 100)
                AddAfterFaults(alerts, MakeAlert(prefix + "Parts out of tolerance at CMM", "", ZoneTheme.Red));
        }

        private static float Oee(MachineSample m) => m.availability * m.performance * m.quality * 100f;

        private static Effectiveness ZoneEffectiveness(TelemetryFrame frame)
        {
            var zone = new Effectiveness();
            foreach (MachineSample m in frame.machines) zone.Add(m.availability, m.performance, m.quality);
            return zone;
        }

        private static Color Limit(float value, float warning, float fault) =>
            value >= fault ? ZoneTheme.Red : value >= warning ? ZoneTheme.Amber : ZoneTheme.Ink;

        private static Stat Prediction(string label, int minutes) => minutes < 0
            ? Value(label, "No rising trend", "")
            : Value(label, $"about {Duration(minutes)}", "", minutes <= 30 ? ZoneTheme.Red : ZoneTheme.Amber);

        private static Color StateColor(string state) => state switch
        {
            "RUNNING" => ZoneTheme.Green,
            "IDLE" => ZoneTheme.Amber,
            "FAULT" => ZoneTheme.Red,
            _ => ZoneTheme.Grey
        };
    }
}
