using UnityEngine;
using UnityEngine.InputSystem;

namespace MinatoTag
{
    [RequireComponent(typeof(CharacterController))]
    public class PlayerTagController : MonoBehaviour
    {
        [Header("On-Foot Movement")]
        public float walkSpeed = 9.0f;
        public float normalJumpVelocity = 8.5f;
        public float gravity = -22.0f;

        [Header("15s Super Jump")]
        public float superJumpCooldown = 15.0f;
        public float superJumpVerticalVelocity = 34.5f;
        public float superJumpForwardBoost = 12.0f;

        [Header("2s Dash")]
        public float dashCooldown = 2.0f;
        public float dashDuration = 0.26f;
        public float dashSpeed = 26.0f;
        public float vehicleBoostDuration = 0.45f;
        public float vehicleBoostBonus = 14.0f;

        [Header("20s Flight (5s Active / 10s Sky-Drop)")]
        public float flightCooldown = 20.0f;
        public float flightDuration = 5.0f;
        public float flightSpeed = 24.0f;
        public float flightAscendSpeed = 13.5f;

        [Header("City Playable Bounds")]
        public Vector2 boundsMin = new Vector2(-840f, -820f);
        public Vector2 boundsMax = new Vector2(820f, 880f);

        public bool isOnlineOni;

        private CharacterController _cc;
        private Transform _runnerVisual;
        private Transform _armL, _armR, _legL, _legR;
        private Quaternion _armLBase, _armRBase, _legLBase, _legRBase;
        private GameObject _oniBeacon;

        private VehicleMount _currentVehicle;
        private VehicleMount _nearestVehicle;
        private float _forwardSpeed;
        private float _verticalVelocity;
        private Vector3 _airHorizontalVelocity;

        private float _superJumpTimer;
        private float _dashCooldownTimer;
        private float _dashActiveTimer;
        private Vector3 _dashDir;

        private float _flightCooldownTimer;
        private float _flightActiveTimer;
        private float _currentFlightDuration = 5.0f;
        private bool _wasFlying;

        private float _walkCycle;
        private Vector3 _lastSafeExteriorPos;
        private bool _hasSafePos;

        private Vector2 _touchMove;
        private bool _jumpQueued;
        private bool _jumpHeld;
        private bool _superJumpQueued;
        private bool _dashQueued;
        private bool _flyQueued;
        private bool _toggleVehicleQueued;
        private bool _isPlaying;

        private ParticleSystem _jumpVfx;
        private ParticleSystem _dashVfx;
        private ParticleSystem _flyVfx;
        private static Texture2D _softParticleTex;

        public bool IsRiding => _currentVehicle != null;
        public VehicleMount CurrentVehicle => _currentVehicle;
        public VehicleMount NearestMountable => _nearestVehicle;
        public bool IsGrounded => _cc != null && _cc.isGrounded;

        public float CurrentSpeedMetersPerSec => IsRiding
            ? Mathf.Abs(_forwardSpeed)
            : new Vector3(_cc.velocity.x, 0f, _cc.velocity.z).magnitude;

        public float SuperJumpCooldownRemaining => _superJumpTimer;
        public float SuperJumpReadyRatio => superJumpCooldown <= 0f ? 1f : 1f - Mathf.Clamp01(_superJumpTimer / superJumpCooldown);
        public bool IsSuperJumpReady => _superJumpTimer <= 0.01f;

        public bool IsDashing => _dashActiveTimer > 0f;
        public float DashCooldownRemaining => _dashCooldownTimer;
        public float DashReadyRatio => dashCooldown <= 0f ? 1f : 1f - Mathf.Clamp01(_dashCooldownTimer / dashCooldown);
        public bool IsDashReady => _dashCooldownTimer <= 0.01f;

        public bool IsFlying => _flightActiveTimer > 0f;
        public float FlightTimeRemaining => _flightActiveTimer;
        public float CurrentFlightDuration => Mathf.Max(0.1f, _currentFlightDuration);
        public float FlightCooldownRemaining => _flightCooldownTimer;
        public float FlightReadyRatio => flightCooldown <= 0f ? 1f : 1f - Mathf.Clamp01(_flightCooldownTimer / flightCooldown);
        public bool IsFlightReady => !IsFlying && _flightCooldownTimer <= 0.01f;

        public bool IsNearBoundary =>
            transform.position.x <= boundsMin.x + 6f || transform.position.x >= boundsMax.x - 6f ||
            transform.position.z <= boundsMin.y + 6f || transform.position.z >= boundsMax.y - 6f;

        public string CurrentModeLabel
        {
            get
            {
                if (IsFlying) return "FLY";
                if (_currentVehicle == null) return "FOOT";
                return _currentVehicle.kind == VehicleKind.Car ? "CAR" : "BIKE";
            }
        }

