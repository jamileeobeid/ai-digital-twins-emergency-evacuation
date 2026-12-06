using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using EvacTwin.Simulation;

namespace EvacTwin.Web
{
    /// <summary>
    /// Connects the simulation to the EvacTwin web dashboard when the project runs as a Unity Web (WebGL) build.
    ///
    ///   Page  -> Unity : unityInstance.SendMessage("DashboardBridge", "ApplyScenario", "{...json...}")
    ///                    unityInstance.SendMessage("DashboardBridge", "StartRun", "")
    ///                    unityInstance.SendMessage("DashboardBridge", "ResetRun", "")
    ///                    unityInstance.SendMessage("DashboardBridge", "RequestState", "")
    ///   Unity -> Page  : EvacTwin_PostToPage(type, json) in Assets/Plugins/WebGL/EvacTwinBridge.jslib
    ///                    types: ready, scenario, started, progress, finished, error
    ///
    /// The bridge creates itself after the first scene loads in a Web build, so no scene changes are needed,
    /// and it only reads/writes public members of SimulationManager, ExitPoint and FireHazard.
    /// In the Editor you can add it to any GameObject named "DashboardBridge" to test; messages are then logged.
    /// </summary>
    public class DashboardBridge : MonoBehaviour
    {
        public const string ObjectName = "DashboardBridge";

        [Tooltip("Send a progress message every N simulated seconds.")]
        public float progressInterval = 1f;

        [Tooltip("Give each agent a random NavMesh avoidance priority (1-99) from the scenario seed, so agents with equal " +
                 "priority do not block each other in doorways. Same seed = same priorities. Off = Unity's default (50 for all).")]
        public bool randomAvoidancePriority = true;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void EvacTwin_PostToPage(string type, string json);
#else
        static void EvacTwin_PostToPage(string type, string json)
        {
            if (type != "progress") Debug.Log($"[DashboardBridge] -> page '{type}': {json}");
        }
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoCreate()
        {
            if (Application.platform != RuntimePlatform.WebGLPlayer) return;
            if (FindFirstObjectByType<DashboardBridge>() != null) return;
            new GameObject(ObjectName).AddComponent<DashboardBridge>();
        }

        SimulationManager _sim;
        readonly List<ExitPoint> _exits = new List<ExitPoint>();
        readonly List<FireHazard> _fires = new List<FireHazard>();
        bool _wasRunning;
        bool _prioritiesApplied;
        float _nextProgress;
        readonly List<float> _curveT = new List<float>();
        readonly List<int> _curveOut = new List<int>();

        void Awake()
        {
            gameObject.name = ObjectName; // SendMessage finds the bridge by this exact name
#if UNITY_WEBGL && !UNITY_EDITOR
            // Let the dashboard's text boxes receive key presses while Unity is on the same page.
            WebGLInput.captureAllKeyboardInput = false;
#endif
            Application.runInBackground = true;
        }

        void Start()
        {
            _sim = FindFirstObjectByType<SimulationManager>();
            // Include inactive objects so fires switched off by the dashboard can be switched on again.
            _exits.AddRange(FindObjectsByType<ExitPoint>(FindObjectsInactive.Include, FindObjectsSortMode.None));
            _fires.AddRange(FindObjectsByType<FireHazard>(FindObjectsInactive.Include, FindObjectsSortMode.None));
            _exits.Sort((a, b) => string.CompareOrdinal(a.exitId, b.exitId));
            _fires.Sort((a, b) => string.CompareOrdinal(a.fireId, b.fireId));

            if (_sim == null) { Error("No SimulationManager in this scene."); return; }
            Post("ready", JsonUtility.ToJson(State()));
        }

        // ---------- Page -> Unity (called with SendMessage; one string argument each) ----------

