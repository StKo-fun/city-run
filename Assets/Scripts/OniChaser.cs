using UnityEngine;

namespace MinatoTag
{
    public class OniChaser : MonoBehaviour
    {
        public float chaseSpeed = 9.2f;
        public float catchRadiusFoot = 1.85f;
        public float catchRadiusVehicle = 2.45f;
        public LayerMask buildingMask = 1 << 6;
        public LayerMask groundMask = (1 << 6) | (1 << 7);

        private PlayerTagController _target;
        private Transform _visualRoot;
        private Transform _armL, _armR, _legL, _legR;
        private Quaternion _armLBase, _armRBase, _legLBase, _legRBase;
        private Transform _beacon;

        private VehicleMount _currentVehicle;
        private VehicleMount _seekVehicle;
        private float _seekCooldown;
        private float _driveSpeed;

        private float _walkCycle;
        private float _verticalVelocity;
        private float _leapCooldown;
        private float _highTargetTimer;
        private float _stuckTimer;
        private Vector3 _lastPos;
        private float _evadeSign = 1f;
        private bool _active;

        public bool IsRiding => _currentVehicle != null;

        public void Initialize(PlayerTagController target, GameObject runnerVisual)
        {
            _target = target;
            _visualRoot = runnerVisual.transform;
            _visualRoot.SetParent(transform, false);
            _visualRoot.localPosition = Vector3.zero;
            _visualRoot.localRotation = Quaternion.identity;

            // Crimson tint on shirt & cap
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            Renderer[] rends = runnerVisual.GetComponentsInChildren<Renderer>();
            for (int i = 0; i < rends.Length; i++)
            {
                string n = rends[i].gameObject.name;
                if (n == "Torso" || n == "Arm_L" || n == "Arm_R" || n == "Cap")
                {
                    MaterialPropertyBlock mpb = new MaterialPropertyBlock();
                    rends[i].GetPropertyBlock(mpb);
                    mpb.SetColor("_BaseColor", new Color(0.92f, 0.12f, 0.14f, 1f));
                    rends[i].SetPropertyBlock(mpb);
                }
            }

            _armL = FindDeepChild(_visualRoot, "Arm_L");
            _armR = FindDeepChild(_visualRoot, "Arm_R");
            _legL = FindDeepChild(_visualRoot, "Leg_L");
            _legR = FindDeepChild(_visualRoot, "Leg_R");
            if (_armL != null) _armLBase = _armL.localRotation;
            if (_armR != null) _armRBase = _armR.localRotation;
            if (_legL != null) _legLBase = _legL.localRotation;
            if (_legR != null) _legRBase = _legR.localRotation;

            // Floating crimson Oni beacon
            GameObject beaconGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            beaconGo.name = "OniBeacon";
            Destroy(beaconGo.GetComponent<Collider>());
            beaconGo.transform.SetParent(transform, false);
            beaconGo.transform.localPosition = new Vector3(0f, 2.45f, 0f);
            beaconGo.transform.localScale = Vector3.one * 0.55f;
            Renderer br = beaconGo.GetComponent<Renderer>();
            if (br != null && urpLit != null)
            {
                Material bm = new Material(urpLit);
                Color red = new Color(1.0f, 0.15f, 0.12f, 1f);
                bm.SetColor("_BaseColor", red);
                bm.EnableKeyword("_EMISSION");
                bm.SetColor("_EmissionColor", red * 2.5f);
                br.sharedMaterial = bm;
            }
            _beacon = beaconGo.transform;
            _lastPos = transform.position;
        }

        public void SetActive(bool active)
        {
            _active = active;
            _verticalVelocity = 0f;
            _highTargetTimer = 0f;
            _stuckTimer = 0f;
            _driveSpeed = 0f;
            _lastPos = transform.position;
        }

        public void ResetAndDismount()
        {
            if (_currentVehicle != null)
            {
                DismountVehicle();
            }
            _seekVehicle = null;
            _seekCooldown = 0f;
            _driveSpeed = 0f;
            _verticalVelocity = 0f;
            _stuckTimer = 0f;
            _highTargetTimer = 0f;
        }