        private void Awake()
        {
            _cc = GetComponent<CharacterController>();
            ConfigureFootCollider();
            SetupVFX();
        }

        public void BindRunnerVisual(GameObject runnerObj)
        {
            _runnerVisual = runnerObj.transform;
            _runnerVisual.SetParent(transform, false);
            _runnerVisual.localPosition = Vector3.zero;
            _runnerVisual.localRotation = Quaternion.identity;

            _armL = FindDeepChild(_runnerVisual, "Arm_L");
            _armR = FindDeepChild(_runnerVisual, "Arm_R");
            _legL = FindDeepChild(_runnerVisual, "Leg_L");
            _legR = FindDeepChild(_runnerVisual, "Leg_R");
            if (_armL != null) _armLBase = _armL.localRotation;
            if (_armR != null) _armRBase = _armR.localRotation;
            if (_legL != null) _legLBase = _legL.localRotation;
            if (_legR != null) _legRBase = _legR.localRotation;

            // Optional floating Oni crown beacon for online PvP Oni player
            if (_oniBeacon == null)
            {
                _oniBeacon = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                _oniBeacon.name = "LocalOniBeacon";
                Destroy(_oniBeacon.GetComponent<Collider>());
                _oniBeacon.transform.SetParent(transform, false);
                _oniBeacon.transform.localPosition = new Vector3(0f, 2.5f, 0f);
                _oniBeacon.transform.localScale = Vector3.one * 0.48f;
                Renderer br = _oniBeacon.GetComponent<Renderer>();
                Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
                if (br != null && urpLit != null)
                {
                    Material bm = new Material(urpLit);
                    Color red = new Color(1.0f, 0.16f, 0.12f, 1f);
                    bm.SetColor("_BaseColor", red);
                    bm.EnableKeyword("_EMISSION");
                    bm.SetColor("_EmissionColor", red * 2.4f);
                    br.sharedMaterial = bm;
                }
                _oniBeacon.SetActive(false);
            }
        }

        public void SetOnlineOniRole(bool oni)
        {
            isOnlineOni = oni;
            if (_oniBeacon != null) _oniBeacon.SetActive(oni);
            if (_runnerVisual == null) return;

            Color tint = oni ? new Color(0.95f, 0.14f, 0.14f, 1f) : new Color(0.22f, 0.68f, 0.98f, 1f);
            Renderer[] rends = _runnerVisual.GetComponentsInChildren<Renderer>();
            for (int i = 0; i < rends.Length; i++)
            {
                string n = rends[i].gameObject.name;
                if (n == "Torso" || n == "Arm_L" || n == "Arm_R" || n == "Cap")
                {
                    MaterialPropertyBlock mpb = new MaterialPropertyBlock();
                    rends[i].GetPropertyBlock(mpb);
                    if (oni || n != "Cap") mpb.SetColor("_BaseColor", tint);
                    rends[i].SetPropertyBlock(mpb);
                }
            }
        }

        public void SetPlaying(bool playing)
        {
            _isPlaying = playing;
            if (!playing)
            {
                _touchMove = Vector2.zero;
                _jumpQueued = false;
                _jumpHeld = false;
                _superJumpQueued = false;
                _dashQueued = false;
                _flyQueued = false;
                _toggleVehicleQueued = false;
                if (_flyVfx != null && _flyVfx.isPlaying) _flyVfx.Stop();
            }
        }

        public void ResetState(Vector3 spawnPos, Quaternion? initialRot = null)
        {
            if (_currentVehicle != null)
            {
                DismountVehicle(false);
            }
            _cc.enabled = false;
            transform.position = spawnPos;
            transform.rotation = initialRot.HasValue ? initialRot.Value : Quaternion.identity;
            _cc.enabled = true;

            _forwardSpeed = 0f;
            _verticalVelocity = 0f;
            _airHorizontalVelocity = Vector3.zero;
            _superJumpTimer = 0f;
            _dashCooldownTimer = 0f;
            _dashActiveTimer = 0f;
            _flightCooldownTimer = 0f;
            _flightActiveTimer = 0f;
            _currentFlightDuration = flightDuration;
            _wasFlying = false;
            _touchMove = Vector2.zero;
            _jumpHeld = false;
            _lastSafeExteriorPos = spawnPos;
            _hasSafePos = true;
            if (_flyVfx != null && _flyVfx.isPlaying) _flyVfx.Stop();

            ConfigureFootCollider();
            ResetLimbs();
        }

