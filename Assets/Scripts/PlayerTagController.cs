using UnityEngine;
using UnityEngine.InputSystem;

namespace MinatoTag
{
    [RequireComponent(typeof(CharacterController))]
    public class PlayerTagController : MonoBehaviour
    {
        [Header("On-Foot Movement")]
        public float walkSpeed = 8.5f;
        public float normalJumpVelocity = 8.2f;
        public float gravity = -22.0f;

        [Header("15s Super Jump")]
        public float superJumpCooldown = 15.0f;
        public float superJumpVerticalVelocity = 34.5f;
        public float superJumpForwardBoost = 12.0f;

        [Header("City Playable Bounds")]
        public Vector2 boundsMin = new Vector2(-580f, -620f);
        public Vector2 boundsMax = new Vector2(560f, 620f);

        private CharacterController _cc;
        private Transform _runnerVisual;
        private Transform _armL, _armR, _legL, _legR;
        private Quaternion _armLBase, _armRBase, _legLBase, _legRBase;

        private VehicleMount _currentVehicle;
        private VehicleMount _nearestVehicle;
        private float _forwardSpeed;
        private float _verticalVelocity;
        private Vector3 _airHorizontalVelocity;
        private float _superJumpTimer;
        private float _walkCycle;

        private Vector2 _touchMove;
        private bool _jumpQueued;
        private bool _superJumpQueued;
        private bool _toggleVehicleQueued;
        private bool _isPlaying;

        private ParticleSystem _jumpVfx;

        public bool IsRiding => _currentVehicle != null;
        public VehicleMount CurrentVehicle => _currentVehicle;
        public VehicleMount NearestMountable => _nearestVehicle;
        public float CurrentSpeedMetersPerSec => IsRiding ? Mathf.Abs(_forwardSpeed) : new Vector3(_cc.velocity.x, 0f, _cc.velocity.z).magnitude;
        public float SuperJumpCooldownRemaining => _superJumpTimer;
        public float SuperJumpReadyRatio => superJumpCooldown <= 0f ? 1f : 1f - Mathf.Clamp01(_superJumpTimer / superJumpCooldown);
        public bool IsSuperJumpReady => _superJumpTimer <= 0.01f;
        public bool IsGrounded => _cc != null && _cc.isGrounded;
        public string CurrentModeLabel => _currentVehicle == null ? "FOOT" : (_currentVehicle.kind == VehicleKind.Car ? "CAR" : "BIKE");

        private void Awake()
        {
            _cc = GetComponent<CharacterController>();
            ConfigureFootCollider();
            SetupJumpVFX();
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
        }

        public void SetPlaying(bool playing)
        {
            _isPlaying = playing;
            if (!playing)
            {
                _touchMove = Vector2.zero;
                _jumpQueued = false;
                _superJumpQueued = false;
                _toggleVehicleQueued = false;
            }
        }

        public void ResetState(Vector3 spawnPos)
        {
            if (_currentVehicle != null)
            {
                DismountVehicle(false);
            }
            _cc.enabled = false;
            transform.position = spawnPos;
            transform.rotation = Quaternion.identity;
            _cc.enabled = true;

            _forwardSpeed = 0f;
            _verticalVelocity = 0f;
            _airHorizontalVelocity = Vector3.zero;
            _superJumpTimer = 0f;
            _touchMove = Vector2.zero;
            ConfigureFootCollider();
            ResetLimbs();
        }

        public void SetTouchMove(Vector2 move) { _touchMove = Vector2.ClampMagnitude(move, 1f); }
        public void RequestJump() { _jumpQueued = true; }
        public void RequestSuperJump() { _superJumpQueued = true; }
        public void RequestToggleVehicle() { _toggleVehicleQueued = true; }

        private void Update()
        {
            if (!_isPlaying)
            {
                UpdateNearestVehiclePrompt();
                return;
            }

            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (_superJumpTimer > 0f)
            {
                _superJumpTimer = Mathf.Max(0f, _superJumpTimer - dt);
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
                else if (_nearestVehicle != null)
                {
                    MountVehicle(_nearestVehicle);
                }
            }

            Vector2 moveInput = GetCombinedMoveInput();

            if (_superJumpQueued)
            {
                _superJumpQueued = false;
                TrySuperJump(moveInput);
            }

            if (_currentVehicle != null)
            {
                UpdateVehicleMovement(moveInput, dt);
            }
            else
            {
                UpdateFootMovement(moveInput, dt);
            }

            _jumpQueued = false;
            ClampToCityArena();
        }

        private void ReadKeyboardInputs()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (kb.spaceKey.wasPressedThisFrame) _jumpQueued = true;
            if (kb.leftShiftKey.wasPressedThisFrame || kb.qKey.wasPressedThisFrame) _superJumpQueued = true;
            if (kb.eKey.wasPressedThisFrame || kb.fKey.wasPressedThisFrame) _toggleVehicleQueued = true;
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
            return (fwd * input.y + right * input.x);
        }

