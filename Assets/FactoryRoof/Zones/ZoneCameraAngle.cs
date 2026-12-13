using UnityEngine;

namespace FactoryZones
{
    /// <summary>A CCTV point: where the camera is mounted, which way it looks and how wide it sees.</summary>
    internal sealed class ZoneCameraAngle
    {
        public readonly string Id;
        public readonly Vector3 Position;
        /// <summary>Degrees below level.</summary>
        public readonly float Pitch;
        /// <summary>Degrees clockwise from +Z, seen from above.</summary>
        public readonly float Yaw;
        public readonly float FieldOfView;

        public ZoneCameraAngle(string id, float x, float y, float z, float pitch, float yaw, float fieldOfView)
        {
            Id = id;
            Position = new Vector3(x, y, z);
            Pitch = pitch;
            Yaw = yaw;
            FieldOfView = fieldOfView;
        }
    }
}
