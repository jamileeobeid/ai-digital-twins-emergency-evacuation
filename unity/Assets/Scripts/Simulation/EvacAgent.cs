using UnityEngine;
using UnityEngine.AI;

namespace EvacTwin.Simulation
{
    public enum AgentStatus { Waiting, Evacuating, Evacuated, Trapped }

    /// <summary>
    /// One simulated occupant. Waits for its reaction time, then walks to the nearest
    /// reachable, unblocked exit (by actual walking distance on the NavMesh, not straight line),
    /// and re-plans if that exit becomes blocked.
    /// Put this on a capsule prefab together with a NavMeshAgent.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class EvacAgent : MonoBehaviour
    {
        public int AgentId { get; private set; }
        public AgentStatus Status { get; private set; } = AgentStatus.Waiting;
        public ExitPoint TargetExit { get; private set; }
        public float ReactionTime { get; private set; }
        public float WalkSpeed { get; private set; }
        public float ExitTime { get; private set; } = -1f;
        public string ExitId => TargetExit != null ? TargetExit.exitId : "";
        public Vector3 Velocity => _nav != null && _nav.enabled ? _nav.velocity : Vector3.zero;

        [Tooltip("How often (s) the agent re-checks whether a better / still-open exit exists.")]
        public float replanInterval = 2f;

        NavMeshAgent _nav;
        Renderer _renderer;
        float _nextReplan;
        float _lastStepTime;
        float _stuckTime;
        Vector3 _lastPos;

        [Tooltip("If an evacuating agent hardly moves for this many seconds, its route is recalculated.")]
        public float stuckTimeout = 3f;

        static readonly Color WaitingColor    = new Color(0.6f, 0.6f, 0.6f);
        static readonly Color EvacuatingColor = new Color(0.2f, 0.5f, 1f);
        static readonly Color EvacuatedColor  = new Color(0.2f, 0.8f, 0.3f);
        static readonly Color TrappedColor    = new Color(0.9f, 0.1f, 0.1f);

        public void Init(int id, float walkSpeed, float reactionTime)
        {
            AgentId = id;
            WalkSpeed = walkSpeed;
            ReactionTime = reactionTime;
            _nav = GetComponent<NavMeshAgent>();
            _renderer = GetComponentInChildren<Renderer>();
            _nav.speed = walkSpeed;
            _nav.isStopped = true;
            SetStatus(AgentStatus.Waiting);
        }

        /// <summary>Called by SimulationManager every simulation step.</summary>
        public void Step(float simTime)
        {
            if (Status == AgentStatus.Evacuated || Status == AgentStatus.Trapped) { _lastStepTime = simTime; return; }

            // Fire carved the NavMesh away under this agent -> cannot move any more
            if (!_nav.isOnNavMesh) { Trap(); return; }

            float prevStep = _lastStepTime;
            _lastStepTime = simTime;

            switch (Status)
            {
                case AgentStatus.Waiting:
                    if (simTime >= ReactionTime) { ChooseExit(simTime); _lastPos = transform.position; _stuckTime = 0f; }
                    break;

                case AgentStatus.Evacuating:
                    // Caught by the fire? (should be rare: fire carves the NavMesh)
                    foreach (var fire in FireHazard.All)
                        if (fire.IsInside(transform.position)) { Trap(); return; }

                    if (TargetExit == null || TargetExit.isBlocked || simTime >= _nextReplan)
                        ChooseExit(simTime);

                    // Safety net: if the agent has barely moved for a while, force a fresh route
                    float dt = simTime - prevStep;
                    if ((transform.position - _lastPos).sqrMagnitude < 0.0025f) _stuckTime += dt;
                    else { _stuckTime = 0f; _lastPos = transform.position; }
                    if (_stuckTime >= stuckTimeout && Status == AgentStatus.Evacuating)
                    {
                        _stuckTime = 0f;
                        _lastPos = transform.position;
                        _nav.ResetPath();
                        TargetExit = null;          // forces ChooseExit to set a new destination
                        ChooseExit(simTime);
                    }

                    if (Status == AgentStatus.Evacuating && TargetExit != null && !_nav.pathPending)
                    {
                        Vector3 d = transform.position - TargetExit.transform.position;
                        d.y = 0f;
                        if (d.magnitude <= TargetExit.arrivalRadius) Evacuate(simTime);
                    }
                    break;
            }
        }

        void ChooseExit(float simTime)
        {
            _nextReplan = simTime + replanInterval;
            ExitPoint best = null;
            float bestLen = float.MaxValue;
            var path = new NavMeshPath();

            foreach (var exit in ExitPoint.All)
            {
                if (exit.isBlocked) continue;
                if (!NavMesh.CalculatePath(transform.position, exit.transform.position, NavMesh.AllAreas, path)) continue;
                if (path.status != NavMeshPathStatus.PathComplete) continue;
                float len = PathLength(path);
                if (len < bestLen) { bestLen = len; best = exit; }
            }

            if (best == null) { Trap(); return; }

            if (best != TargetExit || Status != AgentStatus.Evacuating)
            {
                TargetExit = best;
                _nav.isStopped = false;
                _nav.SetDestination(best.transform.position);
            }
            SetStatus(AgentStatus.Evacuating);
        }

        void Evacuate(float simTime)
        {
            ExitTime = simTime;
            TargetExit.evacueeCount++;
            SetStatus(AgentStatus.Evacuated);
            _nav.isStopped = true;
            _nav.enabled = false;          // stop blocking other agents at the door
            gameObject.SetActive(false);   // leave the building
        }

        void Trap()
        {
            SetStatus(AgentStatus.Trapped);
            if (_nav.enabled && _nav.isOnNavMesh) _nav.isStopped = true;
        }

        void SetStatus(AgentStatus s)
        {
            Status = s;
            if (_renderer == null) return;
            _renderer.material.color = s switch
            {
                AgentStatus.Waiting    => WaitingColor,
                AgentStatus.Evacuating => EvacuatingColor,
                AgentStatus.Evacuated  => EvacuatedColor,
                _                      => TrappedColor,
            };
        }

        static float PathLength(NavMeshPath p)
        {
            float len = 0f;
            var c = p.corners;
            for (int i = 1; i < c.Length; i++) len += Vector3.Distance(c[i - 1], c[i]);
            return len;
        }
    }
}