        public void StartInitialSkyFlight(float duration = 10.0f)
        {
            if (_currentVehicle != null)
            {
                DismountVehicle(false);
            }
            _currentFlightDuration = duration;
            _flightActiveTimer = duration;
            _flightCooldownTimer = flightCooldown;
            _wasFlying = true;
            _verticalVelocity = -0.5f;
            _airHorizontalVelocity = transform.forward * (flightSpeed * 0.55f);

            if (_flyVfx != null) _flyVfx.Play();
            if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.PlayFlyStart();
        }

        public void SetTouchMove(Vector2 move) { _touchMove = Vector2.ClampMagnitude(move, 1f); }
        public void RequestJump() { _jumpQueued = true; }
        public void SetJumpHeld(bool held) { _jumpHeld = held; }
        public void RequestSuperJump() { _superJumpQueued = true; }
        public void RequestDash() { _dashQueued = true; }
        public void RequestFly() { _flyQueued = true; }
        public void RequestToggleVehicle() { _toggleVehicleQueued = true; }

        private void Update()
        {
            if (!_isPlaying)
            {
                UpdateNearestVehiclePrompt();
                return;
            }

            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (_superJumpTimer > 0f) _superJumpTimer = Mathf.Max(0f, _superJumpTimer - dt);
            if (_dashCooldownTimer > 0f) _dashCooldownTimer = Mathf.Max(0f, _dashCooldownTimer - dt);
            if (_dashActiveTimer > 0f) _dashActiveTimer = Mathf.Max(0f, _dashActiveTimer - dt);
            if (_flightCooldownTimer > 0f) _flightCooldownTimer = Mathf.Max(0f, _flightCooldownTimer - dt);

            if (_flightActiveTimer > 0f)
            {
                _flightActiveTimer = Mathf.Max(0f, _flightActiveTimer - dt);
                if (_flightActiveTimer <= 0f && _wasFlying)
                {
                    _wasFlying = false;
                    if (_flyVfx != null && _flyVfx.isPlaying) _flyVfx.Stop();
                    if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.PlayFlyEnd();
                }
            }

            ReadKeyboardInputs();
            UpdateNearestVehiclePrompt();

            if (_toggleVehicleQueued)
            {
                _toggleVehicleQueued = false;
                if (_currentVehicle != null)
                {
                    DismountVehicle(true);
                }
                else if (_nearestVehicle != null && !IsFlying)
                {
                    MountVehicle(_nearestVehicle);
                }
            }

            Vector2 moveInput = GetCombinedMoveInput();

            if (_flyQueued)
            {
                _flyQueued = false;
                TryStartFlight();
            }

            if (_superJumpQueued)
            {
                _superJumpQueued = false;
                TrySuperJump(moveInput);
            }

            if (_dashQueued)
            {
                _dashQueued = false;
                TryDash(moveInput);
            }

            if (IsFlying)
            {
                UpdateFlightMovement(moveInput, dt);
            }
            else if (_currentVehicle != null)
            {
                UpdateVehicleMovement(moveInput, dt);
            }
            else
            {
                UpdateFootMovement(moveInput, dt);
            }

            _jumpQueued = false;
            ClampToCityArena();
            GuardAgainstUnderRoadOrInterior();
        }

        private void ReadKeyboardInputs()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (kb.spaceKey.wasPressedThisFrame) _jumpQueued = true;
            if (kb.leftShiftKey.wasPressedThisFrame) _superJumpQueued = true;
            if (kb.qKey.wasPressedThisFrame || kb.leftCtrlKey.wasPressedThisFrame) _dashQueued = true;
            if (kb.fKey.wasPressedThisFrame) _flyQueued = true;
            if (kb.eKey.wasPressedThisFrame) _toggleVehicleQueued = true;
        }