        private void UpdateFootMovement(Vector2 moveInput, float dt)
        {
            Vector3 desiredDir = GetCameraRelativeDirection(moveInput);
            if (_cc.isGrounded)
            {
                if (_verticalVelocity < 0f) _verticalVelocity = -3.0f;

                if (_jumpQueued)
                {
                    _verticalVelocity = normalJumpVelocity;
                    if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.PlayJump();
                }

                Vector3 targetHoriz = desiredDir * walkSpeed;
                _airHorizontalVelocity = Vector3.MoveTowards(_airHorizontalVelocity, targetHoriz, 48f * dt);
            }
            else
            {
                Vector3 airControl = desiredDir * walkSpeed;
                float controlRate = _airHorizontalVelocity.magnitude > walkSpeed + 1f ? 9f : 22f;
                _airHorizontalVelocity = Vector3.MoveTowards(_airHorizontalVelocity, airControl, controlRate * dt);
            }

            if (desiredDir.sqrMagnitude > 0.01f)
            {
                Quaternion targetRot = Quaternion.LookRotation(desiredDir, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, 720f * dt);
            }

            _verticalVelocity += gravity * dt;
            Vector3 motion = (_airHorizontalVelocity + Vector3.up * _verticalVelocity) * dt;
            _cc.Move(motion);

            AnimateRunnerLimbs(_airHorizontalVelocity.magnitude, _cc.isGrounded, dt);
        }

        private void UpdateVehicleMovement(Vector2 moveInput, float dt)
        {
            VehicleMount v = _currentVehicle;
            Vector3 desiredDir = GetCameraRelativeDirection(moveInput);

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
                    float targetSpd = v.maxSpeed * inputMag;
                    float accelRate = targetSpd > _forwardSpeed ? v.acceleration : v.brakeDecel;
                    _forwardSpeed = Mathf.MoveTowards(_forwardSpeed, targetSpd, accelRate * dt);
                    steerSignal = Mathf.Clamp(signedAngle / 45f, -1f, 1f);
                }
            }
            else
            {
                float coastDecel = v.kind == VehicleKind.Car ? 7.5f : 11.0f;
                _forwardSpeed = Mathf.MoveTowards(_forwardSpeed, 0f, coastDecel * dt);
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

        public bool TrySuperJump(Vector2 moveInput)
        {
            if (_superJumpTimer > 0.01f) return false;

            if (_currentVehicle != null)
            {
                DismountVehicle(false);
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
            if (v == null || v.isOccupied) return;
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

            Vector3 exitPos = transform.position + transform.right * (v.kind == VehicleKind.Car ? 2.1f : 1.15f);
            if (Physics.CheckSphere(exitPos + Vector3.up * 0.9f, 0.45f, 1 << 6))
            {
                exitPos = transform.position - transform.right * (v.kind == VehicleKind.Car ? 2.1f : 1.15f);
            }
            if (Physics.CheckSphere(exitPos + Vector3.up * 0.9f, 0.45f, 1 << 6))
            {
                exitPos = transform.position + Vector3.up * 1.4f;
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
            _cc.stepOffset = 0.45f;
            _cc.slopeLimit = 50f;
        }

        private void UpdateNearestVehiclePrompt()
        {
            VehicleMount best = null;
            if (_currentVehicle == null)
            {
                float bestDist = 5.0f;
                foreach (VehicleMount v in TagGameManager.AllVehicles)
                {
                    if (v == null || v.isOccupied) continue;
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

            if (p.y < -10f)
            {
                p.y = 35f;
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

        private void SetupJumpVFX()
        {
            GameObject vfxGo = new GameObject("SuperJumpVFX");
            vfxGo.transform.SetParent(transform, false);
            vfxGo.transform.localPosition = new Vector3(0f, 0.3f, 0f);
            _jumpVfx = vfxGo.AddComponent<ParticleSystem>();
            _jumpVfx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = _jumpVfx.main;
            main.playOnAwake = false;
            main.duration = 0.45f;
            main.loop = false;
            main.startLifetime = 0.55f;
            main.startSpeed = 7.5f;
            main.startSize = 0.45f;
            main.startColor = new Color(0.25f, 0.90f, 1.0f, 1.0f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            ParticleSystem.EmissionModule em = _jumpVfx.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, 28) });
            ParticleSystem.ShapeModule sh = _jumpVfx.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 55f;
            sh.rotation = new Vector3(90f, 0f, 0f);
            ParticleSystemRenderer pr = vfxGo.GetComponent<ParticleSystemRenderer>();
            if (pr != null)
            {
                Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (s != null) pr.sharedMaterial = new Material(s);
            }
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
