using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace EvacTwin.Simulation
{
    /// <summary>
    /// Runs one what-if evacuation scenario:
    ///   1. validates the scenario,
    ///   2. spawns N agents at random walkable points inside the spawn zones (seeded),
    ///   3. ignites the fire(s), steps the simulation, samples virtual sensors,
    ///   4. writes telemetry + KPIs to CSV/JSON when everyone is out (or max time is reached).
    /// Put this on an empty GameObject called "SimulationManager".
    /// Press Play, then click "Start run" in the top-left panel.
    /// </summary>
    public class SimulationManager : MonoBehaviour
    {
        public ScenarioConfig scenario = new ScenarioConfig();

        [Tooltip("Capsule prefab with NavMeshAgent + EvacAgent.")]
        public EvacAgent agentPrefab;

        [Tooltip("Optional: animated character prefabs (each with NavMeshAgent + EvacAgent). If set, occupants cycle through these instead of the capsule. The choice does not change the random seed, so results stay identical.")]
        public EvacAgent[] agentVariants;

        [Tooltip("Box colliders (Is Trigger) covering the rooms/floors where people start. Agents spawn inside them.")]
        public BoxCollider[] spawnZones;

        [Tooltip("Only place occupants inside the building (walls on almost every side), not in outdoor areas such as the courtyard inside an L-shaped building.")]
        public bool spawnIndoorsOnly = true;

        [Tooltip("Start automatically when entering Play mode.")]
        public bool autoStart = false;

        public bool IsRunning { get; private set; }
        public float SimTime { get; private set; }
        public IReadOnlyList<EvacAgent> Agents => _agents;

        readonly List<EvacAgent> _agents = new List<EvacAgent>();
        TelemetryLogger _logger;
        float _nextSample;
        System.Random _rng;
        int[] _placedPerZone;

        void Start()
        {
            if (autoStart) StartRun();
        }

        void Update()
        {
            if (!IsRunning) return;

            float dt = Time.deltaTime;
            SimTime += dt;

            foreach (var fire in FireHazard.All) fire.Step(dt);
            foreach (var a in _agents) a.Step(SimTime);

            if (SimTime >= _nextSample)
            {
                _logger.Sample(SimTime, _agents);
                _nextSample += scenario.sampleInterval;
            }

            if (AllDone() || SimTime >= scenario.maxDurationSeconds) FinishRun();
        }

        public void StartRun()
        {
            if (!scenario.Validate(out string error))
            {
                Debug.LogError($"[EvacTwin] Invalid scenario: {error} - run not started.");
                return;
            }
            if (agentPrefab == null || spawnZones == null || spawnZones.Length == 0)
            {
                Debug.LogError("[EvacTwin] Assign the agent prefab and at least one spawn zone.");
                return;
            }
            if (ExitPoint.All.Count == 0)
            {
                Debug.LogError("[EvacTwin] No ExitPoint in the scene.");
                return;
            }

            ResetRun();
            _rng = new System.Random(scenario.randomSeed);
            Time.timeScale = scenario.timeScale;

            _placedPerZone = new int[spawnZones.Length];
            for (int i = 0; i < scenario.occupantCount; i++)
            {
                if (!TryRandomSpawnPoint(out Vector3 pos))
                {
                    Debug.LogWarning($"[EvacTwin] Could only place {i} of {scenario.occupantCount} agents - check spawn zones are on the NavMesh.");
                    break;
                }
                var prefab = (agentVariants != null && agentVariants.Length > 0 && agentVariants[i % agentVariants.Length] != null)
                    ? agentVariants[i % agentVariants.Length] : agentPrefab;
                var agent = Instantiate(prefab, pos, Quaternion.identity, transform);
                agent.name = $"Agent_{i:D4}";
                float speed = Mathf.Clamp(NextGaussian(scenario.walkSpeedMean, scenario.walkSpeedStdDev),
                                          scenario.walkSpeedMin, scenario.walkSpeedMax);
                float reaction = Mathf.Lerp(scenario.reactionTimeMin, scenario.reactionTimeMax, (float)_rng.NextDouble());
                agent.Init(i, speed, reaction);
                _agents.Add(agent);
            }

            if (scenario.igniteFireAtStart)
                foreach (var fire in FireHazard.All) fire.Ignite();

            string runId = $"{scenario.scenarioName}_seed{scenario.randomSeed}_{System.DateTime.Now:yyyyMMdd_HHmmss}";
            _logger = new TelemetryLogger(runId);
            SimTime = 0f;
            _nextSample = 0f;
            IsRunning = true;
            Debug.Log($"[EvacTwin] Run {runId} started with {_agents.Count} agents.");
            var perZone = new System.Text.StringBuilder("[EvacTwin] Occupants per spawn zone: ");
            for (int z = 0; z < spawnZones.Length; z++)
            {
                perZone.Append($"{spawnZones[z].name}={_placedPerZone[z]}  ");
                if (_placedPerZone[z] == 0)
                    Debug.LogWarning($"[EvacTwin] Nobody could be placed in {spawnZones[z].name}: that area has no walking route to any exit (check the stairs / NavMesh).");
            }
            Debug.Log(perZone.ToString());
        }

        void FinishRun()
        {
            IsRunning = false;
            Time.timeScale = 1f;
            _logger.Sample(SimTime, _agents);
            _logger.WriteResults(scenario, _agents, SimTime);

            int evac = 0, trapped = 0;
            foreach (var a in _agents)
            {
                if (a.Status == AgentStatus.Evacuated) evac++;
                else if (a.Status == AgentStatus.Trapped) trapped++;
            }
            Debug.Log($"[EvacTwin] Run finished at t={SimTime:F1}s - evacuated {evac}/{_agents.Count}, trapped {trapped}. " +
                      $"Results: {_logger.RunFolder}");
        }

        public void ResetRun()
        {
            IsRunning = false;
            Time.timeScale = 1f;
            foreach (var a in _agents) if (a != null) Destroy(a.gameObject);
            _agents.Clear();
            foreach (var e in ExitPoint.All) e.ResetStats();
            foreach (var f in FireHazard.All) f.Extinguish();
        }

        bool AllDone()
        {
            foreach (var a in _agents)
                if (a.Status == AgentStatus.Waiting || a.Status == AgentStatus.Evacuating) return false;
            return true;
        }

        bool TryRandomSpawnPoint(out Vector3 result)
        {
            for (int attempt = 0; attempt < 120; attempt++)
            {
                int zi = _rng.Next(spawnZones.Length);
                var zone = spawnZones[zi];
                Bounds b = zone.bounds;
                var p = new Vector3(
                    Mathf.Lerp(b.min.x, b.max.x, (float)_rng.NextDouble()),
                    b.center.y,
                    Mathf.Lerp(b.min.z, b.max.z, (float)_rng.NextDouble()));
                if (NavMesh.SamplePosition(p, out NavMeshHit hit, b.extents.y + 0.5f, NavMesh.AllAreas))
                {
                    bool insideFire = false;
                    foreach (var f in FireHazard.All) if (f.IsInside(hit.position)) insideFire = true;
                    if (!insideFire && (!spawnIndoorsOnly || IsIndoors(hit.position)) && CanReachAnyExit(hit.position)) { result = hit.position; _placedPerZone[zi]++; return true; }
                }
            }
            result = Vector3.zero;
            return false;
        }

        /// <summary>
        /// A point counts as indoors when horizontal rays (at knee height, below window sills) hit the
        /// building's walls in at least 7 of 8 directions. Outdoor spots next to the building fail
        /// because most rays go out into open space. Needs the building's colliders (Generate Colliders on the FBX).
        /// </summary>
        bool IsIndoors(Vector3 pos)
        {
            Vector3 origin = pos + Vector3.up * 0.5f;
            int hits = 0;
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI / 4f;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                if (Physics.Raycast(origin, dir, 120f, ~0, QueryTriggerInteraction.Ignore)) hits++;
            }
            return hits >= 7;
        }

        /// <summary>
        /// Rejects spawn points that have no walking route to any exit
        /// (e.g. floor patches outside the building on upper storeys, or sealed rooms),
        /// so occupants are only placed where a real evacuation is possible.
        /// </summary>
        bool CanReachAnyExit(Vector3 pos)
        {
            var path = new NavMeshPath();
            foreach (var exit in ExitPoint.All)
            {
                if (NavMesh.CalculatePath(pos, exit.transform.position, NavMesh.AllAreas, path)
                    && path.status == NavMeshPathStatus.PathComplete)
                    return true;
            }
            return false;
        }

        float NextGaussian(float mean, float sd)
        {
            // Box-Muller using the seeded RNG
            double u1 = 1.0 - _rng.NextDouble();
            double u2 = _rng.NextDouble();
            double z = System.Math.Sqrt(-2.0 * System.Math.Log(u1)) * System.Math.Sin(2.0 * System.Math.PI * u2);
            return mean + sd * (float)z;
        }

        void OnGUI()
        {
            int evac = 0, trapped = 0;
            foreach (var a in _agents)
            {
                if (a.Status == AgentStatus.Evacuated) evac++;
                else if (a.Status == AgentStatus.Trapped) trapped++;
            }
            GUILayout.BeginArea(new Rect(10, 10, 320, 170), GUI.skin.box);
            GUILayout.Label($"EvacTwin - {scenario.scenarioName} (seed {scenario.randomSeed})");
            GUILayout.Label($"Time: {SimTime:F1} s   x{scenario.timeScale:F0}");
            GUILayout.Label($"Evacuated: {evac} / {_agents.Count}    Trapped: {trapped}");
            GUILayout.Label($"Remaining: {_agents.Count - evac - trapped}");
            GUILayout.BeginHorizontal();
            GUI.enabled = !IsRunning;
            if (GUILayout.Button("Start run")) StartRun();
            GUI.enabled = true;
            if (GUILayout.Button("Reset")) ResetRun();
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }
    }
}
