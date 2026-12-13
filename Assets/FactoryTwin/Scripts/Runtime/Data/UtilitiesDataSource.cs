using System.Collections.Generic;
using UnityEngine;

namespace FactoryZones
{
    /// <summary>
    /// Utilities and building services, as received from the data feed. Units are the transformer,
    /// panels, compressor, air receivers and chiller; rooftop air handling is listed with the chiller.
    /// </summary>
    internal sealed class UtilitiesDataSource : ZoneDataBase
    {
        private const int Capacity = 3;
        private const int Transformer = 0;
        private const int Panels = 1;
        private const int Compressor = 2;
        private const int Receivers = 3;
        private const float OilWarning = 95f;
        private const float SupplyWarning = 9.5f;

        private static readonly string[] Names = { "TRANSFORMER", "PANELS", "COMPRESSOR", "RECEIVERS", "CHILLER" };
        private static readonly string[] Feeds =
            { "CNC", "Assembly", "Lab, office", "Pack, dispatch", "Warehouse", "Services" };

        public UtilitiesDataSource(TelemetryFeed feed) : base(feed)
        {
        }

        public override int UnitCount => Names.Length;
        public override string UnitName(int index) => Names[index];

        public override UnitVisual Visual(int index)
        {
            if (Dark) return new UnitVisual { Color = ZoneTheme.Grey };
            UtilitiesSection u = Shown.utilities;
            string state = "RUNNING", warning = "";
            if (index == Compressor)
            {
                state = u.compressor.state;
                warning = u.compressor.maintenance;
            }
            else if (index == Receivers && u.pressure < u.pressureWarning) warning = "low";
            else if (index == Names.Length - 1) warning = u.chiller.maintenance;

            return new UnitVisual
            {
                Color = state == "FAULT" ? ZoneTheme.Red : warning != "" ? ZoneTheme.Amber : ZoneTheme.Green,
                Running = state == "RUNNING",
                Blinking = state == "FAULT"
            };
        }

        public override ZoneSnapshot Zone()
        {
            var snapshot = new ZoneSnapshot { Title = "Utilities", Icon = IconKind.Bolt, Subtitle = LinkText };
            if (FrameCount == 0) return snapshot;

            UtilitiesSection u = Shown.utilities;
            AddAlerts(snapshot.Alerts, u);
            bool fault = u.compressor.state == "FAULT";
            snapshot.StatusColor = fault ? ZoneTheme.Red
                : snapshot.Alerts.Count > 0 ? ZoneTheme.Amber : ZoneTheme.Green;
            // Five plant items in the rooms, plus the air handling on the roof.
            const int assets = 6;
            snapshot.Strip = new[]
            {
                new Stat(IconKind.Box, "Assets", assets.ToString(), "", ZoneTheme.Ink),
                new Stat(IconKind.Play, "Running", (fault ? assets - 1 : assets).ToString(), "", ZoneTheme.Green),
                new Stat(IconKind.Fault, "Fault", fault ? "1" : "0", "", ZoneTheme.Red),
                new Stat(IconKind.Pause, "Warnings", snapshot.Alerts.Count.ToString(), "", ZoneTheme.Amber),
                new Stat(IconKind.Temperature, "Indoor °C", u.hvac.indoor.ToString("0"), "", ZoneTheme.Blue)
            };

            float power = u.power;
            float previous = End > RateWindow ? At(End - 1 - RateWindow).utilities.power : power;
            float change = previous > 0f ? (power - previous) * 100f / previous : 0f;
            snapshot.Headline =
                new Stat(IconKind.Bolt, "Factory power now", power.ToString("N0"), "kW", ZoneTheme.Blue);
            snapshot.HeadlineDelta = $"{(change >= 0f ? "▲ +" : "▼ ")}{change:0.0}%";
            // Using less power is not a bad thing by itself, so the change is not coloured as one.
            snapshot.HeadlineDeltaColor = ZoneTheme.Muted;

            snapshot.Tiles = new[]
            {
                new Stat(IconKind.Vibration, "Air pressure", u.pressure.ToString("0.0"), "bar",
                    u.pressure < u.pressureWarning ? ZoneTheme.Amber : ZoneTheme.Teal),
                new Stat(IconKind.Temperature, "Chilled water", u.chiller.supply.ToString("0.0"), "°C",
                    u.chiller.supply >= SupplyWarning ? ZoneTheme.Amber : ZoneTheme.Teal),
                new Stat(IconKind.Bolt, "Transformer", u.transformer.load.ToString("0"), "%", ZoneTheme.Teal)
            };

            snapshot.ProgressTitle = "Energy this shift";
            snapshot.Progress = Mathf.Clamp01(u.energy / u.budget);
            snapshot.ProgressText = $"{u.energy:N0} / {u.budget:N0} kWh ({snapshot.Progress * 100f:0}%)";

            Trend load = MakeTrend("Power", "kW", end => At(end - 1).utilities.power);
            snapshot.Trends = new[]
            {
                load,
                MakeTrend("Air", "bar", end => At(end - 1).utilities.pressure),
                MakeTrend("Water", "°C", end => At(end - 1).utilities.chiller.supply),
                MakeTrend("Energy", "kWh", end => At(end - 1).utilities.energy)
            };
            snapshot.Spark = load.LastHour.Values.ToArray();
            return snapshot;
        }

