using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

namespace MinatoTag
{
    public class P2PNetworkManager : MonoBehaviour
    {
        public enum OnlineMode
        {
            Coop,
            PvpTag
        }

        [Serializable]
        public class PeerStatePacket
        {
            public string type;
            public string id;
            public float x;
            public float y;
            public float z;
            public float yaw;
            public string mode;
            public float spd;
            public bool oni;
            public bool caught;
            public float rem;
            public int seed;
            public string matchMode;
            public string oniId;
            public string targetId;
        }

        [Serializable]
        public class OpenEventData
        {
            public string id;
            public string room;
            public bool host;
        }

        [Serializable]
        public class RosterEventData
        {
            public string[] peers;
            public string hostId;
        }

        public static P2PNetworkManager Instance { get; private set; }

        public bool IsOnlineActive { get; private set; }
        public bool IsHost { get; private set; }
        public string LocalPeerId { get; private set; } = "";
        public string RoomCode { get; private set; } = "";
        public string StatusMessage { get; private set; } = "";
        public OnlineMode SelectedMode = OnlineMode.Coop;
        public readonly List<string> PeerIds = new List<string>();
        public readonly Dictionary<string, PeerStatePacket> RemoteStates = new Dictionary<string, PeerStatePacket>();

        private readonly Dictionary<string, RemotePlayerVisual> _avatars = new Dictionary<string, RemotePlayerVisual>();
        private float _sendTimer;
        private string _pendingAutoJoinCode = "";

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern int MinatoP2P_IsSupported();
        [DllImport("__Internal")] private static extern void MinatoP2P_CreateRoom(string code);
        [DllImport("__Internal")] private static extern void MinatoP2P_JoinRoom(string code);
        [DllImport("__Internal")] private static extern void MinatoP2P_Send(string json);
        [DllImport("__Internal")] private static extern void MinatoP2P_Leave();
        [DllImport("__Internal")] private static extern void MinatoP2P_PromptRoomCode();
        [DllImport("__Internal")] private static extern void MinatoP2P_CopyInviteUrl(string code);
        [DllImport("__Internal")] private static extern string MinatoP2P_GetUrlRoomCode();
#endif

        public string PendingInviteRoomCode => _pendingAutoJoinCode;
        public int PlayerCount => IsOnlineActive ? Mathf.Max(1, PeerIds.Count) : 1;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try
            {
                string urlRoom = MinatoP2P_GetUrlRoomCode();
                if (!string.IsNullOrEmpty(urlRoom))
                {
                    _pendingAutoJoinCode = urlRoom.Trim().ToUpperInvariant();
                }
            }
            catch (Exception) { }
#endif
        }

        public bool IsWebRTCSupported()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try { return MinatoP2P_IsSupported() == 1; } catch { return false; }
#else
            return true;
#endif
        }

        public void CreateRoom()
        {
            const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
            System.Random rng = new System.Random();
            char[] buf = new char[4];
            for (int i = 0; i < 4; i++) buf[i] = chars[rng.Next(chars.Length)];
            string code = new string(buf);

            RoomCode = code;
            IsHost = true;
            IsOnlineActive = true;
            PeerIds.Clear();
            PeerIds.Add("HOST");
            StatusMessage = "Connecting P2P Room " + code + "...";

#if UNITY_WEBGL && !UNITY_EDITOR
            MinatoP2P_CreateRoom(code);
#else
            LocalPeerId = "EDITOR_HOST";
            StatusMessage = "Lobby Ready (Editor Preview) 1/4";
#endif
        }

        public void PromptAndJoinRoom()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            MinatoP2P_PromptRoomCode();
#else
            StatusMessage = "Enter Room Code works in WebGL browser.";
