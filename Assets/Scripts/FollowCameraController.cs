using UnityEngine;
using UnityEngine.InputSystem;

namespace MinatoTag
{
    public class FollowCameraController : MonoBehaviour
    {
        public PlayerTagController target;
        public LayerMask collisionMask = (1 << 6) | (1 << 7);

        private float _yaw = 0f;
        private float _pitch = 22f;
        private float _currentDist = 7.5f;
        private float _currentHeight = 2.4f;
        private float _lastDragTime = -10f;
        private Camera _cam;
        private bool _overviewMode = true;

        private void Awake()
        {
            _cam = GetComponent<Camera>();
        }

        public void SetOverviewMode(bool overview)
        {
            _overviewMode = overview;
            if (!overview && target != null)
            {
                _yaw = target.transform.eulerAngles.y;
                _pitch = 22f;
                Vector3 focus = target.transform.position + Vector3.up * 2.4f;
                Quaternion orbit = Quaternion.Euler(_pitch, _yaw, 0f);
                transform.position = focus - (orbit * Vector3.forward) * 7.2f;
                transform.LookAt(focus, Vector3.up);
            }
        }

        public void AddLookDelta(Vector2 delta)
        {
            _yaw += delta.x * 0.25f;
            _pitch = Mathf.Clamp(_pitch - delta.y * 0.20f, 6f, 68f);
            _lastDragTime = Time.unscaledTime;
        }

        private void LateUpdate()
        {
            if (_overviewMode)
            {
                float t = Time.unscaledTime * 0.12f;
                Vector3 towerCenter = new Vector3(-70f, 115f, -490f);
                float radius = 340f;
                Vector3 camPos = new Vector3(
                    towerCenter.x + Mathf.Sin(t) * radius,
                    195f + Mathf.Sin(t * 1.4f) * 20f,
                    towerCenter.z + Mathf.Cos(t) * radius
                );
                transform.position = camPos;
                transform.LookAt(new Vector3(-20f, 75f, -240f), Vector3.up);
                if (_cam != null) _cam.fieldOfView = 58f;
                return;
            }

            if (target == null) return;

            float dt = Mathf.Min(Time.deltaTime, 0.05f);

            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.isPressed)
            {
                AddLookDelta(mouse.delta.ReadValue());
            }

            if (Time.unscaledTime - _lastDragTime > 1.2f && target.CurrentSpeedMetersPerSec > 2.5f)
            {
                float targetYaw = target.transform.eulerAngles.y;
                float alignRate = target.IsRiding || target.IsFlying ? 2.4f : 1.0f;
                _yaw = Mathf.LerpAngle(_yaw, targetYaw, 1f - Mathf.Exp(-alignRate * dt));
            }

            float desiredDist = 7.2f;
            float desiredHeight = 2.4f;
            float desiredFov = 58f;
            if (target.IsFlying)
            {
                desiredDist = 10.6f;
                desiredHeight = 2.9f;
                desiredFov = 68f;
            }
            else if (target.CurrentVehicle != null)
            {
                if (target.CurrentVehicle.kind == VehicleKind.Car)
                {
                    desiredDist = 11.8f;
                    desiredHeight = 3.6f;
                    desiredFov = 68f;
                }
                else
                {
                    desiredDist = 8.6f;
                    desiredHeight = 2.8f;
                    desiredFov = 62f;
                }
            }
            else if (!target.IsGrounded && target.transform.position.y > 12f)
            {
                desiredDist += 2.4f;
            }

            if (target.IsDashing)
            {
                desiredFov += 7f;
            }

            _currentDist = Mathf.Lerp(_currentDist, desiredDist, 1f - Mathf.Exp(-6f * dt));
            _currentHeight = Mathf.Lerp(_currentHeight, desiredHeight, 1f - Mathf.Exp(-6f * dt));
            if (_cam != null)
            {
                _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, desiredFov, 1f - Mathf.Exp(-6f * dt));
            }

            Vector3 focus = target.transform.position + Vector3.up * _currentHeight;
            Quaternion orbit = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 desiredCamPos = focus - (orbit * Vector3.forward) * _currentDist;

            Vector3 dir = desiredCamPos - focus;
            float dist = dir.magnitude;
            if (dist > 0.1f)
            {
                RaycastHit hit;
                if (Physics.SphereCast(focus, 0.35f, dir / dist, out hit, dist, collisionMask, QueryTriggerInteraction.Ignore))
                {
                    desiredCamPos = focus + (dir / dist) * Mathf.Max(1.2f, hit.distance - 0.25f);
                }
            }

            transform.position = Vector3.Lerp(transform.position, desiredCamPos, 1f - Mathf.Exp(-14f * dt));
            transform.LookAt(focus, Vector3.up);
        }
    }
}
