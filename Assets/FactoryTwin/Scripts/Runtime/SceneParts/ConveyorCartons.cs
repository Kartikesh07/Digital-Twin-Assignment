using System.Collections.Generic;
using UnityEngine;

namespace FactoryZones
{
    /// <summary>
    /// Cartons travelling along a conveyor in the model. They stand still when the line does.
    /// The cartons modelled into the conveyor are hidden while these replace them.
    /// </summary>
    internal sealed class ConveyorCartons
    {
        private const string CartonMaterial = "Cardboard";
        private const float Size = 0.5f;
        private const float Spacing = 1.3f;
        private const float MetresPerSecond = 0.9f;

        private readonly GameObject root;
        private readonly Renderer conveyor;
        private readonly Material[] originalMaterials;
        private readonly Transform[] boxes;
        private readonly Vector3 start;
        private readonly Vector3 direction;
        private readonly float length;
        private float travelled;

        public ConveyorCartons(Transform parent, Renderer conveyor)
        {
            this.conveyor = conveyor;
            originalMaterials = conveyor.sharedMaterials;
            Bounds bounds = conveyor.bounds;

            // The carton parts come last in the mesh, so leaving their materials off stops them drawing.
            var kept = new List<Material>();
            var cardboard = new List<Material>();
            float belt = bounds.max.y;
            Mesh mesh = conveyor.GetComponent<MeshFilter>().sharedMesh;
            for (int i = 0; i < originalMaterials.Length; i++)
            {
                Material material = originalMaterials[i];
                if (material != null && material.name.StartsWith(CartonMaterial))
                {
                    cardboard.Add(material);
                    // Where the modelled cartons rest is the height of the rollers.
                    Bounds part = mesh.GetSubMesh(i).bounds;
                    float bottom = Mathf.Min(conveyor.transform.TransformPoint(part.min).y,
                        conveyor.transform.TransformPoint(part.max).y);
                    belt = Mathf.Min(belt, bottom);
                }
                else if (cardboard.Count == 0) kept.Add(material);
            }

            if (cardboard.Count > 0 && kept.Count + cardboard.Count == originalMaterials.Length)
                conveyor.sharedMaterials = kept.ToArray();

            // Cartons run along the longer side, towards the end nearer the wrappers (lower X).
            bool alongX = bounds.size.x >= bounds.size.z;
            direction = alongX ? Vector3.left : Vector3.back;
            length = (alongX ? bounds.size.x : bounds.size.z) - Size;
            var top = new Vector3(bounds.center.x, belt + Size * 0.4f, bounds.center.z);
            start = top - direction * (length * 0.5f);

            root = new GameObject(conveyor.name + "-cartons");
            root.transform.SetParent(parent, true);
            boxes = new Transform[Mathf.Max(1, Mathf.FloorToInt(length / Spacing))];
            for (int i = 0; i < boxes.Length; i++)
            {
                GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                // A collider would get in the way of clicking the conveyor.
                Object.Destroy(box.GetComponent<Collider>());
                box.transform.SetParent(root.transform, false);
                box.transform.localScale = new Vector3(Size, Size * 0.8f, Size);
                box.GetComponent<MeshRenderer>().sharedMaterial =
                    cardboard.Count > 0 ? cardboard[i % cardboard.Count] : originalMaterials[0];
                boxes[i] = box.transform;
            }

            Move(0f);
        }

        public void Move(float seconds)
        {
            travelled += seconds * MetresPerSecond;
            for (int i = 0; i < boxes.Length; i++)
            {
                float along = Mathf.Repeat(travelled + i * length / boxes.Length, length);
                boxes[i].position = start + direction * along;
            }
        }

        public void SetVisible(bool visible) => root.SetActive(visible);

        public void Destroy()
        {
            if (conveyor != null) conveyor.sharedMaterials = originalMaterials;
            if (root != null) Object.Destroy(root);
        }
    }
}