        private void Update()
        {
            if (_beacon != null)
            {
                float pulse = 0.5f + 0.12f * Mathf.Sin(Time.unscaledTime * 7f);
                _beacon.localScale = Vector3.one * pulse;
            }

            if (!_active || _target == null) return;

            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (_leapCooldown > 0f) _leapCooldown -= dt;
            if (_seekCooldown > 0f) _seekCooldown -= dt;

            Vector3 toTarget = _target.transform.position - transform.position;
            float dist = toTarget.magnitude;

            float catchDist = (IsRiding || (_target.IsRiding && _target.CurrentSpeedMetersPerSec < 8f))
                ? catchRadiusVehicle
                : catchRadiusFoot;
            if (dist <= catchDist)
            {
                TagGameManager.Instance.NotifyPlayerCaught();
                return;
            }

            // Decide whether to seek, mount, or dismount a vehicle
            UpdateVehicleAI(dist, toTarget.y, dt);

            Vector3 goalPos = (_currentVehicle == null && _seekVehicle != null && !_seekVehicle.IsBusy)
                ? _seekVehicle.transform.position
                : _target.transform.position;

            Vector3 toGoal = goalPos - transform.position;
            Vector3 flatDir = new Vector3(toGoal.x, 0f, toGoal.z);
            if (flatDir.sqrMagnitude > 0.001f) flatDir.Normalize();
            else flatDir = transform.forward;

            float activeRadius = (_currentVehicle != null && _currentVehicle.kind == VehicleKind.Car) ? 1.15f : 0.48f;
            float rayLook = _currentVehicle != null ? 5.5f : 3.2f;
            Vector3 steerDir = ComputeObstacleFreeDirection(flatDir, rayLook);

            // Detect stuck & switch evade side (or dismount vehicle if jammed)
            if ((transform.position - _lastPos).sqrMagnitude < 0.02f * dt * 60f)
            {
                _stuckTimer += dt;
                if (_stuckTimer > 0.75f)
                {
                    _evadeSign = -_evadeSign;
                    if (_currentVehicle != null && _stuckTimer > 1.55f)
                    {
                        DismountVehicle();
                        _seekCooldown = 6f;
                    }
                    else if (_currentVehicle == null && _seekVehicle != null && _stuckTimer > 1.4f)
                    {
                        _seekVehicle = null;
                        _seekCooldown = 5f;
                    }
                    if (_stuckTimer > 1.6f) _stuckTimer = 0f;
                }
            }
            else
            {
                _stuckTimer = 0f;
            }
            _lastPos = transform.position;

            // Rooftop pursuit leap if player camps high up on foot
            if (_currentVehicle == null && _target.transform.position.y > transform.position.y + 4.0f)
            {
                _highTargetTimer += dt;
                if (_highTargetTimer > 5.5f && _leapCooldown <= 0f)
                {
                    _verticalVelocity = 25f;
                    _leapCooldown = 5.5f;
                    _highTargetTimer = 0f;
                }
            }
            else
            {
                _highTargetTimer = 0f;
            }

            float moveSpeed;
            if (_currentVehicle != null)
            {
                float maxV = _currentVehicle.kind == VehicleKind.Car ? 21.5f : 13.8f;
                float accel = _currentVehicle.kind == VehicleKind.Car ? 13.5f : 18.0f;
                float turnSpd = _currentVehicle.kind == VehicleKind.Car ? 105f : 220f;
                float signed = Vector3.SignedAngle(transform.forward, steerDir, Vector3.up);
                float steerSig = Mathf.Clamp(signed / 40f, -1f, 1f);

                _driveSpeed = Mathf.MoveTowards(_driveSpeed, maxV, accel * dt);
                Quaternion targetRot = Quaternion.LookRotation(steerDir, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, turnSpd * dt);
                _currentVehicle.UpdateVisuals(_driveSpeed, steerSig, dt);
                moveSpeed = _driveSpeed;
            }
            else
            {
                if (steerDir.sqrMagnitude > 0.01f)
                {
                    Quaternion look = Quaternion.LookRotation(steerDir, Vector3.up);
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, look, 540f * dt);
                }
                moveSpeed = chaseSpeed;
            }

            Vector3 forwardMove = _currentVehicle != null ? transform.forward : steerDir;
            Vector3 nextPos = transform.position + forwardMove * (moveSpeed * dt);

