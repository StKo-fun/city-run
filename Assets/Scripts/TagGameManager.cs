using System.Collections.Generic;
using UnityEngine;

namespace MinatoTag
{
    public class TagGameManager : MonoBehaviour
    {
        public enum GameState
        {
            Title,
            Playing,
            Won,
            Caught
        }

        public static TagGameManager Instance { get; private set; }
        public static readonly List<VehicleMount> AllVehicles = new List<VehicleMount>();

        [Header("Prefabs")]
        public GameObject humanRunnerPrefab;
        public GameObject cityCarPrefab;
        public GameObject cityBicyclePrefab;

        [Header("Game Rules")]
        public float surviveDuration = 90f;
        public int targetCars = 16;
        public int targetBicycles = 20;
        public int targetOniCount = 3;

        private PlayerTagController _player;
        private FollowCameraController _camCtrl;
        private MobileTouchHUD _hud;
        private readonly List<OniChaser> _oniList = new List<OniChaser>();
        private readonly List<Vector3> _carSpawns = new List<Vector3>();
        private readonly List<Vector3> _bikeSpawns = new List<Vector3>();
        private Vector3 _playerTitleSpawn;
        private Quaternion _playerSpawnRot = Quaternion.identity;

        private GameState _state = GameState.Title;
        private float _remainingTime;
        private float _peakAltitude;
        private bool _onlinePvpActive;

        public GameState State => _state;
        public float RemainingTime => _remainingTime;
        public PlayerTagController LocalPlayer => _player;

