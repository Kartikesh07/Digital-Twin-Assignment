using UnityEngine;
using UnityEngine.Rendering;

namespace FactoryZones
{
    /// <summary>One zone in the scene: its floor area, clickable units, outlines and data.</summary>
    internal sealed class ZoneView
    {
        private const float FloorMargin = 0.55f;
        private static readonly int[] OutlineTriangles =
        {
            0, 1, 5, 0, 5, 4,
            1, 2, 6, 1, 6, 5,
            2, 3, 7, 2, 7, 6,
            3, 0, 4, 3, 4, 7
        };

        public readonly ZoneDefinition Definition;
        public readonly IZoneDataSource Data;
        public readonly int UnitCount;
        public readonly Bounds Bounds;
        public readonly float FloorHeight;

        private readonly MeshRenderer outline;
        private readonly MeshRenderer selection;
        private readonly StackLight[] lights;
        private readonly ConveyorCartons[] cartons;
        private readonly Renderer[][] units;
        private readonly IZoneModel model;
        private readonly MeshRenderer pointed;
        public readonly CctvCamera[] Cameras;
        private int selected = -1;
        private readonly string[] preview;
        private MaterialPropertyBlock tint;
        private MaterialPropertyBlock wash;
        private readonly System.Collections.Generic.List<Material> materials =
            new System.Collections.Generic.List<Material>();
        private int hovered = -1;
        private bool shown;
        private float presence;
        private float glow;
        private float picked;
        private float wait;

        private const float RevealSeconds = 0.9f;
        private const float OutlineWidth = 0.08f;

        /// <summary>Set while the pointer is on this zone or its label.</summary>
        public bool Highlight { get; set; }

        private ZoneView(ZoneDefinition definition, Transform factory, Renderer[][] units, IZoneDataSource data,
            IZoneModel model)
        {
            Definition = definition;
            this.units = units;
            UnitCount = units.Length;
            preview = new string[units.Length];
            Data = data;
            this.model = model;

            Bounds bounds = UnitBounds(0);
            for (int i = 1; i < UnitCount; i++) bounds.Encapsulate(UnitBounds(i));
            foreach (string name in definition.Props)
            {
                Transform prop = factory.Find(name);
                if (prop != null && prop.TryGetComponent(out Renderer renderer)) bounds.Encapsulate(renderer.bounds);
            }

            bounds.Expand(new Vector3(2f * FloorMargin, 0f, 2f * FloorMargin));
            Bounds = bounds;

            Transform floor = factory.Find("Floor_Slab");
            FloorHeight = floor != null && floor.TryGetComponent(out Renderer slab)
                ? slab.bounds.max.y + 0.035f
                : bounds.min.y + 0.035f;

            Material source = units[0][0].sharedMaterial;
            outline = CreateOutline(factory, definition.Id + "-outline", source, ZoneTheme.FloorLine);
            selection = CreateOutline(factory, definition.Id + "-selection", source, ZoneTheme.Blue);
            pointed = CreateOutline(factory, definition.Id + "-pointed", source, ZoneTheme.Teal);
            Cameras = new CctvCamera[definition.Cameras.Length];
            for (int i = 0; i < Cameras.Length; i++)
                Cameras[i] = new CctvCamera(factory, definition.Cameras[i], source, FloorHeight);

            lights = new StackLight[definition.LitUnits < 0 ? UnitCount : definition.LitUnits];
            for (int i = 0; i < lights.Length; i++)
            {
                lights[i] = new StackLight(factory, units[i][0], FloorHeight);
                lights[i].SetVisible(false);
            }

            cartons = new ConveyorCartons[UnitCount];
            for (int i = 0; i < UnitCount; i++)
            {
                if (System.Array.IndexOf(definition.Conveyors, definition.Units[i]) < 0) continue;
                cartons[i] = new ConveyorCartons(factory, units[i][0]);
                cartons[i].SetVisible(false);
            }
        }

        /// <summary>Returns null when the model lacks one of the zone's units.</summary>
        public static ZoneView Create(ZoneDefinition definition, Transform factory, TelemetryFeed feed)
        {
            // Before looking for the units, because it can move them into place or add some.
            IZoneModel model = definition.CreateModel?.Invoke(factory);
            var units = new Renderer[definition.Units.Length][];
            for (int i = 0; i < units.Length; i++)
            {
                units[i] = Find(factory, definition.Units[i]);
                if (units[i].Length == 0)
                {
                    Debug.LogWarning($"{definition.Name} requires a renderer on {definition.Units[i]}.", factory);
                    model?.Destroy();
                    return null;
                }
            }

            return new ZoneView(definition, factory, units, definition.CreateData(feed), model);
        }

