using System.Collections.Generic;
using UnityEngine;

namespace FactoryZones
{
    /// <summary>
    /// The loading bay in 3D: the truck leaves and reverses back in, a copy of the forklift carries
    /// pallets through the doorway to the dock, and the lanes show as many pallets as are waiting.
    /// </summary>
    internal sealed class DispatchModel : IZoneModel
    {
        public const string ForkliftName = "Dock_Forklift";

        private const float TruckSpeed = 6f;
        private const float ForkliftSpeed = 3.5f;
        // How far the truck drives out towards the road before it is out of sight.
        private const float TruckTravel = 22f;
        private const float ForkReach = 1.7f;
        // The forklift's route: from the lanes, through the doorway, then turning up to the dock.
        private const float LaneX = -20.8f;
        private const float TurnX = -23.8f;
        private const float DoorZ = 2.6f;
        private const float DockZ = 4.9f;
        private const float TurnLength = 1.5f;

        private readonly Transform truck;
        private readonly Vector3 truckHome;
        private readonly Transform forklift;
        private readonly Quaternion forkliftHeading;
        private readonly Transform cargo;
        private readonly List<Renderer> lanes = new List<Renderer>();
        private readonly List<Material> materials = new List<Material>();
        private Renderer[] truckParts;
        private float away;
        private float travelled;
        private bool placed;
        private bool visible;

        public DispatchModel(Transform factory)
        {
            for (int i = 1; i <= 18; i++)
            {
                Transform pallet = factory.Find($"Dispatch_Pallet_{i:00}");
                if (pallet != null && pallet.TryGetComponent(out Renderer renderer)) lanes.Add(renderer);
            }

            truck = factory.Find("Box_Truck");
            if (truck != null)
            {
                truckHome = truck.position;
                truckParts = truck.GetComponentsInChildren<Renderer>();
            }

            Transform original = factory.Find("Forklift_01");
            if (original == null) return;
            forkliftHeading = original.rotation;
            forklift = Object.Instantiate(original.gameObject, factory).transform;
            forklift.name = ForkliftName;
            forklift.GetComponent<Renderer>().enabled = false;
            Place(0f);

            Material source = forklift.GetComponent<Renderer>().sharedMaterial;
            cargo = new GameObject(ForkliftName + "-cargo").transform;
            cargo.SetParent(factory, true);
            Box(new Vector3(0f, 0f, 0f), new Vector3(1.1f, 0.14f, 1f), source, new Color(0.6f, 0.45f, 0.28f));
            Box(new Vector3(0f, 0.45f, 0f), new Vector3(0.95f, 0.75f, 0.85f), source, new Color(0.8f, 0.6f, 0.36f));
            cargo.gameObject.SetActive(false);
        }

        private void Box(Vector3 position, Vector3 size, Material source, Color color)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(box.GetComponent<Collider>());
            box.transform.SetParent(cargo, false);
            box.transform.localPosition = position;
            box.transform.localScale = size;
            var material = new Material(source) { color = color };
            materials.Add(material);
            box.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        private static float RouteLength => LaneX - TurnX + TurnLength + DockZ - DoorZ;

        // Puts the forklift a given distance along its route. Forks lead towards the dock.
        private void Place(float distance)
        {
            float across = LaneX - TurnX;
            var position = new Vector3(TurnX, forklift.position.y, DoorZ);
            // Heading 90 degrees from the modelled one faces the doorway, 180 faces the dock.
            float yaw = 90f;
            if (distance < across) position.x = LaneX - distance;
            else if (distance < across + TurnLength) yaw = Mathf.Lerp(90f, 180f, (distance - across) / TurnLength);
            else
            {
                yaw = 180f;
                position.z = DoorZ + distance - across - TurnLength;
            }

            forklift.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f) * forkliftHeading);
        }

        public void Show(IZoneDataSource data, float seconds)
        {
            if (!(data is DispatchDataSource dispatch) || !dispatch.TryGetSection(out DispatchSection section))
                return;
            bool frozen = data.Link == LinkState.NoSignal;

            for (int i = 0; i < lanes.Count; i++) lanes[i].enabled = i < section.waiting;

            string state = section.truck.state;
            float target = state == "DOCKED" || state == "ARRIVING" ? 0f : TruckTravel;
            // The first reading places things where they are instead of driving there.
            if (!placed) away = target;
            else if (!frozen) away = Mathf.MoveTowards(away, target, TruckSpeed * seconds);
            placed = true;
            if (truck != null)
            {
                truck.position = truckHome + Vector3.forward * away;
                foreach (Renderer part in truckParts) part.enabled = away < TruckTravel - 0.01f;
            }

            if (forklift == null) return;
            ForkliftSample sample = section.forklift;
            bool toDock = sample.phase == "TO_DOCK" || sample.phase == "AT_DOCK";
            if (!frozen && sample.state != "STOPPED")
                travelled = Mathf.MoveTowards(travelled, toDock ? RouteLength : 0f, ForkliftSpeed * seconds);
            Place(travelled);
            cargo.gameObject.SetActive(visible && sample.loaded);
            // Forks point along the modelled heading, turned by the same amount as the forklift.
            Vector3 ahead = forklift.rotation * Quaternion.Inverse(forkliftHeading) * Vector3.back;
            cargo.SetPositionAndRotation(
                new Vector3(forklift.position.x, sample.phase == "AT_DOCK" ? 1.15f : 0.3f, forklift.position.z)
                + ahead * ForkReach, Quaternion.LookRotation(ahead));
        }

        public void SetVisible(bool show)
        {
            visible = show;
            if (forklift != null) forklift.GetComponent<Renderer>().enabled = show;
        }

        public void Destroy()
        {
            if (truck != null)
            {
                truck.position = truckHome;
                foreach (Renderer part in truckParts)
                    if (part != null) part.enabled = true;
            }

            foreach (Renderer pallet in lanes)
                if (pallet != null) pallet.enabled = true;
            if (forklift != null) Object.Destroy(forklift.gameObject);
            if (cargo != null) Object.Destroy(cargo.gameObject);
            foreach (Material material in materials) Object.Destroy(material);
        }
    }
}