            if (Physics.CheckSphere(nextPos + Vector3.up * 0.9f, activeRadius, buildingMask, QueryTriggerInteraction.Ignore))
            {
                Vector3 sideDir = Vector3.Cross(Vector3.up, flatDir) * _evadeSign;
                Vector3 altPos = transform.position + sideDir * (moveSpeed * 0.65f * dt);
                if (!Physics.CheckSphere(altPos + Vector3.up * 0.9f, activeRadius, buildingMask, QueryTriggerInteraction.Ignore))
                {
                    nextPos = altPos;
                }
                else
                {
                    nextPos = transform.position;
                    _driveSpeed *= 0.4f;
                }
            }

            // Ground snap / gravity + under-road protection
            bool prevBack = Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces = true;
            RaycastHit roadUp;
            bool underRoad = Physics.Raycast(nextPos + Vector3.up * 0.4f, Vector3.up, out roadUp, 5.5f, 1 << 7, QueryTriggerInteraction.Ignore)
                && roadUp.collider.name.StartsWith("Road_") && Vector3.Dot(roadUp.normal, Vector3.up) > 0.35f;
            Physics.queriesHitBackfaces = prevBack;

            if (underRoad)
            {
                nextPos.y = roadUp.point.y + 0.08f;
                _verticalVelocity = 0f;
            }
            else
            {
                RaycastHit gHit;
                float rayOriginY = nextPos.y + 3.0f;
                bool grounded = Physics.Raycast(new Vector3(nextPos.x, rayOriginY, nextPos.z), Vector3.down, out gHit, 40f, groundMask, QueryTriggerInteraction.Ignore);

                if (_verticalVelocity > 0.1f)
                {
                    _verticalVelocity -= 22f * dt;
                    nextPos.y += _verticalVelocity * dt;
                    if (grounded && nextPos.y <= gHit.point.y)
                    {
                        nextPos.y = gHit.point.y;
                        _verticalVelocity = 0f;
                    }
                }
                else if (grounded)
                {
                    float dy = gHit.point.y - nextPos.y;
                    if (dy > 2.0f)
                    {
                        nextPos.x = transform.position.x;
                        nextPos.z = transform.position.z;
                    }
                    else
                    {
                        nextPos.y = Mathf.Lerp(nextPos.y, gHit.point.y, 1f - Mathf.Exp(-18f * dt));
                    }
                }
                else
                {
                    _verticalVelocity -= 22f * dt;
                    nextPos.y += _verticalVelocity * dt;
                }
            }

            transform.position = nextPos;
            if (_currentVehicle != null)
            {
                PoseRiderLimbs();
            }
            else
            {
                AnimateRun(dt);
            }
        }

