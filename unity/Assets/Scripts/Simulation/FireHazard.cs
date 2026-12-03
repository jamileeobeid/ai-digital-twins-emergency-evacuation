using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace EvacTwin.Simulation
{
    /// <summary>
    /// A simple growing fire zone. It carves a hole in the NavMesh so agents route AROUND it
    /// (Safety First: no route through fire), and blocks any exit it reaches.
    /// Put it on an empty GameObject at the ignition point (on the floor).
    /// </summary>
    [RequireComponent(typeof(NavMeshObstacle))]
    public class FireHazard : MonoBehaviour
    {
        public static readonly List<FireHazard> All = new List<FireHazard>();

        public string fireId = "FIRE_01";

        [Tooltip("Radius (m) at ignition.")]
        public float startRadius = 1.0f;

        [Tooltip("Growth of the radius in metres per simulated second. Placeholder value - replace with a cited source (NFR-03).")]
        public float spreadRate = 0.05f;

        [Tooltip("Maximum radius (m), e.g. the size of the room of origin.")]
        public float maxRadius = 6.0f;

        [Tooltip("Height (m) of the blocked volume - roughly one storey so it does not affect other floors.")]
        public float height = 3.0f;

        [Tooltip("The blocked area is updated in steps of this size (m). Re-carving the NavMesh every frame makes nearby agents freeze, so the fire grows in small jumps instead.")]
        public float radiusStep = 0.5f;

        /// <summary>Radius currently applied to the NavMesh and used for all safety checks.</summary>
        public float CurrentRadius { get; private set; }

        /// <summary>True while the fire is burning (used by FireVisuals).</summary>
        public bool IsBurning => _burning;

        NavMeshObstacle _obstacle;
        bool _burning;
        float _growth;   // continuous radius, only applied when it passes the next step

        void Awake()
        {
            _obstacle = GetComponent<NavMeshObstacle>();
            _obstacle.shape = NavMeshObstacleShape.Capsule;
            _obstacle.carving = true;
            _obstacle.carveOnlyStationary = false;
            _obstacle.carvingMoveThreshold = 0.1f;
            SetRadius(startRadius);
        }

        void OnEnable()  { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }

        public void Ignite()
        {
            _burning = true;
            _growth = startRadius;
            SetRadius(startRadius);
        }

        public void Extinguish()
        {
            _burning = false;
            _growth = startRadius;
            SetRadius(startRadius);
        }

        /// <summary>Called by SimulationManager each simulation step.</summary>
        public void Step(float dt)
        {
            if (!_burning) return;
            _growth = Mathf.Min(maxRadius, _growth + spreadRate * dt);

            // Only touch the NavMesh when the fire has grown by a full step (or reached its maximum)
            bool stepReached = _growth - CurrentRadius >= radiusStep;
            bool reachedMax  = _growth >= maxRadius && CurrentRadius < maxRadius;
            if (stepReached || reachedMax) SetRadius(_growth);

            // Block exits that the fire has reached
            foreach (var exit in ExitPoint.All)
            {
                if (exit.isBlocked) continue;
                if (IsInside(exit.transform.position)) exit.BlockByFire();
            }
        }

        public bool IsInside(Vector3 worldPos)
        {
            Vector3 p = worldPos - transform.position;
            if (p.y < -0.5f || p.y > height) return false; // other floor
            p.y = 0f;
            return p.magnitude <= CurrentRadius;
        }

        void SetRadius(float r)
        {
            CurrentRadius = r;
            if (_obstacle == null) return;
            _obstacle.radius = r;
            _obstacle.height = height;
            _obstacle.center = new Vector3(0f, height * 0.5f, 0f);
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.3f, 0f, 0.8f);
            float r = Application.isPlaying ? CurrentRadius : startRadius;
            Gizmos.DrawWireSphere(transform.position, r);
        }
    }
}