        public override UnitSnapshot Unit(int index)
        {
            UtilitiesSection u = Shown.utilities;
            UnitSnapshot snapshot = index == Transformer ? TransformerView(u)
                : index == Panels ? PanelsView(u)
                : index == Compressor ? CompressorView(u)
                : index == Receivers ? ReceiversView(u)
                : ChillerView(u);
            snapshot.Title = Names[index];
            return snapshot;
        }

        public override PeopleSnapshot People() =>
            MakePeople(Capacity, frame => frame.utilities.occupancy, frame => frame.utilities.entries);

        private UnitSnapshot TransformerView(UtilitiesSection u)
        {
            TransformerSample t = u.transformer;
            return new UnitSnapshot
            {
                State = "RUNNING",
                StateColor = ZoneTheme.Green,
                JobHeading = "Supply",
                JobName = $"{t.rating} kVA transformer",
                JobDetail = "Feeds the six distribution panels",
                JobRemaining = $"{t.load:0}% loaded",
                JobProgress = t.load / 100f,
                PageNames = new[] { "Load", "Supply", "Energy" },
                Pages = new[]
                {
                    Page(
                        ("Load", new[]
                        {
                            Value("Power", u.power.ToString("0"), "kW"),
                            Value("Of rating", t.load.ToString("0"), "%"),
                            Value("Winding", t.winding.ToString("0"), "°C")
                        }),
                        ("", new Stat[0]), ("", new Stat[0])),
                    Page(
                        ("Supply", new[]
                        {
                            Value("Voltage", t.voltage.ToString(), "V"),
                            Value("Power factor", t.powerFactor.ToString("0.00"), "")
                        }),
                        ("", new Stat[0]), ("", new Stat[0])),
                    Page(
                        ("This shift", new[]
                        {
                            Value("Energy", u.energy.ToString("N0"), "kWh"),
                            Value("Budget", u.budget.ToString("N0"), "kWh")
                        }),
                        ("", new Stat[0]), ("", new Stat[0]))
                },
                Trends = new[]
                {
                    MakeTrend("Load", "%", end => At(end - 1).utilities.transformer.load),
                    MakeTrend("Winding", "°C", end => At(end - 1).utilities.transformer.winding)
                }
            };
        }

        private UnitSnapshot PanelsView(UtilitiesSection u)
        {
            int largest = 0;
            for (int i = 1; i < u.panels.Length; i++)
                if (u.panels[i] > u.panels[largest]) largest = i;
            return new UnitSnapshot
            {
                State = "CLOSED",
                StateColor = ZoneTheme.Green,
                JobHeading = "Distribution",
                JobName = $"{u.power:0} kW in use",
                JobDetail = $"Largest load: {Feeds[largest]}",
                JobRemaining = "6 breakers closed",
                JobProgress = u.power > 0f ? u.panels[largest] / u.power : 0f,
                PageNames = new[] { "By zone", "Share", "Breakers" },
                Pages = new[]
                {
                    Page(
                        ("Power by zone", Panel(u, 0, false)), ("", Panel(u, 3, false)), ("", new Stat[0])),
                    Page(
                        ("Share of factory load", Panel(u, 0, true)), ("", Panel(u, 3, true)), ("", new Stat[0])),
                    Page(
                        ("Breakers", new[]
                        {
                            Value("Closed", "6", ""), Value("Tripped", "0", "")
                        }),
                        ("", new Stat[0]), ("", new Stat[0]))
                },
                Trends = new[]
                {
                    MakeTrend("CNC", "kW", end => At(end - 1).utilities.panels[0]),
                    MakeTrend("Assembly", "kW", end => At(end - 1).utilities.panels[1]),
                    MakeTrend("Warehouse", "kW", end => At(end - 1).utilities.panels[4]),
                    MakeTrend("Services", "kW", end => At(end - 1).utilities.panels[5])
                }
            };
        }

