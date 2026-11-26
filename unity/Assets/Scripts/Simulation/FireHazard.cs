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

        public float CurrentRadius { get; private set; }

        NavMeshObstacle _obstacle;
        bool _burning;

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
            SetRadius(startRadius);
        }

        public void Extinguish()
        {
            _burning = false;
            SetRadius(startRadius);
        }

        /// <summary>Called by SimulationManager each simulation step.</summary>
        public void Step(float dt)
        {
            if (!_burning) return;
            SetRadius(Mathf.Min(maxRadius, CurrentRadius + spreadRate * dt));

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
