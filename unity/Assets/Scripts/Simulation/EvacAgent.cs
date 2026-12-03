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

        [Tooltip("Optional: the renderer that shows the status colour (e.g. a ring under an animated character). If empty, the first renderer found is tinted (the capsule).")]
        public Renderer statusRenderer;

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
            _renderer = statusRenderer != null ? statusRenderer : GetComponentInChildren<Renderer>();
            _nav.speed = walkSpeed;
            _nav.isStopped = true;
            SetStatus(AgentStatus.Waiting);
        }

        /// <summary>Called by SimulationManager every simulation step.</summary>
        public void Step(float simTime)
        {
            if (Status == AgentStatus.Evacuated || Status == AgentStatus.Trapped) { _lastStepTime = simTime; return; }

            // Walking a stair link between floors: nothing to check until it arrives
            if (_nav.isOnOffMeshLink) { _lastStepTime = simTime; _lastPos = transform.position; _stuckTime = 0f; return; }

            // Fire carved the NavMesh away under this agent -> cannot move any more
            if (!_nav.isOnNavMesh) { Trap("agent is not on the walkable area (NavMesh)"); return; }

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
                        if (fire.IsInside(transform.position)) { Trap($"inside fire {fire.fireId}"); return; }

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

            if (best == null)
            {
                // Before giving up: the agent may have been pushed by the crowd into a tiny pocket of
                // walkable area (e.g. between a column and a wall). Look for connected floor within 2 m.
                if (TryEscapePocket(out ExitPoint rescued)) best = rescued;
                else { Trap("no complete route to any open exit"); return; }
            }

            if (best != TargetExit || Status != AgentStatus.Evacuating)
            {
                TargetExit = best;
                _nav.isStopped = false;
                _nav.SetDestination(best.transform.position);
            }
            SetStatus(AgentStatus.Evacuating);
        }

        bool TryEscapePocket(out ExitPoint exitFound)
        {
            exitFound = null;
            var path = new NavMeshPath();
            for (float r = 0.75f; r <= 2.0f; r += 0.5f)
            {
                for (int k = 0; k < 12; k++)
                {
                    float a = k * Mathf.PI * 2f / 12f;
                    Vector3 probe = transform.position + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                    if (!NavMesh.SamplePosition(probe, out NavMeshHit hit, 0.5f, NavMesh.AllAreas)) continue;
                    if (Mathf.Abs(hit.position.y - transform.position.y) > 0.6f) continue;   // stay on this floor

                    // Never step through a wall: the line between the two points (at chest height) must be clear
                    Vector3 up = Vector3.up * 1.2f;
                    if (Physics.Linecast(transform.position + up, hit.position + up, out RaycastHit wallHit, ~0, QueryTriggerInteraction.Ignore)
                        && wallHit.collider.GetComponentInParent<EvacAgent>() == null) continue;

                    // Never step into the fire
                    bool inFire = false;
                    foreach (var f in FireHazard.All) if (f.IsInside(hit.position)) { inFire = true; break; }
                    if (inFire) continue;
                    foreach (var exit in ExitPoint.All)
                    {
                        if (exit.isBlocked) continue;
                        if (NavMesh.CalculatePath(hit.position, exit.transform.position, NavMesh.AllAreas, path)
                            && path.status == NavMeshPathStatus.PathComplete)
                        {
                            _nav.Warp(hit.position);   // step out of the pocket
                            exitFound = exit;
                            return true;
                        }
                    }
                }
            }
            return false;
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

        void Trap(string reason)
        {
            LogTrapDiagnostics(reason);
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

        /// <summary>Prints why this agent was marked trapped and what the NavMesh looks like at its position.</summary>
        void LogTrapDiagnostics(string reason)
        {
            var p = transform.position;
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"[EvacTwin] TRAPPED agent {AgentId} at ({p.x:F2}, {p.y:F2}, {p.z:F2}) - reason: {reason}");
            sb.AppendLine($"  NavMeshAgent: enabled={_nav.enabled} isOnNavMesh={_nav.isOnNavMesh} isOnOffMeshLink={(_nav.enabled && _nav.isOnNavMesh && _nav.isOnOffMeshLink)} nextPosition=({_nav.nextPosition.x:F2}, {_nav.nextPosition.y:F2}, {_nav.nextPosition.z:F2})");

            if (NavMesh.SamplePosition(p, out NavMeshHit hit, 5f, NavMesh.AllAreas))
                sb.AppendLine($"  Nearest walkable point: ({hit.position.x:F2}, {hit.position.y:F2}, {hit.position.z:F2}), {Vector3.Distance(p, hit.position):F2} m away, area mask {hit.mask}");
            else
                sb.AppendLine("  No walkable point within 5 m!");

            var path = new NavMeshPath();
            foreach (var e in ExitPoint.All)
            {
                bool ok = NavMesh.CalculatePath(p, e.transform.position, NavMesh.AllAreas, path);
                float len = ok ? PathLength(path) : 0f;
                Vector3 end = (ok && path.corners.Length > 0) ? path.corners[path.corners.Length - 1] : p;
                sb.AppendLine($"  -> {e.exitId}: blocked={e.isBlocked} calc={ok} status={path.status} corners={path.corners.Length} length={len:F1} m ends at ({end.x:F1}, {end.y:F1}, {end.z:F1})");
            }
            foreach (var f in FireHazard.All)
                sb.AppendLine($"  Fire {f.fireId} at ({f.transform.position.x:F1}, {f.transform.position.y:F1}, {f.transform.position.z:F1}) radius {f.CurrentRadius:F1} m, agent inside={f.IsInside(p)}");
            Debug.LogWarning(sb.ToString());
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