        private static Stat[] Panel(UtilitiesSection u, int first, bool share)
        {
            var values = new Stat[3];
            for (int i = 0; i < values.Length; i++)
            {
                float kw = u.panels[first + i];
                values[i] = share
                    ? Value(Feeds[first + i], (u.power > 0f ? kw * 100f / u.power : 0f).ToString("0"), "%")
                    : Value(Feeds[first + i], kw.ToString("0"), "kW");
            }

            return values;
        }

        private UnitSnapshot CompressorView(UtilitiesSection u)
        {
            CompressorSample c = u.compressor;
            var snapshot = new UnitSnapshot
            {
                State = c.state,
                StateColor = Visual(Compressor).Color,
                JobHeading = "Compressed air",
                JobName = "Screw compressor",
                JobDetail = c.reason != "" ? c.reason : "Supplies the grippers and pneumatic tools",
                JobRemaining = $"{u.pressure:0.0} bar",
                JobProgress = Mathf.Clamp01(u.pressure / 8f),
                PageNames = new[] { "Live", "Health", "Shift" },
                Pages = new[]
                {
                    Page(
                        ("Now", new[]
                        {
                            Value("Pressure", u.pressure.ToString("0.0"), "bar"),
                            Value("Motor current", c.current.ToString("0"), "A")
                        }),
                        ("", new Stat[0]), ("", new Stat[0])),
                    Page(
                        ("Condition", new[]
                        {
                            Value("Oil temp", c.oil.ToString("0"), "°C",
                                c.oil >= OilWarning ? ZoneTheme.Amber : ZoneTheme.Ink),
                            Value("Trips at", "105", "°C")
                        }),
                        ("", new Stat[0]), ("", new Stat[0])),
                    Page(
                        ("Service meter", new[] { Value("Run hours", c.hours.ToString("N0"), "h") }),
                        ("", new Stat[0]), ("", new Stat[0]))
                },
                Trends = new[]
                {
                    MakeTrend("Oil", "°C", end => At(end - 1).utilities.compressor.oil),
                    MakeTrend("Pressure", "bar", end => At(end - 1).utilities.pressure)
                }
            };
            if (c.state == "FAULT") snapshot.Alerts.Add(MakeAlert(c.reason, Clock(c.since), ZoneTheme.Red));
            else if (c.maintenance != "")
                snapshot.Alerts.Add(MakeAlert($"Check {c.maintenance}", "", ZoneTheme.Amber));
            return snapshot;
        }

        private UnitSnapshot ReceiversView(UtilitiesSection u)
        {
            bool low = u.pressure < u.pressureWarning;
            var snapshot = new UnitSnapshot
            {
                State = low ? "LOW PRESSURE" : "CHARGED",
                StateColor = low ? ZoneTheme.Amber : ZoneTheme.Green,
                JobHeading = "Storage",
                JobName = "Two air receivers",
                JobDetail = "Carry the factory while the compressor is stopped",
                JobRemaining = $"{u.pressure:0.0} bar",
                JobProgress = Mathf.Clamp01(u.pressure / 8f),
                PageNames = new[] { "Live", "Limits", "Effect" },
                Pages = new[]
                {
                    Page(
                        ("Now", new[] { Value("Pressure", u.pressure.ToString("0.0"), "bar") }),
                        ("", new Stat[0]), ("", new Stat[0])),
                    Page(
                        ("Limits", new[]
                        {
                            Value("Normal", "7.0", "bar"),
                            Value("Warning below", u.pressureWarning.ToString("0.0"), "bar")
                        }),
                        ("", new Stat[0]), ("", new Stat[0])),
                    Page(
                        ("Assembly grippers", new[]
                        {
                            Value("Vacuum lost", (Mathf.Max(0f, 7f - u.pressure) * 4f).ToString("0"), "kPa")
                        }),
                        ("", new Stat[0]), ("", new Stat[0]))
                },
                Trends = new[] { MakeTrend("Pressure", "bar", end => At(end - 1).utilities.pressure) }
            };
            if (low) snapshot.Alerts.Add(MakeAlert("Air pressure low", "", ZoneTheme.Amber));
            return snapshot;
        }

