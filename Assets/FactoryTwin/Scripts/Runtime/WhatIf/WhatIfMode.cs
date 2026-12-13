using System;
using System.Collections.Generic;
using UnityEngine;

namespace FactoryZones
{
    /// <summary>
    /// The mode in which machines can be switched off without touching the live factory. The simulator
    /// does the working out; this keeps the switches, asks it, and shows the answer on screen and on the
    /// floor.
    /// </summary>
    internal sealed class WhatIfMode
    {
        private const float AnswerSeconds = 4f;
        private const int DefaultMinutes = 120;

        private readonly TelemetryFeed feed;
        private readonly WhatIfPanel panel;
        private readonly RectTransform screen;
        private readonly ZoneView cnc;
        private readonly ZoneView assembly;
        private readonly bool[] offMachines = new bool[8];
        private readonly bool[] offCells = new bool[4];
        private readonly ZoneMarker[] labels = new ZoneMarker[12];
        private readonly UiMotion bannerMotion;
        private readonly UiMotion switchesMotion;
        private readonly UiMotion resultsMotion;
        private bool offCompressor;
        private int minutes = DefaultMinutes;
        private int from = -1;
        private int asked;
        private float waiting;
        private WhatIfAnswer answer;

        public bool Active { get; private set; }

        public WhatIfMode(Transform canvas, Transform markerLayer, TelemetryFeed feed, IReadOnlyList<ZoneView> zones,
            Action exit)
        {
            this.feed = feed;
            screen = (RectTransform)canvas;
            foreach (ZoneView zone in zones)
            {
                if (zone.Definition.Id == "cnc-machining") cnc = zone;
                if (zone.Definition.Id == "robotic-assembly") assembly = zone;
            }

            for (int i = 0; i < labels.Length; i++) labels[i] = ZoneMarker.Create(markerLayer, 24f, 0f, () => { });
            panel = new WhatIfPanel(canvas, i => Flip(offMachines, i), i => Flip(offCells, i), () =>
            {
                offCompressor = !offCompressor;
                Ask();
            }, value =>
            {
                minutes = value;
                Ask();
            }, Restart, exit);
            bannerMotion = UiMotion.Add(panel.Banner, new Vector2(0f, 50f));
            switchesMotion = UiMotion.Add(panel.Switches, new Vector2(-60f, 0f));
            resultsMotion = UiMotion.Add(panel.Results, new Vector2(70f, 0f));
            feed.Answered += Receive;
        }

        public void Enter()
        {
            Active = true;
            Restart();
        }

        public void Exit()
        {
            if (!Active) return;
            Active = false;
            answer = null;
            Preview();
            foreach (ZoneMarker label in labels) label.Root.gameObject.SetActive(false);
            Show(false);
        }

        public void Show(bool visible)
        {
            bannerMotion.Show(visible);
            switchesMotion.Show(visible);
            resultsMotion.Show(visible);
        }

        // Everything back on, starting from the present minute.
        private void Restart()
        {
            Array.Clear(offMachines, 0, offMachines.Length);
            Array.Clear(offCells, 0, offCells.Length);
            offCompressor = false;
            minutes = DefaultMinutes;
            from = -1;
            answer = null;
            Ask();
        }

        private void Flip(bool[] list, int index)
        {
            list[index] = !list[index];
            Ask();
        }

        private void Ask()
        {
            panel.ShowSwitches(offMachines, offCells, offCompressor, minutes);
            waiting = 0f;
            answer = null;
            Preview();
            if (from < 0 && feed.Frames.Count > 0) from = feed.Frames[feed.Frames.Count - 1].minute;
            if (from < 0)
            {
                panel.ShowStart("Waiting for data.");
                panel.ShowNote("What-if needs the simulator.", "Start it and press Reset.");
                return;
            }

            panel.ShowStart($"From shift time {from / 60:00}:{from % 60:00}. Live view unchanged.");
            panel.ShowNote("Working it out…", "");
            waiting = AnswerSeconds;
            feed.Ask(new WhatIfRequest
            {
                id = ++asked, from = from, minutes = minutes, machines = Numbers(offMachines),
                cells = Numbers(offCells), compressor = offCompressor
            });
        }

        private static int[] Numbers(bool[] list)
        {
            var numbers = new List<int>();
            for (int i = 0; i < list.Length; i++)
                if (list[i]) numbers.Add(i);
            return numbers.ToArray();
        }

        private void Receive(WhatIfAnswer received)
        {
            // An answer to switches that have changed since is of no use.
            if (!Active || received.id != asked) return;
            answer = received;
            waiting = 0f;
            bool switched = offCompressor || Array.IndexOf(offMachines, true) >= 0 || Array.IndexOf(offCells, true) >= 0;
            panel.Show(answer, switched);
            Preview();
        }

        /// <summary>Called every frame while active.</summary>
        public void Update(float seconds)
        {
            panel.Fit(screen.rect.size);
            if (waiting <= 0f) return;
            waiting -= seconds;
            if (waiting <= 0f)
                panel.ShowNote("The simulator did not answer.", "Close its window and start it again.");
        }

        // Colours the machines and their stack lights: what is switched off at once, the rest once known.
        private void Preview()
        {
            for (int i = 0; i < offMachines.Length; i++) Paint(cnc, i, Active && offMachines[i], answer?.machines);
            for (int i = 0; i < offCells.Length; i++) Paint(assembly, i, Active && offCells[i], answer?.cells);
        }

        private void Paint(ZoneView zone, int unit, bool off, string[] states)
        {
            if (zone == null) return;
            string state = off ? "OFF" : Active && states != null ? states[unit] : null;
            zone.Preview(unit, state);
        }

        /// <summary>Puts a name over each machine the scenario touches.</summary>
        /// <param name="place">Moves a label to a point in the world, hiding it when off screen.</param>
        public void PlaceLabels(Action<RectTransform, Vector3> place)
        {
            for (int i = 0; i < labels.Length; i++)
            {
                bool machine = i < offMachines.Length;
                int unit = machine ? i : i - offMachines.Length;
                ZoneView zone = machine ? cnc : assembly;
                string state = zone?.PreviewState(unit);
                if (state == null || state == "OK")
                {
                    labels[i].Root.gameObject.SetActive(false);
                    continue;
                }

                Bounds bounds = zone.UnitBounds(unit);
                place(labels[i].Root, new Vector3(bounds.center.x, bounds.max.y + 0.28f, bounds.center.z));
                bool off = state == "OFF";
                labels[i].Show($"{(machine ? $"CNC-{unit + 1:00}" : $"A{unit + 1}")} {(off ? "off" : "waiting")}",
                    off ? ZoneTheme.Grey : ZoneTheme.Amber, 0, "");
            }
        }
    }
}
