using System.Collections.Generic;
using UnityEngine;

namespace FactoryZones
{
    /// <summary>
    /// The warehouse in 3D: each forklift drives straight up and down its own aisle, and as many
    /// staging pallets are visible as are waiting to be put away. Everything is restored afterwards.
    /// </summary>
    internal sealed class WarehouseModel : IZoneModel
    {
        private const float MetresPerSecond = 6f;
        // Positions along the aisle, which runs along Z. The forks point towards staging, at low Z.
        private const float StagingZ = -9.8f;
        private const float ChargerZ = 5.5f;
        private const float FirstSectionZ = 4.7f;
        private const float SectionLength = 2.7f;
        private const float ForkReach = 1.7f;

        private sealed class Truck
        {
            public Transform Body;
            public Vector3 OriginalPosition;
            public Quaternion OriginalRotation;
            public Transform Cargo;
            public float AisleX;
            public float Lift;
        }

        private readonly List<Truck> trucks = new List<Truck>();
        private readonly List<Renderer> staging = new List<Renderer>();
        private readonly List<GameObject> chargers = new List<GameObject>();
        private readonly List<Material> materials = new List<Material>();

        public WarehouseModel(Transform factory)
        {
            for (int i = 1; i <= 15; i++)
            {
                Transform pallet = factory.Find($"Staging_Pallet_{i:00}");
                if (pallet != null && pallet.TryGetComponent(out Renderer renderer)) staging.Add(renderer);
            }

            // Forklift 1 works between rows A and B, forklift 2 between rows B and C.
            AddTruck(factory, "Forklift_01", "Rack_A2_01", "Rack_B1_01");
            AddTruck(factory, "Forklift_02", "Rack_B2_01", "Rack_C1_01");
        }

        private void AddTruck(Transform factory, string name, string eastRack, string westRack)
        {
            Transform body = factory.Find(name);
            Transform east = factory.Find(eastRack);
            Transform west = factory.Find(westRack);
            if (body == null || east == null || west == null) return;

            var truck = new Truck
            {
                Body = body,
                OriginalPosition = body.position,
                OriginalRotation = body.rotation,
                AisleX = (east.GetComponent<Renderer>().bounds.min.x + west.GetComponent<Renderer>().bounds.max.x) * 0.5f
            };
            // The first forklift is modelled facing staging; the other takes the same heading.
            if (trucks.Count > 0) body.rotation = trucks[0].Body.rotation;
            body.position = new Vector3(truck.AisleX, body.position.y, ChargerZ);

            Material source = body.GetComponent<Renderer>().sharedMaterial;
            truck.Cargo = new GameObject(name + "-cargo").transform;
            truck.Cargo.SetParent(factory, true);
            Box(truck.Cargo, Vector3.zero, new Vector3(1.1f, 0.14f, 1f), source, new Color(0.6f, 0.45f, 0.28f));
            Box(truck.Cargo, new Vector3(0f, 0.45f, 0f), new Vector3(0.95f, 0.75f, 0.85f), source,
                new Color(0.8f, 0.6f, 0.36f));
            truck.Cargo.gameObject.SetActive(false);

            var charger = new GameObject(name + "-charger").transform;
            charger.SetParent(factory, true);
            charger.position = new Vector3(truck.AisleX, 0f, ChargerZ + 2.3f);
            Box(charger, new Vector3(0f, 0.55f, 0f), new Vector3(0.7f, 1.1f, 0.3f), source,
                new Color(0.25f, 0.75f, 0.45f));
            charger.gameObject.SetActive(false);
            chargers.Add(charger.gameObject);

            trucks.Add(truck);
        }

        private void Box(Transform parent, Vector3 position, Vector3 size, Material source, Color color)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            // A collider would get in the way of clicking the forklift.
            Object.Destroy(box.GetComponent<Collider>());
            box.transform.SetParent(parent, false);
            box.transform.localPosition = position;
            box.transform.localScale = size;
            var material = new Material(source) { color = color };
            materials.Add(material);
            box.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        public void Show(IZoneDataSource data, float seconds)
        {
            if (!(data is WarehouseDataSource warehouse) || !warehouse.TryGetSection(out WarehouseSection section))
                return;

            for (int i = 0; i < staging.Count; i++) staging[i].enabled = i < section.staging;

            for (int i = 0; i < trucks.Count && i < section.forklifts.Length; i++)
            {
                Truck truck = trucks[i];
                ForkliftSample sample = section.forklifts[i];
                float z = truck.Body.position.z;
                // A stopped forklift, or one with no signal, stays where it is.
                if (sample.state != "STOPPED" && data.Link != LinkState.NoSignal)
                    z = Mathf.MoveTowards(z, Target(sample), MetresPerSecond * seconds);
                truck.Body.position = new Vector3(truck.AisleX, truck.Body.position.y, z);

                truck.Lift = Mathf.MoveTowards(truck.Lift, sample.phase == "AT_RACK" ? 1.5f : 0.3f, 2f * seconds);
                truck.Cargo.gameObject.SetActive(sample.loaded);
                truck.Cargo.position = new Vector3(truck.AisleX, truck.Lift, z - ForkReach);
            }
        }

        private static float Target(ForkliftSample sample)
        {
            if (sample.phase == "CHARGER") return ChargerZ;
            if (sample.phase == "TO_RACK" || sample.phase == "AT_RACK")
                return Mathf.Max(StagingZ, FirstSectionZ - sample.section * SectionLength);
            return StagingZ;
        }

        public void SetVisible(bool visible)
        {
            foreach (GameObject charger in chargers) charger.SetActive(visible);
        }

        public void Destroy()
        {
            foreach (Truck truck in trucks)
            {
                if (truck.Body != null)
                    truck.Body.SetPositionAndRotation(truck.OriginalPosition, truck.OriginalRotation);
                if (truck.Cargo != null) Object.Destroy(truck.Cargo.gameObject);
            }

            foreach (Renderer pallet in staging)
                if (pallet != null) pallet.enabled = true;
            foreach (GameObject charger in chargers)
                if (charger != null) Object.Destroy(charger);
            foreach (Material material in materials) Object.Destroy(material);
        }
    }
}