        // The object of that name, or else every object numbered under it.
        private static Renderer[] Find(Transform factory, string name)
        {
            var found = new System.Collections.Generic.List<Renderer>();
            Transform exact = factory.Find(name);
            if (exact != null && exact.TryGetComponent(out Renderer single)) found.Add(single);
            else
                foreach (Transform child in factory)
                    if (child.name.StartsWith(name + "_") && child.TryGetComponent(out Renderer part)) found.Add(part);
            return found.ToArray();
        }

        public Bounds UnitBounds(int unit)
        {
            Bounds bounds = units[unit][0].bounds;
            foreach (Renderer part in units[unit]) bounds.Encapsulate(part.bounds);
            return bounds;
        }

        /// <summary>Distance along the ray to the nearest object of a unit, if it hits one.</summary>
        public bool Hit(int unit, Ray ray, out float distance)
        {
            distance = float.PositiveInfinity;
            foreach (Renderer part in units[unit])
                if (part.bounds.IntersectRay(ray, out float at) && at < distance) distance = at;
            return distance < float.PositiveInfinity;
        }

        /// <summary>Shows the outline and lights once the interior is open.</summary>
        public void Reveal()
        {
            shown = true;
            // Zones come alive one after another, sweeping across the floor.
            wait = Mathf.Clamp01((Bounds.center.x + 28f) / 56f) * 0.6f;
            foreach (ConveyorCartons load in cartons) load?.SetVisible(true);
            model?.SetVisible(true);
        }

        /// <summary>Starts putting the model back to how it looks with the roof on.</summary>
        public void Hide()
        {
            Select(-1);
            HoverUnit(-1);
            Highlight = false;
            shown = false;
            wait = 0f;
        }

        /// <summary>Moves the outlines and lights on; called every frame, open or closed.</summary>
        public void Animate(float seconds)
        {
            if (wait > 0f)
            {
                wait -= seconds;
                return;
            }

            float before = presence;
            float glowBefore = glow;
            float pickedBefore = picked;
            presence = Mathf.MoveTowards(presence, shown ? 1f : 0f, seconds / RevealSeconds);
            glow = Mathf.MoveTowards(glow, Highlight ? 1f : 0f, seconds * 6f);
            picked = Mathf.MoveTowards(picked, selected >= 0 ? 1f : 0f, seconds * 4f);
            bool visible = presence > 0f;
            outline.enabled = visible;
            foreach (StackLight light in lights) light.SetVisible(visible);
            if (!visible)
            {
                if (before <= 0f) return;
                foreach (CctvCamera camera in Cameras) camera.Grow(0f);
                foreach (ConveyorCartons load in cartons) load?.SetVisible(false);
                model?.SetVisible(false);
                return;
            }

            // Nothing to redraw once settled, unless the chosen unit is one that drives around.
            if (presence == before && glow == glowBefore && picked == pickedBefore && selected < lights.Length) return;
            float grown = 1f - Mathf.Pow(1f - presence, 3f);
            // The outline opens out from the middle of the zone; under the pointer it thickens and turns blue.
            var spread = new Bounds(Bounds.center, Bounds.size * Mathf.Lerp(0.2f, 1f, grown));
            SetOutline(outline, spread, OutlineWidth + 0.16f * glow, 0.002f * glow);
            Tint(outline, Color.Lerp(ZoneTheme.FloorLine, ZoneTheme.Blue, glow));
            foreach (StackLight light in lights) light.Grow(grown);
            foreach (CctvCamera camera in Cameras) camera.Grow(grown);
            if (selected >= 0) Outline(selection, selected, Mathf.Lerp(0.9f, 0.32f, 1f - Mathf.Pow(1f - picked, 3f)));
        }

        /// <summary>Brings the lights and moving parts in line with the data being shown.</summary>
        public void UpdateModel(float time, float seconds)
        {
            for (int i = 0; i < UnitCount; i++)
            {
                if (i >= lights.Length && cartons[i] == null) continue;
                UnitVisual visual = preview[i] == null ? Data.Visual(i) : Previewed(preview[i]);
                if (i < lights.Length) lights[i].Show(visual, time);
                cartons[i]?.Move(visual.Running ? seconds : 0f);
            }

            model?.Show(Data, seconds);
            // Units without a light are the ones that drive around, so their outline has to follow.
            if (hovered >= lights.Length) Outline(pointed, hovered, 0.32f);
        }

