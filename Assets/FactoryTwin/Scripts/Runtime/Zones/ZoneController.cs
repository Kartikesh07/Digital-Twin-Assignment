using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace FactoryZones
{
    /// <summary>Drives every zone: floor labels, camera focus, unit picking, CCTV view and the card.</summary>
    [DisallowMultipleComponent]
    public sealed class ZoneController : MonoBehaviour
    {
        // How far a camera turns each way while watched, and how quickly.
        private const float SweepDegrees = 5f;
        private const float SweepRate = 0.3f;

        private readonly List<ZoneView> zones = new List<ZoneView>();
        private readonly List<RectTransform> zoneMarkers = new List<RectTransform>();
        private readonly List<ZoneMarker> zoneLabels = new List<ZoneMarker>();
        private readonly List<RaycastResult> hits = new List<RaycastResult>();
        private RectTransform[] unitMarkers;
        private ZoneMarker[] unitLabels;
        private OpenFactoryRoofOnClick roof;
        private Camera viewCamera;
        private FactoryOrbitCamera orbit;
        private Canvas canvas;
        private GraphicRaycaster raycaster;
        private GameObject eventSystem;
        private ZoneCard card;
        private ReplayBar replayBar;
        private TelemetryFeed feed;
        private RectTransform exteriorHint;
        private OverviewCard overview;
        private InteriorPanel interior;
        private WhatIfMode whatIf;
        private Heatmap heatmap;
        private UiMotion hintMotion;
        private UiMotion overviewMotion;
        private UiMotion overviewButtonMotion;
        private UiMotion interiorMotion;
        private UiMotion cardMotion;
        private UiMotion replayMotion;
        private readonly CameraFlight flight = new CameraFlight();
        private readonly List<CctvCamera> cameras = new List<CctvCamera>();
        private readonly List<ZoneView> cameraZones = new List<ZoneView>();
        private CctvOverlay cctvOverlay;
        private UiMotion cctvMotion;
        private ZoneMarker cameraLabel;
        private int activeCamera = -1;
        private bool cameraFromFactory;
        private float homeFieldOfView;
        private float fieldOfViewSpeed;
        private float watched;
        private InteriorLighting lighting;
        private WeatherService weather;
        private Pose homePose;
        private bool overviewOpen = true;
        private float viewShift;
        private float viewShiftSpeed;

        private ZoneView focused;
        private int unit = -1;
        private bool peopleTab;
        private bool cctv;
        private bool interiorVisible;
        private bool orbitWasEnabled;
        private Pose interiorPose;
        private Vector2Int viewSize;

        public static void CreateFor(OpenFactoryRoofOnClick roof, Camera camera)
        {
            if (camera == null) return;
            roof.gameObject.AddComponent<ZoneController>().Initialize(roof, camera);
        }

        private void Initialize(OpenFactoryRoofOnClick roofController, Camera camera)
        {
            roof = roofController;
            viewCamera = camera;
            orbit = camera.GetComponent<FactoryOrbitCamera>();
            homePose = new Pose(camera.transform.position, camera.transform.rotation);
            homeFieldOfView = camera.fieldOfView;
            lighting = new InteriorLighting(transform);
            weather = gameObject.AddComponent<WeatherService>();
            feed = new TelemetryFeed();
            foreach (ZoneDefinition definition in ZoneDefinition.All)
            {
                ZoneView zone = ZoneView.Create(definition, transform, feed);
                if (zone == null) continue;
                zones.Add(zone);
                foreach (CctvCamera mounted in zone.Cameras)
                {
                    cameras.Add(mounted);
                    cameraZones.Add(zone);
                }
            }

            BuildInterface();
            weather.Changed += () => overview.ShowWeather(weather);
            overview.ShowWeather(weather);
            Refresh();
        }

        private void BuildInterface()
        {
            if (EventSystem.current == null)
                eventSystem = new GameObject("ZoneEventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            var overlay = new GameObject("ZoneCanvas", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas = overlay.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            var scaler = overlay.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.matchWidthOrHeight = 0.85f;
            scaler.dynamicPixelsPerUnit = 2f;
            raycaster = overlay.GetComponent<GraphicRaycaster>();

            var markerLayer = (RectTransform)new GameObject("Markers", typeof(RectTransform)).transform;
            markerLayer.SetParent(overlay.transform, false);
            markerLayer.anchorMin = Vector2.zero;
            markerLayer.anchorMax = Vector2.one;
            markerLayer.offsetMin = markerLayer.offsetMax = Vector2.zero;

            exteriorHint = Hint(overlay.transform, "Pune factory", "Click the roof to open");
            Button(overlay.transform, "Home", IconKind.Home, 18, 96, Home);
            Button(overlay.transform, "What-if", IconKind.Bolt, 122, 108, EnterWhatIf);
            Button(overlay.transform, "Heatmap", IconKind.Temperature, 238, 118, ToggleHeatmap);
            RectTransform overviewButton =
                Button(overlay.transform, "Overview", IconKind.Box, 364, 116, () => SetOverview(true));

            int markerCount = 0;
            foreach (ZoneView zone in zones)
            {
                ZoneView target = zone;
                ZoneMarker marker = ZoneMarker.Create(markerLayer, 30f, 22f, () => Focus(target));
                marker.Delay = zoneLabels.Count * 0.07f;
                marker.Show(zone.Definition.Name, ZoneTheme.Grey, 0, "");
                zoneLabels.Add(marker);
                zoneMarkers.Add(marker.Root);
                markerCount = Mathf.Max(markerCount, zone.UnitCount);
            }

            unitLabels = new ZoneMarker[markerCount];
            unitMarkers = new RectTransform[markerCount];
            for (int i = 0; i < markerCount; i++)
            {
                int index = i;
                unitLabels[i] = ZoneMarker.Create(markerLayer, 24f, 0f, () => SelectUnit(index));
                unitLabels[i].Delay = 0.35f + i * 0.045f;
                unitMarkers[i] = unitLabels[i].Root;
            }

            cameraLabel = ZoneMarker.Create(markerLayer, 26f, 0f, () => { });
            card = new ZoneCard(overlay.transform, Close, () => SelectUnit(-1), ToggleCctv, SetPeopleTab);
            cardMotion = UiMotion.Add(card.Root, new Vector2(70f, 0f));
            replayBar = new ReplayBar(overlay.transform, Seek);
            replayMotion = UiMotion.Add(replayBar.Root, new Vector2(0f, -50f));

            overview = new OverviewCard(overlay.transform, () => SetOverview(false));
            var names = new List<string>();
            foreach (ZoneView zone in zones) names.Add(zone.Definition.Name);
            interior = new InteriorPanel(overlay.transform, names, index => Focus(zones[index]), ToggleLights,
                () => OpenCamera(0));
            cctvOverlay = new CctvOverlay(overlay.transform, () => StepCamera(-1), () => StepCamera(1), LeaveCamera);
            cctvMotion = UiMotion.Add(cctvOverlay.Root, Vector2.zero);
            whatIf = new WhatIfMode(overlay.transform, markerLayer, feed, zones, ExitWhatIf);
            interior.ShowLights(lighting.On);
            heatmap = new Heatmap(overlay.transform, transform, feed, zones, Refresh);
            interiorMotion = UiMotion.Add(interior.Root, new Vector2(-60f, 0f));
            overviewMotion = UiMotion.Add(overview.Root, new Vector2(70f, 0f));
            overviewButtonMotion = UiMotion.Add(overviewButton, new Vector2(0f, 30f));
            hintMotion = UiMotion.Add(exteriorHint, new Vector2(-40f, 0f));
            hintMotion.Show(true);
            ShowPanels();
            if (orbit != null) orbitWasEnabled = orbit.enabled;
        }

        private static RectTransform Button(Transform parent, string text, IconKind icon, float x, float width,
            UnityEngine.Events.UnityAction action)
        {
            RoundedBox box = ZoneTheme.Box(parent, text, x, 18, width, 36, ZoneTheme.Panel, 10, true);
            ZoneTheme.Icon(box.transform, icon, 14, 11, 14, ZoneTheme.Muted);
            ZoneTheme.Label(box.transform, text, 36, 0, width - 40, 36, 13, ZoneTheme.Ink, true);
            ZoneTheme.MakeButton(box, action);
            return box.rectTransform;
        }

        private void SetOverview(bool open)
        {
            overviewOpen = open;
            ShowPanels();
        }

        // Which panels belong on screen: the overview stays with the roof off, and only a zone's card takes
        // its place.
        private void ShowPanels()
        {
            bool zone = focused != null;
            // A scenario has the screen to itself.
            bool scenario = whatIf.Active;
            overviewMotion.Show(overviewOpen && !zone && !scenario);
            overviewButtonMotion.Show(!overviewOpen && !zone && !scenario);
            interiorMotion.Show(interiorVisible && !zone && !scenario);
            hintMotion.Show(!interiorVisible && !scenario);
            whatIf.Show(scenario);
            cardMotion.Show(zone && !cctv);
            replayMotion.Show(zone && !cctv);
            cctvMotion.Show(cctv);
            ShowHeatmap();
        }

        // A camera shows the floor as it looks, and a scenario has colours of its own.
        private void ShowHeatmap()
        {
            bool visible = heatmap.Active && interiorVisible && !cctv && !whatIf.Active;
            heatmap.Show(visible, focused == null ? -1 : focused.Data.ReplayFrame);
        }

        private void ToggleHeatmap()
        {
            // During a scenario the button leaves it for the live floor.
            if (whatIf.Active)
            {
                heatmap.Active = true;
                ExitWhatIf();
                return;
            }

            heatmap.Active = !heatmap.Active;
            if (heatmap.Active) roof.Open();
            ShowPanels();
            Refresh();
        }

        private void ToggleLights()
        {
            lighting.On = !lighting.On;
            interior.ShowLights(lighting.On);
        }

        // Lifts the roof if need be and leaves any zone or camera, so the whole floor can be seen.
        private void EnterWhatIf()
        {
            if (whatIf.Active) return;
            if (cctv)
            {
                cameraFromFactory = false;
                LeaveCamera();
            }

            Close();
            heatmap.Active = false;
            whatIf.Enter();
            roof.Open();
            ShowPanels();
        }

        private void ExitWhatIf()
        {
            whatIf.Exit();
            ShowPanels();
            Refresh();
        }

        /// <summary>Back to the outside view from anywhere: roof on, lights off, camera where it began.</summary>
        private void Home()
        {
            heatmap.Active = false;
            whatIf.Exit();
            EndCamera();
            if (focused != null)
            {
                focused.Data.ReplayFrame = -1;
                focused.Select(-1);
                focused = null;
            }

            interiorVisible = false;
            foreach (ZoneView zone in zones) zone.Hide();
            foreach (RectTransform marker in zoneMarkers) marker.gameObject.SetActive(false);
            foreach (RectTransform marker in unitMarkers) marker.gameObject.SetActive(false);
            lighting.On = true;
            interior.ShowLights(true);
            roof.Close();
            ShowPanels();
            BeginCameraMove(homePose);
            Refresh();
        }

        private void Seek(int frame)
        {
            if (focused == null) return;
            focused.Data.ReplayFrame = frame;
            Refresh();
        }

        private static RectTransform Hint(Transform parent, string title, string text)
        {
            RoundedBox box = ZoneTheme.Box(parent, title, 18, 64, 232, 58, ZoneTheme.Panel, 12, true);
            ZoneTheme.Label(box.transform, title, 14, 9, 210, 22, 16, ZoneTheme.Ink, true);
            ZoneTheme.Label(box.transform, text, 14, 32, 210, 18, 12, ZoneTheme.Muted);
            return box.rectTransform;
        }

        private void LateUpdate()
        {
            if (card == null) return;
            float seconds = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (feed.Pump(Time.unscaledDeltaTime)) Refresh();
            lighting.Update(roof.Openness, seconds);
            if (whatIf.Active) whatIf.Update(Time.unscaledDeltaTime);
            heatmap.Animate(seconds);
            ShiftView();
            Lens(seconds);
            foreach (ZoneView zone in zones) zone.Animate(seconds);

            if (!interiorVisible)
            {
                if (!roof.IsInteriorVisible)
                {
                    UpdateCamera(seconds);
                    return;
                }

                Reveal();
            }

            foreach (ZoneView zone in zones) zone.UpdateModel(Time.unscaledTime, Time.unscaledDeltaTime);

            if (focused != null)
            {
                var size = new Vector2Int(viewCamera.pixelWidth, viewCamera.pixelHeight);
                if (size != viewSize)
                {
                    viewSize = size;
                    Canvas.ForceUpdateCanvases();
                    BeginCameraMove(cctv ? cameras[activeCamera].Pose(0f) : FocusPose());
                }

                HandleKeys();
            }

            UpdateCamera(seconds);
            if (cctv) Watch(seconds);
            PlaceMarkers();
            Point();
        }

        // The roof is coming off: bring the floor to life and lean in for a better view of it.
        private void Reveal()
        {
            interiorVisible = true;
            foreach (ZoneView zone in zones) zone.Reveal();
            ShowPanels();
            Refresh();
            interiorPose = new Pose(viewCamera.transform.position, viewCamera.transform.rotation);
            if (orbit == null) return;
            // Higher up to see in, and further out while the overview takes part of the screen.
            interiorPose = orbit.PoseWith(48f, overviewOpen ? 1.14f : 1f);
            BeginCameraMove(interiorPose);
        }

        private void HandleKeys()
        {
            Keyboard keys = Keyboard.current;
            if (keys == null) return;
            if (keys.escapeKey.wasPressedThisFrame) Back();
            else if (keys.rightArrowKey.wasPressedThisFrame)
            {
                if (cctv) StepCamera(1);
                else Step(1);
            }
            else if (keys.leftArrowKey.wasPressedThisFrame)
            {
                if (cctv) StepCamera(-1);
                else Step(-1);
            }
        }

        // From one zone straight to the next.
        private void Step(int by)
        {
            if (focused == null) return;
            focused.Select(-1);
            focused.Data.ReplayFrame = -1;
            focused = zones[(zones.IndexOf(focused) + by + zones.Count) % zones.Count];
            unit = -1;
            peopleTab = false;
            foreach (RectTransform marker in unitMarkers) marker.gameObject.SetActive(false);
            Refresh();
            viewSize = Vector2Int.zero;
        }

        private void Focus(ZoneView zone)
        {
            if (!interiorVisible || focused != null) return;
            if (!flight.Flying) interiorPose = new Pose(viewCamera.transform.position, viewCamera.transform.rotation);
            if (orbit != null) orbit.enabled = false;
            focused = zone;
            unit = -1;
            peopleTab = false;
            ShowPanels();
            Refresh();
            viewSize = Vector2Int.zero;
        }

        private void Close()
        {
            if (focused == null) return;
            focused.Select(-1);
            // Leaving the zone returns it to live data.
            focused.Data.ReplayFrame = -1;
            focused = null;
            ShowPanels();
            BeginCameraMove(interiorPose);
            Refresh();
        }

        private void Back()
        {
            if (cctv) LeaveCamera();
            else if (unit >= 0) SelectUnit(-1);
            else Close();
        }

        private void SelectUnit(int index)
        {
            if (focused == null || index >= focused.UnitCount) return;
            // Picking a machine seen on camera goes over to its card.
            if (cctv)
            {
                cameraFromFactory = false;
                LeaveCamera();
            }

            unit = index;
            peopleTab = false;
            focused.Select(index);
            Refresh();
        }

        private void SetPeopleTab(bool show)
        {
            peopleTab = show;
            if (show)
            {
                unit = -1;
                focused.Select(-1);
            }

            Refresh();
        }

        // The camera button on a zone's card opens that zone's first camera.
        private void ToggleCctv()
        {
            if (focused != null) OpenCamera(cameras.IndexOf(focused.Cameras[0]));
        }

        private void OpenCamera(int index)
        {
            if (!interiorVisible || index < 0 || index >= cameras.Count || cctv && index == activeCamera) return;
            if (!cctv)
            {
                cameraFromFactory = focused == null;
                if (cameraFromFactory && !flight.Flying)
                    interiorPose = new Pose(viewCamera.transform.position, viewCamera.transform.rotation);
            }
            else cameras[activeCamera].Hidden = false;

            if (focused != null) focused.Select(-1);
            activeCamera = index;
            focused = cameraZones[index];
            focused.Data.ReplayFrame = -1;
            cctv = true;
            unit = -1;
            peopleTab = false;
            watched = 0f;
            viewSize = new Vector2Int(viewCamera.pixelWidth, viewCamera.pixelHeight);
            foreach (RectTransform marker in unitMarkers) marker.gameObject.SetActive(false);
            cctvOverlay.Show(cameras[index].Angle.Id, focused.Definition.Name, index + 1, cameras.Count);
            ShowPanels();
            Refresh();
            BeginCameraMove(cameras[index].Pose(0f));
            ZoneEvents.RaiseCameraFeedClick(focused.Definition.Id, focused.Definition.Name, cameras[index].Angle.Id);
        }

        private void StepCamera(int by)
        {
            if (cctv) OpenCamera((activeCamera + by + cameras.Count) % cameras.Count);
        }

        // Back to wherever the camera was opened from: the whole floor, or the zone's card.
        private void LeaveCamera()
        {
            if (!cctv) return;
            EndCamera();
            if (cameraFromFactory)
            {
                focused = null;
                BeginCameraMove(interiorPose);
            }
            else BeginCameraMove(FocusPose());

            ShowPanels();
            Refresh();
        }

        private void EndCamera()
        {
            if (!cctv) return;
            cctv = false;
            cameras[activeCamera].Hidden = false;
            activeCamera = -1;
            ZoneEvents.RaiseCameraFeedClose();
        }

        // While watching: a slow sweep from side to side, once the flight there has landed.
        private void Watch(float seconds)
        {
            cctvOverlay.Tick(focused.Data.ShownClock, Time.unscaledTime);
            if (flight.Flying) return;
            CctvCamera camera = cameras[activeCamera];
            camera.Hidden = true;
            watched += seconds;
            Pose pose = camera.Pose(Mathf.Sin(watched * SweepRate) * SweepDegrees);
            viewCamera.transform.SetPositionAndRotation(pose.position, pose.rotation);
        }

        // Each camera has its own lens width; everywhere else the view keeps its own.
        private void Lens(float seconds)
        {
            float wanted = cctv ? cameras[activeCamera].Angle.FieldOfView : homeFieldOfView;
            viewCamera.fieldOfView = Mathf.SmoothDamp(viewCamera.fieldOfView, wanted, ref fieldOfViewSpeed, 0.3f,
                Mathf.Infinity, seconds);
        }

        // The building is drawn in the middle of the room the side panels leave, not of the whole screen.
        private void ShiftView()
        {
            bool scenario = whatIf.Active;
            float right = (overviewOpen || scenario) && focused == null ? 1f - ClearWidth() : 0f;
            float width = Mathf.Max(1f, ((RectTransform)canvas.transform).rect.width);
            float left = (interiorVisible || scenario) && focused == null ? (InteriorPanel.Width + 18f) / width : 0f;
            viewShift = Mathf.SmoothDamp(viewShift, right - left, ref viewShiftSpeed, 0.28f, Mathf.Infinity,
                Mathf.Min(Time.unscaledDeltaTime, 0.05f));
            viewCamera.ResetProjectionMatrix();
            if (Mathf.Abs(viewShift) < 0.001f) return;
            Matrix4x4 projection = viewCamera.projectionMatrix;
            projection.m02 = viewShift;
            viewCamera.projectionMatrix = projection;
        }

        // The overview and the interior panel, whichever is in view.
        private void RefreshFactory()
        {
            var alerts = new List<Alert>();
            var status = new List<Color>();
            var figures = new List<(int alerts, string rate, float? oee)>();
            bool hasData = feed.Frames.Count > 0;
            if (hasData)
            {
                foreach (ZoneView zone in zones)
                {
                    // The summary is always about now, whatever was being replayed.
                    zone.Data.ReplayFrame = -1;
                    ZoneSnapshot snapshot = zone.Data.Zone();
                    status.Add(feed.Link == LinkState.Live ? snapshot.StatusColor : ZoneTheme.Grey);
                    figures.Add((snapshot.Alerts.Count, $"{snapshot.Headline.Value} {snapshot.Headline.Unit}",
                        snapshot.Oee?.Oee));
                    foreach (Alert alert in snapshot.Alerts)
                    {
                        Alert named = alert;
                        named.Text = $"{snapshot.Title}: {alert.Text}";
                        if (alert.Color == ZoneTheme.Red) alerts.Insert(0, named);
                        else alerts.Add(named);
                    }
                }
            }

            OverviewData data = hasData ? OverviewData.From(feed.Frames) : null;
            string link = !hasData ? "Waiting for data  ·  start the simulator"
                : feed.Link == LinkState.NoSignal ? $"No signal  ·  last shift time {data.Clock}"
                : $"Live  ·  shift time {data.Clock}  ·  Simulated";
            overview.Show(data, alerts, feed.Link, link);

            var people = new List<int>();
            if (hasData)
            {
                TelemetryFrame f = feed.Frames[feed.Frames.Count - 1];
                var byId = new Dictionary<string, int>
                {
                    ["cnc-machining"] = f.occupancy, ["robotic-assembly"] = f.assembly.occupancy,
                    ["quality-inspection"] = f.quality.occupancy, ["packaging"] = f.packaging.occupancy,
                    ["warehouse"] = f.warehouse.occupancy, ["dispatch"] = f.dispatch.occupancy,
                    ["utilities"] = f.utilities.occupancy, ["office"] = f.office.occupancy
                };
                foreach (ZoneView zone in zones) people.Add(byId[zone.Definition.Id]);
                for (int i = 0; i < zones.Count; i++)
                {
                    // The office's headline already is its head count.
                    string more = zones[i].Definition.Id == "office" ? figures[i].rate
                        : $"{figures[i].rate}  ·  {people[i]} people";
                    zoneLabels[i].Show(zones[i].Definition.Name, status[i], figures[i].alerts, more, figures[i].oee);
                }
            }

            interior.Show(hasData ? $"{data.People} people inside  ·  {alerts.Count} alerts" : link, status, people);
        }

        private void Refresh()
        {
            ShowHeatmap();
            if (focused == null)
            {
                RefreshFactory();
                return;
            }
            IZoneDataSource data = focused.Data;
            replayBar.Show(data);
            if (data.FrameCount == 0)
            {
                card.ShowWaiting(focused.Definition.Name, data.LinkText);
                card.Stale = false;
                return;
            }

            ZoneSnapshot zone = data.Zone();
            if (peopleTab)
                card.ShowPeople(focused.Data.People(), zone.Title, zone.Subtitle, zone.StatusColor);
            else if (unit >= 0)
                card.ShowUnit(focused.Data.Unit(unit), $"{zone.Title}  ·  {zone.Subtitle}");
            else
                card.ShowZone(zone);
            card.Stale = data.Link == LinkState.NoSignal;
        }

        // Share of the screen width left of the card.
        private float ClearWidth()
        {
            float width = ((RectTransform)canvas.transform).rect.width;
            return Mathf.Max(0.4f, 1f - (ZoneCard.Width + 24f) / Mathf.Max(1f, width));
        }

        private void PlaceMarkers()
        {
            float zoneRight = overviewOpen || whatIf.Active ? ClearWidth() : 1f;
            for (int i = 0; i < zones.Count; i++)
            {
                Bounds bounds = zones[i].Bounds;
                var anchor = new Vector3(bounds.center.x, zones[i].FloorHeight + 0.6f, bounds.center.z);
                Place(zoneMarkers[i], anchor, focused == null && !flight.Flying && !whatIf.Active, zoneRight);
                Vector2 shift = zones[i].Definition.MarkerShift * canvas.scaleFactor;
                if (zoneMarkers[i].gameObject.activeSelf) zoneMarkers[i].position += (Vector3)shift;
            }

            if (whatIf.Active) whatIf.PlaceLabels((marker, world) => Place(marker, world, true, zoneRight));

            float right = cctv ? 1f : ClearWidth();
            for (int i = 0; i < unitMarkers.Length; i++)
            {
                if (focused == null || i >= focused.UnitCount || cctv && flight.Flying)
                {
                    unitMarkers[i].gameObject.SetActive(false);
                    continue;
                }

                Bounds bounds = focused.UnitBounds(i);
                Vector3[] offsets = focused.Definition.LabelOffsets;
                var anchor = new Vector3(bounds.center.x, bounds.max.y + 0.28f, bounds.center.z);
                Place(unitMarkers[i], offsets == null ? anchor : anchor + offsets[i], true, right);
                string figure = heatmap.UnitText(focused, i);
                string name = focused.Data.UnitName(i);
                unitLabels[i].Show(figure == null ? name : $"{name}  {figure}", focused.Data.Visual(i).Color, 0, "");
                unitLabels[i].Selected = i == unit;
                if (cctv && unitMarkers[i].gameObject.activeSelf && Unseen(unitMarkers[i], bounds))
                    unitMarkers[i].gameObject.SetActive(false);
            }
        }

        // Behind a wall as the camera sees it, or where the camera view's header sits.
        private bool Unseen(RectTransform marker, Bounds bounds)
        {
            if (marker.position.y > canvas.pixelRect.height - 100f * canvas.scaleFactor &&
                Mathf.Abs(marker.position.x - canvas.pixelRect.width * 0.5f) < 270f * canvas.scaleFactor)
                return true;
            var top = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
            return Physics.Linecast(viewCamera.transform.position, top, out RaycastHit hit) &&
                   hit.transform.name.StartsWith("Walls_");
        }

        private void Place(RectTransform marker, Vector3 world, bool wanted, float right)
        {
            Vector3 screen = viewCamera.WorldToScreenPoint(world);
            bool inside = screen.z > 0f && screen.x > 20f && screen.x < canvas.pixelRect.width * right - 20f
                && screen.y > 12f && screen.y < canvas.pixelRect.height - 30f;
            marker.gameObject.SetActive(wanted && inside);
            if (wanted && inside) marker.position = new Vector3(screen.x, screen.y, 0f);
        }

        // What is under the pointer lights up, and a click opens it: a zone on the floor from above, or a
        // machine once inside a zone.
        private void Point()
        {
            Mouse mouse = Mouse.current;
            int overZone = -1;
            int overUnit = -1;
            int overCamera = -1;
            if (mouse != null && EventSystem.current != null && !flight.Flying && !mouse.rightButton.isPressed)
            {
                Vector2 position = mouse.position.ReadValue();
                hits.Clear();
                raycaster.Raycast(new PointerEventData(EventSystem.current) { position = position }, hits);
                if (hits.Count == 0)
                {
                    Ray ray = viewCamera.ScreenPointToRay(position);
                    overCamera = whatIf.Active ? -1 : CameraUnder(ray);
                    if (overCamera >= 0) { }
                    else if (focused == null && !whatIf.Active) overZone = ZoneUnder(ray);
                    else if (focused != null && !cctv) overUnit = UnitUnder(ray);
                }
            }

            for (int i = 0; i < zones.Count; i++)
            {
                zones[i].Highlight = focused == null && (i == overZone || zoneLabels[i].Hovered);
                zoneLabels[i].Emphasis = i == overZone;
                if (focused != zones[i]) zones[i].HoverUnit(-1);
            }

            PointAtCamera(overCamera);
            if (focused != null)
            {
                for (int i = 0; i < unitLabels.Length; i++)
                {
                    if (unitLabels[i].Hovered && i < focused.UnitCount) overUnit = i;
                }

                focused.HoverUnit(overUnit == unit ? -1 : overUnit);
                for (int i = 0; i < unitLabels.Length; i++) unitLabels[i].Emphasis = i == overUnit;
            }

            if (mouse == null || !mouse.leftButton.wasPressedThisFrame || hits.Count > 0) return;
            if (overCamera >= 0) OpenCamera(overCamera);
            else if (overUnit >= 0) SelectUnit(overUnit);
            else if (overZone >= 0) Focus(zones[overZone]);
        }

        private int CameraUnder(Ray ray)
        {
            float nearest = float.PositiveInfinity;
            int picked = -1;
            for (int i = 0; i < cameras.Count; i++)
            {
                if (i == activeCamera || !cameras[i].Hit(ray, out float distance) || distance >= nearest) continue;
                nearest = distance;
                picked = i;
            }

            return picked;
        }

        // Picks the camera out, draws what it sees and names it.
        private void PointAtCamera(int index)
        {
            for (int i = 0; i < cameras.Count; i++) cameras[i].Pointed = i == index;
            bool show = index >= 0;
            if (show) Place(cameraLabel.Root, cameras[index].Angle.Position + Vector3.up * 0.9f, true, 1f);
            else cameraLabel.Root.gameObject.SetActive(false);
            if (show) cameraLabel.Show($"View {cameras[index].Angle.Id}", ZoneTheme.Red, 0, "");
        }

        private int ZoneUnder(Ray ray)
        {
            if (zones.Count == 0) return -1;
            var floor = new Plane(Vector3.up, new Vector3(0f, zones[0].FloorHeight, 0f));
            if (!floor.Raycast(ray, out float distance)) return -1;
            Vector3 point = ray.GetPoint(distance);
            for (int i = 0; i < zones.Count; i++)
            {
                Bounds bounds = zones[i].Bounds;
                if (point.x >= bounds.min.x && point.x <= bounds.max.x && point.z >= bounds.min.z &&
                    point.z <= bounds.max.z)
                    return i;
            }

            return -1;
        }

        private int UnitUnder(Ray ray)
        {
            float nearest = Physics.Raycast(ray, out RaycastHit hit) ? hit.distance + 0.5f : float.PositiveInfinity;
            int picked = -1;
            for (int i = 0; i < focused.UnitCount; i++)
            {
                if (!focused.Hit(i, ray, out float distance) || distance >= nearest) continue;
                nearest = distance;
                picked = i;
            }

            return picked;
        }

        // Frames the zone in the screen area left of the card.
        private Pose FocusPose()
        {
            ZoneDefinition definition = focused.Definition;
            Bounds bounds = focused.Bounds;
            float aspect = viewCamera.aspect;
            float tanHalfFov = Mathf.Tan(0.5f * homeFieldOfView * Mathf.Deg2Rad);
            float clear = ClearWidth();

            Quaternion rotation = Quaternion.Euler(definition.FocusPitch, 180f, 0f);
            Vector3 extents = bounds.extents;
            float across = Extent(rotation * Vector3.right, extents) / (tanHalfFov * aspect * (clear - 0.1f));
            float upward = Extent(rotation * Vector3.up, extents) / (tanHalfFov * 0.71f);
            float distance = Mathf.Max(across, upward) + Extent(rotation * Vector3.forward, extents);

            Vector3 offset = rotation * Vector3.right * (distance * tanHalfFov * aspect * (1f - clear));
            return new Pose(bounds.center - rotation * Vector3.forward * distance + offset, rotation);
        }

        private static float Extent(Vector3 axis, Vector3 extents) =>
            Mathf.Abs(axis.x) * extents.x + Mathf.Abs(axis.y) * extents.y + Mathf.Abs(axis.z) * extents.z;

        private void BeginCameraMove(Pose target)
        {
            if (orbit != null) orbit.enabled = false;
            float floor = zones.Count > 0 ? zones[0].FloorHeight : 0f;
            flight.Begin(new Pose(viewCamera.transform.position, viewCamera.transform.rotation), target, floor);
        }

        private void UpdateCamera(float seconds)
        {
            if (!flight.Update(seconds, viewCamera.transform)) return;
            // Out of a zone, the view is the visitor's to turn again.
            if (focused != null || orbit == null) return;
            orbit.Sync();
            orbit.enabled = orbitWasEnabled;
        }

        private void OnDestroy()
        {
            heatmap?.Destroy();
            foreach (ZoneView zone in zones) zone.Destroy();
            feed?.Dispose();
            lighting?.Destroy();
            if (canvas != null) Destroy(canvas.gameObject);
            if (eventSystem != null) Destroy(eventSystem);
        }
    }
}