        private Vector2 GetCombinedMoveInput()
        {
            Vector2 kbMove = Vector2.zero;
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) kbMove.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) kbMove.y -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) kbMove.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) kbMove.x -= 1f;
            }
            Vector2 combined = _touchMove + kbMove;
            return combined.sqrMagnitude > 1f ? combined.normalized : combined;
        }

        private Vector3 GetCameraRelativeDirection(Vector2 input)
        {
            if (input.sqrMagnitude < 0.001f) return Vector3.zero;
            Camera cam = Camera.main;
            Vector3 fwd = cam != null ? cam.transform.forward : Vector3.forward;
            Vector3 right = cam != null ? cam.transform.right : Vector3.right;
            fwd.y = 0f;
            right.y = 0f;
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            if (right.sqrMagnitude < 0.001f) right = Vector3.right;
            fwd.Normalize();
            right.Normalize();
            return fwd * input.y + right * input.x;
        }

        private void UpdateFootMovement(Vector2 moveInput, float dt)
        {
            float activeWalk = isOnlineOni ? walkSpeed * 1.16f : walkSpeed;
            Vector3 desiredDir = GetCameraRelativeDirection(moveInput);
            if (_dashActiveTimer > 0f)
            {
                _airHorizontalVelocity = _dashDir * dashSpeed;
                _verticalVelocity = Mathf.Max(_verticalVelocity, -2.5f);
                if (_dashDir.sqrMagnitude > 0.01f)
                {
                    transform.rotation = Quaternion.LookRotation(_dashDir, Vector3.up);
                }
            }
            else if (_cc.isGrounded)
            {
                if (_verticalVelocity < 0f) _verticalVelocity = -3.0f;

                if (_jumpQueued)
                {
                    _verticalVelocity = normalJumpVelocity;
                    if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.PlayJump();
                }

                Vector3 targetHoriz = desiredDir * activeWalk;
                _airHorizontalVelocity = Vector3.MoveTowards(_airHorizontalVelocity, targetHoriz, 52f * dt);
            }
            else
            {
                Vector3 airControl = desiredDir * activeWalk;
                float controlRate = _airHorizontalVelocity.magnitude > activeWalk + 1f ? 9f : 24f;
                _airHorizontalVelocity = Vector3.MoveTowards(_airHorizontalVelocity, airControl, controlRate * dt);
            }

            if (_dashActiveTimer <= 0f && desiredDir.sqrMagnitude > 0.01f)
            {
                Quaternion targetRot = Quaternion.LookRotation(desiredDir, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, 760f * dt);
            }

            _verticalVelocity += gravity * dt;
            Vector3 motion = (_airHorizontalVelocity + Vector3.up * _verticalVelocity) * dt;
            _cc.Move(motion);

            AnimateRunnerLimbs(_airHorizontalVelocity.magnitude, _cc.isGrounded, dt);
        }

        private void UpdateFlightMovement(Vector2 moveInput, float dt)
        {
            Vector3 desiredDir = GetCameraRelativeDirection(moveInput);
            float activeSpeed = _dashActiveTimer > 0f ? Mathf.Max(flightSpeed + 10f, dashSpeed + 6f) : flightSpeed;

            Vector3 targetVel = _dashActiveTimer > 0f ? (_dashDir * activeSpeed) : (desiredDir * activeSpeed);
            _airHorizontalVelocity = Vector3.MoveTowards(_airHorizontalVelocity, targetVel, 46f * dt);

            float targetVert = -0.35f; // Gentle glide; swoop via camera pitch or C key
            Keyboard kb = Keyboard.current;
            bool kbSpace = kb != null && kb.spaceKey.isPressed;
            bool kbDown = kb != null && (kb.cKey.isPressed || kb.xKey.isPressed);
            if (_jumpHeld || kbSpace)
            {
                targetVert = flightAscendSpeed;
            }
            else if (kbDown)
            {
                targetVert = -18.0f;
            }
            else if (moveInput.sqrMagnitude > 0.08f && Camera.main != null)
            {
                float pitchY = Camera.main.transform.forward.y;
                targetVert = Mathf.Clamp(pitchY * 22f + 0.5f, -18f, 12f);
            }

            if (_currentFlightDuration <= 6f && (_currentFlightDuration - _flightActiveTimer) < 0.45f)
            {
                targetVert = Mathf.Max(targetVert, 11.5f);
            }

            _verticalVelocity = Mathf.MoveTowards(_verticalVelocity, targetVert, 36f * dt);

            if (desiredDir.sqrMagnitude > 0.01f)
            {
                Quaternion targetRot = Quaternion.LookRotation(desiredDir, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, 540f * dt);
            }

            Vector3 motion = (_airHorizontalVelocity + Vector3.up * _verticalVelocity) * dt;
            _cc.Move(motion);
            AnimateFlyLimbs(dt);
        }

        private void UpdateVehicleMovement(Vector2 moveInput, float dt)
        {
            VehicleMount v = _currentVehicle;
            Vector3 desiredDir = GetCameraRelativeDirection(moveInput);

            float boostExtra = _dashActiveTimer > 0f ? vehicleBoostBonus : 0f;
            float topSpeed = v.maxSpeed + boostExtra;

            float steerSignal = 0f;
            if (desiredDir.sqrMagnitude > 0.02f)
            {
                float inputMag = Mathf.Clamp01(moveInput.magnitude);
                float signedAngle = Vector3.SignedAngle(transform.forward, desiredDir.normalized, Vector3.up);

                if (Mathf.Abs(signedAngle) > 135f && _forwardSpeed < 4.0f)
                {
                    float reverseTarget = -v.maxSpeed * 0.35f * inputMag;
                    _forwardSpeed = Mathf.MoveTowards(_forwardSpeed, reverseTarget, v.brakeDecel * dt);
                    steerSignal = -Mathf.Sign(signedAngle);
                }
                else
                {
                    float targetSpd = topSpeed * inputMag;
                    float accelRate = _dashActiveTimer > 0f ? v.acceleration * 2.5f : (targetSpd > _forwardSpeed ? v.acceleration : v.brakeDecel);
                    _forwardSpeed = Mathf.MoveTowards(_forwardSpeed, targetSpd, accelRate * dt);
                    steerSignal = Mathf.Clamp(signedAngle / 45f, -1f, 1f);
                }
            }
            else if (_dashActiveTimer > 0f)
            {
                _forwardSpeed = Mathf.MoveTowards(_forwardSpeed, topSpeed, v.acceleration * 2.5f * dt);
            }
            else
            {
                float coastDecel = v.kind == VehicleKind.Car ? 7.5f : 11.0f;
                _forwardSpeed = Mathf.MoveTowards(_forwardSpeed, 0f, coastDecel * dt);
            }

            if (v.kind == VehicleKind.Car && _forwardSpeed > 4f)
            {
                RaycastHit hoodHit;
                if (Physics.SphereCast(transform.position + Vector3.up * 0.75f, 0.65f, transform.forward, out hoodHit, 1.5f, 1 << 6, QueryTriggerInteraction.Ignore))
                {
                    if (Mathf.Abs(hoodHit.normal.y) < 0.5f)
                    {
                        _forwardSpeed = Mathf.Min(_forwardSpeed, 4f);
                    }
                }
            }

            float speedRatio = Mathf.Abs(_forwardSpeed) >= v.minSpeedForTurn
                ? 1f
                : Mathf.Clamp01(Mathf.Abs(_forwardSpeed) / Mathf.Max(0.1f, v.minSpeedForTurn));
            float yawDelta = steerSignal * v.turnRate * speedRatio * dt;
            if (_forwardSpeed < -0.2f) yawDelta = -yawDelta;
            transform.Rotate(0f, yawDelta, 0f);

            if (_cc.isGrounded && _verticalVelocity < 0f) _verticalVelocity = -4.0f;
            _verticalVelocity += gravity * dt;

            Vector3 horizVel = transform.forward * _forwardSpeed;
            _cc.Move((horizVel + Vector3.up * _verticalVelocity) * dt);

            v.UpdateVisuals(_forwardSpeed, steerSignal, dt);

            if (_runnerVisual != null)
            {
                _runnerVisual.localPosition = v.seatLocalPos - new Vector3(0f, 0.55f, 0f);
                _runnerVisual.localRotation = Quaternion.identity;
                PoseRiderLimbs();
            }
        }

        public bool TryStartFlight()
        {
            if (IsFlying || _flightCooldownTimer > 0.01f) return false;

            if (_currentVehicle != null)
            {
                DismountVehicle(false);
            }

            _currentFlightDuration = flightDuration;
            _flightActiveTimer = flightDuration;
            _flightCooldownTimer = flightCooldown;
            _wasFlying = true;
            _verticalVelocity = Mathf.Max(_verticalVelocity, 11.0f);

            if (_flyVfx != null) _flyVfx.Play();
            if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.PlayFlyStart();
            return true;
        }

        public bool TryDash(Vector2 moveInput)
        {
            if (_dashCooldownTimer > 0.01f) return false;

            _dashCooldownTimer = dashCooldown;

            if (_currentVehicle != null)
            {
                _dashActiveTimer = vehicleBoostDuration;
                _forwardSpeed = Mathf.Max(_forwardSpeed, _currentVehicle.maxSpeed * 0.65f) + vehicleBoostBonus * 0.6f;
                _dashDir = transform.forward;
            }
            else
            {
                _dashActiveTimer = dashDuration;
                Vector3 dir = GetCameraRelativeDirection(moveInput);
                if (dir.sqrMagnitude < 0.01f) dir = transform.forward;
                dir.y = 0f;
                dir.Normalize();
                _dashDir = dir;
                transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
                _airHorizontalVelocity = dir * dashSpeed;
            }

            if (_dashVfx != null) _dashVfx.Play();
            if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.PlayDash();
            return true;
        }

        public bool TrySuperJump(Vector2 moveInput)
        {
            if (_superJumpTimer > 0.01f) return false;

            if (_currentVehicle != null)
            {
                DismountVehicle(false);
            }
            if (IsFlying)
            {
                _flightActiveTimer = 0f;
                _wasFlying = false;
                if (_flyVfx != null && _flyVfx.isPlaying) _flyVfx.Stop();
            }

            _superJumpTimer = superJumpCooldown;
            _verticalVelocity = superJumpVerticalVelocity;

            Vector3 boostDir = GetCameraRelativeDirection(moveInput);
            if (boostDir.sqrMagnitude < 0.01f) boostDir = transform.forward;
            boostDir.Normalize();
            transform.rotation = Quaternion.LookRotation(boostDir, Vector3.up);
            _airHorizontalVelocity = boostDir * superJumpForwardBoost;

            if (_jumpVfx != null) _jumpVfx.Play();
            if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.PlaySuperJump();
            return true;
        }

        private void MountVehicle(VehicleMount v)
        {
            if (v == null || v.IsBusy) return;
            _currentVehicle = v;
            v.isOccupied = true;
            v.SetPromptHighlighted(false);

            _cc.enabled = false;
            transform.position = v.transform.position;
            transform.rotation = v.transform.rotation;
            _cc.radius = v.controllerRadius;
            _cc.height = v.controllerHeight;
            _cc.center = new Vector3(0f, v.controllerHeight * 0.5f, 0f);
            _cc.enabled = true;

            v.transform.SetParent(transform, false);
            v.transform.localPosition = Vector3.zero;
            v.transform.localRotation = Quaternion.identity;

            if (_oniBeacon != null) _oniBeacon.transform.localPosition = new Vector3(0f, 2.75f, 0f);

            _forwardSpeed = Mathf.Max(0f, Vector3.Dot(_airHorizontalVelocity, transform.forward));
            _airHorizontalVelocity = Vector3.zero;
            if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.PlayMount();
        }

        private void DismountVehicle(bool playSound)
        {
            if (_currentVehicle == null) return;
            VehicleMount v = _currentVehicle;
            _currentVehicle = null;
            v.isOccupied = false;
            v.ResetVisualTilt();
            v.transform.SetParent(null, true);

            float sideDist = v.kind == VehicleKind.Car ? 2.1f : 1.15f;
            Vector3[] offsets = new Vector3[]
            {
                transform.right * sideDist,
                -transform.right * sideDist,
                -transform.forward * (sideDist + 0.5f),
                transform.forward * (sideDist + 0.5f),
                Vector3.up * 1.5f
            };

            Vector3 exitPos = transform.position + Vector3.up * 1.5f;
            Vector3 centerOrigin = transform.position + Vector3.up * 0.9f;
            for (int i = 0; i < offsets.Length; i++)
            {
                Vector3 cand = transform.position + offsets[i];
                Vector3 delta = offsets[i];
                float len = delta.magnitude;
                bool blockedBySweep = len > 0.05f && Physics.SphereCast(centerOrigin, 0.40f, delta / len, out _, len + 0.15f, 1 << 6, QueryTriggerInteraction.Ignore);
                bool insideWall = Physics.CheckSphere(cand + Vector3.up * 0.9f, 0.45f, 1 << 6, QueryTriggerInteraction.Ignore);
                if (!blockedBySweep && !insideWall)
                {
                    exitPos = cand;
                    break;
                }
            }

            _cc.enabled = false;
            transform.position = exitPos;
            ConfigureFootCollider();
            _cc.enabled = true;

            if (_runnerVisual != null)
            {
                _runnerVisual.localPosition = Vector3.zero;
                _runnerVisual.localRotation = Quaternion.identity;
            }
            if (_oniBeacon != null) _oniBeacon.transform.localPosition = new Vector3(0f, 2.5f, 0f);
            ResetLimbs();
            _airHorizontalVelocity = transform.forward * Mathf.Clamp(_forwardSpeed * 0.5f, 0f, walkSpeed);
            _forwardSpeed = 0f;

            if (playSound && ProceduralSFX.Instance != null) ProceduralSFX.Instance.PlayExit();
        }

        private void ConfigureFootCollider()
        {
            _cc.radius = 0.42f;
            _cc.height = 1.72f;
            _cc.center = new Vector3(0f, 0.86f, 0f);
            _cc.stepOffset = 0.55f;
            _cc.slopeLimit = 58f;
            _cc.skinWidth = 0.08f;
        }

        private void UpdateNearestVehiclePrompt()
        {
            VehicleMount best = null;
            if (_currentVehicle == null && !IsFlying)
            {
                float bestDist = 5.2f;
                foreach (VehicleMount v in TagGameManager.AllVehicles)
                {
                    if (v == null || v.IsBusy) continue;
                    float d = Vector3.Distance(transform.position, v.transform.position);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        best = v;
                    }
                }
            }

            if (_nearestVehicle != null && _nearestVehicle != best)
            {
                _nearestVehicle.SetPromptHighlighted(false);
            }
            _nearestVehicle = best;
            if (_nearestVehicle != null)
            {
                _nearestVehicle.SetPromptHighlighted(true);
            }
        }

        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (_currentVehicle != null && hit.gameObject.layer == 6 && Mathf.Abs(hit.normal.y) < 0.5f)
            {
                float headOn = Mathf.Abs(Vector3.Dot(transform.forward, hit.normal));
                if (headOn > 0.45f)
                {
                    _forwardSpeed *= 0.35f;
                }
            }
        }

        private void ClampToCityArena()
        {
            Vector3 p = transform.position;
            bool clamped = false;
            if (p.x < boundsMin.x) { p.x = boundsMin.x; clamped = true; }
            else if (p.x > boundsMax.x) { p.x = boundsMax.x; clamped = true; }
            if (p.z < boundsMin.y) { p.z = boundsMin.y; clamped = true; }
            else if (p.z > boundsMax.y) { p.z = boundsMax.y; clamped = true; }

            if (p.y > 360f)
            {
                p.y = 360f;
                if (_verticalVelocity > 0f) _verticalVelocity = 0f;
                clamped = true;
            }
            else if (p.y < -12f)
            {
                p = _hasSafePos ? _lastSafeExteriorPos + Vector3.up * 0.5f : new Vector3(p.x, 35f, p.z);
                _verticalVelocity = 0f;
                clamped = true;
            }
            if (clamped)
            {
                _cc.enabled = false;
                transform.position = p;
                _cc.enabled = true;
                _forwardSpeed *= 0.25f;
            }
        }

        private void GuardAgainstUnderRoadOrInterior()
        {
            Vector3 p = transform.position;
            bool prevBack = Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces = true;

            // 1. Prevent sneaking/slipping underneath ground-level roads when not flying (allow passing under elevated bridges)
            if (!IsFlying)
            {
                RaycastHit roadUp;
                if (Physics.Raycast(p + Vector3.up * 0.45f, Vector3.up, out roadUp, 1.8f, 1 << 7, QueryTriggerInteraction.Ignore))
                {
                    if (roadUp.collider.name.StartsWith("Road_") && Vector3.Dot(roadUp.normal, Vector3.up) > 0.35f && !(_cc.isGrounded && roadUp.distance > 1.5f))
                    {
                        Physics.queriesHitBackfaces = prevBack;
                        _cc.enabled = false;
                        transform.position = new Vector3(p.x, roadUp.point.y + 0.14f, p.z);
                        _cc.enabled = true;
                        if (_verticalVelocity < 0f) _verticalVelocity = 0f;
                        return;
                    }
                }
            }

            // 2. Prevent slipping underneath hollow building bottoms or inside walls
            RaycastHit upHit;
            bool hitAbove = Physics.Raycast(p + Vector3.up * 0.85f, Vector3.up, out upHit, 60f, 1 << 6, QueryTriggerInteraction.Ignore);
            Physics.queriesHitBackfaces = prevBack;

            if (hitAbove && upHit.collider.name.StartsWith("bldg_") && Vector3.Dot(upHit.normal, Vector3.up) > 0.38f)
            {
                RaycastHit roadHit;
                bool overRoad = Physics.Raycast(p + Vector3.up * 0.6f, Vector3.down, out roadHit, 3.5f, 1 << 7, QueryTriggerInteraction.Ignore)
                    && roadHit.collider.name.StartsWith("Road_");
                if (!overRoad && _hasSafePos)
                {
                    _cc.enabled = false;
                    transform.position = _lastSafeExteriorPos + Vector3.up * 0.25f;
                    _cc.enabled = true;
                    _forwardSpeed = 0f;
                    return;
                }
            }
            else if (_cc.isGrounded && !hitAbove)
            {
                _lastSafeExteriorPos = p;
                _hasSafePos = true;
            }
        }

        private void AnimateRunnerLimbs(float speed, bool grounded, float dt)
        {
            if (_runnerVisual == null) return;
            if (!grounded)
            {
                if (_legL != null) _legL.localRotation = _legLBase * Quaternion.Euler(-28f, 0f, 0f);
                if (_legR != null) _legR.localRotation = _legRBase * Quaternion.Euler(22f, 0f, 0f);
                if (_armL != null) _armL.localRotation = _armLBase * Quaternion.Euler(-65f, 0f, 0f);
                if (_armR != null) _armR.localRotation = _armRBase * Quaternion.Euler(-65f, 0f, 0f);
                return;
            }

            if (speed > 0.3f)
            {
                _walkCycle += dt * speed * 1.8f;
                float swing = Mathf.Sin(_walkCycle) * 42f;
                if (_legL != null) _legL.localRotation = _legLBase * Quaternion.Euler(swing, 0f, 0f);
                if (_legR != null) _legR.localRotation = _legRBase * Quaternion.Euler(-swing, 0f, 0f);
                if (_armL != null) _armL.localRotation = _armLBase * Quaternion.Euler(-swing * 0.85f, 0f, 0f);
                if (_armR != null) _armR.localRotation = _armRBase * Quaternion.Euler(swing * 0.85f, 0f, 0f);
            }
            else
            {
                ResetLimbs();
            }
        }

        private void AnimateFlyLimbs(float dt)
        {
            if (_runnerVisual == null) return;
            float wave = Mathf.Sin(Time.unscaledTime * 8f) * 8f;
            if (_armL != null) _armL.localRotation = _armLBase * Quaternion.Euler(-15f, 0f, 75f + wave);
            if (_armR != null) _armR.localRotation = _armRBase * Quaternion.Euler(-15f, 0f, -75f - wave);
            if (_legL != null) _legL.localRotation = _legLBase * Quaternion.Euler(-18f, 0f, 0f);
            if (_legR != null) _legR.localRotation = _legRBase * Quaternion.Euler(-10f, 0f, 0f);
        }

        private void PoseRiderLimbs()
        {
            if (_legL != null) _legL.localRotation = _legLBase * Quaternion.Euler(-65f, 0f, 0f);
            if (_legR != null) _legR.localRotation = _legRBase * Quaternion.Euler(-65f, 0f, 0f);
            if (_armL != null) _armL.localRotation = _armLBase * Quaternion.Euler(-48f, 0f, 0f);
            if (_armR != null) _armR.localRotation = _armRBase * Quaternion.Euler(-48f, 0f, 0f);
        }

        private void ResetLimbs()
        {
            if (_armL != null) _armL.localRotation = _armLBase;
            if (_armR != null) _armR.localRotation = _armRBase;
            if (_legL != null) _legL.localRotation = _legLBase;
            if (_legR != null) _legR.localRotation = _legRBase;
        }

        private void SetupVFX()
        {
            _jumpVfx = CreateBurstVfx("SuperJumpVFX", new Vector3(0f, 0.3f, 0f), new Color(0.25f, 0.92f, 1.0f, 1f), 90f, 7.5f, 28, false);
            _dashVfx = CreateBurstVfx("DashVFX", new Vector3(0f, 0.8f, 0f), new Color(1.0f, 0.86f, 0.25f, 1f), 180f, 6.0f, 18, false);
            _flyVfx = CreateBurstVfx("FlyTrailVFX", new Vector3(0f, 0.9f, -0.2f), new Color(0.28f, 0.96f, 0.82f, 1f), 180f, 2.8f, 0, true);
        }

        private static Texture2D GetSoftParticleTexture()
        {
            if (_softParticleTex != null) return _softParticleTex;
            const int s = 32;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            Color[] cols = new Color[s * s];
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float dx = (x + 0.5f) / s * 2f - 1f;
                    float dy = (y + 0.5f) / s * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a;
                    cols[y * s + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(cols);
            tex.Apply();
            _softParticleTex = tex;
            return _softParticleTex;
        }

        private ParticleSystem CreateBurstVfx(string vfxName, Vector3 localPos, Color col, float coneRotX, float speed, int burstCount, bool loopTrail)
        {
            GameObject vfxGo = new GameObject(vfxName);
            vfxGo.transform.SetParent(transform, false);
            vfxGo.transform.localPosition = localPos;
            ParticleSystem ps = vfxGo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.duration = loopTrail ? 1.0f : 0.40f;
            main.loop = loopTrail;
            main.startLifetime = loopTrail ? 0.45f : 0.50f;
            main.startSpeed = speed;
            main.startSize = loopTrail ? 0.42f : 0.55f;
            main.startColor = col;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            ParticleSystem.EmissionModule em = ps.emission;
            em.rateOverTime = loopTrail ? 34f : 0f;
            if (!loopTrail && burstCount > 0)
            {
                em.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, burstCount) });
            }

            ParticleSystem.ShapeModule sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = loopTrail ? 35f : 55f;
            sh.rotation = new Vector3(coneRotX, 0f, 0f);

            ParticleSystemRenderer pr = vfxGo.GetComponent<ParticleSystemRenderer>();
            if (pr != null)
            {
                Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (s != null)
                {
                    Material pMat = new Material(s);
                    pMat.SetFloat("_Surface", 1f);
                    pMat.SetFloat("_Blend", 2f);
                    pMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    pMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
                    pMat.SetInt("_ZWrite", 0);
                    pMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    pMat.renderQueue = 3000;
                    pMat.SetTexture("_BaseMap", GetSoftParticleTexture());
                    pr.sharedMaterial = pMat;
                }
            }
            return ps;
        }

        private static Transform FindDeepChild(Transform parent, string targetName)
        {
            if (parent.name == targetName) return parent;
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform found = FindDeepChild(parent.GetChild(i), targetName);
                if (found != null) return found;
            }
            return null;
        }
    }
}
