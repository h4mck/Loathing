using UnityEngine;
using UnityEngine.InputSystem;

namespace Loathing
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class FirstPersonController : MonoBehaviour
    {
        [Header("Movement")]
        [SerializeField] private Transform cameraPivot;
        [SerializeField, Min(0.1f)] private float moveSpeed = 5f;
        [SerializeField, Min(0.1f)] private float sprintSpeed = 8f;
        [SerializeField, Min(0.01f)] private float lookSensitivity = 0.12f;
        [SerializeField] private float gravity = -20f;
        [SerializeField, Min(0.1f)] private float jumpHeight = 1.5f;
        [SerializeField, Min(1f)] private float jumpForwardMultiplier = 1.2f;
        [SerializeField, Min(0f)] private float groundAcceleration = 22f;
        [SerializeField, Min(0f)] private float groundDeceleration = 16f;
        [SerializeField, Min(0f)] private float airAcceleration = 3f;

        [Header("Fall Damage")]
        [SerializeField, Min(0f)] private float fallRespawnDistance;
        [SerializeField, Min(0f)] private float safeLandingSpeed = 12f;
        [SerializeField, Min(0f)] private float fallDamagePerSpeed;

        [Header("Slide")]
        [SerializeField, Min(0.5f)] private float slideHeight = 1.1f;
        [SerializeField, Min(0.1f)] private float slideDuration = 0.85f;
        [SerializeField, Min(0f)] private float slideFriction = 5f;
        [SerializeField, Min(0f)] private float slideSteering = 2f;
        [SerializeField, Min(0.1f)] private float minimumSlideSpeed = 4f;
        [SerializeField, Min(0.1f)] private float crawlSpeed = 1.8f;
        [SerializeField, Min(0f)] private float crawlAcceleration = 8f;

        [Header("Vault")]
        [SerializeField, Min(0.1f)] private float vaultReach = 1.2f;
        [SerializeField, Min(0.1f)] private float vaultMaxHeight = 1.1f;
        [SerializeField, Min(0.1f)] private float vaultDuration = 0.38f;
        [SerializeField, Min(0.1f)] private float vaultLandingDistance = 1.2f;
        [SerializeField, Min(0f)] private float vaultClearance = 0.1f;

        [Header("Mantle")]
        [SerializeField, Min(0.1f)] private float mantleReach = 1.2f;
        [SerializeField, Min(0.1f)] private float mantleMinHeight = 1.2f;
        [SerializeField, Min(0.1f)] private float mantleMaxHeight = 1.8f;
        [SerializeField, Min(0.1f)] private float mantleDuration = 0.65f;
        [SerializeField, Min(0f)] private float mantleClearance = 0.2f;

        [Header("Wall Run")]
        [SerializeField, Min(0.1f)] private float wallCheckDistance = 0.85f;
        [SerializeField, Min(0.1f)] private float minimumWallRunSpeed = 5f;
        [SerializeField, Min(0.1f)] private float wallRunDuration = 1.1f;
        [SerializeField, Min(0f)] private float wallRunGravity = 2.5f;
        [SerializeField, Min(0f)] private float wallStickSpeed = 1.5f;
        [SerializeField, Min(0f)] private float wallJumpPush = 5f;

        [Header("Feedback")]
        [SerializeField, Min(0f)] private float sprintFieldOfViewBonus = 5f;
        [SerializeField, Min(0f)] private float wallRunCameraTilt = 5f;
        [SerializeField, Min(0f)] private float landingCameraDrop = 0.09f;
        [SerializeField, Range(0f, 1f)] private float movementSoundVolume = 0.08f;

        [Header("Weapon Recoil")]
        [SerializeField, Min(0f)] private float hipRecoil = 1.5f;
        [SerializeField, Min(0f)] private float aimedRecoil = 0.75f;
        [SerializeField, Min(0f)] private float maximumRecoil = 4.5f;
        [SerializeField, Min(0.1f)] private float recoilReturnSpeed = 9f;

        private CharacterController controller;
        private Camera playerCamera;
        private PlayerWeapon weapon;
        private PlayerResources resources;
        private AudioSource movementAudio;
        private AudioClip stepClip, landingClip;
        private InputAction moveAction, lookAction, jumpAction, clickAction, sprintAction, slideAction;
        private InputAction aimAction, knifeAction;
        private Vector3 horizontalVelocity, wallNormal, vaultStart, vaultEnd, mantleStart, mantleEnd,
            standingCenter, cameraRestPosition;
        private Collider currentWall, blockedWall;
        private readonly Collider[] clearanceHits = new Collider[32];
        private Pose checkpointPose;
        private Quaternion cameraLookRotation;
        private float recoilPitch;
        private float fallLimit;
        private bool ridingElevator;
        // Касание опоры под ногами не должно блокировать приземление.
        private const float LandingClearanceOffset = 0.02f;
        private float standingHeight, cameraFov, pitch, verticalVelocity, slideTime, wallTime, vaultTime,
            mantleTime, landingDrop, stepTime;
        private int wallSide;
        private bool sliding, wallRunning, vaulting, mantling, wasGrounded, slideQueuedInAir;
        private float FeetY => transform.position.y + controller.center.y - controller.height * 0.5f;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            weapon = GetComponent<PlayerWeapon>();
            resources = GetComponent<PlayerResources>();
            standingHeight = controller.height;
            standingCenter = controller.center;
            checkpointPose = new Pose(transform.position, transform.rotation);
            fallLimit = transform.position.y - fallRespawnDistance;
            if (cameraPivot != null)
            {
                cameraRestPosition = cameraPivot.localPosition;
                cameraLookRotation = cameraPivot.localRotation;
                playerCamera = cameraPivot.GetComponent<Camera>();
                if (playerCamera != null) cameraFov = playerCamera.fieldOfView;
            }
            moveAction = new InputAction("Move", InputActionType.Value);
            moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            lookAction = new InputAction("Look", InputActionType.Value, "<Mouse>/delta");
            jumpAction = new InputAction("Jump", InputActionType.Button, "<Keyboard>/space");
            clickAction = new InputAction("Capture Cursor or Fire", InputActionType.Button, "<Mouse>/leftButton");
            aimAction = new InputAction("Aim", InputActionType.Button, "<Mouse>/rightButton");
            sprintAction = new InputAction("Sprint", InputActionType.Button, "<Keyboard>/leftShift");
            slideAction = new InputAction("Slide", InputActionType.Button, "<Keyboard>/leftCtrl");
            knifeAction = new InputAction("Knife", InputActionType.Button, "<Keyboard>/f");
            movementAudio = GetComponent<AudioSource>();
            if (movementAudio == null) movementAudio = gameObject.AddComponent<AudioSource>();
            movementAudio.playOnAwake = false;
            movementAudio.spatialBlend = 0f;
            stepClip = CreateClip("Step", 0.055f, 85f);
            landingClip = CreateClip("Landing", 0.14f, 55f);
            wasGrounded = controller.isGrounded;
        }

        private void OnEnable()
        {
            moveAction?.Enable(); lookAction?.Enable(); jumpAction?.Enable();
            clickAction?.Enable(); sprintAction?.Enable(); slideAction?.Enable();
            aimAction?.Enable();
            knifeAction?.Enable();
        }

        private void OnDisable()
        {
            moveAction?.Disable(); lookAction?.Disable(); jumpAction?.Disable();
            clickAction?.Disable(); sprintAction?.Disable(); slideAction?.Disable();
            aimAction?.Disable();
            knifeAction?.Disable();
            ReleaseCursor();
            if (controller != null && sliding && CanStand()) SetSliding(false);
        }

        private void OnDestroy()
        {
            moveAction?.Dispose(); lookAction?.Dispose(); jumpAction?.Dispose();
            clickAction?.Dispose(); sprintAction?.Dispose(); slideAction?.Dispose();
            aimAction?.Dispose();
            knifeAction?.Dispose();
            if (stepClip != null) Destroy(stepClip);
            if (landingClip != null) Destroy(landingClip);
        }

        private void OnApplicationFocus(bool focused) { if (!focused) ReleaseCursor(); }
        private void ReleaseCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (weapon != null) weapon.SetAiming(false);
        }

        private bool HandleCombatInput()
        {
            // обработка ESC
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                ReleaseCursor();
                return false;
            }

            bool leftClick = clickAction.WasPressedThisFrame();
            if (Cursor.lockState != CursorLockMode.Locked)
            {
                if (weapon != null) weapon.SetAiming(false);
                if (leftClick)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
                return false; // Первый щелчок только захватывает курсор.
            }

            if (weapon != null)
                weapon.SetAiming(aimAction.IsPressed());

            return leftClick;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || ridingElevator) return;
            if (fallRespawnDistance > 0f && FeetY < fallLimit)
            {
                RespawnAtCheckpoint();
                return;
            }
            bool cursorWasLocked = Cursor.lockState == CursorLockMode.Locked;
            bool firePressed = HandleCombatInput();
            if (Cursor.lockState == CursorLockMode.Locked && cameraPivot != null)
            {
                Vector2 look = lookAction.ReadValue<Vector2>() * lookSensitivity;
                transform.Rotate(Vector3.up, look.x);
                pitch = Mathf.Clamp(pitch - look.y, -85f, 85f);
            }

            Vector2 input = moveAction.ReadValue<Vector2>();
            Vector3 desiredDirection = Vector3.ClampMagnitude(transform.right * input.x + transform.forward * input.y, 1f);
            bool grounded = controller.isGrounded;
            if (!grounded && slideAction.WasPressedThisFrame()) slideQueuedInAir = true;
            if (!slideAction.IsPressed()) slideQueuedInAir = false;
            if (grounded)
            {
                blockedWall = null;
            }

            if (mantling) UpdateMantle(dt);
            else if (vaulting) UpdateVault(dt);
            else
            {
                if (wallRunning && (grounded || wallTime >= wallRunDuration || !WallStillValid())) StopWallRun();
                if (sliding)
                {
                    slideTime += dt;
                    bool underCeiling = !CanStand();
                    if (underCeiling && (slideTime >= slideDuration || horizontalVelocity.magnitude < 1f))
                        horizontalVelocity = Vector3.MoveTowards(horizontalVelocity,
                            desiredDirection * crawlSpeed, crawlAcceleration * dt);
                    else
                    {
                        horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, Vector3.zero, slideFriction * dt);
                        horizontalVelocity = Vector3.MoveTowards(horizontalVelocity,
                            desiredDirection * horizontalVelocity.magnitude, slideSteering * dt);
                    }
                    if (!underCeiling && (slideTime >= slideDuration || horizontalVelocity.magnitude < 1f))
                        SetSliding(false);
                }
                else if (!wallRunning)
                {
                    float targetSpeed = sprintAction.IsPressed() ? sprintSpeed : moveSpeed;
                    float acceleration = grounded
                        ? (desiredDirection.sqrMagnitude > 0.01f ? groundAcceleration : groundDeceleration)
                        : airAcceleration;
                    horizontalVelocity = Vector3.MoveTowards(horizontalVelocity,
                        desiredDirection * targetSpeed, acceleration * dt);
                }

                if (grounded)
                {
                    if (verticalVelocity < 0f) verticalVelocity = -2f;
                    if (!sliding && slideAction.WasPressedThisFrame()
                        && (horizontalVelocity.magnitude >= minimumSlideSpeed || !CanStand() || CeilingAhead()))
                        SetSliding(true);
                }
                else if (!wallRunning && !sliding) TryStartWallRun();

                if (jumpAction.WasPressedThisFrame())
                {
                    if (wallRunning)
                    {
                        Vector3 push = wallNormal;
                        StopWallRun();
                        horizontalVelocity += push * wallJumpPush;
                        verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
                    }
                    else if (grounded)
                    {
                        bool startedTraversal = !sliding && input.y > 0.25f
                            && (TryStartMantle() || TryStartVault());
                        if (!startedTraversal && (!sliding || CanStand()))
                        {
                            if (sliding) SetSliding(false);
                            if (desiredDirection.sqrMagnitude > 0.01f)
                                horizontalVelocity = desiredDirection * Mathf.Max(horizontalVelocity.magnitude, moveSpeed)
                                    * jumpForwardMultiplier;
                            verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
                        }
                    }
                }

                if (!vaulting && !mantling)
                {
                    if (wallRunning)
                    {
                        wallTime += dt;
                        verticalVelocity = Mathf.Max(verticalVelocity - wallRunGravity * dt, -wallRunGravity);
                        Vector3 along = Vector3.ProjectOnPlane(horizontalVelocity, wallNormal);
                        horizontalVelocity = along.normalized * Mathf.Max(along.magnitude, minimumWallRunSpeed);
                        controller.Move((horizontalVelocity - wallNormal * wallStickSpeed
                            + Vector3.up * verticalVelocity) * dt);
                    }
                    else
                    {
                        verticalVelocity += gravity * dt;
                        controller.Move((horizontalVelocity + Vector3.up * verticalVelocity) * dt);
                    }
                }
            }
            bool landed = !wasGrounded && controller.isGrounded;
            if (landed)
            {
                float excessSpeed = Mathf.Max(0f, -verticalVelocity - safeLandingSpeed);
                if (ApplyFallDamage(Mathf.CeilToInt(excessSpeed * fallDamagePerSpeed)))
                {
                    RespawnAtCheckpoint();
                    return;
                }
                landingDrop = landingCameraDrop;
                PlaySound(landingClip, 1f);
                if (slideQueuedInAir && slideAction.IsPressed() && !sliding)
                    SetSliding(true);
                slideQueuedInAir = false;
            }
            wasGrounded = controller.isGrounded;
            UpdateFeedback(dt);
            if (weapon == null)
                return;
            if (cursorWasLocked && knifeAction.WasPressedThisFrame())
                weapon.TryKnife(playerCamera);
            else if (firePressed && weapon.TryFire(playerCamera))
            {
                recoilPitch = Mathf.Min(maximumRecoil, recoilPitch + (weapon.IsAiming ? aimedRecoil : hipRecoil));
                ApplyCameraRotation();
            }
        }

        private bool ApplyFallDamage(int damage)
        {
            if (damage <= 0 || resources == null || resources.IsDefeated)
                return false;

            resources.TakeDamage(damage);
            if (!resources.IsDefeated)
                return false;

            resources.ResetForRespawn();
            return true;
        }

        public void BeginElevatorRide()
        {
            ridingElevator = true;
            controller.enabled = false;
            weapon?.SetAiming(false);
        }

        public void SetElevatorShake(float angle)
        {
            if (cameraPivot != null)
                cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, angle);
        }

        public void ArriveAtElevatorCheckpoint(Transform checkpoint)
        {
            checkpointPose = new Pose(checkpoint.position, checkpoint.rotation);
            ridingElevator = false;
            RespawnAtCheckpoint();
        }

        private void RespawnAtCheckpoint()
        {
            controller.enabled = false;
            transform.SetPositionAndRotation(checkpointPose.position, checkpointPose.rotation);
            controller.height = standingHeight;
            controller.center = standingCenter;
            controller.enabled = true;

            horizontalVelocity = Vector3.zero;
            verticalVelocity = -2f;
            sliding = wallRunning = vaulting = mantling = slideQueuedInAir = false;
            currentWall = blockedWall = null;
            wallSide = 0;
            pitch = landingDrop = stepTime = recoilPitch = 0f;
            cameraLookRotation = Quaternion.identity;
            controller.Move(Vector3.down * controller.skinWidth);
            wasGrounded = controller.isGrounded;

            if (cameraPivot != null)
            {
                cameraPivot.localPosition = cameraRestPosition;
                cameraPivot.localRotation = Quaternion.identity;
            }
            if (playerCamera != null) playerCamera.fieldOfView = cameraFov;
            weapon?.SetAiming(false);
        }

        private void SetSliding(bool active)
        {
            if (active == sliding || (!active && !CanStand())) return;
            sliding = active;
            if (active)
            {
                slideTime = 0f;
                if (horizontalVelocity.magnitude >= minimumSlideSpeed)
                    weapon?.RecordParkour();
            }
            float height = active ? Mathf.Min(Mathf.Max(slideHeight, controller.radius * 2f), standingHeight)
                : standingHeight;
            controller.height = height;
            controller.center = standingCenter + Vector3.down * (standingHeight - height) * 0.5f;
        }

        private bool CanStand()
        {
            float feet = FeetY, radius = controller.radius * 0.95f;
            Vector3 bottom = new Vector3(transform.position.x, feet + radius, transform.position.z);
            Vector3 top = new Vector3(transform.position.x, feet + standingHeight - radius, transform.position.z);
            return CapsuleIsFree(bottom, top, radius);
        }

        private bool CeilingAhead()
        {
            Vector3 head = transform.position + standingCenter
                + Vector3.up * (standingHeight * 0.5f - 0.15f);
            return Physics.Raycast(head, transform.forward, out RaycastHit hit,
                controller.radius + 0.7f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && !hit.collider.transform.IsChildOf(transform);
        }

        private bool CapsuleIsFree(Vector3 bottom, Vector3 top, float radius)
        {
            int count = Physics.OverlapCapsuleNonAlloc(bottom, top, radius, clearanceHits,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count == clearanceHits.Length) return false;
            for (int i = 0; i < count; i++)
                if (clearanceHits[i] != controller && !clearanceHits[i].transform.IsChildOf(transform))
                    return false;
            return true;
        }

        private bool TryStartVault()
        {
            Vector3 forward = transform.forward;
            Vector3 origin = transform.position + Vector3.up * (standingCenter.y - standingHeight * 0.5f + 0.3f);
            if (!Physics.Raycast(origin, forward, out RaycastHit front, vaultReach,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                || front.collider.transform.IsChildOf(transform) || Mathf.Abs(front.normal.y) > 0.3f)
                return false;
            Vector3 topOrigin = front.point - front.normal * 0.08f
                + Vector3.up * (vaultMaxHeight + vaultClearance);
            if (!Physics.Raycast(topOrigin, Vector3.down, out RaycastHit top,
                vaultMaxHeight + vaultClearance + 0.4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                || top.collider != front.collider) return false;
            float rise = top.point.y - FeetY;
            if (rise < controller.stepOffset || rise > vaultMaxHeight) return false;
            Vector3 probe = top.point + forward * (vaultLandingDistance + controller.radius) + Vector3.up * 0.5f;
            if (!Physics.Raycast(probe, Vector3.down, out RaycastHit landing, vaultMaxHeight + 1.2f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || landing.collider == front.collider
                || landing.normal.y < 0.65f
                || Mathf.Abs(landing.point.y - FeetY) > vaultMaxHeight) return false;
            Vector3 destination = new Vector3(landing.point.x,
                landing.point.y - standingCenter.y + standingHeight * 0.5f, landing.point.z);
            float radius = controller.radius * 0.95f;
            Vector3 bottom = destination + standingCenter
                + Vector3.down * (standingHeight * 0.5f - radius - LandingClearanceOffset);
            Vector3 capsuleTop = destination + standingCenter + Vector3.up * (standingHeight * 0.5f - radius);
            if (!CapsuleIsFree(bottom, capsuleTop, radius)) return false;
            vaultStart = transform.position;
            vaultEnd = destination;
            vaultTime = 0f;
            vaulting = true;
            verticalVelocity = 0f;
            return true;
        }

        private void UpdateVault(float dt)
        {
            vaultTime += dt;
            float progress = Mathf.Clamp01(vaultTime / vaultDuration);
            Vector3 target = Vector3.Lerp(vaultStart, vaultEnd, progress);
            target.y += Mathf.Sin(progress * Mathf.PI) * (vaultMaxHeight + vaultClearance);
            controller.Move(target - transform.position);
            if ((target - transform.position).sqrMagnitude > 0.16f || progress >= 1f)
            {
                vaulting = false;
                weapon?.RecordParkour();
                verticalVelocity = -2f;
            }
        }

        private bool TryStartMantle()
        {
            Vector3 forward = transform.forward;
            Vector3 origin = transform.position + Vector3.up
                * (standingCenter.y - standingHeight * 0.5f + 0.75f);
            if (!Physics.Raycast(origin, forward, out RaycastHit front, mantleReach,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                || front.collider.transform.IsChildOf(transform) || Mathf.Abs(front.normal.y) > 0.3f)
                return false;

            Vector3 topOrigin = front.point - front.normal * 0.08f
                + Vector3.up * (mantleMaxHeight + mantleClearance);
            if (!Physics.Raycast(topOrigin, Vector3.down, out RaycastHit top,
                mantleMaxHeight + mantleClearance + 0.8f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                || top.collider != front.collider || top.normal.y < 0.65f)
                return false;
            float rise = top.point.y - FeetY;
            if (rise < mantleMinHeight || rise > mantleMaxHeight) return false;

            Vector3 landing = front.point - front.normal * (controller.radius + 0.35f);
            Vector3 supportOrigin = new Vector3(landing.x, top.point.y + 0.4f, landing.z);
            if (!Physics.Raycast(supportOrigin, Vector3.down, out RaycastHit support, 0.6f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                || support.collider != front.collider || support.normal.y < 0.65f)
                return false;

            Vector3 destination = new Vector3(landing.x,
                support.point.y - standingCenter.y + standingHeight * 0.5f, landing.z);
            float radius = controller.radius * 0.95f;
            Vector3 bottom = destination + standingCenter
                + Vector3.down * (standingHeight * 0.5f - radius - LandingClearanceOffset);
            Vector3 capsuleTop = destination + standingCenter + Vector3.up * (standingHeight * 0.5f - radius);
            if (!CapsuleIsFree(bottom, capsuleTop, radius)) return false;

            mantleStart = transform.position;
            mantleEnd = destination;
            mantleTime = 0f;
            mantling = true;
            verticalVelocity = 0f;
            return true;
        }

        private void UpdateMantle(float dt)
        {
            mantleTime += dt;
            float progress = Mathf.Clamp01(mantleTime / mantleDuration);
            Vector3 lifted = new Vector3(mantleStart.x, mantleEnd.y + mantleClearance, mantleStart.z);
            Vector3 advanced = new Vector3(mantleEnd.x, lifted.y, mantleEnd.z);
            Vector3 target;
            if (progress < 0.45f)
                target = Vector3.Lerp(mantleStart, lifted, Mathf.SmoothStep(0f, 1f, progress / 0.45f));
            else if (progress < 0.8f)
                target = Vector3.Lerp(lifted, advanced, Mathf.SmoothStep(0f, 1f, (progress - 0.45f) / 0.35f));
            else
                target = Vector3.Lerp(advanced, mantleEnd, Mathf.SmoothStep(0f, 1f, (progress - 0.8f) / 0.2f));

            controller.Move(target - transform.position);
            if ((target - transform.position).sqrMagnitude > 0.16f || progress >= 1f)
            {
                mantling = false;
                weapon?.RecordParkour();
                verticalVelocity = -2f;
            }
        }

        private void TryStartWallRun()
        {
            if (horizontalVelocity.magnitude < minimumWallRunSpeed
                || (verticalVelocity > 0.5f && blockedWall == null)) return;
            if (TryFindWall(-1, out RaycastHit left)) StartWallRun(left, -1);
            else if (TryFindWall(1, out RaycastHit right)) StartWallRun(right, 1);
        }

        private bool TryFindWall(int side, out RaycastHit hit)
        {
            if (!Physics.Raycast(transform.position + controller.center, transform.right * side,
                out hit, wallCheckDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return false;
            if (hit.collider == blockedWall || hit.collider.transform.IsChildOf(transform)
                || Mathf.Abs(hit.normal.y) > 0.2f) return false;
            var restriction = hit.collider.GetComponentInParent<DisableWallRun>();
            if (restriction != null && restriction.isActiveAndEnabled) return false;
            // На подъёме после отталкивания можно сразу поймать встречную стену.
            if (verticalVelocity > 0.5f && Vector3.Dot(wallNormal, hit.normal) > -0.5f) return false;
            Vector3 tangent = Vector3.ProjectOnPlane(horizontalVelocity, hit.normal);
            return tangent.magnitude >= minimumWallRunSpeed * 0.7f && Vector3.Dot(tangent, transform.forward) > 0f;
        }

        private void StartWallRun(RaycastHit hit, int side)
        {
            wallRunning = true;
            currentWall = hit.collider;
            wallNormal = hit.normal;
            wallSide = side;
            wallTime = 0f;
            verticalVelocity = Mathf.Clamp(verticalVelocity, -1f, 0.5f);
        }

        private bool WallStillValid()
        {
            return TryFindWall(wallSide, out RaycastHit hit) && hit.collider == currentWall;
        }

        private void StopWallRun()
        {
            weapon?.RecordParkour();
            blockedWall = currentWall;
            currentWall = null;
            wallRunning = false;
            wallSide = 0;
        }

        private void ApplyCameraRotation()
        {
            cameraPivot.localRotation = cameraLookRotation * Quaternion.Euler(-recoilPitch, 0f, 0f);
        }

        private void UpdateFeedback(float dt)
        {
            float speed = horizontalVelocity.magnitude;
            if (cameraPivot != null)
            {
                float targetY = cameraRestPosition.y
                    - (sliding ? (standingHeight - controller.height) * 0.5f : 0f);
                float mantleArc = mantling ? Mathf.Sin(mantleTime / mantleDuration * Mathf.PI) : 0f;
                targetY += mantleArc * 0.08f;
                landingDrop = Mathf.MoveTowards(landingDrop, 0f, dt * 0.55f);
                float bob = wasGrounded && !sliding && speed > 1f
                    ? Mathf.Sin(Time.time * (9f + speed)) * Mathf.Min(speed / sprintSpeed, 1f) * 0.015f : 0f;
                cameraPivot.localPosition = Vector3.Lerp(cameraPivot.localPosition,
                    new Vector3(cameraRestPosition.x, targetY + bob - landingDrop, cameraRestPosition.z), dt * 12f);
                cameraLookRotation = Quaternion.Slerp(cameraLookRotation,
                    Quaternion.Euler(pitch + mantleArc * 6f, 0f,
                        wallRunning ? wallSide * wallRunCameraTilt : 0f), dt * 10f);
                recoilPitch = Mathf.MoveTowards(recoilPitch, 0f, recoilReturnSpeed * dt);
                ApplyCameraRotation();
            }
            if (playerCamera != null)
            {
                float bonus = Mathf.Clamp01((speed - moveSpeed) / Mathf.Max(0.1f, sprintSpeed - moveSpeed));
                float normalFov = cameraFov + bonus * sprintFieldOfViewBonus;
                float targetFov = weapon != null ? weapon.GetTargetFieldOfView(normalFov) : normalFov;
                playerCamera.fieldOfView = Mathf.Lerp(playerCamera.fieldOfView, targetFov, dt * 5f);
            }
            if (!wasGrounded || sliding || vaulting || mantling || speed < 1f)
            { stepTime = 0f; return; }
            stepTime += dt;
            if (stepTime >= Mathf.Lerp(0.52f, 0.32f, Mathf.Clamp01(speed / sprintSpeed)))
            {
                stepTime = 0f;
                PlaySound(stepClip, Mathf.Clamp(speed / sprintSpeed, 0.4f, 1f));
            }
        }

        private void PlaySound(AudioClip clip, float volume)
        {
            if (movementAudio != null && clip != null)
                movementAudio.PlayOneShot(clip, movementSoundVolume * volume);
        }

        private static AudioClip CreateClip(string clipName, float duration, float frequency)
        {
            const int sampleRate = 22050;
            int count = Mathf.CeilToInt(duration * sampleRate);
            float[] samples = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)sampleRate;
                float envelope = Mathf.Pow(1f - i / (float)count, 2f);
                float noise = Mathf.Sin(i * 12.9898f) * Mathf.Sin(i * 7.233f);
                samples[i] = (Mathf.Sin(t * frequency * Mathf.PI * 2f) * 0.45f + noise * 0.25f) * envelope;
            }
            AudioClip clip = AudioClip.Create(clipName, count, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
