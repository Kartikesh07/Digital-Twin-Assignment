using UnityEngine;

namespace FactoryZones
{
    /// <summary>
    /// A camera move that swings round what it is looking at, rather than sliding in a straight line:
    /// the point looked at, the heading, the tilt and the distance each ease from start to end, and on a long
    /// move the camera draws back a little on the way.
    /// </summary>
    internal sealed class CameraFlight
    {
        private struct View
        {
            public Vector3 Pivot;
            public float Yaw;
            public float Pitch;
            public float Distance;
        }

        private const float ShortSeconds = 0.9f;
        private const float LongSeconds = 1.7f;

        private View from;
        private View to;
        private Pose target;
        private float floor;
        private float elapsed;
        private float seconds;
        private float lift;

        public bool Flying { get; private set; }

        public void Begin(Pose start, Pose end, float floorHeight)
        {
            floor = floorHeight;
            target = end;
            from = Describe(start);
            to = Describe(end);
            float travel = Vector3.Distance(from.Pivot, to.Pivot) + Mathf.Abs(to.Distance - from.Distance)
                + Mathf.Abs(Mathf.DeltaAngle(from.Yaw, to.Yaw)) * 0.25f;
            seconds = Mathf.Lerp(ShortSeconds, LongSeconds, travel / 60f);
            lift = Mathf.Clamp(Vector3.Distance(from.Pivot, to.Pivot) / 120f, 0f, 0.22f);
            elapsed = 0f;
            Flying = true;
        }

        public void Stop() => Flying = false;

        /// <summary>Moves the camera on; true on the frame it arrives.</summary>
        public bool Update(float deltaSeconds, Transform camera)
        {
            if (!Flying) return false;
            elapsed += deltaSeconds;
            float t = Mathf.Clamp01(elapsed / seconds);
            if (t >= 1f)
            {
                Flying = false;
                camera.SetPositionAndRotation(target.position, target.rotation);
                return true;
            }

            float eased = t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;
            Quaternion rotation = Quaternion.Euler(Mathf.LerpAngle(from.Pitch, to.Pitch, eased),
                Mathf.LerpAngle(from.Yaw, to.Yaw, eased), 0f);
            // Distance changes by equal ratios, so closing in does not rush at the end.
            float distance = from.Distance * Mathf.Pow(to.Distance / from.Distance, eased)
                * (1f + lift * Mathf.Sin(Mathf.PI * eased));
            Vector3 pivot = Vector3.Lerp(from.Pivot, to.Pivot, eased);
            camera.SetPositionAndRotation(pivot - rotation * Vector3.forward * distance, rotation);
            return false;
        }

        // Where on the floor the pose is looking, and from how far.
        private View Describe(Pose pose)
        {
            Vector3 forward = pose.rotation * Vector3.forward;
            float distance = forward.y < -0.05f ? (pose.position.y - floor) / -forward.y : 40f;
            distance = Mathf.Clamp(distance, 1f, 300f);
            Vector3 angles = pose.rotation.eulerAngles;
            return new View
            {
                Pivot = pose.position + forward * distance,
                Yaw = angles.y,
                Pitch = angles.x,
                Distance = distance
            };
        }
    }
}
