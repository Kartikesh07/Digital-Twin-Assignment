using System.Collections.Generic;
using UnityEngine;

namespace FactoryZones
{
    /// <summary>A small glow over every desk in use, so occupancy can be seen in the model.</summary>
    internal sealed class OfficeModel : IZoneModel
    {
        private readonly List<GameObject> glows = new List<GameObject>();
        private readonly Material material;
        private bool visible;

        public OfficeModel(Transform factory)
        {
            for (int i = 1; i <= 10; i++)
            {
                Transform desk = factory.Find($"Desk_{i:00}");
                if (desk == null || !desk.TryGetComponent(out Renderer renderer)) continue;
                if (material == null)
                {
                    material = new Material(renderer.sharedMaterial) { color = ZoneTheme.Teal };
                    material.EnableKeyword("_EMISSION");
                    material.SetColor("_EmissionColor", ZoneTheme.Teal * 0.8f);
                }

                GameObject glow = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Object.Destroy(glow.GetComponent<Collider>());
                glow.name = desk.name + "-in-use";
                glow.transform.SetParent(factory, true);
                Bounds bounds = renderer.bounds;
                glow.transform.position = new Vector3(bounds.center.x, bounds.max.y + 0.3f, bounds.center.z);
                glow.transform.localScale = new Vector3(0.6f, 0.04f, 0.6f);
                glow.GetComponent<MeshRenderer>().sharedMaterial = material;
                glow.SetActive(false);
                glows.Add(glow);
            }
        }

        public void Show(IZoneDataSource data, float seconds)
        {
            if (!(data is OfficeDataSource office) || !office.TryGetSection(out OfficeSection section)) return;
            for (int i = 0; i < glows.Count && i < section.desks.Length; i++)
                glows[i].SetActive(visible && section.desks[i] > 0 && data.Link != LinkState.NoSignal);
        }

        public void SetVisible(bool show) => visible = show;

        public void Destroy()
        {
            foreach (GameObject glow in glows)
                if (glow != null) Object.Destroy(glow);
            if (material != null) Object.Destroy(material);
        }
    }
}
