using System.Collections.Generic;
using UnityEngine;

namespace FactoryZones
{
    /// <summary>
    /// Office and administration, as received from the data feed. It carries counts and room states
    /// only, never who is where.
    /// </summary>
    internal sealed class OfficeDataSource : ZoneDataBase
    {
        private const int Desks = 0;
        private const int Meeting = 1;
        private const int Reception = 2;
        private const float WarmLimit = 24f;

        private static readonly string[] Names = { "DESKS", "MEETING", "RECEPTION", "RECORDS" };

        public OfficeDataSource(TelemetryFeed feed) : base(feed)
        {
        }

        public override int UnitCount => Names.Length;
        public override string UnitName(int index) => Names[index];

        public bool TryGetSection(out OfficeSection section)
        {
            section = FrameCount == 0 ? null : Shown.office;
            return section != null;
        }

        public override UnitVisual Visual(int index)
        {
            if (Dark) return new UnitVisual { Color = ZoneTheme.Grey };
            OfficeSection o = Shown.office;
            bool warning = index == Meeting ? o.co2 > o.co2Warning
                : index == Reception ? o.visitors >= o.visitorWarning
                : index != Desks && o.cabinet.open;
            return new UnitVisual { Color = warning ? ZoneTheme.Amber : ZoneTheme.Green };
        }

        public override ZoneSnapshot Zone()
        {
            var snapshot = new ZoneSnapshot { Title = "Office", Icon = IconKind.People, Subtitle = LinkText };
            if (FrameCount == 0) return snapshot;

            OfficeSection o = Shown.office;
            AddAlerts(snapshot.Alerts, o);
            snapshot.StatusColor = snapshot.Alerts.Count > 0 ? ZoneTheme.Amber : ZoneTheme.Green;
            int used = Used(o);
            snapshot.Strip = new[]
            {
                new Stat(IconKind.People, "Present", o.occupancy.ToString(), "", ZoneTheme.Ink),
                new Stat(IconKind.Play, "Desks used", used.ToString(), "", ZoneTheme.Green),
                new Stat(IconKind.Box, "Free desks", (o.desks.Length - used).ToString(), "", ZoneTheme.Blue),
                new Stat(IconKind.People, "Visitors", o.visitors.ToString(), "",
                    o.visitors >= o.visitorWarning ? ZoneTheme.Amber : ZoneTheme.Ink),
                new Stat(IconKind.Pause, "Meeting", o.meeting.people.ToString(), "",
                    o.meeting.busy ? ZoneTheme.Amber : ZoneTheme.Grey)
            };

            int before = End > RateWindow ? At(End - 1 - RateWindow).office.occupancy : o.occupancy;
            int change = o.occupancy - before;
            snapshot.Headline = new Stat(IconKind.People, "People in the office", o.occupancy.ToString(),
                $"of {o.capacity}", ZoneTheme.Blue);
            snapshot.HeadlineDelta = change == 0 ? "no change" : $"{(change > 0 ? "▲ +" : "▼ ")}{change}";
            snapshot.HeadlineDeltaColor = ZoneTheme.Muted;

            snapshot.Tiles = new[]
            {
                new Stat(IconKind.Temperature, "Temperature", o.temperature.ToString("0.0"), "°C",
                    o.temperature > WarmLimit ? ZoneTheme.Amber : ZoneTheme.Teal),
                new Stat(IconKind.Vibration, "CO₂", o.co2.ToString(), "ppm",
                    o.co2 > o.co2Warning ? ZoneTheme.Amber : ZoneTheme.Teal),
                new Stat(IconKind.Bolt, "Lighting", o.lighting.ToString(), "lux", ZoneTheme.Teal)
            };

            snapshot.ProgressTitle = "Desks in use";
            snapshot.Progress = (float)used / o.desks.Length;
            snapshot.ProgressText = $"{used} of {o.desks.Length} ({snapshot.Progress * 100f:0}%)";

            Trend people = MakeTrend("People", "in the office", end => At(end - 1).office.occupancy);
            snapshot.Trends = new[]
            {
                people,
                MakeTrend("CO₂", "ppm", end => At(end - 1).office.co2),
                MakeTrend("Temp", "°C", end => At(end - 1).office.temperature),
                MakeTrend("Power", "kW", end => At(end - 1).office.power)
            };
            snapshot.Spark = people.LastHour.Values.ToArray();
            return snapshot;
        }

