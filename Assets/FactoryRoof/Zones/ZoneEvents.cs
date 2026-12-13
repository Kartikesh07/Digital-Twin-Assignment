using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace FactoryZones
{
    /// <summary>Events the hosting web interface listens to.</summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class ZoneEvents
    {
        /// <summary>ON_CameraFeed_CLICK: raised with the zone id and camera id when a camera is opened.</summary>
        public static event Action<string, string> CameraFeedClicked;

        /// <summary>ON_CameraFeed_CLOSE: raised when the camera view is left.</summary>
        public static event Action CameraFeedClosed;

        [Serializable]
        private struct Feed
        {
            public string zoneId;
            public string zoneName;
            public string cameraId;
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern void CameraFeedSend(string name, string json);
#else
        // Outside a web build there is no page to tell, so the message is only logged.
        private static void CameraFeedSend(string name, string json) => Debug.Log($"{name} {json}");
#endif

        internal static void RaiseCameraFeedClick(string zoneId, string zoneName, string cameraId)
        {
            var feed = new Feed { zoneId = zoneId, zoneName = zoneName, cameraId = cameraId };
            CameraFeedSend("ON_CameraFeed_CLICK", JsonUtility.ToJson(feed));
            CameraFeedClicked?.Invoke(zoneId, cameraId);
        }

        internal static void RaiseCameraFeedClose()
        {
            CameraFeedSend("ON_CameraFeed_CLOSE", "{}");
            CameraFeedClosed?.Invoke();
        }
    }
}
