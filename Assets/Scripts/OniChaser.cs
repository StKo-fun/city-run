using UnityEngine;

namespace MinatoTag
{
    public class OniChaser : MonoBehaviour
    {
        public float chaseSpeed = 9.2f;
        public float catchRadiusFoot = 1.85f;
        public float catchRadiusVehicle = 2.35f;
        public LayerMask buildingMask = 1 << 6;
        public LayerMask groundMask = (1 << 6) | (1 << 7);

        private PlayerTagController _target;
        private Transform _armL, _armR, _legL, _legR;
        private Quaternion _armLBase, _armRBase, _legLBase, _legRBase;
        private Transform _beacon;
        private float _walkCycle;
        private float _verticalVelocity;
        private float _leapCooldown;
        private float _highTargetTimer;
        private float _stuckTimer;
        private Vector3 _lastPos;
        private float _evadeSign = 1f;
        private bool _active;

        public void Initialize(PlayerTagController target, GameObject runnerVisual)
        {
            _target = target;
            runnerVisual.transform.SetParent(transform, false);
            runnerVisual.transform.localPosition = Vector3.zero;
            runnerVisual.transform.localRotation = Quaternion.identity;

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

            _armL = FindDeepChild(runnerVisual.transform, "Arm_L");
            _armR = FindDeepChild(runnerVisual.transform, "Arm_R");
            _legL = FindDeepChild(runnerVisual.transform, "Leg_L");
            _legR = FindDeepChild(runnerVisual.transform, "Leg_R");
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
            _lastPos = transform.position;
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

            Vector3 toTarget = _target.transform.position - transform.position;
            float dist = toTarget.magnitude;

            float catchDist = (_target.IsRiding && _target.CurrentSpeedMetersPerSec < 8f)
                ? catchRadiusVehicle
                : catchRadiusFoot;
            if (dist <= catchDist)
            {
                TagGameManager.Instance.NotifyPlayerCaught();
                return;
            }

            Vector3 flatDir = new Vector3(toTarget.x, 0f, toTarget.z);
            if (flatDir.sqrMagnitude > 0.001f) flatDir.Normalize();
            else flatDir = transform.forward;

            // Whisker obstacle avoidance against buildings
            Vector3 steerDir = ComputeObstacleFreeDirection(flatDir);

            // Detect stuck & switch evade side
            if ((transform.position - _lastPos).sqrMagnitude < 0.02f * dt * 60f)
            {
                _stuckTimer += dt;
                if (_stuckTimer > 0.7f)
                {
                    _evadeSign = -_evadeSign;
                    _stuckTimer = 0f;
                }
            }
            else
            {
                _stuckTimer = 0f;
            }
            _lastPos = transform.position;

            // Rooftop pursuit leap if player camps high up
            if (_target.transform.position.y > transform.position.y + 4.0f)
            {
                _highTargetTimer += dt;
                if (_highTargetTimer > 6.0f && _leapCooldown <= 0f)
                {
                    _verticalVelocity = 24f;
                    _leapCooldown = 5.5f;
                    _highTargetTimer = 0f;
                }
            }
            else
            {
                _highTargetTimer = 0f;
            }

            if (steerDir.sqrMagnitude > 0.01f)
            {
                Quaternion look = Quaternion.LookRotation(steerDir, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, look, 540f * dt);
            }

            Vector3 nextPos = transform.position + steerDir * (chaseSpeed * dt);

            // Prevent walking through walls
            if (Physics.CheckSphere(nextPos + Vector3.up * 0.9f, 0.45f, buildingMask, QueryTriggerInteraction.Ignore))
            {
                Vector3 sideDir = Vector3.Cross(Vector3.up, flatDir) * _evadeSign;
                Vector3 altPos = transform.position + sideDir * (chaseSpeed * 0.85f * dt);
                if (!Physics.CheckSphere(altPos + Vector3.up * 0.9f, 0.45f, buildingMask, QueryTriggerInteraction.Ignore))
                {
                    nextPos = altPos;
                }
                else
                {
                    nextPos = transform.position;
                }
            }

            // Ground snap / gravity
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
                    // Step wall too steep -> don't teleport up skyscrapers instantly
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

            transform.position = nextPos;
            AnimateRun(dt);
        }

        private Vector3 ComputeObstacleFreeDirection(Vector3 desired)
        {
            Vector3 origin = transform.position + Vector3.up * 0.9f;
            if (!Physics.Raycast(origin, desired, 3.2f, buildingMask, QueryTriggerInteraction.Ignore))
            {
                return desired;
            }

            float[] angles = new float[] { 35f, -35f, 70f, -70f, 110f, -110f };
            for (int i = 0; i < angles.Length; i++)
            {
                float a = angles[i] * _evadeSign;
                Vector3 test = Quaternion.Euler(0f, a, 0f) * desired;
                if (!Physics.Raycast(origin, test, 3.6f, buildingMask, QueryTriggerInteraction.Ignore))
                {
                    return test.normalized;
                }
            }
            return Quaternion.Euler(0f, 90f * _evadeSign, 0f) * desired;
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