        public override UnitSnapshot Unit(int index)
        {
            OfficeSection o = Shown.office;
            UnitSnapshot snapshot = index == Desks ? DeskView(o) : index == Meeting ? MeetingView(o)
                : index == Reception ? ReceptionView(o) : RecordsView(o);
            snapshot.Title = Names[index];
            snapshot.StateColor = Visual(index).Color;
            return snapshot;
        }

        public override PeopleSnapshot People() =>
            MakePeople(Shown.office.capacity, frame => frame.office.occupancy, frame => frame.office.entries);

        private UnitSnapshot DeskView(OfficeSection o)
        {
            int used = Used(o);
            float total = 0f;
            for (int i = 0; i < End; i++) total += Used(At(i).office);
            return new UnitSnapshot
            {
                State = "IN USE",
                JobHeading = "Work desks",
                JobName = $"{used} of {o.desks.Length} desks in use",
                JobDetail = "Counted by desk sensors, not by name",
                JobRemaining = $"{o.desks.Length - used} free",
                JobProgress = (float)used / o.desks.Length,
                PageNames = new[] { "Now", "Comfort", "Shift" },
                Pages = new[]
                {
                    Page(
                        ("Desks", new[]
                        {
                            Value("In use", used.ToString(), ""),
                            Value("Free", (o.desks.Length - used).ToString(), "")
                        }),
                        ("", new Stat[0]), ("", new Stat[0])),
                    Page(
                        ("Comfort", new[]
                        {
                            Value("Temperature", o.temperature.ToString("0.0"), "°C"),
                            Value("Lighting", o.lighting.ToString(), "lux"),
                            Value("Power", o.power.ToString("0.0"), "kW")
                        }),
                        ("", new Stat[0]), ("", new Stat[0])),
                    Page(
                        ("This shift", new[]
                        {
                            Value("Average in use", (total / End).ToString("0.0"), "desks")
                        }),
                        ("", new Stat[0]), ("", new Stat[0]))
                },
                Trends = new[] { MakeTrend("Desks", "in use", end => Used(At(end - 1).office)) }
            };
        }

        private UnitSnapshot MeetingView(OfficeSection o)
        {
            MeetingSample m = o.meeting;
            var snapshot = new UnitSnapshot
            {
                State = m.busy ? "BUSY" : "FREE",
                JobHeading = "Meeting room",
                JobName = m.busy ? m.title : "Free",
                JobDetail = m.busy ? $"Booked until {Clock(m.until)}" : "No meeting now",
                JobRemaining = $"{m.people} inside",
                JobProgress = Mathf.Clamp01(o.co2 / 1500f),
                PageNames = new[] { "Air", "Bookings", "Ventilation" },
                Pages = new[]
                {
                    Page(
                        ("Air", new[]
                        {
                            Value("CO₂", o.co2.ToString(), "ppm",
                                o.co2 > o.co2Warning ? ZoneTheme.Amber : ZoneTheme.Ink),
                            Value("Limit", o.co2Warning.ToString(), "ppm"),
                            Value("Temperature", o.temperature.ToString("0.0"), "°C")
                        }),
                        ("", new Stat[0]), ("", new Stat[0])),
                    Page(
                        ("Next booking", new[]
                        {
                            Value("Starts", m.nextAt > 0 ? Clock(m.nextAt) : "–", ""),
                            Value("Meeting", m.nextTitle != "" ? m.nextTitle : "None", "")
                        }),
                        ("", new Stat[0]), ("", new Stat[0])),
                    Page(
                        ("Ventilation", new[] { Value("Mode", o.boost ? "Boost" : "Normal", "") }),
                        ("", new Stat[0]), ("", new Stat[0]))
                },
                Trends = new[] { MakeTrend("CO₂", "ppm", end => At(end - 1).office.co2) }
            };
            if (o.co2 > o.co2Warning)
                snapshot.Alerts.Add(MakeAlert($"Air is stale, {o.co2} ppm", "", ZoneTheme.Amber));
            return snapshot;
        }

