using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Playables;
using UnityEngine.Timeline;

/// <summary>
/// Lifts the roof off with the RoofLift timeline when the building is clicked, and plays the same
/// timeline backwards to put it on again. The motion is eased, and the roof fades away as it leaves.
/// Pointing at the closed building raises the roof a little, to show that it opens.
/// </summary>
[RequireComponent(typeof(Animator))]
public sealed class OpenFactoryRoofOnClick : MonoBehaviour
{
    private enum State { Closed, Opening, Open, Closing }

    private const string TimelineResource = "Timelines/RoofLift";
    private const float OpenSeconds = 3.2f;
    private const float CloseSeconds = 2.6f;
    // Shares of the way: the roof starts to fade, is gone, and the interior starts to come alive.
    private const float FadeFrom = 0.3f;
    private const float FadeTo = 0.88f;
    private const float RevealAt = 0.45f;
    // How far into the timeline the roof is raised under the pointer.
    private const float HoverSeconds = 0.55f;

    [SerializeField] private Camera viewCamera;
    [SerializeField] private GameObject movableRoof;

    private PlayableDirector director;
    private RoofFader fader;
    private State state;
    private float progress;
    private float hover;
    private float duration;

    public bool IsClosed => state == State.Closed;

    /// <summary>True from partway through opening, when what is under the roof should show itself.</summary>
    public bool IsInteriorVisible => state == State.Open || state == State.Opening && progress >= RevealAt;

    /// <summary>True while the pointer is on the closed building.</summary>
    public bool Hovered { get; private set; }

    /// <summary>0 with the roof on, 1 once it is fully lifted.</summary>
    public float Openness => Ease(progress);

    private void Awake() => SetUpTimeline();

    private void SetUpTimeline()
    {
        var animator = GetComponent<Animator>();
        // The timeline drives the animator, so its old controller must not.
        animator.runtimeAnimatorController = null;

        var timeline = Resources.Load<TimelineAsset>(TimelineResource);
        if (timeline == null)
        {
            Debug.LogError("RoofLift timeline is missing. Use Tools > Factory > Create Roof Timeline.", this);
            return;
        }

        director = gameObject.AddComponent<PlayableDirector>();
        director.playOnAwake = false;
        director.timeUpdateMode = DirectorUpdateMode.Manual;
        director.extrapolationMode = DirectorWrapMode.Hold;
        director.playableAsset = timeline;
        foreach (PlayableBinding output in timeline.outputs)
            if (output.sourceObject is AnimationTrack)
                director.SetGenericBinding(output.sourceObject, animator);
        duration = (float)timeline.duration;
    }

    private void Start()
    {
        fader = new RoofFader(movableRoof.transform, transform.Find("LoadingBay_Roof"));
        FactoryZones.ZoneController.CreateFor(this, viewCamera);
    }

    private void OnDestroy() => fader?.Destroy();

    public void Open()
    {
        if (state == State.Open || state == State.Opening) return;
        movableRoof.SetActive(true);
        // Carries on from where the hover had raised it, so the roof does not drop first.
        if (state == State.Closed) progress = InverseEase(hover * HoverSeconds / Mathf.Max(0.01f, duration));
        state = State.Opening;
    }

    public void Close()
    {
        if (state == State.Closed || state == State.Closing) return;
        movableRoof.SetActive(true);
        state = State.Closing;
    }

    private void Update()
    {
        Hovered = false;
        Mouse mouse = Mouse.current;
        // A pointer on the interface is not on the building.
        if (state != State.Closed || mouse == null || mouse.rightButton.isPressed ||
            EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            return;

        Ray ray = viewCamera.ScreenPointToRay(mouse.position.ReadValue());
        Hovered = Physics.Raycast(ray, out RaycastHit hit) && hit.transform.IsChildOf(transform);
        if (Hovered && mouse.leftButton.wasPressedThisFrame) Open();
    }

    private void LateUpdate()
    {
        float seconds = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        if (state == State.Opening)
        {
            progress = Mathf.MoveTowards(progress, 1f, seconds / OpenSeconds);
            Evaluate(Openness * duration);
            if (progress < 1f) return;
            state = State.Open;
            hover = 0f;
            // Already invisible by now.
            movableRoof.SetActive(false);
        }
        else if (state == State.Closing)
        {
            progress = Mathf.MoveTowards(progress, 0f, seconds / CloseSeconds);
            Evaluate(Openness * duration);
            if (progress <= 0f) state = State.Closed;
        }
        else if (state == State.Closed)
        {
            float wanted = Hovered ? 1f : 0f;
            if (Mathf.Approximately(hover, wanted)) return;
            hover = Mathf.MoveTowards(hover, wanted, seconds * 4f);
            Evaluate(Ease(hover) * HoverSeconds);
        }
    }

    private void Evaluate(float time)
    {
        fader?.Show(1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(FadeFrom, FadeTo, progress)));
        if (director == null) return;
        director.time = time;
        director.Evaluate();
    }

    // Starts and ends gently.
    private static float Ease(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * t * (t * (t * 6f - 15f) + 10f);
    }

    private static float InverseEase(float value)
    {
        float low = 0f, high = 1f;
        for (int i = 0; i < 20; i++)
        {
            float middle = (low + high) * 0.5f;
            if (Ease(middle) < value) low = middle;
            else high = middle;
        }

        return low;
    }
}