#endif
        }

        public void JoinRoom(string code)
        {
            if (string.IsNullOrEmpty(code)) return;
            code = code.Trim().ToUpperInvariant();
            RoomCode = code;
            IsHost = false;
            IsOnlineActive = true;
            PeerIds.Clear();
            StatusMessage = "Joining Room " + code + "...";
#if UNITY_WEBGL && !UNITY_EDITOR
            MinatoP2P_JoinRoom(code);
#else
            LocalPeerId = "EDITOR_GUEST";
            PeerIds.Add("HOST");
            PeerIds.Add(LocalPeerId);
            StatusMessage = "Joined " + code + " (Editor)";
#endif
        }

        public void CopyInviteLink()
        {
            if (string.IsNullOrEmpty(RoomCode)) return;
#if UNITY_WEBGL && !UNITY_EDITOR
            MinatoP2P_CopyInviteUrl(RoomCode);
#endif
            StatusMessage = "Copied Invite Link (?room=" + RoomCode + ")!";
        }

        public void ToggleMode()
        {
            if (!IsHost) return;
            SelectedMode = SelectedMode == OnlineMode.Coop ? OnlineMode.PvpTag : OnlineMode.Coop;
            BroadcastConfig();
        }

        public void HostStartMatch()
        {
            if (!IsOnlineActive || !IsHost) return;
            int seed = UnityEngine.Random.Range(1000, 999999);
            string oniId = "";
            if (SelectedMode == OnlineMode.PvpTag && PeerIds.Count > 0)
            {
                oniId = PeerIds[seed % PeerIds.Count];
            }
            PeerStatePacket pkt = new PeerStatePacket
            {
                type = "START",
                id = LocalPeerId,
                seed = seed,
                matchMode = SelectedMode == OnlineMode.PvpTag ? "PVP" : "COOP",
                oniId = oniId
            };
            SendPacket(pkt);
            if (TagGameManager.Instance != null)
            {
                TagGameManager.Instance.StartOnlineMatch(seed, SelectedMode, oniId);
            }
        }

        public void SendLocalCaughtEvent()
        {
            if (!IsOnlineActive) return;
            SendPacket(new PeerStatePacket
            {
                type = "TAG",
                id = LocalPeerId,
                targetId = LocalPeerId,
                caught = true
            });
        }

        public void SendTagCatch(string runnerPeerId)
        {
            if (!IsOnlineActive || string.IsNullOrEmpty(runnerPeerId)) return;
            SendPacket(new PeerStatePacket
            {
                type = "TAG",
                id = LocalPeerId,
                targetId = runnerPeerId,
                caught = true
            });
        }

        public void LeaveRoom()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try { MinatoP2P_Leave(); } catch { }
#endif
            IsOnlineActive = false;
            IsHost = false;
            RoomCode = "";
            StatusMessage = "";
            PeerIds.Clear();
            RemoteStates.Clear();
            ClearAllRemoteAvatars();
        }

        private void BroadcastConfig()
        {
            SendPacket(new PeerStatePacket
            {
                type = "CFG",
                id = LocalPeerId,
                matchMode = SelectedMode == OnlineMode.PvpTag ? "PVP" : "COOP"
            });
        }

        private void SendPacket(PeerStatePacket pkt)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try
            {
                string json = JsonUtility.ToJson(pkt);
                MinatoP2P_Send(json);
            }
            catch (Exception) { }