        /// <summary>Copies the dashboard's what-if settings into the scene. Ignored while a run is in progress.</summary>
        public void ApplyScenario(string json)
        {
            if (_sim == null) { Error("No SimulationManager in this scene."); return; }
            if (_sim.IsRunning) { Error("A run is in progress. Reset it before changing the scenario."); return; }

            ScenarioMessage m;
            try { m = JsonUtility.FromJson<ScenarioMessage>(json); }
            catch (System.Exception e) { Error("Scenario JSON could not be read: " + e.Message); return; }
            if (m == null) { Error("Empty scenario message."); return; }

            var s = _sim.scenario;
            if (!string.IsNullOrWhiteSpace(m.scenarioName)) s.scenarioName = m.scenarioName.Trim();
            s.randomSeed = m.randomSeed;
            if (m.occupantCount > 0) s.occupantCount = m.occupantCount;
            if (m.timeScale > 0) s.timeScale = Mathf.Clamp(m.timeScale, 1f, 20f);

            var blocked = new HashSet<string>(m.blockedExits ?? new string[0]);
            foreach (var e in _exits) e.isBlocked = blocked.Contains(e.exitId);

            var active = new HashSet<string>(m.activeFires ?? new string[0]);
            foreach (var f in _fires) f.gameObject.SetActive(active.Contains(f.fireId));

            if (!s.Validate(out string err)) { Error("Invalid scenario: " + err); return; }
            Post("scenario", JsonUtility.ToJson(State()));
        }

        public void StartRun(string _)
        {
            if (_sim == null) { Error("No SimulationManager in this scene."); return; }
            if (_sim.IsRunning) { Error("A run is already in progress."); return; }
            _curveT.Clear(); _curveOut.Clear();
            _nextProgress = 0f;
            _sim.StartRun(); // logs its own reason to the console if it refuses to start
            if (!_sim.IsRunning) { Error("The run did not start. Check the browser console for the [EvacTwin] message."); return; }
            ApplyAvoidancePriorities();
            _wasRunning = true;
            Post("started", JsonUtility.ToJson(Counts()));
        }

        public void ResetRun(string _)
        {
            if (_sim == null) return;
            _sim.ResetRun();
            _wasRunning = false;
            Post("scenario", JsonUtility.ToJson(State()));
        }

        public void RequestState(string _)
        {
            if (_sim != null) Post("ready", JsonUtility.ToJson(State()));
        }

        // ---------- Unity -> Page ----------

        void Update()
        {
            if (_sim == null) return;
            bool running = _sim.IsRunning;
            if (!running) _prioritiesApplied = false;
            else if (!_prioritiesApplied) ApplyAvoidancePriorities(); // also covers runs started with Unity's own button
            if (running && _sim.SimTime >= _nextProgress)
            {
                var c = Counts();
                _curveT.Add(Round(c.t)); _curveOut.Add(c.evacuated);
                Post("progress", JsonUtility.ToJson(c));
                _nextProgress += Mathf.Max(0.25f, progressInterval);
            }
            if (_wasRunning && !running)
            {
                _wasRunning = false;
                Post("finished", JsonUtility.ToJson(Finished()));
            }
        }

        /// <summary>Seeded random avoidance priority per agent (variant "V1" from the avoidance tests, 30 Nov).
        /// Only touches NavMeshAgent.avoidancePriority; the shared simulation scripts are unchanged.</summary>
        void ApplyAvoidancePriorities()
        {
            _prioritiesApplied = true;
            if (!randomAvoidancePriority) return;
            var rng = new System.Random(_sim.scenario.randomSeed);
            int n = 0;
            foreach (var a in _sim.Agents)
            {
                if (a == null) continue;
                var nav = a.GetComponent<UnityEngine.AI.NavMeshAgent>();
                if (nav == null) continue;
                nav.avoidancePriority = rng.Next(1, 100);
                n++;
            }
            Debug.Log($"[DashboardBridge] Random avoidance priorities (seed {_sim.scenario.randomSeed}) set for {n} agents.");
        }

