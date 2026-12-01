using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace MinatoTag
{
    public class MobileTouchHUD : MonoBehaviour
    {
        private PlayerTagController _player;
        private FollowCameraController _camCtrl;
        private Font _font;

        private Text _timerText;
        private Text _statusText;
        private Text _oniText;
        private Image _oniBannerBg;

        private Button _superJumpBtn;
        private Image _superJumpFill;
        private Text _superJumpLabel;

        private Button _jumpBtn;
        private Button _rideBtn;
        private Image _rideBtnBg;
        private Text _rideBtnLabel;

        private GameObject _titlePanel;
        private GameObject _resultPanel;
        private Text _resultTitle;
        private Text _resultSubtitle;

        private TouchJoystickWidget _joystick;

        private void Awake()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            EnsureEventSystem();
            BuildUI();
        }

        public void Bind(PlayerTagController player, FollowCameraController camCtrl)
        {
            _player = player;
            _camCtrl = camCtrl;
        }

        public void ShowTitle()
        {
            if (_titlePanel != null) _titlePanel.SetActive(true);
            if (_resultPanel != null) _resultPanel.SetActive(false);
        }

        public void ShowGameplay()
        {
            if (_titlePanel != null) _titlePanel.SetActive(false);
            if (_resultPanel != null) _resultPanel.SetActive(false);
        }

        public void ShowResult(bool won, float survivedSeconds, float maxAlt)
        {
            if (_titlePanel != null) _titlePanel.SetActive(false);
            if (_resultPanel != null) _resultPanel.SetActive(true);
            if (_resultTitle != null)
            {
                _resultTitle.text = won ? "ESCAPED!" : "CAUGHT!";
                _resultTitle.color = won ? new Color(0.25f, 0.95f, 0.55f) : new Color(1.0f, 0.30f, 0.28f);
            }
            if (_resultSubtitle != null)
            {
                _resultSubtitle.text = string.Format("TIME: {0:F1}s   |   PEAK HEIGHT: {1:F0}m", survivedSeconds, maxAlt);
            }
        }

        private void Update()
        {
            if (_player == null || TagGameManager.Instance == null) return;

            TagGameManager gm = TagGameManager.Instance;
            if (_joystick != null)
            {
                _player.SetTouchMove(_joystick.Value);
            }

            // Timer
            float rem = Mathf.Max(0f, gm.RemainingTime);
            int mins = Mathf.FloorToInt(rem / 60f);
            int secs = Mathf.FloorToInt(rem % 60f);
            if (_timerText != null)
            {
                _timerText.text = string.Format("{0:00}:{1:00}", mins, secs);
            }

            // Mode, Speed & Altitude
            float kmh = _player.CurrentSpeedMetersPerSec * 3.6f;
            float alt = Mathf.Max(0f, _player.transform.position.y);
            if (_statusText != null)
            {
                _statusText.text = string.Format("{0}  |  {1:0} km/h  |  ALT {2:0}m", _player.CurrentModeLabel, kmh, alt);
            }

            // Nearest Oni warning
            float oniDist = gm.NearestOniDistance;
            if (_oniText != null && _oniBannerBg != null)
            {
                _oniText.text = string.Format("ONI: {0:0}m", oniDist);
                bool danger = oniDist < 22f;
                _oniBannerBg.color = danger
                    ? new Color(0.85f, 0.12f, 0.12f, 0.88f)
                    : new Color(0.08f, 0.10f, 0.16f, 0.72f);
                if (danger && gm.State == TagGameManager.GameState.Playing && ProceduralSFX.Instance != null)
                {
                    ProceduralSFX.Instance.PlayOniAlert();
                }
            }

            // 15s Super Jump Button state
            if (_superJumpFill != null && _superJumpLabel != null && _superJumpBtn != null)
            {
                float ratio = _player.SuperJumpReadyRatio;
                _superJumpFill.fillAmount = ratio;
                if (_player.IsSuperJumpReady)
                {
                    _superJumpLabel.text = "SUPER\nJUMP\nREADY!";
                    _superJumpFill.color = new Color(0.10f, 0.82f, 0.96f, 0.92f);
                    _superJumpBtn.interactable = true;
                }
                else
                {
                    _superJumpLabel.text = string.Format("SUPER\nJUMP\n{0:0.0}s", _player.SuperJumpCooldownRemaining);
                    _superJumpFill.color = new Color(0.18f, 0.36f, 0.45f, 0.75f);
                    _superJumpBtn.interactable = false;
                }
            }

            // Contextual Ride / Exit button
            if (_rideBtn != null && _rideBtnBg != null && _rideBtnLabel != null)
            {
                if (_player.IsRiding)
                {
                    _rideBtn.gameObject.SetActive(true);
                    _rideBtnBg.color = new Color(0.95f, 0.45f, 0.12f, 0.92f);
                    _rideBtnLabel.text = "EXIT";
                }
                else if (_player.NearestMountable != null)
                {
                    _rideBtn.gameObject.SetActive(true);
                    bool isCar = _player.NearestMountable.kind == VehicleKind.Car;
                    _rideBtnBg.color = isCar
                        ? new Color(0.96f, 0.78f, 0.12f, 0.94f)
                        : new Color(0.18f, 0.85f, 0.52f, 0.94f);
                    _rideBtnLabel.text = isCar ? "RIDE\nCAR" : "RIDE\nBIKE";
                }
                else
                {
                    _rideBtn.gameObject.SetActive(false);
                }
            }

            if (_jumpBtn != null)
            {
                _jumpBtn.gameObject.SetActive(!_player.IsRiding);
            }
        }

        private void EnsureEventSystem()
        {
            EventSystem es = FindAnyObjectByType<EventSystem>();
            if (es == null)
            {
                GameObject esGo = new GameObject("EventSystem");
                es = esGo.AddComponent<EventSystem>();
            }
            if (es.GetComponent<InputSystemUIInputModule>() == null)
            {
                es.gameObject.AddComponent<InputSystemUIInputModule>();
            }
        }

        private void BuildUI()
        {
            GameObject canvasGo = new GameObject("MobileTouchHUD_Canvas");
            canvasGo.transform.SetParent(transform, false);
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            // Full-screen Camera Drag Area (underneath buttons/joystick)
            GameObject dragPad = CreatePanel(canvasGo.transform, "CameraDragArea", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0f));
            CameraDragPad padComp = dragPad.AddComponent<CameraDragPad>();
            padComp.onDragDelta = delegate (Vector2 d) { if (_camCtrl != null) _camCtrl.AddLookDelta(d); };

            // Top HUD Bar
            GameObject topBar = CreatePanel(canvasGo.transform, "TopBar", new Vector2(0.03f, 0.87f), new Vector2(0.97f, 0.97f), Vector2.zero, Vector2.zero, new Color(0.05f, 0.07f, 0.12f, 0.65f));
            _timerText = CreateText(topBar.transform, "Timer", "01:30", 34, TextAnchor.MiddleLeft, Color.white, new Vector2(0.02f, 0f), new Vector2(0.24f, 1f));
            _statusText = CreateText(topBar.transform, "Status", "FOOT | 0 km/h | ALT 0m", 24, TextAnchor.MiddleCenter, new Color(0.88f, 0.95f, 1f), new Vector2(0.24f, 0f), new Vector2(0.74f, 1f));

            GameObject oniPill = CreatePanel(topBar.transform, "OniPill", new Vector2(0.76f, 0.12f), new Vector2(0.99f, 0.88f), Vector2.zero, Vector2.zero, new Color(0.08f, 0.10f, 0.16f, 0.72f));
            _oniBannerBg = oniPill.GetComponent<Image>();
            _oniText = CreateText(oniPill.transform, "OniText", "ONI: 99m", 24, TextAnchor.MiddleCenter, Color.white, Vector2.zero, Vector2.one);

            // Bottom-Left Touch Joystick
            GameObject joyBg = CreatePanel(canvasGo.transform, "JoystickBase", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(40f, 40f), new Vector2(260f, 260f), new Color(1f, 1f, 1f, 0.16f));
            GameObject joyKnob = CreatePanel(joyBg.transform, "Knob", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-42f, -42f), new Vector2(42f, 42f), new Color(1f, 1f, 1f, 0.72f));
            _joystick = joyBg.AddComponent<TouchJoystickWidget>();
            _joystick.knob = joyKnob.GetComponent<RectTransform>();
            _joystick.radius = 85f;

            // Bottom-Right Action Buttons: SUPER JUMP (big), JUMP, RIDE/EXIT
            _superJumpBtn = CreateButton(canvasGo.transform, "SuperJumpBtn", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-210f, 42f), new Vector2(-42f, 210f), new Color(0.08f, 0.14f, 0.20f, 0.85f), "", 22, out _superJumpLabel);
            GameObject fillGo = CreatePanel(_superJumpBtn.transform, "CooldownFill", Vector2.zero, Vector2.one, new Vector2(4f, 4f), new Vector2(-4f, -4f), new Color(0.10f, 0.82f, 0.96f, 0.92f));
            fillGo.transform.SetAsFirstSibling();
            _superJumpFill = fillGo.GetComponent<Image>();
            _superJumpFill.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0.5f));
            _superJumpFill.type = Image.Type.Filled;
            _superJumpFill.fillMethod = Image.FillMethod.Vertical;
            _superJumpFill.fillOrigin = 0;
            _superJumpBtn.onClick.AddListener(delegate { if (_player != null) _player.RequestSuperJump(); });

            _jumpBtn = CreateButton(canvasGo.transform, "JumpBtn", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-365f, 45f), new Vector2(-235f, 155f), new Color(0.22f, 0.56f, 0.95f, 0.88f), "JUMP", 24, out _);
            _jumpBtn.onClick.AddListener(delegate { if (_player != null) _player.RequestJump(); });

            _rideBtn = CreateButton(canvasGo.transform, "RideBtn", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-365f, 175f), new Vector2(-235f, 285f), new Color(0.96f, 0.78f, 0.12f, 0.94f), "RIDE", 24, out _rideBtnLabel);
            _rideBtnBg = _rideBtn.GetComponent<Image>();
            _rideBtnLabel.color = new Color(0.08f, 0.08f, 0.10f);
            _rideBtn.onClick.AddListener(delegate { if (_player != null) _player.RequestToggleVehicle(); });
            _rideBtn.gameObject.SetActive(false);

            // Title Overlay
            _titlePanel = CreatePanel(canvasGo.transform, "TitlePanel", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.04f, 0.06f, 0.11f, 0.76f));
            CreateText(_titlePanel.transform, "Title", "MINATO TAG", 68, TextAnchor.MiddleCenter, new Color(0.25f, 0.92f, 1f), new Vector2(0.1f, 0.62f), new Vector2(0.9f, 0.85f));
            CreateText(_titlePanel.transform, "Rules",
                "Survive 90s across Tokyo Tower & Minato-ku!\n" +
                "FOOT: Nimble   |   BIKE: Balanced   |   CAR: Fast, Wide Turns\n" +
                "SUPER JUMP (15s): Vault onto skyscrapers!  [WASD / Touch Stick]",
                24, TextAnchor.MiddleCenter, Color.white, new Vector2(0.08f, 0.36f), new Vector2(0.92f, 0.60f));
            Button playBtn = CreateButton(_titlePanel.transform, "PlayButton", new Vector2(0.36f, 0.16f), new Vector2(0.64f, 0.30f), Vector2.zero, Vector2.zero, new Color(0.14f, 0.82f, 0.48f, 1f), "PLAY", 36, out _);
            playBtn.onClick.AddListener(delegate { if (TagGameManager.Instance != null) TagGameManager.Instance.StartGame(); });

            // Result Overlay
            _resultPanel = CreatePanel(canvasGo.transform, "ResultPanel", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.04f, 0.05f, 0.09f, 0.82f));
            _resultTitle = CreateText(_resultPanel.transform, "ResultTitle", "ESCAPED!", 70, TextAnchor.MiddleCenter, Color.white, new Vector2(0.1f, 0.56f), new Vector2(0.9f, 0.80f));
            _resultSubtitle = CreateText(_resultPanel.transform, "ResultSub", "", 28, TextAnchor.MiddleCenter, new Color(0.9f, 0.94f, 1f), new Vector2(0.1f, 0.38f), new Vector2(0.9f, 0.54f));
            Button retryBtn = CreateButton(_resultPanel.transform, "RetryButton", new Vector2(0.34f, 0.16f), new Vector2(0.66f, 0.30f), Vector2.zero, Vector2.zero, new Color(0.20f, 0.72f, 0.96f, 1f), "PLAY AGAIN", 32, out _);
            retryBtn.onClick.AddListener(delegate { if (TagGameManager.Instance != null) TagGameManager.Instance.StartGame(); });
            _resultPanel.SetActive(false);
        }

        private GameObject CreatePanel(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax, Color col)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.offsetMin = offMin;
            rt.offsetMax = offMax;
            Image img = go.AddComponent<Image>();
            img.color = col;
            return go;
        }

        private Text CreateText(Transform parent, string name, string content, int size, TextAnchor align, Color col, Vector2 aMin, Vector2 aMax)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            Text txt = go.AddComponent<Text>();
            txt.font = _font;
            txt.text = content;
            txt.fontSize = size;
            txt.alignment = align;
            txt.color = col;
            txt.fontStyle = FontStyle.Bold;
            txt.raycastTarget = false;
            Outline ol = go.AddComponent<Outline>();
            ol.effectColor = new Color(0f, 0f, 0f, 0.65f);
            ol.effectDistance = new Vector2(1.5f, -1.5f);
            return txt;
        }

        private Button CreateButton(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax, Color bgCol, string label, int fontSize, out Text outText)
        {
            GameObject go = CreatePanel(parent, name, aMin, aMax, offMin, offMax, bgCol);
            Button btn = go.AddComponent<Button>();
            outText = CreateText(go.transform, "Label", label, fontSize, TextAnchor.MiddleCenter, Color.white, Vector2.zero, Vector2.one);
            return btn;
        }
    }

    public class TouchJoystickWidget : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public RectTransform knob;
        public float radius = 85f;
        public Vector2 Value { get; private set; }

        private RectTransform _rect;

        private void Awake()
        {
            _rect = GetComponent<RectTransform>();
        }

        public void OnPointerDown(PointerEventData eventData) { UpdateStick(eventData); }
        public void OnDrag(PointerEventData eventData) { UpdateStick(eventData); }

        public void OnPointerUp(PointerEventData eventData)
        {
            Value = Vector2.zero;
            if (knob != null) knob.anchoredPosition = Vector2.zero;
        }

        private void UpdateStick(PointerEventData eventData)
        {
            Vector2 local;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_rect, eventData.position, eventData.pressEventCamera, out local))
            {
                Vector2 center = _rect.rect.center;
                Vector2 offset = local - center;
                Vector2 clamped = Vector2.ClampMagnitude(offset, radius);
                Value = clamped / radius;
                if (knob != null) knob.anchoredPosition = clamped;
            }
        }
    }

    public class CameraDragPad : MonoBehaviour, IPointerDownHandler, IDragHandler
    {
        public System.Action<Vector2> onDragDelta;
        private Vector2 _lastPos;

        public void OnPointerDown(PointerEventData eventData) { _lastPos = eventData.position; }

        public void OnDrag(PointerEventData eventData)
        {
            Vector2 delta = eventData.position - _lastPos;
            _lastPos = eventData.position;
            if (onDragDelta != null) onDragDelta(delta);
        }
    }
}
