using UnityEngine;

namespace MinatoTag
{
    public enum VehicleKind
    {
        Car,
        Bicycle
    }

    public class VehicleMount : MonoBehaviour
    {
        public VehicleKind kind = VehicleKind.Car;
        public float maxSpeed = 30f;
        public float acceleration = 16f;
        public float brakeDecel = 26f;
        public float turnRate = 62f;
        public float minSpeedForTurn = 2.5f;
        public float controllerRadius = 1.15f;
        public float controllerHeight = 1.45f;
        public float visualTiltAngle = 0f;
        public Vector3 seatLocalPos = new Vector3(0f, 0.55f, 0.05f);
        public bool isOccupied;
        public bool isOccupiedByOni;

        public bool IsBusy => isOccupied || isOccupiedByOni;

        private Transform _modelRoot;
        private Quaternion _modelBaseRot = Quaternion.identity;

        private Transform _wheelFL;
        private Transform _wheelFR;
        private Transform _wheelRL;
        private Transform _wheelRR;
        private Quaternion _wflBase, _wfrBase, _wrlBase, _wrrBase;

        private Transform _bikeHandlebar;
        private Transform _bikeWheelF;
        private Transform _bikeWheelR;
        private Quaternion _hbBase, _bwfBase, _bwrBase;

        private float _wheelSpinDeg;
        private float _currentSteerDeg;
        private float _currentTiltDeg;
        private GameObject _highlightRing;

        private void Awake()
        {
            _modelRoot = transform.Find("Model");
            if (_modelRoot != null) _modelBaseRot = _modelRoot.localRotation;

            Transform seat = FindDeepChild(transform, "Seat_Point");
            if (seat != null)
            {
                seatLocalPos = transform.InverseTransformPoint(seat.position);
            }

            if (kind == VehicleKind.Car)
            {
                _wheelFL = FindDeepChild(transform, "Wheel_FL");
                _wheelFR = FindDeepChild(transform, "Wheel_FR");
                _wheelRL = FindDeepChild(transform, "Wheel_RL");
                _wheelRR = FindDeepChild(transform, "Wheel_RR");
                if (_wheelFL != null) _wflBase = _wheelFL.localRotation;
                if (_wheelFR != null) _wfrBase = _wheelFR.localRotation;
                if (_wheelRL != null) _wrlBase = _wheelRL.localRotation;
                if (_wheelRR != null) _wrrBase = _wheelRR.localRotation;
            }
            else
            {
                _bikeHandlebar = FindDeepChild(transform, "Bike_Handlebar");
                _bikeWheelF = FindDeepChild(transform, "Bike_Wheel_Front");
                _bikeWheelR = FindDeepChild(transform, "Bike_Wheel_Rear");
                if (_bikeHandlebar != null) _hbBase = _bikeHandlebar.localRotation;
                if (_bikeWheelF != null) _bwfBase = _bikeWheelF.localRotation;
                if (_bikeWheelR != null) _bwrBase = _bikeWheelR.localRotation;
            }

            CreateHighlightRing();
        }

        private void CreateHighlightRing()
        {
            _highlightRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            _highlightRing.name = "MountRing";
            Destroy(_highlightRing.GetComponent<Collider>());
            _highlightRing.transform.SetParent(transform, false);
            float diameter = kind == VehicleKind.Car ? 4.4f : 2.2f;
            _highlightRing.transform.localScale = new Vector3(diameter, 0.03f, diameter);
            _highlightRing.transform.localPosition = new Vector3(0f, 0.08f, 0f);

            Renderer r = _highlightRing.GetComponent<Renderer>();
            if (r != null)
            {
                Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
                Material mat = urpLit != null ? new Material(urpLit) : new Material(r.sharedMaterial);
                Color ringCol = kind == VehicleKind.Car
                    ? new Color(1.0f, 0.85f, 0.15f, 1.0f)
                    : new Color(0.20f, 0.95f, 0.65f, 1.0f);
                mat.SetColor("_BaseColor", ringCol);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", ringCol * 1.4f);
                r.sharedMaterial = mat;
            }
            _highlightRing.SetActive(false);
        }

        public void SetPromptHighlighted(bool active)
        {
            if (_highlightRing != null && _highlightRing.activeSelf != active)
            {
                _highlightRing.SetActive(active);
            }
        }

        public void ClearOccupancy()
        {
            isOccupied = false;
            isOccupiedByOni = false;
            SetPromptHighlighted(false);
            ResetVisualTilt();
            transform.SetParent(null, true);
        }

        public void SetBodyColor(Color bodyColor)
        {
            string targetPart = kind == VehicleKind.Car ? "Car_Body" : "Bike_Frame";
            Transform part = FindDeepChild(transform, targetPart);
            if (part == null) return;
            Renderer r = part.GetComponent<Renderer>();
            if (r == null) return;
            MaterialPropertyBlock mpb = new MaterialPropertyBlock();
            r.GetPropertyBlock(mpb);
            mpb.SetColor("_BaseColor", bodyColor);
            r.SetPropertyBlock(mpb);
        }

        public void UpdateVisuals(float forwardSpeed, float steerInput, float dt)
        {
            float wheelRadius = 0.34f;
            _wheelSpinDeg = (_wheelSpinDeg + (forwardSpeed / wheelRadius) * Mathf.Rad2Deg * dt) % 360f;
            float maxSteer = kind == VehicleKind.Car ? 26f : 32f;
            _currentSteerDeg = Mathf.Lerp(_currentSteerDeg, steerInput * maxSteer, 1f - Mathf.Exp(-12f * dt));

            if (kind == VehicleKind.Car)
            {
                if (_wheelFL != null) _wheelFL.localRotation = _wflBase * Quaternion.Euler(0f, 0f, -_currentSteerDeg) * Quaternion.Euler(_wheelSpinDeg, 0f, 0f);
                if (_wheelFR != null) _wheelFR.localRotation = _wfrBase * Quaternion.Euler(0f, 0f, -_currentSteerDeg) * Quaternion.Euler(_wheelSpinDeg, 0f, 0f);
                if (_wheelRL != null) _wheelRL.localRotation = _wrlBase * Quaternion.Euler(_wheelSpinDeg, 0f, 0f);
                if (_wheelRR != null) _wheelRR.localRotation = _wrrBase * Quaternion.Euler(_wheelSpinDeg, 0f, 0f);
            }
            else
            {
                if (_bikeHandlebar != null) _bikeHandlebar.localRotation = _hbBase * Quaternion.Euler(0f, 0f, -_currentSteerDeg);
                if (_bikeWheelF != null) _bikeWheelF.localRotation = _bwfBase * Quaternion.Euler(_wheelSpinDeg, 0f, 0f);
                if (_bikeWheelR != null) _bikeWheelR.localRotation = _bwrBase * Quaternion.Euler(_wheelSpinDeg, 0f, 0f);

                float speedWeight = Mathf.Clamp01(Mathf.Abs(forwardSpeed) / 8f);
                float targetTilt = -steerInput * visualTiltAngle * speedWeight;
                _currentTiltDeg = Mathf.Lerp(_currentTiltDeg, targetTilt, 1f - Mathf.Exp(-10f * dt));
                if (_modelRoot != null)
                {
                    _modelRoot.localRotation = Quaternion.Euler(0f, 0f, _currentTiltDeg) * _modelBaseRot;
                }
            }
        }

        public void ResetVisualTilt()
        {
            _currentTiltDeg = 0f;
            _currentSteerDeg = 0f;
            if (_modelRoot != null) _modelRoot.localRotation = _modelBaseRot;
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
