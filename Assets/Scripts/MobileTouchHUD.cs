using System.Text;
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

        private Sprite _pillSprite;
        private Sprite _cardSprite;
        private Sprite _circleSprite;
        private Sprite _ringSprite;
        private Sprite _joyBaseSprite;
        private Sprite _joyKnobSprite;

        private Sprite _icoPlay;
        private Sprite _icoJump;
        private Sprite _icoDash;
        private Sprite _icoSuper;
        private Sprite _icoFly;
        private Sprite _icoCar;
        private Sprite _icoBike;
        private Sprite _icoOni;

        // Top HUD Pills
        private GameObject _hudRoot;
        private Image _timerPillBg;
        private Text _timerText;
        private Image _modePillBg;
        private Text _modeBadgeText;
        private Text _speedAltText;
        private Image _oniPillBg;
        private Text _oniText;
        private Image _dangerEdgeFrame;

        // Flight & Boundary banners
        private GameObject _flightBanner;
        private Image _flightFillBar;
        private Text _flightBannerText;
        private GameObject _boundaryBanner;

        // Action Circle Buttons
        private Button _jumpBtn;
        private Image _jumpBtnBg;
        private Text _jumpLabel;

        private Button _dashBtn;
        private Image _dashBtnBg;
        private Image _dashRing;
        private Text _dashLabel;

        private Button _superJumpBtn;
        private Image _superJumpBg;
        private Image _superJumpRing;
        private Text _superJumpLabel;

        private Button _flyBtn;
        private Image _flyBtnBg;
        private Image _flyRing;
        private Text _flyLabel;

        private Button _rideBtn;
        private Image _rideBtnBg;
        private Image _rideIconImg;
        private Text _rideBtnLabel;

        // Title / Online Lobby / Result Overlays
        private GameObject _titlePanel;
        private RectTransform _playBtnRt;

        private GameObject _lobbyPanel;
        private Text _lobbyRoomText;
        private Text _lobbyStatusText;
        private Text _lobbyRosterText;
        private Button _lobbyCreateBtn;
        private Button _lobbyJoinBtn;
        private Button _lobbyCopyBtn;
        private Button _lobbyModeBtn;
        private Text _lobbyModeText;
        private Button _lobbyStartBtn;

        private GameObject _resultPanel;
        private Image _resultBadgeBg;
        private Text _resultBadgeText;
        private Text _resultTitle;
        private Text _resultSubtitle;

        private TouchJoystickWidget _joystick;
        private bool _checkedAutoInvite;

        private void Awake()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            EnsureEventSystem();
            GenerateSprites();
            BuildUI();
        }

        private void GenerateSprites()
        {
            _pillSprite = ProceduralUISprites.CreateRoundedPill(160, 72, 30f, 2.5f, true, 6f);
            _cardSprite = ProceduralUISprites.CreateRoundedPill(240, 240, 34f, 3.0f, true, 8f);
            _circleSprite = ProceduralUISprites.CreateCircleButton(144, 3.5f, true);
            _ringSprite = ProceduralUISprites.CreateRadialRing(144, 0.80f, 0.96f);
            _joyBaseSprite = ProceduralUISprites.CreateJoystickBase(192);
            _joyKnobSprite = ProceduralUISprites.CreateJoystickKnob(96);

            _icoPlay = ProceduralUISprites.CreateIconPlay(72);
            _icoJump = ProceduralUISprites.CreateIconJump(72);
            _icoDash = ProceduralUISprites.CreateIconDash(72);
            _icoSuper = ProceduralUISprites.CreateIconSuperJump(72);
            _icoFly = ProceduralUISprites.CreateIconFly(72);
            _icoCar = ProceduralUISprites.CreateIconCar(72);
            _icoBike = ProceduralUISprites.CreateIconBike(72);
            _icoOni = ProceduralUISprites.CreateIconOni(72);
        }

        public void Bind(PlayerTagController player, FollowCameraController camCtrl)
        {
            _player = player;
            _camCtrl = camCtrl;
        }

        public void ShowTitle()
        {
            if (_titlePanel != null) _titlePanel.SetActive(true);
            if (_lobbyPanel != null) _lobbyPanel.SetActive(false);
            if (_resultPanel != null) _resultPanel.SetActive(false);
            if (_hudRoot != null) _hudRoot.SetActive(false);
        }

        public void ShowOnlineLobby()
        {
            if (_titlePanel != null) _titlePanel.SetActive(false);
            if (_lobbyPanel != null) _lobbyPanel.SetActive(true);
            if (_resultPanel != null) _resultPanel.SetActive(false);
            if (_hudRoot != null) _hudRoot.SetActive(false);
        }

        public void ShowGameplay()
        {
            if (_titlePanel != null) _titlePanel.SetActive(false);
            if (_lobbyPanel != null) _lobbyPanel.SetActive(false);
            if (_resultPanel != null) _resultPanel.SetActive(false);
            if (_hudRoot != null) _hudRoot.SetActive(true);
        }

        public void ShowResult(bool won, float survivedSeconds, float maxAlt)
        {
            if (_titlePanel != null) _titlePanel.SetActive(false);
            if (_lobbyPanel != null) _lobbyPanel.SetActive(false);
            if (_hudRoot != null) _hudRoot.SetActive(false);
            if (_resultPanel != null) _resultPanel.SetActive(true);
            if (_resultBadgeBg != null && _resultBadgeText != null)
            {
                _resultBadgeBg.color = won ? new Color(0.10f, 0.82f, 0.52f, 1f) : new Color(0.95f, 0.25f, 0.28f, 1f);
                _resultBadgeText.text = won ? "MISSION CLEAR" : "CAUGHT BY ONI";
            }
            if (_resultTitle != null)
            {
                _resultTitle.text = won ? "ESCAPED!" : "CAUGHT!";
                _resultTitle.color = won ? new Color(0.14f, 0.88f, 0.56f) : new Color(1.0f, 0.34f, 0.30f);
            }
            if (_resultSubtitle != null)
            {
                _resultSubtitle.text = string.Format("SURVIVED: {0:F1}s   |   PEAK ALT: {1:F0}m", survivedSeconds, maxAlt);
            }
        }

        private void Update()
        {
            if (!_checkedAutoInvite && P2PNetworkManager.Instance != null)
            {
                _checkedAutoInvite = true;
                string inviteCode = P2PNetworkManager.Instance.PendingInviteRoomCode;
                if (!string.IsNullOrEmpty(inviteCode))
                {
                    ShowOnlineLobby();
                    P2PNetworkManager.Instance.JoinRoom(inviteCode);
                }
            }

            if (_titlePanel != null && _titlePanel.activeSelf && _playBtnRt != null)
            {
                float s = 1.0f + 0.03f * Mathf.Sin(Time.unscaledTime * 4.2f);
                _playBtnRt.localScale = new Vector3(s, s, 1f);
            }

            if (_lobbyPanel != null && _lobbyPanel.activeSelf)
            {
                UpdateLobbyUI();
            }

            if (_player == null || TagGameManager.Instance == null) return;

            TagGameManager gm = TagGameManager.Instance;
            if (_joystick != null)
            {
                _player.SetTouchMove(_joystick.Value);
            }

            if (_hudRoot == null || !_hudRoot.activeSelf) return;

            // Timer pill
            float rem = Mathf.Max(0f, gm.RemainingTime);
            int mins = Mathf.FloorToInt(rem / 60f);
            int secs = Mathf.FloorToInt(rem % 60f);
            if (_timerText != null && _timerPillBg != null)
            {
                _timerText.text = string.Format("{0:00}:{1:00}", mins, secs);
                if (rem <= 15f)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 9f);
                    _timerPillBg.color = Color.Lerp(new Color(0.86f, 0.18f, 0.22f, 0.92f), new Color(0.98f, 0.38f, 0.22f, 0.96f), pulse);
                }
                else
                {
                    _timerPillBg.color = new Color(0.08f, 0.16f, 0.30f, 0.86f);
                }
            }

            // Mode, Speed & Altitude pill
            float kmh = _player.CurrentSpeedMetersPerSec * 3.6f;
            float alt = Mathf.Max(0f, _player.transform.position.y);
            if (_modeBadgeText != null && _modePillBg != null && _speedAltText != null)
            {
                string mode = _player.isOnlineOni ? "ONI" : _player.CurrentModeLabel;
                _modeBadgeText.text = mode;
                if (mode == "ONI") _modePillBg.color = new Color(0.95f, 0.18f, 0.20f, 0.96f);
                else if (mode == "FLY") _modePillBg.color = new Color(0.06f, 0.78f, 0.64f, 0.96f);
                else if (mode == "CAR") _modePillBg.color = new Color(0.96f, 0.62f, 0.10f, 0.96f);
                else if (mode == "BIKE") _modePillBg.color = new Color(0.18f, 0.78f, 0.42f, 0.96f);
                else _modePillBg.color = new Color(0.16f, 0.56f, 0.96f, 0.96f);

                _speedAltText.text = string.Format("{0:0} km/h  |  {1:0}m", kmh, alt);
            }

            // Oni distance & subtle danger frame
            float oniDist = gm.NearestOniDistance;
            if (_oniText != null && _oniPillBg != null)
            {
                if (_player.isOnlineOni)
                {
                    _oniText.text = "YOU";
                    _oniPillBg.color = new Color(0.92f, 0.16f, 0.18f, 0.92f);
                    if (_dangerEdgeFrame != null) _dangerEdgeFrame.color = new Color(1f, 0f, 0f, 0f);
                }
                else
                {
                    _oniText.text = oniDist > 900f ? "--" : string.Format("{0:0}m", oniDist);
                    bool danger = oniDist < 24f;
                    if (danger)
                    {
                        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 11f);
                        _oniPillBg.color = Color.Lerp(new Color(0.88f, 0.14f, 0.16f, 0.94f), new Color(1.0f, 0.32f, 0.20f, 0.96f), pulse);
                        if (_dangerEdgeFrame != null) _dangerEdgeFrame.color = new Color(1f, 0.15f, 0.15f, 0.06f * pulse);
                        if (gm.State == TagGameManager.GameState.Playing && ProceduralSFX.Instance != null)
                        {
                            ProceduralSFX.Instance.PlayOniAlert();
                        }
                    }
                    else
                    {
                        _oniPillBg.color = new Color(0.10f, 0.16f, 0.28f, 0.86f);
                        if (_dangerEdgeFrame != null) _dangerEdgeFrame.color = new Color(1f, 0f, 0f, 0f);
                    }
                }
            }

            // Active 5s / 10s Sky-Drop Flight progress pill
            if (_flightBanner != null)
            {
                bool flying = _player.IsFlying;
                _flightBanner.SetActive(flying);
                if (flying && _flightFillBar != null && _flightBannerText != null)
                {
                    float frac = Mathf.Clamp01(_player.FlightTimeRemaining / _player.CurrentFlightDuration);
                    _flightFillBar.fillAmount = frac;
                    string tag = _player.CurrentFlightDuration > 7f ? "SKY DROP FLY" : "FLYING";
                    _flightBannerText.text = string.Format("{0}  {1:0.0}s   (JUMP = UP)", tag, _player.FlightTimeRemaining);
                }
            }

            if (_boundaryBanner != null)
            {
                _boundaryBanner.SetActive(_player.IsNearBoundary);
            }

            // JUMP / UP circle button
            if (_jumpBtn != null && _jumpLabel != null && _jumpBtnBg != null)
            {
                bool showJump = !_player.IsRiding || _player.IsFlying;
                _jumpBtn.gameObject.SetActive(showJump);
                if (showJump)
                {
                    _jumpLabel.text = _player.IsFlying ? "UP" : "JUMP";
                    _jumpBtnBg.color = _player.IsFlying
                        ? new Color(0.14f, 0.78f, 0.98f, 0.96f)
                        : new Color(0.16f, 0.58f, 0.98f, 0.94f);
                }
            }

            // 2s DASH circle button
            if (_dashRing != null && _dashLabel != null && _dashBtn != null && _dashBtnBg != null)
            {
                _dashRing.fillAmount = _player.DashReadyRatio;
                if (_player.IsDashReady)
                {
                    _dashLabel.text = "DASH";
                    _dashBtnBg.color = new Color(0.98f, 0.68f, 0.12f, 0.96f);
                    _dashRing.color = new Color(1.0f, 0.95f, 0.55f, 0.95f);
                    _dashBtn.interactable = true;
                }
                else
                {
                    _dashLabel.text = string.Format("{0:0.0}s", _player.DashCooldownRemaining);
                    _dashBtnBg.color = new Color(0.24f, 0.22f, 0.18f, 0.78f);
                    _dashRing.color = new Color(1.0f, 0.76f, 0.20f, 0.90f);
                    _dashBtn.interactable = false;
                }
            }

            // 15s SUPER JUMP circle button
            if (_superJumpRing != null && _superJumpLabel != null && _superJumpBtn != null && _superJumpBg != null)
            {
                _superJumpRing.fillAmount = _player.SuperJumpReadyRatio;
                if (_player.IsSuperJumpReady)
                {
                    _superJumpLabel.text = "SUPER";
                    _superJumpBg.color = new Color(0.98f, 0.36f, 0.22f, 0.96f);
                    _superJumpRing.color = new Color(1.0f, 0.92f, 0.65f, 0.96f);
                    _superJumpBtn.interactable = true;
                }
                else
                {
                    _superJumpLabel.text = string.Format("{0:0.0}s", _player.SuperJumpCooldownRemaining);
                    _superJumpBg.color = new Color(0.24f, 0.18f, 0.18f, 0.78f);
                    _superJumpRing.color = new Color(1.0f, 0.45f, 0.28f, 0.92f);
                    _superJumpBtn.interactable = false;
                }
            }

            // 20s / 5s FLY circle button
            if (_flyRing != null && _flyLabel != null && _flyBtn != null && _flyBtnBg != null)
            {
                if (_player.IsFlying)
                {
                    _flyRing.fillAmount = Mathf.Clamp01(_player.FlightTimeRemaining / _player.CurrentFlightDuration);
                    _flyLabel.text = string.Format("{0:0.0}s", _player.FlightTimeRemaining);
                    _flyBtnBg.color = new Color(0.98f, 0.78f, 0.14f, 0.98f);
                    _flyRing.color = new Color(1.0f, 1.0f, 1.0f, 0.98f);
                    _flyBtn.interactable = false;
                }
                else if (_player.IsFlightReady)
                {
                    _flyRing.fillAmount = 1f;
                    _flyLabel.text = "FLY";
                    _flyBtnBg.color = new Color(0.08f, 0.82f, 0.64f, 0.96f);
                    _flyRing.color = new Color(0.75f, 1.0f, 0.92f, 0.96f);
                    _flyBtn.interactable = true;
                }
                else
                {
                    _flyRing.fillAmount = _player.FlightReadyRatio;
                    _flyLabel.text = string.Format("{0:0}s", Mathf.Ceil(_player.FlightCooldownRemaining));
                    _flyBtnBg.color = new Color(0.14f, 0.26f, 0.24f, 0.78f);
                    _flyRing.color = new Color(0.16f, 0.88f, 0.70f, 0.92f);
                    _flyBtn.interactable = false;
                }
            }

            // Contextual Rounded Pill RIDE / EXIT button
            if (_rideBtn != null && _rideBtnBg != null && _rideBtnLabel != null && _rideIconImg != null)
            {
                if (_player.IsRiding)
                {
                    _rideBtn.gameObject.SetActive(true);
                    _rideBtnBg.color = new Color(0.96f, 0.42f, 0.16f, 0.96f);
                    _rideBtnLabel.text = "EXIT";
                    _rideIconImg.sprite = _icoJump;
                }
                else if (_player.NearestMountable != null && !_player.IsFlying)
                {
                    _rideBtn.gameObject.SetActive(true);
                    bool isCar = _player.NearestMountable.kind == VehicleKind.Car;
                    _rideBtnBg.color = isCar
                        ? new Color(0.98f, 0.74f, 0.12f, 0.98f)
                        : new Color(0.16f, 0.84f, 0.52f, 0.98f);
                    _rideBtnLabel.text = isCar ? "RIDE CAR" : "RIDE BIKE";
                    _rideIconImg.sprite = isCar ? _icoCar : _icoBike;
                }
                else
                {
                    _rideBtn.gameObject.SetActive(false);
                }
            }
        }

        private void UpdateLobbyUI()
        {
            P2PNetworkManager net = P2PNetworkManager.Instance;
            if (net == null) return;

            bool inRoom = net.IsOnlineActive;
            if (_lobbyRoomText != null)
            {
                _lobbyRoomText.text = inRoom ? ("ROOM: " + net.RoomCode) : "WEB-RTC DIRECT P2P (MAX 4P)";
            }
            if (_lobbyStatusText != null)
            {
                _lobbyStatusText.text = string.IsNullOrEmpty(net.StatusMessage)
                    ? "Create a room or enter friend's room code"
                    : net.StatusMessage;
            }
            if (_lobbyRosterText != null)
            {
                if (!inRoom)
                {
                    _lobbyRosterText.text = "Players: 0 / 4   (Create or Join Room)";
                }
                else
                {
                    StringBuilder rsb = new StringBuilder();
                    rsb.AppendFormat("Players ({0}/4): ", net.PeerIds.Count);
                    for (int i = 0; i < net.PeerIds.Count; i++)
                    {
                        if (i > 0) rsb.Append("  |  ");
                        rsb.Append("P").Append(i + 1);
                        if (i == 0) rsb.Append("(HOST)");
                        if (net.PeerIds[i] == net.LocalPeerId) rsb.Append("*YOU");
                    }
                    _lobbyRosterText.text = rsb.ToString();
                }
            }

            if (_lobbyCreateBtn != null) _lobbyCreateBtn.gameObject.SetActive(!inRoom);
            if (_lobbyJoinBtn != null) _lobbyJoinBtn.gameObject.SetActive(!inRoom);
            if (_lobbyCopyBtn != null) _lobbyCopyBtn.gameObject.SetActive(inRoom);
            if (_lobbyModeBtn != null)
            {
                _lobbyModeBtn.gameObject.SetActive(inRoom);
                _lobbyModeBtn.interactable = net.IsHost;
            }
            if (_lobbyModeText != null)
            {
                _lobbyModeText.text = net.SelectedMode == P2PNetworkManager.OnlineMode.PvpTag
                    ? "MODE: PVP TAG (対人鬼)"
                    : "MODE: CO-OP (協力逃走)";
            }
            if (_lobbyStartBtn != null)
            {
                _lobbyStartBtn.gameObject.SetActive(inRoom && net.IsHost);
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

            // Gameplay HUD Container
            _hudRoot = new GameObject("GameplayHUD");
            _hudRoot.transform.SetParent(canvasGo.transform, false);
            RectTransform hudRt = _hudRoot.AddComponent<RectTransform>();
            hudRt.anchorMin = Vector2.zero;
            hudRt.anchorMax = Vector2.one;
            hudRt.offsetMin = Vector2.zero;
            hudRt.offsetMax = Vector2.zero;

            GameObject dangerGo = CreateRawPanel(_hudRoot.transform, "DangerFrame", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(1f, 0f, 0f, 0f));
            _dangerEdgeFrame = dangerGo.GetComponent<Image>();
            _dangerEdgeFrame.raycastTarget = false;

            GameObject dragPad = CreateRawPanel(_hudRoot.transform, "CameraDragArea", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0f));
            CameraDragPad padComp = dragPad.AddComponent<CameraDragPad>();
            padComp.onDragDelta = delegate (Vector2 d) { if (_camCtrl != null) _camCtrl.AddLookDelta(d); };

            // Top Floating Pills Bar
            GameObject timerPill = CreateSlicedPanel(_hudRoot.transform, "TimerPill", _pillSprite, new Vector2(0.025f, 0.875f), new Vector2(0.20f, 0.965f), Vector2.zero, Vector2.zero, new Color(0.08f, 0.16f, 0.30f, 0.86f));
            _timerPillBg = timerPill.GetComponent<Image>();
            _timerText = CreateText(timerPill.transform, "TimerText", "01:30", 30, TextAnchor.MiddleCenter, Color.white, Vector2.zero, Vector2.one);

            GameObject statusPill = CreateSlicedPanel(_hudRoot.transform, "StatusPill", _pillSprite, new Vector2(0.26f, 0.875f), new Vector2(0.74f, 0.965f), Vector2.zero, Vector2.zero, new Color(0.08f, 0.16f, 0.30f, 0.84f));
            GameObject modeBadge = CreateSlicedPanel(statusPill.transform, "ModeBadge", _pillSprite, new Vector2(0.02f, 0.12f), new Vector2(0.27f, 0.88f), Vector2.zero, Vector2.zero, new Color(0.16f, 0.56f, 0.96f, 0.96f));
            _modePillBg = modeBadge.GetComponent<Image>();
            _modeBadgeText = CreateText(modeBadge.transform, "ModeText", "FOOT", 20, TextAnchor.MiddleCenter, Color.white, Vector2.zero, Vector2.one);
            _speedAltText = CreateText(statusPill.transform, "SpeedAlt", "0 km/h  |  0m", 23, TextAnchor.MiddleCenter, new Color(0.92f, 0.97f, 1f), new Vector2(0.29f, 0f), new Vector2(0.97f, 1f));

            GameObject oniPill = CreateSlicedPanel(_hudRoot.transform, "OniPill", _pillSprite, new Vector2(0.80f, 0.875f), new Vector2(0.975f, 0.965f), Vector2.zero, Vector2.zero, new Color(0.10f, 0.16f, 0.28f, 0.86f));
            _oniPillBg = oniPill.GetComponent<Image>();
            CreateIcon(_oniPillBg.transform, "OniIcon", _icoOni, new Vector2(0.12f, 0.22f), new Vector2(0.36f, 0.78f), new Color(1f, 0.35f, 0.32f, 1f));
            _oniText = CreateText(oniPill.transform, "OniText", "99m", 26, TextAnchor.MiddleCenter, Color.white, new Vector2(0.36f, 0f), new Vector2(0.94f, 1f));

            // Active Flight Progress Pill
            _flightBanner = CreateSlicedPanel(_hudRoot.transform, "FlightBanner", _pillSprite, new Vector2(0.30f, 0.79f), new Vector2(0.70f, 0.855f), Vector2.zero, Vector2.zero, new Color(0.06f, 0.22f, 0.28f, 0.88f));
            GameObject fBarObj = CreateRawPanel(_flightBanner.transform, "FlightFill", new Vector2(0.04f, 0.16f), new Vector2(0.96f, 0.84f), Vector2.zero, Vector2.zero, new Color(0.14f, 0.92f, 0.72f, 0.90f));
            _flightFillBar = fBarObj.GetComponent<Image>();
            _flightFillBar.sprite = _pillSprite;
            _flightFillBar.type = Image.Type.Filled;
            _flightFillBar.fillMethod = Image.FillMethod.Horizontal;
            _flightFillBar.fillOrigin = 0;
            _flightBannerText = CreateText(_flightBanner.transform, "FlightTxt", "SKY DROP FLY  10.0s", 19, TextAnchor.MiddleCenter, Color.white, Vector2.zero, Vector2.one);
            _flightBanner.SetActive(false);

            // City Boundary subtle pill
            _boundaryBanner = CreateSlicedPanel(_hudRoot.transform, "BoundaryBanner", _pillSprite, new Vector2(0.38f, 0.72f), new Vector2(0.62f, 0.78f), Vector2.zero, Vector2.zero, new Color(0.95f, 0.45f, 0.14f, 0.92f));
            CreateText(_boundaryBanner.transform, "BoundTxt", "CITY BOUNDARY", 18, TextAnchor.MiddleCenter, Color.white, Vector2.zero, Vector2.one);
            _boundaryBanner.SetActive(false);

            // Bottom-Left Modern Circular Touch Joystick
            GameObject joyBg = new GameObject("JoystickBase");
            joyBg.transform.SetParent(_hudRoot.transform, false);
            RectTransform joyRt = joyBg.AddComponent<RectTransform>();
            joyRt.anchorMin = Vector2.zero;
            joyRt.anchorMax = Vector2.zero;
            joyRt.offsetMin = new Vector2(36f, 32f);
            joyRt.offsetMax = new Vector2(236f, 232f);
            Image joyBaseImg = joyBg.AddComponent<Image>();
            joyBaseImg.sprite = _joyBaseSprite;
            joyBaseImg.color = Color.white;

            GameObject joyKnob = new GameObject("Knob");
            joyKnob.transform.SetParent(joyBg.transform, false);
            RectTransform knobRt = joyKnob.AddComponent<RectTransform>();
            knobRt.anchorMin = new Vector2(0.5f, 0.5f);
            knobRt.anchorMax = new Vector2(0.5f, 0.5f);
            knobRt.offsetMin = new Vector2(-40f, -40f);
            knobRt.offsetMax = new Vector2(40f, 40f);
            Image knobImg = joyKnob.AddComponent<Image>();
            knobImg.sprite = _joyKnobSprite;
            knobImg.color = new Color(0.35f, 0.92f, 1.0f, 0.96f);

            _joystick = joyBg.AddComponent<TouchJoystickWidget>();
            _joystick.knob = knobRt;
            _joystick.radius = 74f;

            // Bottom-Right Circular Arcade Action Cluster
            _jumpBtn = CreateCircleActionButton(_hudRoot.transform, "JumpBtn", new Vector2(-245f, 78f), 104f, new Color(0.16f, 0.58f, 0.98f, 0.94f), _icoJump, "JUMP", false, out _jumpBtnBg, out _, out _jumpLabel);
            _jumpBtn.onClick.AddListener(delegate { if (_player != null) _player.RequestJump(); });
            HoldButtonRelay jumpHold = _jumpBtn.gameObject.AddComponent<HoldButtonRelay>();
            jumpHold.onHoldChanged = delegate (bool held) { if (_player != null) _player.SetJumpHeld(held); };

            _dashBtn = CreateCircleActionButton(_hudRoot.transform, "DashBtn", new Vector2(-128f, 60f), 96f, new Color(0.98f, 0.68f, 0.12f, 0.96f), _icoDash, "DASH", true, out _dashBtnBg, out _dashRing, out _dashLabel);
            _dashBtn.onClick.AddListener(delegate { if (_player != null) _player.RequestDash(); });

            _superJumpBtn = CreateCircleActionButton(_hudRoot.transform, "SuperJumpBtn", new Vector2(-68f, 174f), 112f, new Color(0.98f, 0.36f, 0.22f, 0.96f), _icoSuper, "SUPER", true, out _superJumpBg, out _superJumpRing, out _superJumpLabel);
            _superJumpBtn.onClick.AddListener(delegate { if (_player != null) _player.RequestSuperJump(); });

            _flyBtn = CreateCircleActionButton(_hudRoot.transform, "FlyBtn", new Vector2(-192f, 198f), 108f, new Color(0.08f, 0.82f, 0.64f, 0.96f), _icoFly, "FLY", true, out _flyBtnBg, out _flyRing, out _flyLabel);
            _flyBtn.onClick.AddListener(delegate { if (_player != null) _player.RequestFly(); });

            // Contextual Rounded Pill RIDE / EXIT Button
            GameObject rideGo = CreateSlicedPanel(_hudRoot.transform, "RidePillBtn", _pillSprite, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-288f, 266f), new Vector2(-96f, 322f), new Color(0.98f, 0.74f, 0.12f, 0.98f));
            _rideBtnBg = rideGo.GetComponent<Image>();
            _rideBtn = rideGo.AddComponent<Button>();
            rideGo.AddComponent<UIButtonBounce>();
            _rideIconImg = CreateIcon(rideGo.transform, "RideIcon", _icoCar, new Vector2(0.08f, 0.18f), new Vector2(0.32f, 0.82f), Color.white);
            _rideBtnLabel = CreateText(rideGo.transform, "RideLabel", "RIDE CAR", 20, TextAnchor.MiddleCenter, Color.white, new Vector2(0.30f, 0f), new Vector2(0.94f, 1f));
            _rideBtn.onClick.AddListener(delegate { if (_player != null) _player.RequestToggleVehicle(); });
            _rideBtn.gameObject.SetActive(false);

            // Title Screen
            _titlePanel = CreateRawPanel(canvasGo.transform, "TitlePanel", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.10f, 0.30f, 0.55f, 0.18f));
            GameObject titleCard = CreateSlicedPanel(_titlePanel.transform, "TitleCard", _cardSprite, new Vector2(0.14f, 0.10f), new Vector2(0.86f, 0.90f), Vector2.zero, Vector2.zero, new Color(0.07f, 0.14f, 0.28f, 0.86f));

            GameObject tagPill = CreateSlicedPanel(titleCard.transform, "TagBadge", _pillSprite, new Vector2(0.30f, 0.85f), new Vector2(0.70f, 0.95f), Vector2.zero, Vector2.zero, new Color(0.10f, 0.78f, 0.96f, 0.96f));
            CreateText(tagPill.transform, "BadgeTxt", "TOKYO  MINATO-KU", 20, TextAnchor.MiddleCenter, Color.white, new Vector2(0.06f, 0f), new Vector2(0.94f, 1f));

            CreateText(titleCard.transform, "MainTitle", "MINATO TAG", 62, TextAnchor.MiddleCenter, Color.white, new Vector2(0.06f, 0.64f), new Vector2(0.94f, 0.84f));
            CreateText(titleCard.transform, "SubTitle", "港区・東京タワー 鬼ごっこ  |  SKY DROP 10s FLY", 21, TextAnchor.MiddleCenter, new Color(0.62f, 0.92f, 1.0f), new Vector2(0.06f, 0.54f), new Vector2(0.94f, 0.63f));

            CreateTitleFeaturePill(titleCard.transform, "Feat1", new Vector2(0.06f, 0.37f), new Vector2(0.48f, 0.50f), new Color(0.98f, 0.68f, 0.12f, 0.92f), _icoCar, "鬼も車・自転車に乗換");
            CreateTitleFeaturePill(titleCard.transform, "Feat2", new Vector2(0.52f, 0.37f), new Vector2(0.94f, 0.50f), new Color(0.98f, 0.36f, 0.22f, 0.92f), _icoSuper, "15s 超ジャンプ [Shift]");
            CreateTitleFeaturePill(titleCard.transform, "Feat3", new Vector2(0.06f, 0.22f), new Vector2(0.48f, 0.34f), new Color(0.08f, 0.82f, 0.64f, 0.92f), _icoFly, "開始10秒＆20s 飛行 [F]");
            CreateTitleFeaturePill(titleCard.transform, "Feat4", new Vector2(0.52f, 0.22f), new Vector2(0.94f, 0.34f), new Color(0.16f, 0.58f, 0.98f, 0.92f), _icoDash, "2s 瞬速ダッシュ [Q]");

            GameObject playGo = CreateSlicedPanel(titleCard.transform, "SoloPlayButton", _pillSprite, new Vector2(0.07f, 0.05f), new Vector2(0.48f, 0.17f), Vector2.zero, Vector2.zero, new Color(0.10f, 0.86f, 0.56f, 1.0f));
            _playBtnRt = playGo.GetComponent<RectTransform>();
            Button playBtn = playGo.AddComponent<Button>();
            playGo.AddComponent<UIButtonBounce>();
            CreateIcon(playGo.transform, "PlayIco", _icoPlay, new Vector2(0.12f, 0.22f), new Vector2(0.26f, 0.78f), Color.white);
            CreateText(playGo.transform, "PlayTxt", "SOLO PLAY", 28, TextAnchor.MiddleCenter, Color.white, new Vector2(0.24f, 0f), new Vector2(0.92f, 1f));
            playBtn.onClick.AddListener(delegate { if (TagGameManager.Instance != null) TagGameManager.Instance.StartGame(); });

            GameObject onlineGo = CreateSlicedPanel(titleCard.transform, "OnlineButton", _pillSprite, new Vector2(0.52f, 0.05f), new Vector2(0.93f, 0.17f), Vector2.zero, Vector2.zero, new Color(0.14f, 0.64f, 0.98f, 1.0f));
            Button onlineBtn = onlineGo.AddComponent<Button>();
            onlineGo.AddComponent<UIButtonBounce>();
            CreateIcon(onlineGo.transform, "OnlineIco", _icoFly, new Vector2(0.10f, 0.22f), new Vector2(0.24f, 0.78f), Color.white);
            CreateText(onlineGo.transform, "OnlineTxt", "ONLINE (4P P2P)", 24, TextAnchor.MiddleCenter, Color.white, new Vector2(0.22f, 0f), new Vector2(0.94f, 1f));
            onlineBtn.onClick.AddListener(delegate { ShowOnlineLobby(); });

            // Online P2P Lobby Panel
            BuildOnlineLobbyUI(canvasGo.transform);

            // Result Overlay Card
            _resultPanel = CreateRawPanel(canvasGo.transform, "ResultPanel", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.06f, 0.16f, 0.32f, 0.28f));
            GameObject resCard = CreateSlicedPanel(_resultPanel.transform, "ResultCard", _cardSprite, new Vector2(0.20f, 0.18f), new Vector2(0.80f, 0.82f), Vector2.zero, Vector2.zero, new Color(0.07f, 0.14f, 0.28f, 0.90f));
            GameObject resBadge = CreateSlicedPanel(resCard.transform, "ResBadge", _pillSprite, new Vector2(0.28f, 0.78f), new Vector2(0.72f, 0.90f), Vector2.zero, Vector2.zero, new Color(0.10f, 0.82f, 0.52f, 1f));
            _resultBadgeBg = resBadge.GetComponent<Image>();
            _resultBadgeText = CreateText(resBadge.transform, "BadgeTxt", "MISSION CLEAR", 20, TextAnchor.MiddleCenter, Color.white, new Vector2(0.06f, 0f), new Vector2(0.94f, 1f));
            _resultTitle = CreateText(resCard.transform, "ResultTitle", "ESCAPED!", 66, TextAnchor.MiddleCenter, Color.white, new Vector2(0.08f, 0.50f), new Vector2(0.92f, 0.76f));
            _resultSubtitle = CreateText(resCard.transform, "ResultSub", "", 24, TextAnchor.MiddleCenter, new Color(0.88f, 0.95f, 1f), new Vector2(0.08f, 0.30f), new Vector2(0.92f, 0.46f));

            GameObject retryGo = CreateSlicedPanel(resCard.transform, "RetryButton", _pillSprite, new Vector2(0.10f, 0.08f), new Vector2(0.56f, 0.24f), Vector2.zero, Vector2.zero, new Color(0.16f, 0.76f, 0.98f, 1f));
            Button retryBtn = retryGo.AddComponent<Button>();
            retryGo.AddComponent<UIButtonBounce>();
            CreateIcon(retryGo.transform, "RetryIco", _icoPlay, new Vector2(0.12f, 0.22f), new Vector2(0.26f, 0.78f), Color.white);
            CreateText(retryGo.transform, "RetryTxt", "PLAY AGAIN", 26, TextAnchor.MiddleCenter, Color.white, new Vector2(0.24f, 0f), new Vector2(0.92f, 1f));
            retryBtn.onClick.AddListener(delegate
            {
                if (P2PNetworkManager.Instance != null && P2PNetworkManager.Instance.IsOnlineActive)
                {
                    if (P2PNetworkManager.Instance.IsHost) P2PNetworkManager.Instance.HostStartMatch();
                    else ShowOnlineLobby();
                }
                else if (TagGameManager.Instance != null)
                {
                    TagGameManager.Instance.StartGame();
                }
            });

            GameObject homeGo = CreateSlicedPanel(resCard.transform, "HomeButton", _pillSprite, new Vector2(0.60f, 0.08f), new Vector2(0.90f, 0.24f), Vector2.zero, Vector2.zero, new Color(0.24f, 0.32f, 0.48f, 0.96f));
            Button homeBtn = homeGo.AddComponent<Button>();
            homeGo.AddComponent<UIButtonBounce>();
            CreateText(homeGo.transform, "HomeTxt", "TITLE", 24, TextAnchor.MiddleCenter, Color.white, new Vector2(0.08f, 0f), new Vector2(0.92f, 1f));
            homeBtn.onClick.AddListener(delegate
            {
                if (P2PNetworkManager.Instance != null && P2PNetworkManager.Instance.IsOnlineActive) P2PNetworkManager.Instance.LeaveRoom();
                ShowTitle();
            });
            _resultPanel.SetActive(false);
        }

        private void BuildOnlineLobbyUI(Transform canvasTransform)
        {
            _lobbyPanel = CreateRawPanel(canvasTransform, "LobbyPanel", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.08f, 0.24f, 0.48f, 0.22f));
            GameObject card = CreateSlicedPanel(_lobbyPanel.transform, "LobbyCard", _cardSprite, new Vector2(0.14f, 0.10f), new Vector2(0.86f, 0.90f), Vector2.zero, Vector2.zero, new Color(0.07f, 0.14f, 0.28f, 0.90f));

            GameObject headPill = CreateSlicedPanel(card.transform, "LobbyBadge", _pillSprite, new Vector2(0.24f, 0.84f), new Vector2(0.76f, 0.94f), Vector2.zero, Vector2.zero, new Color(0.12f, 0.72f, 0.98f, 0.98f));
            _lobbyRoomText = CreateText(headPill.transform, "RoomTxt", "WEB-RTC DIRECT P2P (MAX 4P)", 22, TextAnchor.MiddleCenter, Color.white, new Vector2(0.06f, 0f), new Vector2(0.94f, 1f));

            _lobbyStatusText = CreateText(card.transform, "LobbyStatus", "Create a room or enter friend's room code", 22, TextAnchor.MiddleCenter, new Color(0.68f, 0.94f, 1.0f), new Vector2(0.06f, 0.70f), new Vector2(0.94f, 0.82f));
            _lobbyRosterText = CreateText(card.transform, "LobbyRoster", "Players: 0 / 4", 20, TextAnchor.MiddleCenter, Color.white, new Vector2(0.06f, 0.56f), new Vector2(0.94f, 0.68f));

            GameObject createGo = CreateSlicedPanel(card.transform, "CreateRoomBtn", _pillSprite, new Vector2(0.10f, 0.32f), new Vector2(0.48f, 0.48f), Vector2.zero, Vector2.zero, new Color(0.10f, 0.86f, 0.56f, 1.0f));
            _lobbyCreateBtn = createGo.AddComponent<Button>();
            createGo.AddComponent<UIButtonBounce>();
            CreateText(createGo.transform, "Txt", "CREATE ROOM", 24, TextAnchor.MiddleCenter, Color.white, new Vector2(0.08f, 0f), new Vector2(0.92f, 1f));
            _lobbyCreateBtn.onClick.AddListener(delegate { if (P2PNetworkManager.Instance != null) P2PNetworkManager.Instance.CreateRoom(); });

            GameObject joinGo = CreateSlicedPanel(card.transform, "JoinRoomBtn", _pillSprite, new Vector2(0.52f, 0.32f), new Vector2(0.90f, 0.48f), Vector2.zero, Vector2.zero, new Color(0.16f, 0.62f, 0.98f, 1.0f));
            _lobbyJoinBtn = joinGo.AddComponent<Button>();
            joinGo.AddComponent<UIButtonBounce>();
            CreateText(joinGo.transform, "Txt", "JOIN ROOM CODE", 24, TextAnchor.MiddleCenter, Color.white, new Vector2(0.08f, 0f), new Vector2(0.92f, 1f));
            _lobbyJoinBtn.onClick.AddListener(delegate { if (P2PNetworkManager.Instance != null) P2PNetworkManager.Instance.PromptAndJoinRoom(); });

            GameObject copyGo = CreateSlicedPanel(card.transform, "CopyLinkBtn", _pillSprite, new Vector2(0.08f, 0.36f), new Vector2(0.48f, 0.50f), Vector2.zero, Vector2.zero, new Color(0.98f, 0.68f, 0.14f, 1.0f));
            _lobbyCopyBtn = copyGo.AddComponent<Button>();
            copyGo.AddComponent<UIButtonBounce>();
            CreateText(copyGo.transform, "Txt", "COPY INVITE URL", 21, TextAnchor.MiddleCenter, Color.white, new Vector2(0.08f, 0f), new Vector2(0.92f, 1f));
            _lobbyCopyBtn.onClick.AddListener(delegate { if (P2PNetworkManager.Instance != null) P2PNetworkManager.Instance.CopyInviteLink(); });

            GameObject modeGo = CreateSlicedPanel(card.transform, "ModeBtn", _pillSprite, new Vector2(0.52f, 0.36f), new Vector2(0.92f, 0.50f), Vector2.zero, Vector2.zero, new Color(0.44f, 0.36f, 0.92f, 1.0f));
            _lobbyModeBtn = modeGo.AddComponent<Button>();
            modeGo.AddComponent<UIButtonBounce>();
            _lobbyModeText = CreateText(modeGo.transform, "Txt", "MODE: CO-OP", 20, TextAnchor.MiddleCenter, Color.white, new Vector2(0.08f, 0f), new Vector2(0.92f, 1f));
            _lobbyModeBtn.onClick.AddListener(delegate { if (P2PNetworkManager.Instance != null) P2PNetworkManager.Instance.ToggleMode(); });

            GameObject startGo = CreateSlicedPanel(card.transform, "StartMatchBtn", _pillSprite, new Vector2(0.28f, 0.18f), new Vector2(0.72f, 0.32f), Vector2.zero, Vector2.zero, new Color(0.10f, 0.86f, 0.56f, 1.0f));
            _lobbyStartBtn = startGo.AddComponent<Button>();
            startGo.AddComponent<UIButtonBounce>();
            CreateText(startGo.transform, "Txt", "START ONLINE MATCH", 24, TextAnchor.MiddleCenter, Color.white, new Vector2(0.08f, 0f), new Vector2(0.92f, 1f));
            _lobbyStartBtn.onClick.AddListener(delegate { if (P2PNetworkManager.Instance != null) P2PNetworkManager.Instance.HostStartMatch(); });

            GameObject backGo = CreateSlicedPanel(card.transform, "BackBtn", _pillSprite, new Vector2(0.36f, 0.04f), new Vector2(0.64f, 0.14f), Vector2.zero, Vector2.zero, new Color(0.26f, 0.32f, 0.44f, 0.95f));
            Button backBtn = backGo.AddComponent<Button>();
            backGo.AddComponent<UIButtonBounce>();
            CreateText(backGo.transform, "Txt", "BACK", 20, TextAnchor.MiddleCenter, Color.white, new Vector2(0.08f, 0f), new Vector2(0.92f, 1f));
            backBtn.onClick.AddListener(delegate
            {
                if (P2PNetworkManager.Instance != null && P2PNetworkManager.Instance.IsOnlineActive) P2PNetworkManager.Instance.LeaveRoom();
                ShowTitle();
            });

            _lobbyPanel.SetActive(false);
        }

        private void CreateTitleFeaturePill(Transform parent, string name, Vector2 aMin, Vector2 aMax, Color bgCol, Sprite ico, string txt)
        {
            GameObject pill = CreateSlicedPanel(parent, name, _pillSprite, aMin, aMax, Vector2.zero, Vector2.zero, new Color(0.12f, 0.22f, 0.40f, 0.85f));
            GameObject icoBg = CreateCircleRaw(pill.transform, "IcoBg", _circleSprite, new Vector2(0.04f, 0.14f), new Vector2(0.20f, 0.86f), bgCol);
            CreateIcon(icoBg.transform, "Ico", ico, new Vector2(0.20f, 0.20f), new Vector2(0.80f, 0.80f), Color.white);
            CreateText(pill.transform, "Label", txt, 20, TextAnchor.MiddleLeft, Color.white, new Vector2(0.23f, 0f), new Vector2(0.96f, 1f));
        }

        private Button CreateCircleActionButton(Transform parent, string name, Vector2 centerFromBottomRight, float size, Color bgCol, Sprite icon, string label, bool hasRing, out Image outBg, out Image outRing, out Text outLabel)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            float half = size * 0.5f;
            rt.offsetMin = new Vector2(centerFromBottomRight.x - half, centerFromBottomRight.y - half);
            rt.offsetMax = new Vector2(centerFromBottomRight.x + half, centerFromBottomRight.y + half);

            outBg = go.AddComponent<Image>();
            outBg.sprite = _circleSprite;
            outBg.color = bgCol;

            Button btn = go.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            go.AddComponent<UIButtonBounce>();

            if (hasRing)
            {
                GameObject ringGo = new GameObject("Ring");
                ringGo.transform.SetParent(go.transform, false);
                RectTransform rrt = ringGo.AddComponent<RectTransform>();
                rrt.anchorMin = Vector2.zero;
                rrt.anchorMax = Vector2.one;
                rrt.offsetMin = new Vector2(-4f, -4f);
                rrt.offsetMax = new Vector2(4f, 4f);
                outRing = ringGo.AddComponent<Image>();
                outRing.sprite = _ringSprite;
                outRing.type = Image.Type.Filled;
                outRing.fillMethod = Image.FillMethod.Radial360;
                outRing.fillOrigin = (int)Image.Origin360.Top;
                outRing.fillClockwise = true;
                outRing.raycastTarget = false;
            }
            else
            {
                outRing = null;
            }

            CreateIcon(go.transform, "Icon", icon, new Vector2(0.26f, 0.36f), new Vector2(0.74f, 0.84f), Color.white);
            outLabel = CreateText(go.transform, "Label", label, 18, TextAnchor.MiddleCenter, Color.white, new Vector2(0.06f, 0.08f), new Vector2(0.94f, 0.40f));
            return btn;
        }

        private GameObject CreateRawPanel(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax, Color col)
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

        private GameObject CreateSlicedPanel(Transform parent, string name, Sprite sprite, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax, Color col)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.offsetMin = offMin;
            rt.offsetMax = offMax;
            Image img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.color = col;
            return go;
        }

        private GameObject CreateCircleRaw(Transform parent, string name, Sprite sprite, Vector2 aMin, Vector2 aMax, Color col)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            Image img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.color = col;
            return go;
        }

        private Image CreateIcon(Transform parent, string name, Sprite sprite, Vector2 aMin, Vector2 aMax, Color col)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            Image img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.color = col;
            img.raycastTarget = false;
            return img;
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
            txt.resizeTextForBestFit = true;
            txt.resizeTextMinSize = 11;
            txt.resizeTextMaxSize = size;
            txt.alignment = align;
            txt.color = col;
            txt.fontStyle = FontStyle.Bold;
            txt.raycastTarget = false;
            Outline ol = go.AddComponent<Outline>();
            ol.effectColor = new Color(0f, 0.04f, 0.10f, 0.55f);
            ol.effectDistance = new Vector2(1.3f, -1.3f);
            return txt;
        }
    }

    public class HoldButtonRelay : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public System.Action<bool> onHoldChanged;

        public void OnPointerDown(PointerEventData eventData) { if (onHoldChanged != null) onHoldChanged(true); }
        public void OnPointerUp(PointerEventData eventData) { if (onHoldChanged != null) onHoldChanged(false); }
        public void OnPointerExit(PointerEventData eventData) { if (onHoldChanged != null) onHoldChanged(false); }
    }

    public class TouchJoystickWidget : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public RectTransform knob;
        public float radius = 74f;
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