        private UnitSnapshot ChillerView(UtilitiesSection u)
        {
            ChillerSample c = u.chiller;
            HvacSample h = u.hvac;
            var snapshot = new UnitSnapshot
            {
                State = c.state,
                StateColor = Visual(Names.Length - 1).Color,
                JobHeading = "Cooling",
                JobName = "Chiller and air handling",
                JobDetail = c.reason != "" ? c.reason : "Chilled water to the CNC coolant loop",
                JobRemaining = $"{c.supply:0.0} °C supply",
                JobProgress = Mathf.Clamp01(c.load / 100f),
                PageNames = new[] { "Chiller", "HVAC", "Effect" },
                Pages = new[]
                {
                    Page(
                        ("Water", new[]
                        {
                            Value("Supply", c.supply.ToString("0.0"), "°C",
                                c.supply >= SupplyWarning ? ZoneTheme.Amber : ZoneTheme.Ink),
                            Value("Return", c.returnTemp.ToString("0.0"), "°C")
                        }),
                        ("Performance", new[]
                        {
                            Value("Load", c.load.ToString(), "%"),
                            Value("Efficiency", c.cop.ToString("0.0"), "COP")
                        }),
                        ("", new Stat[0])),
                    Page(
                        ("Rooftop air handling", new[]
                        {
                            Value("Indoor", h.indoor.ToString("0.0"), "°C"),
                            Value("Filter", h.filter.ToString(), "%",
                                h.filter < h.filterWarning ? ZoneTheme.Amber : ZoneTheme.Ink),
                            Value("Fans", "On", "")
                        }),
                        ("", new Stat[0]), ("", new Stat[0])),
                    Page(
                        ("CNC spindles", new[]
                        {
                            Value("Warmer by", (Mathf.Max(0f, c.supply - 7f) * 0.6f).ToString("0.0"), "°C")
                        }),
                        ("", new Stat[0]), ("", new Stat[0]))
                },
                Trends = new[]
                {
                    MakeTrend("Supply", "°C", end => At(end - 1).utilities.chiller.supply),
                    MakeTrend("Indoor", "°C", end => At(end - 1).utilities.hvac.indoor),
                    MakeTrend("Filter", "%", end => At(end - 1).utilities.hvac.filter)
                }
            };
            if (c.maintenance != "")
                snapshot.Alerts.Add(MakeAlert($"Check {c.maintenance}", "", ZoneTheme.Amber));
            if (h.filter < h.filterWarning)
                snapshot.Alerts.Add(MakeAlert($"HVAC filter at {h.filter}%", "", ZoneTheme.Amber));
            return snapshot;
        }

        private static void AddAlerts(List<Alert> alerts, UtilitiesSection u)
        {
            CompressorSample c = u.compressor;
            if (c.state == "FAULT")
                alerts.Add(MakeAlert("Compressor: " + c.reason, Clock(c.since), ZoneTheme.Red));
            else if (c.maintenance != "")
                alerts.Add(MakeAlert($"Compressor: check {c.maintenance}", "", ZoneTheme.Amber));
            if (u.pressure < u.pressureWarning)
                alerts.Add(MakeAlert($"Air pressure low, {u.pressure:0.0} bar", "", ZoneTheme.Amber));
            if (u.chiller.maintenance != "")
                alerts.Add(MakeAlert($"Chiller: {u.chiller.maintenance}", "", ZoneTheme.Amber));
            if (u.hvac.filter < u.hvac.filterWarning)
                alerts.Add(MakeAlert($"HVAC filter at {u.hvac.filter}%", "", ZoneTheme.Amber));
        }
    }
}