        private void UpdateVehicleAI(float distToPlayer, float targetDy, float dt)
        {
            if (_currentVehicle != null)
            {
                // Dismount to chase on foot if target climbs onto a rooftop or is cornered nearby
                if (targetDy > 4.5f || (distToPlayer < 11f && !_target.IsRiding))
                {
                    DismountVehicle();
                    _seekCooldown = 5.0f;
                }
                return;
            }

            if (_seekVehicle != null)
            {
                if (_seekVehicle.IsBusy || targetDy > 5.0f || distToPlayer < 14f)
                {
                    _seekVehicle = null;
                    return;
                }
                if (Vector3.Distance(transform.position, _seekVehicle.transform.position) <= 3.0f)
                {
                    MountVehicle(_seekVehicle);
                    _seekVehicle = null;
                    return;
                }
            }

            if (_seekVehicle == null && _seekCooldown <= 0f && targetDy < 4.5f && (distToPlayer > 22f || _target.IsRiding))
            {
                _seekCooldown = 0.45f;
                VehicleMount best = null;
                float bestScore = 999f;
                for (int i = 0; i < TagGameManager.AllVehicles.Count; i++)
                {
                    VehicleMount v = TagGameManager.AllVehicles[i];
                    if (v == null || v.IsBusy) continue;
                    float dv = Vector3.Distance(transform.position, v.transform.position);
                    if (dv > 38f) continue;
                    if (Physics.Linecast(transform.position + Vector3.up * 1.0f, v.transform.position + Vector3.up * 1.0f, buildingMask, QueryTriggerInteraction.Ignore))
                    {
                        continue;
                    }
                    float score = dv - (v.kind == VehicleKind.Car && distToPlayer > 40f ? 8f : 0f);
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = v;
                    }
                }
                _seekVehicle = best;
            }
        }

        private void MountVehicle(VehicleMount v)
        {
            if (v == null || v.IsBusy) return;
            _currentVehicle = v;
            v.isOccupiedByOni = true;
            _driveSpeed = 4f;
            transform.position = v.transform.position;
            transform.rotation = v.transform.rotation;
            v.transform.SetParent(transform, false);
            v.transform.localPosition = Vector3.zero;
            v.transform.localRotation = Quaternion.identity;

            if (_visualRoot != null)
            {
                _visualRoot.localPosition = v.seatLocalPos - new Vector3(0f, 0.55f, 0f);
                _visualRoot.localRotation = Quaternion.identity;
            }
            if (_beacon != null)
            {
                _beacon.localPosition = new Vector3(0f, 2.75f, 0f);
            }
        }

        private void DismountVehicle()
        {
            if (_currentVehicle == null) return;
            VehicleMount v = _currentVehicle;
            _currentVehicle = null;
            v.isOccupiedByOni = false;
            v.ResetVisualTilt();
            v.transform.SetParent(null, true);
            _driveSpeed = 0f;

            Vector3 exitPos = transform.position + transform.right * (v.kind == VehicleKind.Car ? 2.0f : 1.1f);
            if (Physics.CheckSphere(exitPos + Vector3.up * 0.9f, 0.45f, buildingMask, QueryTriggerInteraction.Ignore))
            {
                exitPos = transform.position + Vector3.up * 1.2f;
            }
            transform.position = exitPos;

            if (_visualRoot != null)
            {
                _visualRoot.localPosition = Vector3.zero;
                _visualRoot.localRotation = Quaternion.identity;
            }
            if (_beacon != null)
            {
                _beacon.localPosition = new Vector3(0f, 2.45f, 0f);
            }
        }

        private Vector3 ComputeObstacleFreeDirection(Vector3 desired, float checkLen)
        {
            Vector3 origin = transform.position + Vector3.up * 0.9f;
            if (!Physics.Raycast(origin, desired, checkLen, buildingMask, QueryTriggerInteraction.Ignore))
            {
                return desired;
            }

            float[] angles = new float[] { 35f, -35f, 70f, -70f, 110f, -110f };
            for (int i = 0; i < angles.Length; i++)
            {
                float a = angles[i] * _evadeSign;
                Vector3 test = Quaternion.Euler(0f, a, 0f) * desired;
                if (!Physics.Raycast(origin, test, checkLen + 0.5f, buildingMask, QueryTriggerInteraction.Ignore))
                {
                    return test.normalized;
                }
            }
            return Quaternion.Euler(0f, 90f * _evadeSign, 0f) * desired;
        }

        private void PoseRiderLimbs()
        {
            if (_legL != null) _legL.localRotation = _legLBase * Quaternion.Euler(-65f, 0f, 0f);
            if (_legR != null) _legR.localRotation = _legRBase * Quaternion.Euler(-65f, 0f, 0f);
            if (_armL != null) _armL.localRotation = _armLBase * Quaternion.Euler(-48f, 0f, 0f);
            if (_armR != null) _armR.localRotation = _armRBase * Quaternion.Euler(-48f, 0f, 0f);
        }

        private void AnimateRun(float dt)
        {
            _walkCycle += dt * chaseSpeed * 1.9f;
            float swing = Mathf.Sin(_walkCycle) * 46f;
            if (_legL != null) _legL.localRotation = _legLBase * Quaternion.Euler(swing, 0f, 0f);
            if (_legR != null) _legR.localRotation = _legRBase * Quaternion.Euler(-swing, 0f, 0f);
            if (_armL != null) _armL.localRotation = _armLBase * Quaternion.Euler(-swing * 0.9f, 0f, 0f);
            if (_armR != null) _armR.localRotation = _armRBase * Quaternion.Euler(swing * 0.9f, 0f, 0f);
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
