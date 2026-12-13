using UnityEngine;
using UnityEngine.Rendering;

namespace FactoryZones
{
    /// <summary>
    /// A CCTV camera standing in the model on its pole. Under the pointer it is picked out, and the patch
    /// of floor it can see is drawn.
    /// </summary>
    internal sealed class CctvCamera
    {
        private const float PickSize = 1.7f;
        private const float Reach = 26f;

        public readonly ZoneCameraAngle Angle;

        private readonly GameObject root;
        private readonly Transform head;
        private readonly Material body;
        private readonly Material trim;
        private readonly Material post;
        private readonly Material lamp;
        private readonly MeshRenderer footprint;
        private bool pointed;
        private float size = -1f;

        public CctvCamera(Transform parent, ZoneCameraAngle angle, Material source, float floor)
        {
            Angle = angle;
            root = new GameObject("CCTV " + angle.Id);
            root.transform.position = angle.Position;

            body = new Material(source) { color = new Color(0.9f, 0.92f, 0.95f) };
            trim = new Material(source) { color = new Color(0.14f, 0.16f, 0.2f) };
            post = new Material(source) { color = new Color(0.55f, 0.59f, 0.65f) };
            lamp = new Material(source) { color = new Color(0.95f, 0.25f, 0.22f) };
            lamp.EnableKeyword("_EMISSION");
            lamp.SetColor("_EmissionColor", lamp.color);

            float height = angle.Position.y - floor;
            Part(root.transform, PrimitiveType.Cylinder, new Vector3(0f, -height * 0.5f - 0.2f, 0f),
                new Vector3(0.07f, height * 0.5f - 0.2f, 0.07f), post);

            head = new GameObject("Head").transform;
            head.SetParent(root.transform, false);
            head.rotation = Quaternion.Euler(angle.Pitch, angle.Yaw, 0f);
            Part(head, PrimitiveType.Cube, Vector3.zero, new Vector3(0.46f, 0.4f, 0.82f), body);
            Part(head, PrimitiveType.Cube, new Vector3(0f, 0.23f, 0.08f), new Vector3(0.56f, 0.07f, 1f), body);
            Transform lens = Part(head, PrimitiveType.Cylinder, new Vector3(0f, -0.01f, 0.45f),
                new Vector3(0.28f, 0.06f, 0.28f), trim);
            lens.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Part(head, PrimitiveType.Sphere, new Vector3(0.14f, 0.1f, 0.43f), Vector3.one * 0.09f, lamp);
            root.transform.SetParent(parent, true);

            footprint = Footprint(parent, source, floor + 0.06f);
            Grow(0f);
        }

        public Pose Pose(float sweep) =>
            new Pose(Angle.Position, Quaternion.Euler(Angle.Pitch, Angle.Yaw + sweep, 0f));

        /// <summary>Raises the camera into place, from nothing at 0 to full size at 1.</summary>
        public void Grow(float amount)
        {
            if (Mathf.Approximately(amount, size)) return;
            size = amount;
            root.SetActive(amount > 0f);
            head.localScale = Vector3.one * (amount * (pointed ? 1.35f : 1f));
            if (amount <= 0f) Pointed = false;
        }

        public bool Pointed
        {
            set
            {
                if (pointed == value) return;
                pointed = value;
                footprint.enabled = value;
                head.localScale = Vector3.one * (Mathf.Max(0f, size) * (value ? 1.35f : 1f));
                body.color = value ? ZoneTheme.Blue : new Color(0.9f, 0.92f, 0.95f);
            }
        }

        /// <summary>Hidden while the view is from this very spot.</summary>
        public bool Hidden
        {
            set
            {
                foreach (Renderer part in root.GetComponentsInChildren<Renderer>(true)) part.enabled = !value;
            }
        }

        public bool Hit(Ray ray, out float distance)
        {
            distance = float.PositiveInfinity;
            return size > 0.9f && new Bounds(Angle.Position, Vector3.one * PickSize).IntersectRay(ray, out distance);
        }

        public void Destroy()
        {
            Object.Destroy(body);
            Object.Destroy(trim);
            Object.Destroy(post);
            Object.Destroy(lamp);
            if (footprint != null)
            {
                Object.Destroy(footprint.GetComponent<MeshFilter>().sharedMesh);
                Object.Destroy(footprint.sharedMaterial);
                Object.Destroy(footprint.gameObject);
            }

            if (root != null) Object.Destroy(root);
        }

        private static Transform Part(Transform parent, PrimitiveType shape, Vector3 position, Vector3 scale,
            Material material)
        {
            GameObject part = GameObject.CreatePrimitive(shape);
            // A collider would get in the way of clicking the machines behind.
            Object.Destroy(part.GetComponent<Collider>());
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.GetComponent<MeshRenderer>().sharedMaterial = material;
            return part.transform;
        }

        // The outline of where the four corners of the picture meet the floor, kept inside the building.
        private MeshRenderer Footprint(Transform parent, Material source, float y)
        {
            Quaternion look = Quaternion.Euler(Angle.Pitch, Angle.Yaw, 0f);
            float tall = Mathf.Tan(Angle.FieldOfView * 0.5f * Mathf.Deg2Rad);
            float wide = tall * 16f / 9f;
            var corners = new Vector3[4];
            Vector2[] picture = { new Vector2(-1f, 1f), new Vector2(1f, 1f), new Vector2(1f, -1f), new Vector2(-1f, -1f) };
            for (int i = 0; i < corners.Length; i++)
            {
                Vector3 way = look * new Vector3(picture[i].x * wide, picture[i].y * tall, 1f).normalized;
                float distance = way.y < -0.01f ? (y - Angle.Position.y) / way.y : Reach;
                Vector3 point = Angle.Position + way * Mathf.Min(distance, Reach);
                corners[i] = new Vector3(Mathf.Clamp(point.x, -28f, 28f), y, Mathf.Clamp(point.z, -18f, 19.5f));
            }

            const float Width = 0.14f;
            var vertices = new Vector3[16];
            var triangles = new int[24];
            var line = new GameObject("CCTV " + Angle.Id + " view", typeof(MeshFilter), typeof(MeshRenderer));
            line.transform.SetParent(parent, false);
            for (int i = 0; i < 4; i++)
            {
                Vector3 from = corners[i];
                Vector3 to = corners[(i + 1) % 4];
                Vector3 side = Vector3.Cross(Vector3.up, (to - from).normalized) * (Width * 0.5f);
                Vector3[] quad = { from + side, to + side, to - side, from - side };
                for (int k = 0; k < 4; k++) vertices[i * 4 + k] = line.transform.InverseTransformPoint(quad[k]);
                int[] order = { 0, 1, 2, 0, 2, 3 };
                for (int k = 0; k < order.Length; k++) triangles[i * 6 + k] = i * 4 + order[k];
            }

            var mesh = new Mesh { vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            line.GetComponent<MeshFilter>().sharedMesh = mesh;
            var material = new Material(source) { color = ZoneTheme.Blue };
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", ZoneTheme.Blue);
            var renderer = line.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
            return renderer;
        }
    }
}
