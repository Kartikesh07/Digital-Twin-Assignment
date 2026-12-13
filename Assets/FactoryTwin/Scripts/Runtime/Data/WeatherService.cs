using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

namespace FactoryZones
{
    /// <summary>Current weather at the factory in Pune, from the free Open-Meteo API.</summary>
    internal sealed class WeatherService : MonoBehaviour
    {
        public const string Place = "Pune";
        private const string Url = "https://api.open-meteo.com/v1/forecast?latitude=18.52&longitude=73.86"
            + "&current=temperature_2m,relative_humidity_2m,weather_code,wind_speed_10m,is_day"
            + "&timezone=Asia%2FKolkata";
        private const float RefreshSeconds = 600f;
        private const float RetrySeconds = 30f;
        // Older than this and it is no longer shown as the current weather.
        private const float StaleSeconds = 1800f;

#pragma warning disable 0649 // Filled in by JsonUtility.
        [Serializable]
        private sealed class Response
        {
            public Current current;
        }

        [Serializable]
        internal sealed class Current
        {
            public string time;
            public float temperature_2m;
            public float relative_humidity_2m;
            public int weather_code;
            public float wind_speed_10m;
            public int is_day;
        }
#pragma warning restore 0649

        private Current latest;
        private float receivedAt;

        /// <summary>The latest reading, or null when there is none recent enough.</summary>
        public Current Now =>
            latest != null && Time.realtimeSinceStartup - receivedAt < StaleSeconds ? latest : null;

        /// <summary>True once a request has failed and no recent reading is available.</summary>
        public bool Failed { get; private set; }

        /// <summary>Raised when the reading or the failure state changes.</summary>
        public event Action Changed;

        private IEnumerator Start()
        {
            while (true)
            {
                bool ok = false;
                using (UnityWebRequest request = UnityWebRequest.Get(Url))
                {
                    request.timeout = 10;
                    yield return request.SendWebRequest();
                    if (request.result == UnityWebRequest.Result.Success)
                    {
                        Response response = JsonUtility.FromJson<Response>(request.downloadHandler.text);
                        if (!string.IsNullOrEmpty(response?.current?.time))
                        {
                            latest = response.current;
                            receivedAt = Time.realtimeSinceStartup;
                            ok = true;
                        }
                    }
                    else
                    {
                        Debug.LogWarning($"Weather request failed: {request.error}");
                    }
                }

                Failed = !ok && Now == null;
                Changed?.Invoke();
                yield return new WaitForSecondsRealtime(ok ? RefreshSeconds : RetrySeconds);
            }
        }

        /// <summary>Words and an icon for a WMO weather code.</summary>
        public static (string text, IconKind icon) Describe(int code, bool day)
        {
            IconKind clear = day ? IconKind.Sun : IconKind.Moon;
            if (code == 0) return ("Clear sky", clear);
            if (code <= 2) return ("Partly cloudy", clear);
            if (code == 3) return ("Overcast", IconKind.Cloud);
            if (code <= 48) return ("Fog", IconKind.Fog);
            if (code <= 57) return ("Drizzle", IconKind.Rain);
            if (code <= 67) return ("Rain", IconKind.Rain);
            if (code <= 77) return ("Snow", IconKind.Cloud);
            if (code <= 82) return ("Rain showers", IconKind.Rain);
            return code <= 86 ? ("Snow showers", IconKind.Cloud) : ("Thunderstorm", IconKind.Storm);
        }
    }
}
