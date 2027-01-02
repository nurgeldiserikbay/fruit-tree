using System;
using UnityEngine;
using UnityEngine.EventSystems;
using System.Collections.Generic;

namespace FruitTree
{
    [RequireComponent(typeof(Camera))]
    public sealed class OrbitPickingCamera : MonoBehaviour
    {
        public Transform target;
        [Range(3.1f, 12f)] public float distance = 8.4f;
        public float yaw = 20f;
        public float pitch = 13f;
        public float focusHeight = 2.65f;
        public float sensitivity = .2f;
        public const float MinimumCameraHeight = .85f;
        // The player stays beside the canopy, among the branches.
        public const float MinimumOrbitDistance = 2.8f;
        public const float MaximumOrbitDistance = 8f;
        // The look-at point travels only through the crown, not the bare trunk.
        public const float MinimumFocusHeight = 2.2f;
        public const float MaximumFocusHeight = 4.6f;
        private const float HomePitch = 13f;
        private const float MinimumPitch = -20f;
        private const float MaximumPitch = 58f;
        private const float NearestStartDistance = 5.2f;
        // Far enough to read the rounded crown, still close to the branches.
        private const float FarthestStartDistance = 6.6f;
        // The garden: a sprout is seen from a step away, looking down a little at its bed.
        public const float GardenNearestStartDistance = 1.8f, GardenPitch = 24f;
        public const float EmptyBedDistance = 2.5f, EmptyBedFocusHeight = .12f, EmptyBedPitch = 34f;
        /// <summary>Share of the screen height left free between the garden card and its buttons.</summary>
        public const float GardenVisibleHeight = .58f;
        // The home screen: the whole tree stands on the meadow, seen from across it,
        // the title in the sky above its crown and its foot above the buttons.
        public const float HomeViewPitch = 6f;
        /// <summary>Where the tree's top and foot sit, as shares of half the screen height above and below its centre.</summary>
        public const float HomeTopOnScreen = .56f, HomeFootOnScreen = .44f;
        public const float HomeNearestDistance = 8f, HomeFarthestDistance = 18f;
        /// <summary>Seconds the camera takes to glide between the home view and the tree.</summary>
        public const float GlideSeconds = 1.4f;
        private float wantedYaw, wantedPitch, wantedDistance, wantedFocusHeight;
        private bool gliding;
        private float glideStart, fromYaw, fromPitch, fromDistance, fromFocusHeight;
        private Vector2 pointerDown, lastPointer;
        private int activeFinger = -1;
        private bool pointerOnUI;
        private bool tracking, moved, pinching;
        private Camera viewCamera;
        private float tapThreshold;
        private readonly List<RaycastResult> uiHits = new List<RaycastResult>(8);

        private void Awake()
        {
            viewCamera = GetComponent<Camera>();
            viewCamera.nearClipPlane = .06f;
            wantedYaw = yaw; wantedPitch = pitch; wantedDistance = distance;
            wantedFocusHeight = focusHeight;
            tapThreshold = Mathf.Max(18f, Screen.dpi > 0 ? Screen.dpi * .13f : 18f);
        }

        private void Start()
        {
            FitTreeInPortrait();
        }

        // The orchard's limits; the garden's small young trees widen them.
        private float focusMin = MinimumFocusHeight, focusMax = MaximumFocusHeight;
        private float distanceMin = MinimumOrbitDistance, distanceMax = MaximumOrbitDistance;
        private float homePitch = HomePitch, heightPerScreen = 6.5f;
        private bool closeUp;

        /// <summary>
        /// Garden close-up: a sprout is a few dozen centimetres tall, so the
        /// camera may come down and much nearer. Off again for the orchard.
        /// </summary>
        public void SetCloseUp(bool on)
        {
            closeUp = on;
            if (on)
            {
                AtHome = false;
                gliding = false;
            }
            focusMin = on ? .2f : MinimumFocusHeight;
            distanceMin = on ? 1.1f : MinimumOrbitDistance;
            homePitch = on ? GardenPitch : HomePitch;
            heightPerScreen = on ? 3.2f : 6.5f;
            wantedPitch = pitch = homePitch;
        }