#endif
        }

        private void Update()
        {
            if (!IsOnlineActive) return;

            // Interpolate remote player visuals smoothly
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            foreach (KeyValuePair<string, RemotePlayerVisual> kv in _avatars)
            {
                if (kv.Value != null) kv.Value.Tick(dt);
            }

            TagGameManager gm = TagGameManager.Instance;
            if (gm == null || gm.State != TagGameManager.GameState.Playing) return;

            _sendTimer += dt;
            if (_sendTimer >= 0.066f) // 15 Hz direct P2P sync
            {
                _sendTimer = 0f;
                PlayerTagController p = gm.LocalPlayer;
                if (p != null)
                {
                    SendPacket(new PeerStatePacket
                    {
                        type = "STATE",
                        id = LocalPeerId,
                        x = p.transform.position.x,
                        y = p.transform.position.y,
                        z = p.transform.position.z,
                        yaw = p.transform.eulerAngles.y,
                        mode = p.CurrentModeLabel,
                        spd = p.CurrentSpeedMetersPerSec,
                        oni = p.isOnlineOni,
                        caught = false,
                        rem = gm.RemainingTime
                    });
                }
            }
        }

        // JS -> Unity SendMessage callbacks
        public void OnP2POpened(string json)
        {
            OpenEventData d = JsonUtility.FromJson<OpenEventData>(json);
            if (d == null) return;
            LocalPeerId = d.id;
            RoomCode = d.room;
            IsHost = d.host;
            IsOnlineActive = true;
            if (!PeerIds.Contains(LocalPeerId)) PeerIds.Insert(0, LocalPeerId);
            StatusMessage = IsHost
                ? "Room " + RoomCode + " Open! Share link to invite (max 4P)"
                : "Connected to Room " + RoomCode + "!";
            if (IsHost) BroadcastConfig();
        }

        public void OnP2PRoster(string json)
        {
            RosterEventData d = JsonUtility.FromJson<RosterEventData>(json);
            if (d == null || d.peers == null) return;
            PeerIds.Clear();
            for (int i = 0; i < d.peers.Length; i++)
            {
                if (!string.IsNullOrEmpty(d.peers[i])) PeerIds.Add(d.peers[i]);
            }
            StatusMessage = "Room " + RoomCode + "  (" + PeerIds.Count + "/4 Players)";
            if (IsHost) BroadcastConfig();

            // Clean up avatars for disconnected peers
            List<string> toRemove = new List<string>();
            foreach (KeyValuePair<string, RemotePlayerVisual> kv in _avatars)
            {
                if (!PeerIds.Contains(kv.Key)) toRemove.Add(kv.Key);
            }
            for (int i = 0; i < toRemove.Count; i++)
            {
                if (_avatars[toRemove[i]] != null) Destroy(_avatars[toRemove[i]].gameObject);
                _avatars.Remove(toRemove[i]);
                RemoteStates.Remove(toRemove[i]);
            }
        }

        public void OnP2PRoomCodeEntered(string code)
        {
            if (!string.IsNullOrEmpty(code)) JoinRoom(code);
        }

        public void OnP2PError(string msg)
        {
            StatusMessage = "P2P Error: " + msg;
        }

        public void OnP2PClosed(string reason)
        {
            IsOnlineActive = false;
            StatusMessage = "Disconnected: " + reason;
            ClearAllRemoteAvatars();
        }

        public void OnP2PMessage(string json)
        {
            PeerStatePacket pkt = JsonUtility.FromJson<PeerStatePacket>(json);
            if (pkt == null || string.IsNullOrEmpty(pkt.type)) return;
            if (pkt.id == LocalPeerId && pkt.type == "STATE") return;

            if (pkt.type == "CFG")
            {
                SelectedMode = pkt.matchMode == "PVP" ? OnlineMode.PvpTag : OnlineMode.Coop;
            }
            else if (pkt.type == "START")
            {
                OnlineMode m = pkt.matchMode == "PVP" ? OnlineMode.PvpTag : OnlineMode.Coop;
                SelectedMode = m;
                if (TagGameManager.Instance != null)
                {
                    TagGameManager.Instance.StartOnlineMatch(pkt.seed, m, pkt.oniId);
                }
            }
            else if (pkt.type == "TAG")
            {
                if (TagGameManager.Instance != null && pkt.targetId == LocalPeerId && pkt.caught)
                {
                    TagGameManager.Instance.NotifyPlayerCaught();
                }
            }
            else if (pkt.type == "STATE")
            {
                RemoteStates[pkt.id] = pkt;
                RemotePlayerVisual av;
                if (!_avatars.TryGetValue(pkt.id, out av) || av == null)
                {
                    av = CreateRemoteAvatar(pkt.id, PeerIds.IndexOf(pkt.id));
                    _avatars[pkt.id] = av;
                }
                av.ApplyState(pkt);
            }
        }

        public Vector3 GetNearestAliveRunnerPos(Vector3 fromPos, out string targetPeerId)
        {
            targetPeerId = "";
            Vector3 bestPos = fromPos;
            float bestDist = 99999f;
            foreach (KeyValuePair<string, RemotePlayerVisual> kv in _avatars)
            {
                PeerStatePacket st;
                if (!RemoteStates.TryGetValue(kv.Key, out st)) continue;
                if (st.oni || st.caught) continue;
                float d = Vector3.Distance(fromPos, kv.Value.transform.position);
                if (d < bestDist)
                {
                    bestDist = d;
                    bestPos = kv.Value.transform.position;
                    targetPeerId = kv.Key;
                }
            }
            return bestPos;
        }

        private RemotePlayerVisual CreateRemoteAvatar(string peerId, int index)
        {
            TagGameManager gm = TagGameManager.Instance;
            GameObject root = new GameObject("RemotePlayer_" + peerId);
            RemotePlayerVisual av = root.AddComponent<RemotePlayerVisual>();
            GameObject runner = gm != null && gm.humanRunnerPrefab != null ? Instantiate(gm.humanRunnerPrefab) : GameObject.CreatePrimitive(PrimitiveType.Capsule);
            GameObject car = gm != null && gm.cityCarPrefab != null ? Instantiate(gm.cityCarPrefab) : null;
            GameObject bike = gm != null && gm.cityBicyclePrefab != null ? Instantiate(gm.cityBicyclePrefab) : null;
            av.Setup(peerId, index < 0 ? 1 : index, runner, car, bike);
            return av;
        }

        public void ClearAllRemoteAvatars()
        {
            foreach (KeyValuePair<string, RemotePlayerVisual> kv in _avatars)
            {
                if (kv.Value != null) Destroy(kv.Value.gameObject);
            }
            _avatars.Clear();
            RemoteStates.Clear();
        }
    }

    public class RemotePlayerVisual : MonoBehaviour
    {
        private GameObject _runner;
        private GameObject _car;
        private GameObject _bike;
        private GameObject _beacon;
        private Renderer _beaconRend;
        private Vector3 _targetPos;
        private float _targetYaw;
        private bool _hasTarget;
        private string _curMode = "FOOT";
        private bool _isOni;

        public void Setup(string peerId, int slotIndex, GameObject runner, GameObject car, GameObject bike)
        {
            _runner = runner;
            _car = car;
            _bike = bike;

            if (_runner != null)
            {
                _runner.transform.SetParent(transform, false);
                _runner.transform.localPosition = Vector3.zero;
            }
            if (_car != null)
            {
                _car.transform.SetParent(transform, false);
                _car.transform.localPosition = Vector3.zero;
                _car.SetActive(false);
            }
            if (_bike != null)
            {
                _bike.transform.SetParent(transform, false);
                _bike.transform.localPosition = Vector3.zero;
                _bike.SetActive(false);
            }

            Color[] slotColors = new Color[]
            {
                new Color(0.18f, 0.85f, 0.56f),
                new Color(0.22f, 0.68f, 0.98f),
                new Color(0.98f, 0.78f, 0.14f),
                new Color(0.76f, 0.42f, 0.98f)
            };
            Color col = slotColors[Mathf.Abs(slotIndex) % slotColors.Length];
            TintRunner(col);

            _beacon = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _beacon.name = "RemoteBeacon";
            Destroy(_beacon.GetComponent<Collider>());
            _beacon.transform.SetParent(transform, false);
            _beacon.transform.localPosition = new Vector3(0f, 2.5f, 0f);
            _beacon.transform.localScale = Vector3.one * 0.45f;
            _beaconRend = _beacon.GetComponent<Renderer>();
            SetBeaconColor(col);
        }

        public void ApplyState(P2PNetworkManager.PeerStatePacket pkt)
        {
            Vector3 p = new Vector3(pkt.x, pkt.y, pkt.z);
            if (!_hasTarget)
            {
                transform.position = p;
                transform.rotation = Quaternion.Euler(0f, pkt.yaw, 0f);
                _hasTarget = true;
            }
            _targetPos = p;
            _targetYaw = pkt.yaw;

            if (pkt.oni != _isOni)
            {
                _isOni = pkt.oni;
                Color c = _isOni ? new Color(1f, 0.16f, 0.12f) : new Color(0.22f, 0.88f, 0.62f);
                TintRunner(c);
                SetBeaconColor(c);
            }

            string m = string.IsNullOrEmpty(pkt.mode) ? "FOOT" : pkt.mode;
            if (m != _curMode)
            {
                _curMode = m;
                if (_car != null) _car.SetActive(m == "CAR");
                if (_bike != null) _bike.SetActive(m == "BIKE");
                if (_runner != null)
                {
                    _runner.SetActive(true);
                    _runner.transform.localPosition = (m == "CAR" || m == "BIKE") ? new Vector3(0f, 0.45f, 0f) : Vector3.zero;
                }
                if (_beacon != null)
                {
                    _beacon.transform.localPosition = new Vector3(0f, (m == "CAR" ? 2.85f : 2.5f), 0f);
                }
            }
        }

        public void Tick(float dt)
        {
            if (!_hasTarget) return;
            transform.position = Vector3.Lerp(transform.position, _targetPos, 1f - Mathf.Exp(-16f * dt));
            Quaternion tRot = Quaternion.Euler(0f, _targetYaw, 0f);
            transform.rotation = Quaternion.Slerp(transform.rotation, tRot, 1f - Mathf.Exp(-16f * dt));
        }

        private void TintRunner(Color col)
        {
            if (_runner == null) return;
            Renderer[] rs = _runner.GetComponentsInChildren<Renderer>();
            for (int i = 0; i < rs.Length; i++)
            {
                string n = rs[i].gameObject.name;
                if (n == "Torso" || n == "Arm_L" || n == "Arm_R")
                {
                    MaterialPropertyBlock mpb = new MaterialPropertyBlock();
                    rs[i].GetPropertyBlock(mpb);
                    mpb.SetColor("_BaseColor", col);
                    rs[i].SetPropertyBlock(mpb);
                }
            }
        }

        private void SetBeaconColor(Color col)
        {
            if (_beaconRend == null) return;
            Shader s = Shader.Find("Universal Render Pipeline/Lit");
            if (s != null)
            {
                Material m = new Material(s);
                m.SetColor("_BaseColor", col);
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", col * 2.2f);
                _beaconRend.sharedMaterial = m;
            }
        }
    }
}
