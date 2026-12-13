using UnityEngine;

namespace FactoryZones
{
    /// <summary>
    /// A signal light on top of a machine in the model: coloured by state, blinking on a fault,
    /// with a beacon that turns only while the machine runs.
    /// </summary>
    internal sealed class StackLight
    {
        private readonly GameObject root;
        private readonly Material lamp;
        private readonly Material pole;
        private readonly Transform beacon;
        private Color shown;
        private Vector3 fullScale;

        public StackLight(Transform parent, Renderer machine, float floorHeight)
        {
            Bounds bounds = machine.bounds;
            root = new GameObject(machine.name + "-stack-light");
            // A post standing on the floor at the machine's front corner.
            root.transform.position = new Vector3(bounds.max.x - 0.12f, floorHeight, bounds.max.z - 0.12f);
            float height = Mathf.Min(1.5f, bounds.max.y - floorHeight);
            root.transform.SetParent(parent, true);
            fullScale = root.transform.localScale;

            pole = new Material(machine.sharedMaterial) { color = new Color(0.62f, 0.66f, 0.72f) };
            lamp = new Material(machine.sharedMaterial);
            lamp.EnableKeyword("_EMISSION");
            Part(PrimitiveType.Cylinder, new Vector3(0f, height * 0.5f, 0f),
                new Vector3(0.09f, height * 0.5f, 0.09f), pole);
            Part(PrimitiveType.Cylinder, new Vector3(0f, height + 0.2f, 0f), new Vector3(0.34f, 0.2f, 0.34f), lamp);
            beacon = Part(PrimitiveType.Cube, new Vector3(0f, height + 0.46f, 0f),
                new Vector3(0.46f, 0.07f, 0.11f), lamp);
        }

        public void Show(UnitVisual visual, float time)
        {
            Color color = visual.Blinking && Mathf.Repeat(time, 0.8f) > 0.4f ? visual.Color * 0.25f : visual.Color;
            color.a = 1f;
            if (color != shown)
            {
                shown = color;
                lamp.color = color;
                lamp.SetColor("_EmissionColor", color * 0.35f);
            }

            beacon.gameObject.SetActive(visual.Running);
            if (visual.Running) beacon.localRotation = Quaternion.Euler(0f, time * 240f, 0f);
        }

        public void SetVisible(bool visible) => root.SetActive(visible);

        /// <summary>Raises the light from the floor, from 0 to its full height at 1.</summary>
        public void Grow(float amount) =>
            root.transform.localScale = new Vector3(fullScale.x, fullScale.y * amount, fullScale.z);

        public void Destroy()
        {
            Object.Destroy(lamp);
            Object.Destroy(pole);
            if (root != null) Object.Destroy(root);
        }

        private Transform Part(PrimitiveType shape, Vector3 position, Vector3 scale, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(shape);
            // A collider would get in the way of clicking the machine.
            Object.Destroy(part.GetComponent<Collider>());
            part.transform.SetParent(root.transform, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.GetComponent<MeshRenderer>().sharedMaterial = material;
            return part.transform;
        }
    }
}
