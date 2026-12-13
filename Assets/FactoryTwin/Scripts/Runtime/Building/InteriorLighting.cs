using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FactoryZones
{
    /// <summary>
    /// The building's lighting. With the roof lifted the daylight is turned down and ceiling lamps
    /// light the floor; the switch turns those lamps off. With the roof on, the scene is as authored.
    /// </summary>
    internal sealed class InteriorLighting
    {
        private const float LampHeight = 8.5f;
        private const float LampIntensity = 14f;

        private readonly List<Light> lamps = new List<Light>();
        private readonly GameObject root;
        private readonly Light sun;
        private readonly float sunIntensity;
        private readonly AmbientMode ambientMode;
        private readonly Color ambient;
        private float power;

        public bool On { get; set; } = true;

        public InteriorLighting(Transform parent)
        {
            sun = RenderSettings.sun;
            if (sun == null)
                foreach (Light light in Object.FindObjectsByType<Light>())
                    if (light.type == LightType.Directional) sun = light;
            if (sun != null) sunIntensity = sun.intensity;
            ambientMode = RenderSettings.ambientMode;
            ambient = RenderSettings.ambientLight;

            root = new GameObject("InteriorLights");
            root.transform.SetParent(parent, true);
            foreach (float x in new[] { -21f, -7f, 7f, 21f })
            foreach (float z in new[] { -11f, 0f, 11f })
            {
                var lamp = new GameObject("CeilingLamp").AddComponent<Light>();
                lamp.transform.SetParent(root.transform, false);
                lamp.transform.position = new Vector3(x, LampHeight, z);
                lamp.type = LightType.Point;
                lamp.range = 18f;
                lamp.color = new Color(1f, 0.9f, 0.74f);
                lamp.intensity = 0f;
                lamp.shadows = LightShadows.None;
                lamp.enabled = false;
                lamps.Add(lamp);
            }
        }

        /// <param name="openness">How far the roof is lifted, 0 to 1.</param>
        public void Update(float openness, float seconds)
        {
            power = Mathf.MoveTowards(power, On ? 1f : 0f, seconds * 2.5f);
            float lit = power * openness;
            foreach (Light lamp in lamps)
            {
                lamp.enabled = lit > 0.001f;
                lamp.intensity = LampIntensity * lit;
            }

            // Inside, daylight drops so the lamps (or their absence) can be seen.
            if (sun != null) sun.intensity = sunIntensity * Mathf.Lerp(1f, Mathf.Lerp(0.22f, 0.45f, power), openness);
            if (openness > 0f)
            {
                RenderSettings.ambientMode = AmbientMode.Flat;
                Color inside = ambient * Mathf.Lerp(0.45f, 0.8f, power);
                RenderSettings.ambientLight = Color.Lerp(ambient, inside, openness);
            }
            else
            {
                RenderSettings.ambientMode = ambientMode;
                RenderSettings.ambientLight = ambient;
            }
        }

        public void Destroy()
        {
            if (sun != null) sun.intensity = sunIntensity;
            RenderSettings.ambientMode = ambientMode;
            RenderSettings.ambientLight = ambient;
            if (root != null) Object.Destroy(root);
        }
    }
}