        /// <summary>
        /// Shows a unit as a what-if scenario leaves it: "OFF" greyed, "WAITING" amber, "OK" running.
        /// Null returns it to the live data.
        /// </summary>
        public void Preview(int unit, string state)
        {
            if (preview[unit] == state) return;
            preview[unit] = state;
            MaterialPropertyBlock block = null;
            if (state == "OFF" || state == "WAITING")
            {
                block = tint ??= new MaterialPropertyBlock();
                block.SetColor("_BaseColor", state == "OFF" ? new Color(0.3f, 0.32f, 0.35f) : ZoneTheme.Amber);
            }

            foreach (Renderer part in units[unit]) part.SetPropertyBlock(block);
        }

        public string PreviewState(int unit) => preview[unit];

        /// <summary>
        /// Washes a unit toward one colour for the heatmap, keeping its parts apart. At zero it has its own
        /// colours back. A unit a what-if scenario has painted is left alone.
        /// </summary>
        public void Tint(int unit, Color color, float amount)
        {
            bool clear = amount <= 0f || preview[unit] != null;
            wash ??= new MaterialPropertyBlock();
            foreach (Renderer part in units[unit])
            {
                part.GetSharedMaterials(materials);
                for (int i = 0; i < materials.Count; i++)
                {
                    if (clear || !materials[i].HasProperty("_BaseColor"))
                    {
                        part.SetPropertyBlock(null, i);
                        continue;
                    }

                    wash.SetColor("_BaseColor", Color.Lerp(materials[i].GetColor("_BaseColor"), color, amount));
                    part.SetPropertyBlock(wash, i);
                }
            }
        }

        private static UnitVisual Previewed(string state) => new UnitVisual
        {
            Color = state == "OFF" ? ZoneTheme.Grey : state == "WAITING" ? ZoneTheme.Amber : ZoneTheme.Green,
            Running = state == "OK"
        };

        public void Select(int unit)
        {
            if (unit != selected) picked = 0f;
            selected = unit;
            selection.enabled = unit >= 0;
            if (unit >= 0) Outline(selection, unit, 0.9f);
        }

        public void HoverUnit(int unit)
        {
            if (unit == hovered) return;
            hovered = unit;
            pointed.enabled = unit >= 0;
            if (unit >= 0) Outline(pointed, unit, 0.32f);
        }

        private void Outline(Renderer line, int unit, float margin)
        {
            Bounds bounds = UnitBounds(unit);
            bounds.Expand(new Vector3(margin, 0f, margin));
            SetOutline(line, bounds, 0.12f, line == selection ? 0.014f : 0.008f);
        }

        private static void Tint(Renderer line, Color color)
        {
            line.sharedMaterial.color = color;
            line.sharedMaterial.SetColor("_EmissionColor", color * 0.5f);
        }

        public void Destroy()
        {
            Destroy(outline);
            Destroy(selection);
            Destroy(pointed);
            foreach (CctvCamera camera in Cameras) camera.Destroy();
            foreach (StackLight light in lights) light.Destroy();
            foreach (ConveyorCartons load in cartons) load?.Destroy();
            model?.Destroy();
        }

        private static void Destroy(MeshRenderer line)
        {
            if (line == null) return;
            Object.Destroy(line.GetComponent<MeshFilter>().sharedMesh);
            Object.Destroy(line.sharedMaterial);
        }

        private static MeshRenderer CreateOutline(Transform parent, string name, Material source, Color color)
        {
            var line = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            line.transform.SetParent(parent, false);
            line.GetComponent<MeshFilter>().sharedMesh = new Mesh { name = name };
            var material = new Material(source) { name = name, color = color };
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * 0.5f);
            var renderer = line.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
            return renderer;
        }

        private void SetOutline(Renderer line, Bounds bounds, float width, float elevation)
        {
            Vector3 min = bounds.min;
            Vector3 max = bounds.max;
            float y = FloorHeight + elevation;
            var corners = new Vector3[]
            {
                new Vector3(min.x, y, min.z), new Vector3(min.x, y, max.z),
                new Vector3(max.x, y, max.z), new Vector3(max.x, y, min.z),
                new Vector3(min.x + width, y, min.z + width), new Vector3(min.x + width, y, max.z - width),
                new Vector3(max.x - width, y, max.z - width), new Vector3(max.x - width, y, min.z + width)
            };
            for (int i = 0; i < corners.Length; i++)
                corners[i] = line.transform.InverseTransformPoint(corners[i]);

            Mesh mesh = line.GetComponent<MeshFilter>().sharedMesh;
            mesh.Clear();
            mesh.vertices = corners;
            mesh.SetTriangles(OutlineTriangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }
    }
}