        /// <summary>True on the home screen: the camera shows the whole tree and takes no touches.</summary>
        public bool AtHome { get; private set; }
        /// <summary>True while the camera glides between the home view and the tree.</summary>
        public bool Gliding => gliding;

        /// <summary>The home screen's view: the whole tree from across the meadow.</summary>
        public void ShowHome(bool glide)
        {
            AtHome = true;
            ForgetGesture();
            if (glide) BeginGlide();
            else gliding = false;
            FitTreeInPortrait(glide);
        }

        /// <summary>Play: in from the home view to the tree, where the player picks.</summary>
        public void LeaveHome(bool glide)
        {
            if (!AtHome) return;
            AtHome = false;
            ForgetGesture();
            wantedPitch = homePitch;
            if (glide) BeginGlide();
            else
            {
                gliding = false;
                pitch = homePitch;
            }
            FitTreeInPortrait(glide);
        }

        /// <summary>
        /// The home view of a tree <paramref name="treeTop"/> metres tall: far enough
        /// that it stands whole on the meadow, its top under the title and its foot
        /// above the buttons, whatever the tree.
        /// </summary>
        public static void HomeFraming(float treeTop, float verticalFov,
            out float orbitDistance, out float orbitFocusHeight)
        {
            float tan = Mathf.Tan(Mathf.Clamp(verticalFov, 20f, 90f) * Mathf.Deg2Rad * .5f);
            orbitDistance = Mathf.Clamp(Mathf.Max(1f, treeTop) / ((HomeTopOnScreen + HomeFootOnScreen) * tan),
                HomeNearestDistance, HomeFarthestDistance);
            orbitFocusHeight = HomeFootOnScreen * orbitDistance * tan;
        }

        private void BeginGlide()
        {
            gliding = true;
            glideStart = Time.unscaledTime;
            fromYaw = yaw; fromPitch = pitch; fromDistance = distance; fromFocusHeight = focusHeight;
            wantedYaw = yaw;
        }

        // An eased glide, slow to leave and slow to arrive; no touches meanwhile.
        private void Glide()
        {
            lastInteraction = Time.unscaledTime;
            float t = Mathf.Clamp01((Time.unscaledTime - glideStart) / GlideSeconds);
            float s = t * t * t * (t * (6f * t - 15f) + 10f);
            yaw = Mathf.LerpAngle(fromYaw, wantedYaw, s);
            pitch = Mathf.Lerp(fromPitch, wantedPitch, s);
            distance = Mathf.Lerp(fromDistance, wantedDistance, s);
            focusHeight = Mathf.Lerp(fromFocusHeight, wantedFocusHeight, s);
            if (t >= 1f) gliding = false;
        }

        private void ForgetGesture()
        {
            tracking = false;
            pinching = false;
            activeFinger = -1;
            moved = false;
        }

        /// <summary>Frames the entire tree at launch regardless of mobile aspect ratio.</summary>
        public void FitTreeInPortrait() => FitTreeInPortrait(false);

