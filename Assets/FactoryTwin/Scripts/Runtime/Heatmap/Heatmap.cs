using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace FactoryZones
{
    /// <summary>
    /// Colours the floor by one measure at a time: each machine and assembly cell by OEE or temperature,
    /// or each zone by how full of people it is. Green is good, amber wants watching and red is bad.
    /// </summary>
    internal sealed class Heatmap
    {
        private enum Measure { Oee, Temperature, People }

        private const float Width = 340f;
        private const float Height = 142f;
        private const float ScaleLeft = 16f;
        private const float ScaleWidth = Width - 32f;
        // The simulator's warning limits: red means at or over them.
        private const float SpindleWarning = 70f;
        private const float MotorWarning = 70f;
        private const float CoolTemperature = 40f;

        // The sizes the shader is written for.
        private const int Machines = 8;
        private const int Cells = 4;
        private const int Units = Machines + Cells;
        private const int ZoneSlots = 8;

        private const float ArriveSeconds = 1.5f;
        private const float SweepSeconds = 1.2f;
        private const float BeamHeight = 6.5f;
        private const float TintStrength = 0.82f;

        private static readonly string[][] Keys =
        {
            new[] { "90% or more", "80%", "70% or less" },
            new[] { "40 °C", "55 °C", "70 °C limit" },
            new[] { "Half full or less", "75%", "Full" }
        };

        private readonly TelemetryFeed feed;
        private readonly IReadOnlyList<ZoneView> zones;
        private readonly ZoneView cnc;
        private readonly ZoneView assembly;
        private readonly MeshRenderer floor;
        private readonly Material field;
        private readonly Material beam;
        private readonly Mesh tube;
        private readonly Vector3 origin;
        private readonly float reach;

        private readonly TextTab[] tabs = new TextTab[3];
        private readonly TMP_Text[] key = new TMP_Text[3];
        private readonly TMP_Text worst;
        private readonly RoundedBox worstDot;
        private readonly RoundedBox[] ticks = new RoundedBox[Units];
        private readonly UiMotion motion;

        // Per unit: where it is heading and what is on screen now.
        private readonly float[] heat = new float[Units];
        private readonly float[] wantedHeat = new float[Units];
        private readonly float[] figure = new float[Units];
        private readonly float[] wantedFigure = new float[Units];
        private readonly float[] live = new float[Units];
        private readonly bool[] off = new bool[Units];
        private readonly MeshRenderer[] beams = new MeshRenderer[Units];
        private readonly float[] zoneShare = new float[ZoneSlots];
        private readonly float[] wantedShare = new float[ZoneSlots];
        private readonly float[] zoneHeat = new float[ZoneSlots];
        private readonly float[] wantedZoneHeat = new float[ZoneSlots];

        private readonly Vector4[] spots = new Vector4[Units];
        private readonly float[] spotOn = new float[Units];
        private readonly Vector4[] areas = new Vector4[ZoneSlots];
        private readonly Vector4[] areaInfo = new Vector4[ZoneSlots];
        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();

        private Measure measure;
        private Measure shown;
        private bool wanted;
        private float alpha;
        private float arrive;
        private float sweep = 1f;
        private float people;

        /// <summary>Switched on by the visitor, whether or not it is in view just now.</summary>
        public bool Active { get; set; }

        public Heatmap(Transform canvas, Transform factory, TelemetryFeed feed, IReadOnlyList<ZoneView> zones,
            System.Action changed)
        {
            this.feed = feed;
            this.zones = zones;
            foreach (ZoneView zone in zones)
            {
                if (zone.Definition.Id == "cnc-machining") cnc = zone;
                if (zone.Definition.Id == "robotic-assembly") assembly = zone;
            }

            var area = new Bounds(zones.Count > 0 ? zones[0].Bounds.center : Vector3.zero, Vector3.zero);
            foreach (ZoneView zone in zones) area.Encapsulate(zone.Bounds);
            Transform slab = factory.Find("Floor_Slab");
            if (slab != null && slab.TryGetComponent(out Renderer ground)) area = ground.bounds;
            // Just under the zone outlines, so they stay on top.
            float level = (zones.Count > 0 ? zones[0].FloorHeight : area.max.y) - 0.012f;
            origin = new Vector3(area.center.x, level, area.center.z);
            reach = new Vector2(area.extents.x, area.extents.z).magnitude + 1f;

            field = new Material(Resources.Load<Shader>("Shaders/HeatField"));
            field.SetColor("_Good", ZoneTheme.Green);
            field.SetColor("_Warn", ZoneTheme.Amber);
            field.SetColor("_Bad", ZoneTheme.Red);
            field.SetColor("_Glow", ZoneTheme.Teal);
            field.SetVector("_Origin", origin);
            field.SetFloat("_MaxRadius", reach);
            floor = Sheet(factory, "Heatmap", Plane(factory, area, level), field);

            beam = new Material(Resources.Load<Shader>("Shaders/HeatBeam"));
            tube = Tube(32);
            for (int i = 0; i < Units; i++) beams[i] = Sheet(factory, "HeatBeam", tube, beam);

            RoundedBox panel = ZoneTheme.Box(canvas, "HeatmapPanel", 0, 0, Width, Height, ZoneTheme.Panel, 12, true);
            panel.raycastTarget = true;
            RectTransform root = panel.rectTransform;
            root.anchorMin = root.anchorMax = root.pivot = Vector2.zero;
            root.anchoredPosition = new Vector2(18f, 82f);

            string[] names = { "OEE", "Temperature", "People" };
            float[] widths = { 74f, 134f, 100f };
            float x = 16f;
            for (int i = 0; i < names.Length; i++)
            {
                int index = i;
                tabs[i] = new TextTab(root, names[i], x, 6, widths[i], 30, 13, () =>
                {
                    measure = (Measure)index;
                    changed();
                });
                x += widths[i];
            }

            ZoneTheme.Divider(root, 1, 40, Width - 2);
            worstDot = ZoneTheme.Dot(root, 16, 53, 8, ZoneTheme.Grey);
            worst = ZoneTheme.Label(root, "", 30, 47, Width - 46, 20, 12, ZoneTheme.Ink, true);

            const int Steps = 56;
            float step = ScaleWidth / Steps;
            for (int i = 0; i < Steps; i++)
                ZoneTheme.Box(root, "Scale", ScaleLeft + i * step, 88, step + 0.5f, 8, Ramp(i / (Steps - 1f)), 0f);
            // One mark per unit or zone, so the spread shows at a glance.
            for (int i = 0; i < ticks.Length; i++)
                ticks[i] = ZoneTheme.Box(root, "Tick", ScaleLeft, 77, 3, 9, ZoneTheme.Ink, 1.5f);
            TextAnchor[] aligns = { TextAnchor.MiddleLeft, TextAnchor.MiddleCenter, TextAnchor.MiddleRight };
            for (int i = 0; i < key.Length; i++)
                key[i] = ZoneTheme.Label(root, "", ScaleLeft + i * ScaleWidth / 3f, 106, ScaleWidth / 3f, 18, 11,
                    ZoneTheme.Muted, false, aligns[i]);

            motion = UiMotion.Add(root, new Vector2(0f, -50f));
        }

        // 0 is good, 1 is bad.
        private static Color Ramp(float worse) => worse < 0.5f
            ? Color.Lerp(ZoneTheme.Green, ZoneTheme.Amber, worse * 2f)
            : Color.Lerp(ZoneTheme.Amber, ZoneTheme.Red, worse * 2f - 1f);

        /// <summary>The figure to put beside a unit's name, or null when the heatmap has none for it.</summary>
        public string UnitText(ZoneView zone, int unit)
        {
            if (!wanted || measure == Measure.People) return null;
            int slot = zone == cnc && unit < Machines ? unit
                : zone == assembly && unit < Cells ? Machines + unit : -1;
            return slot < 0 ? null : Figure(slot, figure[slot]);
        }

        private string Figure(int slot, float value) =>
            off[slot] ? "off" : measure == Measure.Oee ? $"{value:0}%" : $"{value:0} °C";

        /// <summary>Takes in the minute being shown, or starts taking the colours away.</summary>
        /// <param name="replay">The replayed minute, or -1 for the latest.</param>
        public void Show(bool visible, int replay)
        {
            motion.Show(visible);
            for (int i = 0; i < tabs.Length; i++) tabs[i].Active = i == (int)measure;
            for (int i = 0; i < key.Length; i++) key[i].text = Keys[(int)measure][i];

            // Nothing is coloured from data that has stopped arriving.
            bool data = feed.Frames.Count > 0 && (replay >= 0 || feed.Link == LinkState.Live);
            wanted = visible && data;
            if (!wanted)
            {
                worst.text = visible ? "No live data" : worst.text;
                worstDot.color = ZoneTheme.Grey;
                return;
            }

            TelemetryFrame frame = feed.Frames[replay >= 0 && replay < feed.Frames.Count
                ? replay : feed.Frames.Count - 1];
            for (int i = 0; i < Machines && i < frame.machines.Length; i++) Machine(i, frame.machines[i]);
            for (int i = 0; i < Cells && i < frame.assembly.cells.Length; i++) Cell(Machines + i, frame.assembly.cells[i]);
            for (int i = 0; i < ZoneSlots && i < zones.Count; i++)
            {
                PeopleSnapshot snapshot = zones[i].Data.People();
                wantedShare[i] = Mathf.Clamp01(snapshot.Occupancy / (float)Mathf.Max(1, snapshot.Capacity));
                wantedZoneHeat[i] = Mathf.InverseLerp(0.5f, 1f, wantedShare[i]);
            }

            if (alpha <= 0f)
            {
                // It arrives as a wave with its values in place.
                arrive = 0f;
                sweep = 1f;
                shown = measure;
                people = measure == Measure.People ? 1f : 0f;
                System.Array.Copy(wantedHeat, heat, Units);
                System.Array.Copy(wantedFigure, figure, Units);
                System.Array.Copy(wantedZoneHeat, zoneHeat, ZoneSlots);
                System.Array.Clear(zoneShare, 0, ZoneSlots);
            }
            else if (shown != measure)
            {
                shown = measure;
                sweep = 0f;
                System.Array.Copy(wantedFigure, figure, Units);
                // The zones fill afresh each time People is chosen.
                if (measure == Measure.People) System.Array.Clear(zoneShare, 0, ZoneSlots);
            }

            ShowWorst();
        }

        private void Machine(int slot, MachineSample m)
        {
            off[slot] = measure == Measure.Temperature && m.state == "OFFLINE";
            if (measure == Measure.Temperature) Set(slot, m.temperature, SpindleWarning);
            else SetOee(slot, m.availability, m.performance, m.quality);
        }

        private void Cell(int slot, CellSample c)
        {
            off[slot] = false;
            if (measure != Measure.Temperature)
            {
                SetOee(slot, c.availability, c.performance, c.quality);
                return;
            }

            // A robot is as hot as its hottest joint.
            float hottest = 0f;
            foreach (float joint in c.motorTemperatures) hottest = Mathf.Max(hottest, joint);
            Set(slot, hottest, MotorWarning);
        }

        private void SetOee(int slot, float availability, float performance, float quality)
        {
            wantedFigure[slot] = Effectiveness.Of(availability, performance, quality).Oee;
            wantedHeat[slot] = Mathf.InverseLerp(90f, 70f, wantedFigure[slot]);
        }

        private void Set(int slot, float temperature, float warning)
        {
            wantedFigure[slot] = temperature;
            wantedHeat[slot] = Mathf.InverseLerp(CoolTemperature, warning, temperature);
        }

        // Names whatever most needs looking at.
        private void ShowWorst()
        {
            if (measure == Measure.People)
            {
                int full = 0;
                for (int i = 1; i < ZoneSlots && i < zones.Count; i++)
                    if (wantedShare[i] > wantedShare[full]) full = i;
                worst.text = zones.Count == 0 ? ""
                    : $"Fullest  <color=#8B929C>{zones[full].Definition.Name}, {wantedShare[full] * 100f:0}%</color>";
                worstDot.color = Ramp(wantedZoneHeat[full]);
                return;
            }

            int slot = -1;
            for (int i = 0; i < Units; i++)
                if (!off[i] && (slot < 0 || (measure == Measure.Oee ? wantedFigure[i] < wantedFigure[slot]
                        : wantedHeat[i] > wantedHeat[slot])))
                    slot = i;
            if (slot < 0)
            {
                worst.text = "Nothing is running";
                worstDot.color = ZoneTheme.Grey;
                return;
            }

            ZoneView zone = slot < Machines ? cnc : assembly;
            string name = zone == null ? "" : zone.Data.UnitName(slot < Machines ? slot : slot - Machines);
            string title = measure == Measure.Oee ? "Lowest OEE" : "Hottest";
            worst.text = $"{title}  <color=#8B929C>{name}, {Figure(slot, wantedFigure[slot])}</color>";
            worstDot.color = Ramp(wantedHeat[slot]);
        }

        /// <summary>Moves the colours on; called every frame.</summary>
        public void Animate(float seconds)
        {
            bool was = alpha > 0f;
            alpha = Mathf.MoveTowards(alpha, wanted ? 1f : 0f, seconds * (wanted ? 4f : 2.5f));
            if (alpha <= 0f)
            {
                if (was) Clear();
                return;
            }

            arrive = Mathf.MoveTowards(arrive, 1.2f, seconds / ArriveSeconds);
            sweep = Mathf.MoveTowards(sweep, 1f, seconds / SweepSeconds);
            people = Mathf.MoveTowards(people, measure == Measure.People ? 1f : 0f, seconds * 2f);
            float ease = 1f - Mathf.Exp(-4f * seconds);
            // How far the wave has got, and so what has lit up.
            float front = arrive * reach;

            for (int i = 0; i < Units; i++)
            {
                heat[i] = Mathf.Lerp(heat[i], wantedHeat[i], ease);
                figure[i] = Mathf.Lerp(figure[i], wantedFigure[i], ease);
                live[i] = Mathf.MoveTowards(live[i], off[i] ? 0f : 1f, seconds * 3f);
                ZoneView zone = i < Machines ? cnc : assembly;
                int unit = i < Machines ? i : i - Machines;
                if (zone == null || unit >= zone.UnitCount)
                {
                    spotOn[i] = 0f;
                    beams[i].enabled = false;
                    continue;
                }

                Bounds bounds = zone.UnitBounds(unit);
                float size = Mathf.Max(bounds.size.x, bounds.size.z);
                float lit = Mathf.Clamp01((front - Flat(bounds.center - origin)) / 3f) * alpha;
                spots[i] = new Vector4(bounds.center.x, bounds.center.z, size * 1.05f, heat[i]);
                spotOn[i] = live[i];

                // The bad ones throb.
                float bad = Mathf.InverseLerp(0.55f, 1f, heat[i]) * live[i];
                float throb = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4f + i);
                Color colour = Color.Lerp(ZoneTheme.Grey, Ramp(heat[i]), live[i]);
                zone.Tint(unit, Color.Lerp(colour, Color.white, bad * throb * 0.3f),
                    lit * (1f - people) * TintStrength);

                float strength = bad * lit * (1f - people);
                beams[i].enabled = strength > 0.01f;
                if (!beams[i].enabled) continue;
                Transform column = beams[i].transform;
                column.position = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
                column.localScale = Vector3.one;
                Vector3 parent = column.lossyScale;
                float radius = size * 0.13f;
                column.localScale = new Vector3(radius / parent.x,
                    BeamHeight * Mathf.SmoothStep(0f, 1f, lit) / parent.y, radius / parent.z);
                column.rotation = Quaternion.identity;
                block.SetColor("_Color", Ramp(heat[i]));
                block.SetFloat("_Strength", strength * (0.7f + 0.3f * throb));
                beams[i].SetPropertyBlock(block);
            }

            for (int i = 0; i < ZoneSlots; i++)
            {
                zoneShare[i] = Mathf.Lerp(zoneShare[i], wantedShare[i], 1f - Mathf.Exp(-2.5f * seconds));
                zoneHeat[i] = Mathf.Lerp(zoneHeat[i], wantedZoneHeat[i], ease);
                if (i >= zones.Count) continue;
                Bounds bounds = zones[i].Bounds;
                areas[i] = new Vector4(bounds.center.x, bounds.center.z, bounds.extents.x, bounds.extents.z);
                areaInfo[i] = new Vector4(zoneShare[i], zoneHeat[i]);
            }

            field.SetVectorArray("_Spots", spots);
            field.SetFloatArray("_SpotOn", spotOn);
            field.SetVectorArray("_Zones", areas);
            field.SetVectorArray("_ZoneInfo", areaInfo);
            field.SetFloat("_Reveal", arrive);
            field.SetFloat("_Sweep", sweep);
            field.SetFloat("_Alpha", alpha);
            field.SetFloat("_Blend", people);
            floor.enabled = true;
            MoveTicks(ease);
        }

        // The marks slide to where their values sit on the scale.
        private void MoveTicks(float ease)
        {
            for (int i = 0; i < ticks.Length; i++)
            {
                bool zone = measure == Measure.People;
                bool used = zone ? i < zones.Count && i < ZoneSlots : !off[i];
                ticks[i].gameObject.SetActive(used);
                if (!used) continue;
                float at = zone ? wantedZoneHeat[i] : wantedHeat[i];
                RectTransform rect = ticks[i].rectTransform;
                float x = ScaleLeft + at * (ScaleWidth - 3f);
                rect.anchoredPosition = new Vector2(Mathf.Lerp(rect.anchoredPosition.x, x, ease),
                    rect.anchoredPosition.y);
            }
        }

        private static float Flat(Vector3 offset) => new Vector2(offset.x, offset.z).magnitude;

        private void Clear()
        {
            floor.enabled = false;
            foreach (MeshRenderer column in beams) column.enabled = false;
            for (int i = 0; cnc != null && i < cnc.UnitCount; i++) cnc.Tint(i, Color.white, 0f);
            for (int i = 0; assembly != null && i < assembly.UnitCount; i++) assembly.Tint(i, Color.white, 0f);
        }

        public void Destroy()
        {
            if (floor == null) return;
            Object.Destroy(floor.GetComponent<MeshFilter>().sharedMesh);
            Object.Destroy(tube);
            Object.Destroy(field);
            Object.Destroy(beam);
        }

        private static MeshRenderer Sheet(Transform parent, string name, Mesh mesh, Material material)
        {
            var sheet = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            sheet.transform.SetParent(parent, false);
            sheet.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = sheet.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
            return renderer;
        }

        private static Mesh Plane(Transform parent, Bounds area, float y)
        {
            var corners = new[]
            {
                new Vector3(area.min.x, y, area.min.z), new Vector3(area.min.x, y, area.max.z),
                new Vector3(area.max.x, y, area.max.z), new Vector3(area.max.x, y, area.min.z)
            };
            for (int i = 0; i < corners.Length; i++) corners[i] = parent.InverseTransformPoint(corners[i]);
            var mesh = new Mesh { name = "Heatmap", vertices = corners, triangles = new[] { 0, 1, 2, 0, 2, 3 } };
            mesh.RecalculateBounds();
            return mesh;
        }

        // An open tube of radius and height one, standing on the origin.
        private static Mesh Tube(int sides)
        {
            var corners = new Vector3[(sides + 1) * 2];
            var uvs = new Vector2[corners.Length];
            var triangles = new int[sides * 6];
            for (int i = 0; i <= sides; i++)
            {
                float turn = i / (float)sides;
                var rim = new Vector3(Mathf.Cos(turn * Mathf.PI * 2f), 0f, Mathf.Sin(turn * Mathf.PI * 2f));
                corners[i * 2] = rim;
                corners[i * 2 + 1] = rim + Vector3.up;
                uvs[i * 2] = new Vector2(turn, 0f);
                uvs[i * 2 + 1] = new Vector2(turn, 1f);
                if (i == sides) break;
                int at = i * 2;
                new[] { at, at + 1, at + 3, at, at + 3, at + 2 }.CopyTo(triangles, i * 6);
            }

            var mesh = new Mesh { name = "HeatBeam", vertices = corners, uv = uvs, triangles = triangles };
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
