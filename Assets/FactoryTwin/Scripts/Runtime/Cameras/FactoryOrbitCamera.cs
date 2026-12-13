using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Camera))]
public sealed class FactoryOrbitCamera : MonoBehaviour
{
    private const float DegreesPerPixel = 0.25f;
    private const float MinElevation = 25f;
    private const float MaxElevation = 75f;
    private const float MinOrbitDistance = 20f;
    private const float MaxOrbitDistance = 116f;
    private const float ZoomPerScrollStep = 0.88f;
    // How long the view takes to catch up with the mouse.
    private const float Glide = 0.11f;

    [SerializeField] private Vector3 orbitCenter;

    private float orbitRadius;
    private float azimuth;
    private float elevation;
    private float shownRadius;
    private float shownAzimuth;
    private float shownElevation;
    private float radiusSpeed;
    private float azimuthSpeed;
    private float elevationSpeed;

    public bool RotatedThisFrame { get; private set; }

    private void Awake() => Sync();

    /// <summary>Takes the orbit from wherever the camera is now, after something else has moved it.</summary>
    public void Sync()
    {
        Vector3 offset = transform.position - orbitCenter;
        orbitRadius = offset.magnitude;
        azimuth = Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg;
        float horizontalDistance = new Vector2(offset.x, offset.z).magnitude;
        elevation = Mathf.Atan2(offset.y, horizontalDistance) * Mathf.Rad2Deg;
        shownRadius = orbitRadius;
        shownAzimuth = azimuth;
        shownElevation = elevation;
        radiusSpeed = azimuthSpeed = elevationSpeed = 0f;
    }

    /// <summary>The view from the present heading, at least this high up and this much further out.</summary>
    public Pose PoseWith(float leastElevation, float radiusScale)
    {
        float radius = Mathf.Clamp(orbitRadius * radiusScale, MinOrbitDistance, MaxOrbitDistance);
        float up = Mathf.Clamp(Mathf.Max(elevation, leastElevation), MinElevation, MaxElevation);
        Vector3 offset = Quaternion.Euler(-up, azimuth, 0f) * Vector3.forward * radius;
        return new Pose(orbitCenter + offset, Quaternion.LookRotation(-offset));
    }

    private void Update()
    {
        RotatedThisFrame = false;
        Mouse mouse = Mouse.current;
        if (mouse != null)
        {
            Vector2 drag = mouse.delta.ReadValue();
            RotatedThisFrame = mouse.rightButton.isPressed && !mouse.rightButton.wasPressedThisFrame &&
                               drag != Vector2.zero;
            if (RotatedThisFrame)
            {
                azimuth = Mathf.Repeat(azimuth + drag.x * DegreesPerPixel, 360f);
                elevation = Mathf.Clamp(elevation - drag.y * DegreesPerPixel, MinElevation, MaxElevation);
            }

            float scroll = mouse.scroll.ReadValue().y;
            if (scroll != 0f)
            {
                float zoomDistance = orbitRadius * Mathf.Pow(ZoomPerScrollStep, scroll);
                orbitRadius = Mathf.Clamp(zoomDistance, MinOrbitDistance, MaxOrbitDistance);
            }
        }

        if (Mathf.Abs(Mathf.DeltaAngle(shownAzimuth, azimuth)) < 0.01f && Mathf.Abs(shownElevation - elevation) < 0.01f &&
            Mathf.Abs(shownRadius - orbitRadius) < 0.01f)
            return;

        float seconds = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        shownAzimuth = Mathf.SmoothDampAngle(shownAzimuth, azimuth, ref azimuthSpeed, Glide, Mathf.Infinity, seconds);
        shownElevation = Mathf.SmoothDamp(shownElevation, elevation, ref elevationSpeed, Glide, Mathf.Infinity, seconds);
        shownRadius = Mathf.SmoothDamp(shownRadius, orbitRadius, ref radiusSpeed, Glide, Mathf.Infinity, seconds);
        Vector3 offset = Quaternion.Euler(-shownElevation, shownAzimuth, 0f) * Vector3.forward * shownRadius;
        transform.SetPositionAndRotation(orbitCenter + offset, Quaternion.LookRotation(-offset));
    }
}