        StateMessage State()
        {
            var s = _sim.scenario;
            var st = new StateMessage
            {
                scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name,
                running = _sim.IsRunning,
                scenarioName = s.scenarioName,
                randomSeed = s.randomSeed,
                occupantCount = s.occupantCount,
                timeScale = s.timeScale,
                exits = new ExitInfo[_exits.Count],
                fires = new FireInfo[_fires.Count],
            };
            for (int i = 0; i < _exits.Count; i++)
            {
                var p = _exits[i].transform.position;
                st.exits[i] = new ExitInfo { id = _exits[i].exitId, blocked = _exits[i].isBlocked, x = Round(p.x), y = Round(p.y), z = Round(p.z) };
            }
            for (int i = 0; i < _fires.Count; i++)
            {
                var p = _fires[i].transform.position;
                st.fires[i] = new FireInfo { id = _fires[i].fireId, active = _fires[i].gameObject.activeSelf, x = Round(p.x), y = Round(p.y), z = Round(p.z) };
            }
            return st;
        }

        CountsMessage Counts()
        {
            var c = new CountsMessage { t = _sim.SimTime };
            foreach (var a in _sim.Agents)
            {
                c.total++;
                if (a.Status == AgentStatus.Evacuated) c.evacuated++;
                else if (a.Status == AgentStatus.Trapped) c.trapped++;
            }
            c.remaining = c.total - c.evacuated - c.trapped;
            return c;
        }

        FinishedMessage Finished()
        {
            var c = Counts();
            var s = _sim.scenario;
            float last = 0f, sum = 0f;
            foreach (var a in _sim.Agents)
                if (a.Status == AgentStatus.Evacuated) { last = Mathf.Max(last, a.ExitTime); sum += a.ExitTime; }

            _curveT.Add(Round(c.t)); _curveOut.Add(c.evacuated);
            var f = new FinishedMessage
            {
                runId = $"{s.scenarioName}_seed{s.randomSeed}",
                scenarioName = s.scenarioName,
                randomSeed = s.randomSeed,
                total = c.total,
                evacuated = c.evacuated,
                trapped = c.trapped,
                remaining = c.remaining,
                totalEvacuationTime = Round(last),
                averageExitTime = c.evacuated > 0 ? Round(sum / c.evacuated) : 0f,
                simDuration = Round(c.t),
                timedOut = c.remaining > 0,
                exits = new ExitUsage[_exits.Count],
                curveT = _curveT.ToArray(),
                curveEvacuated = _curveOut.ToArray(),
            };
            for (int i = 0; i < _exits.Count; i++)
                f.exits[i] = new ExitUsage { id = _exits[i].exitId, evacuees = _exits[i].evacueeCount, blocked = _exits[i].isBlocked };
            return f;
        }

        static float Round(float v) => Mathf.Round(v * 100f) / 100f;

        void Error(string msg)
        {
            Debug.LogWarning("[DashboardBridge] " + msg);
            Post("error", JsonUtility.ToJson(new ErrorMessage { message = msg }));
        }

        static void Post(string type, string json) => EvacTwin_PostToPage(type, json);

        // ---------- Message shapes (JsonUtility needs [Serializable] classes with public fields) ----------

        [System.Serializable] public class ScenarioMessage
        {
            public string scenarioName;
            public int randomSeed = 42;
            public int occupantCount = -1;
            public float timeScale = -1f;
            public string[] blockedExits;
            public string[] activeFires;
        }
        [System.Serializable] public class ExitInfo { public string id; public bool blocked; public float x, y, z; }
        [System.Serializable] public class FireInfo { public string id; public bool active; public float x, y, z; }
        [System.Serializable] public class StateMessage
        {
            public string scene; public bool running;
            public string scenarioName; public int randomSeed; public int occupantCount; public float timeScale;
            public ExitInfo[] exits; public FireInfo[] fires;
        }
        [System.Serializable] public class CountsMessage { public float t; public int total, evacuated, trapped, remaining; }
        [System.Serializable] public class ExitUsage { public string id; public int evacuees; public bool blocked; }
        [System.Serializable] public class FinishedMessage
        {
            public string runId, scenarioName; public int randomSeed;
            public int total, evacuated, trapped, remaining;
            public float totalEvacuationTime, averageExitTime, simDuration; public bool timedOut;
            public ExitUsage[] exits; public float[] curveT; public int[] curveEvacuated;
        }
        [System.Serializable] public class ErrorMessage { public string message; }
    }
}