        private UnitSnapshot ReceptionView(OfficeSection o)
        {
            var snapshot = new UnitSnapshot
            {
                State = o.visitors > 0 ? "OCCUPIED" : "CLEAR",
                JobHeading = "Reception",
                JobName = $"{o.visitors} visitors waiting",
                JobDetail = "Front desk and seating",
                JobRemaining = $"{o.signedIn} signed in today",
                JobProgress = Mathf.Clamp01(o.visitors / 8f),
                PageNames = new[] { "Now", "Today", "Limits" },
                Pages = new[]
                {
                    Page(
                        ("Now", new[]
                        {
                            Value("Waiting", o.visitors.ToString(), ""),
                            Value("Longest wait", o.waitMinutes.ToString(), "min")
                        }),
                        ("", new Stat[0]), ("", new Stat[0])),
                    Page(
                        ("Today", new[] { Value("Signed in", o.signedIn.ToString(), "") }),
                        ("", new Stat[0]), ("", new Stat[0])),
                    Page(
                        ("Limits", new[] { Value("Flag at", o.visitorWarning.ToString(), "waiting") }),
                        ("", new Stat[0]), ("", new Stat[0]))
                },
                Trends = new[] { MakeTrend("Visitors", "waiting", end => At(end - 1).office.visitors) }
            };
            if (o.visitors >= o.visitorWarning)
                snapshot.Alerts.Add(MakeAlert($"Reception busy, {o.visitors} waiting", "", ZoneTheme.Amber));
            return snapshot;
        }

        private UnitSnapshot RecordsView(OfficeSection o)
        {
            CabinetSample c = o.cabinet;
            var snapshot = new UnitSnapshot
            {
                State = c.open ? "OPEN" : "LOCKED",
                JobHeading = "Records",
                JobName = "Four file cabinets",
                JobDetail = c.open ? "A cabinet has been left unlocked" : "All cabinets locked",
                JobRemaining = c.open ? $"open {c.minutesOpen} min" : "secure",
                JobColor = c.open ? ZoneTheme.Amber : ZoneTheme.Green,
                JobProgress = c.open ? Mathf.Clamp01(c.minutesOpen / 30f) : 0f,
                PageNames = new[] { "Access", "Lock", "Today" },
                Pages = new[]
                {
                    Page(
                        ("Access", new[]
                        {
                            Value("Last opened", Clock(c.lastOpened), ""),
                            Value("Times today", c.opens.ToString(), "")
                        }),
                        ("", new Stat[0]), ("", new Stat[0])),
                    Page(
                        ("Lock", new[]
                        {
                            Value("State", c.open ? "Unlocked" : "Locked", "",
                                c.open ? ZoneTheme.Amber : ZoneTheme.Green)
                        }),
                        ("", new Stat[0]), ("", new Stat[0])),
                    Page(
                        ("Today", new[] { Value("Openings", c.opens.ToString(), "") }),
                        ("", new Stat[0]), ("", new Stat[0]))
                },
                Trends = new[] { MakeTrend("Openings", "this shift", end => At(end - 1).office.cabinet.opens) }
            };
            if (c.open) snapshot.Alerts.Add(MakeAlert("Records cabinet left unlocked", "", ZoneTheme.Amber));
            return snapshot;
        }

        private static int Used(OfficeSection o)
        {
            int used = 0;
            foreach (int desk in o.desks) used += desk;
            return used;
        }

        private static void AddAlerts(List<Alert> alerts, OfficeSection o)
        {
            if (o.co2 > o.co2Warning)
                alerts.Add(MakeAlert($"Meeting room air is stale, {o.co2} ppm", "", ZoneTheme.Amber));
            if (o.cabinet.open) alerts.Add(MakeAlert("Records cabinet left unlocked", "", ZoneTheme.Amber));
            if (o.visitors >= o.visitorWarning)
                alerts.Add(MakeAlert($"Reception busy, {o.visitors} waiting", "", ZoneTheme.Amber));
        }
    }
}