        public float NearestOniDistance
        {
            get
            {
                if (_player == null) return 999f;
                float best = 999f;
                for (int i = 0; i < _oniList.Count; i++)
                {
                    if (_oniList[i] == null || !_oniList[i].gameObject.activeInHierarchy) continue;
                    float d = Vector3.Distance(_player.transform.position, _oniList[i].transform.position);
                    if (d < best) best = d;
                }
                if (_onlinePvpActive && P2PNetworkManager.Instance != null && !_player.isOnlineOni)
                {
                    foreach (KeyValuePair<string, P2PNetworkManager.PeerStatePacket> kv in P2PNetworkManager.Instance.RemoteStates)
                    {
                        if (!kv.Value.oni) continue;
                        float d = Vector3.Distance(_player.transform.position, new Vector3(kv.Value.x, kv.Value.y, kv.Value.z));
                        if (d < best) best = d;
                    }
                }
                return best;
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            _camCtrl = Camera.main != null ? Camera.main.GetComponent<FollowCameraController>() : null;
            _hud = GetComponent<MobileTouchHUD>();

            SetupPlayer();
            SpawnAllVehicles();
            SpawnOniChasers();

            if (_camCtrl != null)
            {
                _camCtrl.target = _player;
                _camCtrl.SetOverviewMode(true);
            }
            if (_hud != null)
            {
                _hud.Bind(_player, _camCtrl);
                _hud.ShowTitle();
            }
            _remainingTime = surviveDuration;
        }

        public void StartGame()
        {
            _onlinePvpActive = false;
            StartMatchInternal(UnityEngine.Random.Range(1000, 999999), true, false);
        }

        public void StartOnlineMatch(int seed, P2PNetworkManager.OnlineMode mode, string oniPeerId)
        {
            bool pvp = mode == P2PNetworkManager.OnlineMode.PvpTag;
            _onlinePvpActive = pvp;
            bool localIsOni = pvp && P2PNetworkManager.Instance != null && P2PNetworkManager.Instance.LocalPeerId == oniPeerId;
            StartMatchInternal(seed, !pvp, localIsOni);
        }

        private void StartMatchInternal(int skySeed, bool enableAiOni, bool localIsOni)
        {
            _state = GameState.Playing;
            _remainingTime = surviveDuration;

            // Reset vehicles and Oni cleanly first
            for (int i = 0; i < _oniList.Count; i++)
            {
                if (_oniList[i] != null) _oniList[i].ResetAndDismount();
            }
            RepositionVehicles();

            Vector3 skyPos;
            Quaternion skyRot;
            PickRandomSkySpawn(skySeed, out skyPos, out skyRot);
            _peakAltitude = skyPos.y;

            _player.ResetState(skyPos, skyRot);
            _player.SetOnlineOniRole(localIsOni);
            _player.SetPlaying(true);
            _player.StartInitialSkyFlight(10.0f); // First 10s free panoramic flight!

            if (enableAiOni)
            {
                RepositionOniChasers();
            }
            else
            {
                for (int i = 0; i < _oniList.Count; i++)
                {
                    if (_oniList[i] != null)
                    {
                        _oniList[i].SetActive(false);
                        _oniList[i].gameObject.SetActive(false);
                    }
                }
            }

            if (_camCtrl != null) _camCtrl.SetOverviewMode(false);
            if (_hud != null) _hud.ShowGameplay();
        }

        public void NotifyPlayerCaught()
        {
            if (_state != GameState.Playing) return;
            _state = GameState.Caught;
            _player.SetPlaying(false);
            for (int i = 0; i < _oniList.Count; i++)
            {
                if (_oniList[i] != null) _oniList[i].SetActive(false);
            }
            if (P2PNetworkManager.Instance != null && P2PNetworkManager.Instance.IsOnlineActive)
            {
                P2PNetworkManager.Instance.SendLocalCaughtEvent();
            }
            if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.PlayCaught();
            if (_hud != null) _hud.ShowResult(false, surviveDuration - _remainingTime, _peakAltitude);
        }

        private void Update()
        {
            if (_state != GameState.Playing) return;

            _remainingTime -= Time.deltaTime;
            if (_player != null && _player.transform.position.y > _peakAltitude)
            {
                _peakAltitude = _player.transform.position.y;
            }

            // Online PvP Oni catch check
            if (_onlinePvpActive && _player != null && _player.isOnlineOni && P2PNetworkManager.Instance != null)
            {
                string targetId;
                Vector3 runnerPos = P2PNetworkManager.Instance.GetNearestAliveRunnerPos(_player.transform.position, out targetId);
                if (!string.IsNullOrEmpty(targetId) && Vector3.Distance(_player.transform.position, runnerPos) <= 2.3f)
                {
                    P2PNetworkManager.Instance.SendTagCatch(targetId);
                    _remainingTime = 0f;
                    _state = GameState.Won;
                    _player.SetPlaying(false);
                    if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.PlayWin();
                    if (_hud != null) _hud.ShowResult(true, surviveDuration, _peakAltitude);
                    return;
                }
            }

            if (_remainingTime <= 0f)
            {
                _remainingTime = 0f;
                bool won = !(_onlinePvpActive && _player != null && _player.isOnlineOni);
                _state = won ? GameState.Won : GameState.Caught;
                _player.SetPlaying(false);
                for (int i = 0; i < _oniList.Count; i++)
                {
                    if (_oniList[i] != null) _oniList[i].SetActive(false);
                }
                if (ProceduralSFX.Instance != null)
                {
                    if (won) ProceduralSFX.Instance.PlayWin();
                    else ProceduralSFX.Instance.PlayCaught();
                }
                if (_hud != null) _hud.ShowResult(won, surviveDuration, _peakAltitude);
            }
        }

        private void PickRandomSkySpawn(int seed, out Vector3 skyPos, out Quaternion skyRot)
        {
            System.Random rng = new System.Random(seed);
            skyPos = new Vector3(0f, 200f, 0f);
            for (int i = 0; i < 16; i++)
            {
                float sx = Mathf.Lerp(-420f, 420f, (float)rng.NextDouble());
                float sz = Mathf.Lerp(-460f, 380f, (float)rng.NextDouble());

                RaycastHit hit;
                float groundOrRoofY = 25f;
                if (Physics.SphereCast(new Vector3(sx, 450f, sz), 8f, Vector3.down, out hit, 500f, (1 << 6) | (1 << 7), QueryTriggerInteraction.Ignore))
                {
                    groundOrRoofY = hit.point.y;
                }
                float skyY = Mathf.Clamp(Mathf.Max(195f, groundOrRoofY + 65f), 195f, 340f);
                Vector3 candPos = new Vector3(sx, skyY, sz);
                if (i == 0) skyPos = candPos;
                if (!Physics.CheckSphere(candPos, 10f, 1 << 6, QueryTriggerInteraction.Ignore))
                {
                    skyPos = candPos;
                    break;
                }
            }

            // Face toward Tokyo Tower / Minato skyline center so the panoramic view looks incredible on start
            Vector3 lookTarget = new Vector3(-40f, 95f, -260f);
            Vector3 flat = lookTarget - skyPos;
            flat.y = 0f;
            if (flat.sqrMagnitude < 25f) flat = Vector3.forward;
            skyRot = Quaternion.LookRotation(flat.normalized, Vector3.up);
        }

        private void SetupPlayer()
        {
            _playerTitleSpawn = FindValidRoadSpot(new Vector2(125f, -355f), 2.8f, 65f);
            Vector3 toTower = new Vector3(-70f, _playerTitleSpawn.y, -490f) - _playerTitleSpawn;
            toTower.y = 0f;
            if (toTower.sqrMagnitude > 1f)
            {
                _playerSpawnRot = Quaternion.LookRotation(toTower.normalized, Vector3.up);
            }

            GameObject pGo = new GameObject("Player");
            pGo.transform.position = _playerTitleSpawn;
            pGo.transform.rotation = _playerSpawnRot;
            pGo.AddComponent<CharacterController>();
            _player = pGo.AddComponent<PlayerTagController>();

            if (humanRunnerPrefab != null)
            {
                GameObject visual = Instantiate(humanRunnerPrefab);
                visual.name = "RunnerVisual";
                _player.BindRunnerVisual(visual);
            }
            _player.SetPlaying(false);
        }

        private void SpawnAllVehicles()
        {
            AllVehicles.Clear();
            _carSpawns.Clear();
            _bikeSpawns.Clear();

            Color[] carColors = new Color[]
            {
                new Color(0.98f, 0.80f, 0.12f),
                new Color(0.14f, 0.68f, 0.98f),
                new Color(0.95f, 0.28f, 0.24f),
                new Color(0.98f, 0.48f, 0.14f),
                new Color(0.20f, 0.84f, 0.56f),
                new Color(0.22f, 0.48f, 0.96f),
                new Color(0.96f, 0.97f, 0.99f),
                new Color(0.68f, 0.44f, 0.96f),
            };

            Vector3 nearCar = FindValidRoadSpot(new Vector2(_playerTitleSpawn.x + 12f, _playerTitleSpawn.z + 10f), 2.5f, 35f);
            Vector3 nearBike = FindValidRoadSpot(new Vector2(_playerTitleSpawn.x - 10f, _playerTitleSpawn.z + 8f), 1.4f, 30f);
            _carSpawns.Add(nearCar);
            _bikeSpawns.Add(nearBike);

            System.Random rng = new System.Random(2025);
            for (int attempt = 0; attempt < 340 && _carSpawns.Count < targetCars; attempt++)
            {
                Vector2 candidate = new Vector2(
                    Mathf.Lerp(-680f, 660f, (float)rng.NextDouble()),
                    Mathf.Lerp(-700f, 700f, (float)rng.NextDouble())
                );
                Vector3 hitPos;
                if (TryFindRoadSurface(candidate, 2.5f, out hitPos))
                {
                    if (!TooClose(hitPos, _carSpawns, 30f))
                    {
                        _carSpawns.Add(hitPos);
                    }
                }
            }

            for (int attempt = 0; attempt < 400 && _bikeSpawns.Count < targetBicycles; attempt++)
            {
                Vector2 candidate = new Vector2(
                    Mathf.Lerp(-680f, 660f, (float)rng.NextDouble()),
                    Mathf.Lerp(-700f, 700f, (float)rng.NextDouble())
                );
                Vector3 hitPos;
                if (TryFindRoadSurface(candidate, 1.4f, out hitPos))
                {
                    if (!TooClose(hitPos, _bikeSpawns, 22f) && !TooClose(hitPos, _carSpawns, 6f))
                    {
                        _bikeSpawns.Add(hitPos);
                    }
                }
            }

            for (int i = 0; i < _carSpawns.Count; i++)
            {
                if (cityCarPrefab == null) break;
                GameObject carGo = Instantiate(cityCarPrefab, _carSpawns[i], Quaternion.Euler(0f, (i * 53f) % 360f, 0f));
                carGo.name = "City_Car_" + i;
                carGo.layer = 8;
                VehicleMount vm = carGo.AddComponent<VehicleMount>();
                vm.kind = VehicleKind.Car;
                vm.maxSpeed = 30f;
                vm.acceleration = 16f;
                vm.brakeDecel = 26f;
                vm.turnRate = 62f;
                vm.minSpeedForTurn = 2.5f;
                vm.controllerRadius = 1.15f;
                vm.controllerHeight = 1.45f;
                vm.visualTiltAngle = 0f;
                vm.SetBodyColor(carColors[i % carColors.Length]);
                AllVehicles.Add(vm);
            }

            for (int i = 0; i < _bikeSpawns.Count; i++)
            {
                if (cityBicyclePrefab == null) break;
                GameObject bikeGo = Instantiate(cityBicyclePrefab, _bikeSpawns[i], Quaternion.Euler(0f, (i * 71f) % 360f, 0f));
                bikeGo.name = "City_Bicycle_" + i;
                bikeGo.layer = 8;
                VehicleMount vm = bikeGo.AddComponent<VehicleMount>();
                vm.kind = VehicleKind.Bicycle;
                vm.maxSpeed = 15f;
                vm.acceleration = 22f;
                vm.brakeDecel = 28f;
                vm.turnRate = 165f;
                vm.minSpeedForTurn = 0.2f;
                vm.controllerRadius = 0.52f;
                vm.controllerHeight = 1.45f;
                vm.visualTiltAngle = 18f;
                vm.SetBodyColor(i % 2 == 0 ? new Color(0.16f, 0.84f, 0.58f) : new Color(0.98f, 0.42f, 0.22f));
                AllVehicles.Add(vm);
            }
        }

        private void RepositionVehicles()
        {
            int carIdx = 0;
            int bikeIdx = 0;
            for (int i = 0; i < AllVehicles.Count; i++)
            {
                VehicleMount v = AllVehicles[i];
                if (v == null) continue;
                v.ClearOccupancy();
                if (v.kind == VehicleKind.Car && carIdx < _carSpawns.Count)
                {
                    v.transform.position = _carSpawns[carIdx];
                    v.transform.rotation = Quaternion.Euler(0f, (carIdx * 53f) % 360f, 0f);
                    carIdx++;
                }
                else if (v.kind == VehicleKind.Bicycle && bikeIdx < _bikeSpawns.Count)
                {
                    v.transform.position = _bikeSpawns[bikeIdx];
                    v.transform.rotation = Quaternion.Euler(0f, (bikeIdx * 71f) % 360f, 0f);
                    bikeIdx++;
                }
            }
        }

        private void SpawnOniChasers()
        {
            _oniList.Clear();
            Vector2[] offsets = new Vector2[]
            {
                new Vector2(95f, 45f),
                new Vector2(-105f, 65f),
                new Vector2(20f, 130f)
            };

            for (int i = 0; i < targetOniCount; i++)
            {
                Vector2 targetXZ = new Vector2(_playerTitleSpawn.x, _playerTitleSpawn.z) + offsets[i % offsets.Length];
                Vector3 pos = FindValidRoadSpot(targetXZ, 1.5f, 50f);
                GameObject oniGo = new GameObject("Oni_" + i);
                oniGo.transform.position = pos;
                OniChaser oni = oniGo.AddComponent<OniChaser>();
                if (humanRunnerPrefab != null)
                {
                    GameObject visual = Instantiate(humanRunnerPrefab);
                    visual.name = "OniVisual";
                    oni.Initialize(_player, visual);
                }
                oni.SetActive(false);
                _oniList.Add(oni);
            }
        }

        private void RepositionOniChasers()
        {
            Vector2[] offsets = new Vector2[]
            {
                new Vector2(95f, 45f),
                new Vector2(-105f, 65f),
                new Vector2(20f, 130f)
            };

            for (int i = 0; i < _oniList.Count; i++)
            {
                if (_oniList[i] == null) continue;
                _oniList[i].gameObject.SetActive(true);
                _oniList[i].ResetAndDismount();
                Vector2 targetXZ = new Vector2(_player.transform.position.x, _player.transform.position.z) + offsets[i % offsets.Length];
                _oniList[i].transform.position = FindValidRoadSpot(targetXZ, 1.5f, 60f);
                _oniList[i].SetActive(true);
            }
        }

        private Vector3 FindValidRoadSpot(Vector2 centerXZ, float clearRadius, float searchRadius)
        {
            Vector3 hitPos;
            if (TryFindRoadSurface(centerXZ, clearRadius, out hitPos)) return hitPos;

            for (float r = 6f; r <= searchRadius; r += 6f)
            {
                for (int a = 0; a < 16; a++)
                {
                    float rad = (a / 16f) * Mathf.PI * 2f;
                    Vector2 testXZ = centerXZ + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * r;
                    if (TryFindRoadSurface(testXZ, clearRadius, out hitPos)) return hitPos;
                }
            }
            return new Vector3(centerXZ.x, 12f, centerXZ.y);
        }

        private bool TryFindRoadSurface(Vector2 xz, float clearRadius, out Vector3 worldPos)
        {
            RaycastHit[] hits = Physics.RaycastAll(new Vector3(xz.x, 220f, xz.y), Vector3.down, 260f, 1 << 7, QueryTriggerInteraction.Ignore);
            float bestRoadY = -999f;
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].collider.name.StartsWith("Road_") && hits[i].normal.y > 0.75f && hits[i].point.y > bestRoadY)
                {
                    bestRoadY = hits[i].point.y;
                }
            }

            if (bestRoadY > -900f)
            {
                Vector3 candidate = new Vector3(xz.x, bestRoadY + 0.05f, xz.y);
                if (!Physics.CheckSphere(candidate + Vector3.up * (clearRadius + 0.35f), clearRadius, 1 << 6, QueryTriggerInteraction.Ignore))
                {
                    worldPos = candidate;
                    return true;
                }
            }
            worldPos = Vector3.zero;
            return false;
        }

        private static bool TooClose(Vector3 pos, List<Vector3> others, float minDist)
        {
            float sq = minDist * minDist;
            for (int i = 0; i < others.Count; i++)
            {
                if ((pos - others[i]).sqrMagnitude < sq) return true;
            }
            return false;
        }
    }
}