        /// <summary>Frames the tree; <paramref name="smooth"/> glides there instead of jumping.</summary>
        public void FitTreeInPortrait(bool smooth)
        {
            if (target == null) return;
            if (viewCamera == null) viewCamera = GetComponent<Camera>();
            Renderer[] renderers = target.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                // An empty garden bed: look down at the soil and its edge, ready for a seed.
                if (!closeUp) return;
                wantedFocusHeight = EmptyBedFocusHeight;
                wantedDistance = EmptyBedDistance;
                if (smooth) return;
                wantedPitch = pitch = EmptyBedPitch;
                focusHeight = wantedFocusHeight;
                distance = wantedDistance;
                ApplyCameraTransform();
                return;
            }
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);
            if (AtHome && !closeUp)
            {
                HomeFraming(bounds.max.y - target.position.y, viewCamera.fieldOfView,
                    out float homeDistance, out float homeFocus);
                wantedDistance = homeDistance;
                wantedFocusHeight = homeFocus;
                wantedPitch = HomeViewPitch;
                if (smooth) return;
                distance = homeDistance;
                focusHeight = homeFocus;
                pitch = HomeViewPitch;
                ApplyCameraTransform();
                return;
            }
            float aspect = Mathf.Max(.35f, viewCamera.aspect);
            float verticalTan = Mathf.Tan(viewCamera.fieldOfView * Mathf.Deg2Rad * .5f);
            float horizontalTan = verticalTan * aspect;
            float radial = Mathf.Max(bounds.extents.x, bounds.extents.z);
            // In the garden the card above and the buttons below cover part of the
            // screen: a young tree is framed in the band between them, with a little
            // room at the sides for branch tips, so it never grows in under the card.
            if (closeUp)
            {
                verticalTan *= GardenVisibleHeight;
                radial *= 1.1f;
            }
            // Perspective framing must also account for the closest side
            // of a deep canopy. A simple radius / tan(FOV) fit clips the
            // front branches even though the crown center fits.
            float framedDistance = Mathf.Max(
                radial + radial / horizontalTan,
                radial + bounds.extents.y / verticalTan);
            // Start close: the crown fills the portrait screen and the player
            // orbits to reach its sides instead of viewing the tree from afar.
            // In the garden a small tree is seen with its bed round it, never filling the screen.
            framedDistance = closeUp ? Mathf.Clamp(framedDistance * 1.05f, GardenNearestStartDistance, FarthestStartDistance) :
                Mathf.Clamp(framedDistance * 1.12f, NearestStartDistance, FarthestStartDistance);
            wantedFocusHeight = Mathf.Clamp(bounds.center.y, focusMin, 4.1f);
            wantedDistance = framedDistance;
            if (smooth) return;
            // Small garden trees are seen a little from above; a grown one from the orchard's angle.
            if (closeUp) wantedPitch = pitch = Mathf.Lerp(homePitch, HomePitch, Mathf.InverseLerp(1.5f, 4.5f, bounds.size.y));
            focusHeight = wantedFocusHeight;
            distance = framedDistance;
            ApplyCameraTransform(); // Home backdrop must be framed before input is disabled.
        }

        /// <summary>
        /// An optional, player-initiated last-fruit guide. It never harvests fruit
        /// or disables manual 360-degree orbit after the camera reaches the target.
        /// </summary>
        public void LookTowardFruit(Vector3 worldPosition)
        {
            if (target == null) return;
            Vector3 offset = worldPosition - target.position;
            Vector2 radial = new Vector2(offset.x, offset.z);
            if (radial.sqrMagnitude > .0001f)
                wantedYaw = Mathf.Atan2(-offset.x, -offset.z) * Mathf.Rad2Deg;
            wantedFocusHeight = Mathf.Clamp(offset.y, MinimumFocusHeight, MaximumFocusHeight);
            // Move gently closer if the player is far away. Keep user freedom to zoom.
            wantedDistance = Mathf.Min(wantedDistance, FarthestStartDistance);
        }

        /// <summary>Calm panel "SLOW VIEW": the camera drifts round the tree when left alone.</summary>
        public const string DriftPref = "FruitTree.CalmDrift";
        public const float DriftIdleSeconds = 20f, DriftRampSeconds = 4f, DriftDegreesPerSecond = 2.2f;
        private static int driftSetting = -1;
        private float lastInteraction;

        public static bool SlowView
        {
            get
            {
                if (driftSetting < 0) driftSetting = PlayerPrefs.GetInt(DriftPref, 0) != 0 ? 1 : 0;
                return driftSetting == 1;
            }
            set
            {
                driftSetting = value ? 1 : 0;
                PlayerPrefs.SetInt(DriftPref, driftSetting);
                PlayerPrefs.Save();
            }
        }

        /// <summary>
        /// Degrees to turn this frame after <paramref name="idleSeconds"/> without
        /// a touch: nothing at first, then a slow start up to a steady drift.
        /// </summary>
        public static float DriftStep(float idleSeconds, float deltaSeconds)
        {
            float ramp = Mathf.Clamp01((idleSeconds - DriftIdleSeconds) / DriftRampSeconds);
            return DriftDegreesPerSecond * Mathf.SmoothStep(0f, 1f, ramp) * Mathf.Max(0f, deltaSeconds);
        }

        private void OnEnable()
        {
            lastInteraction = Time.unscaledTime;
        }

        private void Update()
        {
            if (gliding)
            {
                Glide();
                return;
            }
            if (AtHome) return; // The home screen's backdrop takes no touches.
            // Taps on menus count too, so closing the pause menu starts no sudden turn.
            bool touched = Input.touchCount > 0 || Input.anyKey || Input.mouseScrollDelta.y != 0f;
            if (touched || Time.timeScale == 0) lastInteraction = Time.unscaledTime;
            if (target == null || Time.timeScale == 0) return;
            if (!touched && SlowView)
                wantedYaw += DriftStep(Time.unscaledTime - lastInteraction, Time.unscaledDeltaTime);
            if (Input.touchCount > 0) TouchInput();
            else if (Application.isMobilePlatform)
            {
                // If both fingers are lifted simultaneously we still leave pinch mode.
                pinching = false;
                tracking = false;
                activeFinger = -1;
            }
            else
            {
                pinching = false;
                MouseInput();
            }
            yaw = Mathf.LerpAngle(yaw, wantedYaw, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
            pitch = Mathf.Lerp(pitch, wantedPitch, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
            distance = Mathf.Lerp(distance, wantedDistance, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));
            focusHeight = Mathf.Lerp(focusHeight, wantedFocusHeight,
                1f - Mathf.Exp(-10f * Time.unscaledDeltaTime));
            // Pitch below this angle would move the camera under the meadow.
            // Enforce on both the target and the smoothed actual camera pose.
            float safePitch = GroundSafeMinimumPitch(distance, focusHeight);
            pitch = Mathf.Max(pitch, safePitch);
            wantedPitch = Mathf.Max(wantedPitch,
                GroundSafeMinimumPitch(wantedDistance, wantedFocusHeight));
        }

        private void LateUpdate() { ApplyCameraTransform(); }

        /// <summary>
        /// One source of truth for orbit geometry, shared with the Editor's
        /// portrait fruit-reachability audit. View controls never need a
        /// separate, approximate camera model.
        /// </summary>
        public static Vector3 OrbitPosition(Vector3 pivot, float orbitDistance,
            float orbitYaw, float orbitPitch, float orbitFocusHeight)
        {
            Vector3 focus = pivot + Vector3.up * orbitFocusHeight;
            Quaternion rotation = Quaternion.Euler(orbitPitch, orbitYaw, 0f);
            return focus + rotation * (Vector3.back * orbitDistance);
        }

        /// <summary>
        /// True only when a point can be aimed at within the tighter 9:20
        /// portrait view, with a small margin around the screen edges.
        /// Does not test wood or other physical occluders.
        /// </summary>
        public static bool IsInsidePortraitView(Vector3 cameraPosition,
            Vector3 lookAt, Vector3 worldPoint, float verticalFov = 47f,
            float aspectRatio = .45f)
        {
            Vector3 aim = lookAt - cameraPosition;
            if (aim.sqrMagnitude < .000001f ||
                verticalFov <= 0f || verticalFov >= 180f || aspectRatio <= 0f)
                return false;
            Quaternion rotation = Quaternion.LookRotation(aim, Vector3.up);
            Vector3 local = Quaternion.Inverse(rotation) * (worldPoint - cameraPosition);
            if (local.z <= .001f) return false;
            float verticalLimit = Mathf.Tan(verticalFov * Mathf.Deg2Rad * .5f) *
                local.z * .95f;
            return Mathf.Abs(local.y) <= verticalLimit &&
                Mathf.Abs(local.x) <= verticalLimit * aspectRatio;
        }

        /// <summary>Minimum downward pitch that keeps the lens over the lawn.</summary>
        public static float GroundSafeMinimumPitch(float orbitDistance, float orbitFocusHeight)
        {
            float ratio = (MinimumCameraHeight - orbitFocusHeight) /
                Mathf.Max(2.8f, orbitDistance);
            return Mathf.Asin(Mathf.Clamp(ratio, -1f, 1f)) * Mathf.Rad2Deg;
        }

        private void ApplyCameraTransform()
        {
            if (target == null) return;
            pitch = Mathf.Max(pitch, GroundSafeMinimumPitch(distance, focusHeight));
            Vector3 focus = target.position + Vector3.up * focusHeight;
            transform.position = OrbitPosition(target.position, distance,
                yaw, pitch, focusHeight);
            transform.rotation = Quaternion.LookRotation(focus - transform.position, Vector3.up);
        }

        private void TouchInput()
        {
            if (Input.touchCount >= 2)
            {
                var a = Input.GetTouch(0);
                var b = Input.GetTouch(1);
                float oldGap = Vector2.Distance(a.position - a.deltaPosition, b.position - b.deltaPosition);
                float newGap = Vector2.Distance(a.position, b.position);
                if (pinching)
                {
                    wantedDistance = Mathf.Clamp(wantedDistance - (newGap - oldGap) * .009f,
                        distanceMin, distanceMax);
                    // A two-finger vertical slide can inspect upper or lower branches.
                    float verticalSlide = (a.deltaPosition.y + b.deltaPosition.y) * .5f;
                    wantedFocusHeight = Mathf.Clamp(wantedFocusHeight - verticalSlide * .005f,
                        focusMin, focusMax);
                }
                pinching = true;
                // The old one-finger gesture must never finish as a tap after
                // zooming: its pointer-down event predates the pinch.
                tracking = false;
                activeFinger = -1;
                moved = true;
                return;
            }
            var touch = Input.GetTouch(0);
            if (pinching)
            {
                // One finger remains on the screen after pinch. Start a fresh
                // drag at its current position, not the stale pre-pinch point.
                // Mark it moved so lifting it cannot accidentally pick fruit.
                pinching = false;
                tracking = false;
                activeFinger = -1;
                if (CanResumeOrbitAfterPinch(touch.phase))
                {
                    activeFinger = touch.fingerId;
                    Begin(touch.position);
                    moved = true;
                }
                return;
            }
            if (touch.phase == TouchPhase.Began)
            {
                activeFinger = touch.fingerId;
                Begin(touch.position);
            }
            else if (tracking && touch.fingerId == activeFinger)
            {
                if (touch.phase == TouchPhase.Moved) Move(touch.position);
                if (touch.phase == TouchPhase.Ended)
                {
                    End(touch.position, activeFinger);
                    activeFinger = -1;
                }
                if (touch.phase == TouchPhase.Canceled)
                {
                    tracking = false;
                    activeFinger = -1;
                }
            }
        }

        /// <summary>
        /// A surviving finger may continue camera rotation, but an ended or
        /// canceled pointer cannot start a drag or trigger a fruit pick.
        /// Kept pure so Editor tests can validate mobile touch transitions.
        /// </summary>
        public static bool CanResumeOrbitAfterPinch(TouchPhase phase)
        {
            return phase != TouchPhase.Ended && phase != TouchPhase.Canceled;
        }

        private void OnDisable()
        {
            // Home/menu transitions must not retain a stale gesture or pick it
            // when the user returns to the orchard.
            ForgetGesture();
        }

        private void MouseInput()
        {
            var pos = (Vector2)Input.mousePosition;
            if (Input.GetMouseButtonDown(0)) Begin(pos);
            if (Input.GetMouseButton(0) && tracking) Move(pos);
            if (Input.GetMouseButtonUp(0) && tracking) End(pos, -1);
            if (Input.mouseScrollDelta.y != 0)
                wantedDistance = Mathf.Clamp(wantedDistance - Input.mouseScrollDelta.y * .5f,
                    distanceMin, distanceMax);
            if (Input.GetKey(KeyCode.LeftShift) && Input.GetMouseButton(1))
                wantedFocusHeight = Mathf.Clamp(wantedFocusHeight + Input.GetAxis("Mouse Y") * .18f,
                    focusMin, focusMax);
        }

        private void Begin(Vector2 position)
        {
            pointerOnUI = OverUI(position, activeFinger);
            tracking = !pointerOnUI;
            moved = false;
            pointerDown = lastPointer = position;
        }

        private void Move(Vector2 position)
        {
            Vector2 delta = position - lastPointer;
            if (Vector2.Distance(pointerDown, position) > tapThreshold) moved = true;
            if (moved)
            {
                wantedYaw += delta.x * sensitivity;
                ApplyVerticalDrag(delta.y, heightPerScreen / Mathf.Max(480f, Screen.height), sensitivity,
                    ref wantedFocusHeight, ref wantedPitch, focusMin, focusMax, homePitch);
            }
            lastPointer = position;
        }

        /// <summary>
        /// A vertical drag moves the view along the tree. Past the top or bottom
        /// it tilts the camera, and dragging back levels the tilt before moving.
        /// </summary>
        public static void ApplyVerticalDrag(float pixels, float heightPerPixel,
            float degreesPerPixel, ref float height, ref float orbitPitch)
        {
            ApplyVerticalDrag(pixels, heightPerPixel, degreesPerPixel, ref height, ref orbitPitch,
                MinimumFocusHeight, MaximumFocusHeight, HomePitch);
        }

        public static void ApplyVerticalDrag(float pixels, float heightPerPixel,
            float degreesPerPixel, ref float height, ref float orbitPitch,
            float lowest, float highest, float levelPitch)
        {
            float remaining = pixels;
            if (degreesPerPixel > 0f && remaining * (orbitPitch - levelPitch) > 0f)
            {
                float toHome = (orbitPitch - levelPitch) / degreesPerPixel;
                float used = Mathf.Abs(remaining) < Mathf.Abs(toHome) ? remaining : toHome;
                orbitPitch -= used * degreesPerPixel;
                remaining -= used;
            }
            if (heightPerPixel > 0f)
            {
                float next = Mathf.Clamp(height - remaining * heightPerPixel, lowest, highest);
                remaining -= (height - next) / heightPerPixel;
                height = next;
            }
            orbitPitch = Mathf.Clamp(orbitPitch - remaining * degreesPerPixel,
                MinimumPitch, MaximumPitch);
        }

        private void End(Vector2 position, int fingerId)
        {
            if (!moved && !pointerOnUI && Vector2.Distance(pointerDown, position) <= tapThreshold && !OverUI(position, fingerId))
                TryPick(position);
            tracking = false;
        }

        private bool OverUI(Vector2 position, int fingerId)
        {
            // Explicit hit testing is reliable on the touch-end frame, even when
            // EventSystem's cached finger state has already been removed.
            if (EventSystem.current == null) return false;
            var data = new PointerEventData(EventSystem.current) { position = position };
            uiHits.Clear();
            EventSystem.current.RaycastAll(data, uiHits);
            return uiHits.Count > 0;
        }

        /// <summary>
        /// Converts a small finger-sized screen margin into a bounded world
        /// radius. The cap prevents a tap on one branch from taking distant fruit.
        /// </summary>
        public static float TouchAssistRadius(int screenHeight, float verticalFov, float depth)
        {
            float fov = Mathf.Clamp(verticalFov, 20f, 90f) * Mathf.Deg2Rad;
            float unitsPerPixel = 2f * Mathf.Max(1f, depth) *
                Mathf.Tan(fov * .5f) / Mathf.Max(1, screenHeight);
            return Mathf.Clamp(unitsPerPixel * 14f, .035f, .12f);
        }

        // Transparent pixels of an optional foliage atlas are not occluders.
        // Opaque leaf pixels remain blocking, so touching foliage cannot
        // harvest a fruit that is visually hidden behind it.
        public static bool IsTransparentFoliageHit(RaycastHit hit)
        {
            if (hit.collider == null || hit.collider.name != "Merged Leaves")
                return false;
            var renderer = hit.collider.GetComponent<MeshRenderer>();
            Material material = renderer != null ? renderer.sharedMaterial : null;
            if (material == null || !material.HasProperty("_AlphaCutoff") ||
                material.GetFloat("_AlphaCutoff") <= 0f)
                return false;
            Texture2D texture = material.mainTexture as Texture2D;
            if (texture == null || !texture.isReadable)
                return false; // Conservative: do not pick hidden fruit.
            return texture.GetPixelBilinear(hit.textureCoord.x,
                hit.textureCoord.y).a < material.GetFloat("_AlphaCutoff");
        }

        private static bool HasVisibleFruitLine(Vector3 origin,
            Collider fruitCollider, float maxDistance)
        {
            Vector3 towardsFruit = fruitCollider.bounds.center - origin;
            float length = towardsFruit.magnitude;
            if (length <= .001f || length > maxDistance) return false;
            var sight = new Ray(origin, towardsFruit / length);
            RaycastHit[] hits = Physics.RaycastAll(sight, length + .15f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (RaycastHit hit in hits)
            {
                if (IsTransparentFoliageHit(hit)) continue;
                return hit.collider == fruitCollider;
            }
            return false;
        }

        /// <summary>Fruit must be this close to the camera: zoom in to pick.</summary>
        public const float MaximumPickDistance = 4.5f;
        /// <summary>A visible fruit was tapped but is too far away to pick.</summary>
        public event Action<Vector2> FruitOutOfReach;
        /// <summary>A tap that took no fruit, with the first solid thing under it (null for none).</summary>
        public event Action<Vector2, Collider> TappedWithoutFruit;

        private void TryPick(Vector2 point)
        {
            Ray ray = viewCamera.ScreenPointToRay(point);
            const float maxDistance = 30f;
            bool previousBackfaces = Physics.queriesHitBackfaces;
            try
            {
                Physics.queriesHitBackfaces = true;
                // A tap is infrequent; sorting all hits allows transparent
                // leaf texels to be skipped while respecting opaque blockers.
                RaycastHit[] hits = Physics.RaycastAll(ray, maxDistance,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                for (int i = 0; i < hits.Length; i++)
                {
                    if (IsTransparentFoliageHit(hits[i])) continue;
                    Apple fruit = hits[i].collider.GetComponentInParent<Apple>();
                    if (fruit != null)
                    {
                        if (hits[i].distance <= MaximumPickDistance) fruit.Pick();
                        else FruitOutOfReach?.Invoke(point);
                    }
                    else TappedWithoutFruit?.Invoke(point, hits[i].collider);
                    return;
                }

                float depth = target == null ? distance :
                    Vector3.Distance(viewCamera.transform.position, target.position);
                float radius = TouchAssistRadius(Screen.height,
                    viewCamera.fieldOfView, depth);
                if (Physics.SphereCast(ray, radius, out RaycastHit hit, MaximumPickDistance,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    // Touch assist cannot go through an opaque leaf or branch.
                    Apple fruit = hit.collider.GetComponentInParent<Apple>();
                    // A wide sphere can graze a fruit hidden just behind a
                    // nearby leaf. Confirm a clear central line of sight before
                    // letting touch assistance harvest anything.
                    if (fruit != null && HasVisibleFruitLine(ray.origin,
                        hit.collider, MaximumPickDistance))
                    {
                        fruit.Pick();
                        return;
                    }
                }
                TappedWithoutFruit?.Invoke(point, null);
            }
            finally
            {
                Physics.queriesHitBackfaces = previousBackfaces;
            }
        }
    }
}
