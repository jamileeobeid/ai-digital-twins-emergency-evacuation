using System.Collections.Generic;
using UnityEngine;

namespace EvacTwin.Simulation
{
    /// <summary>
    /// Marks an emergency exit. Place one on an empty GameObject just OUTSIDE each exit door,
    /// sitting on the NavMesh. Agents that reach it count as evacuated.
    /// Tick "isBlocked" in the Inspector (or let a FireHazard block it) for what-if scenarios.
    /// </summary>
    public class ExitPoint : MonoBehaviour
    {
        public static readonly List<ExitPoint> All = new List<ExitPoint>();

        [Tooltip("Unique ID used in the telemetry logs, e.g. BLD-MAIN_EXIT_01")]
        public string exitId = "EXIT_01";

        [Tooltip("Blocked exits are never chosen as a destination.")]
        public bool isBlocked = false;

        [Tooltip("Distance (m) at which an agent counts as having left the building.")]
        public float arrivalRadius = 1.0f;

        [HideInInspector] public int evacueeCount;
        bool _blockedByFire;

        /// <summary>Called by FireHazard when the fire reaches this exit.</summary>
        public void BlockByFire() { isBlocked = true; _blockedByFire = true; }

        void OnEnable()  { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }

        /// <summary>Clears counts and undoes any blocking caused by fire during the last run.</summary>
        public void ResetStats()
        {
            evacueeCount = 0;
            if (_blockedByFire) { isBlocked = false; _blockedByFire = false; }
        }

        void OnDrawGizmos()
        {
            Gizmos.color = isBlocked ? Color.red : Color.green;
            Gizmos.DrawWireSphere(transform.position, arrivalRadius);
            Gizmos.DrawLine(transform.position, transform.position + Vector3.up * 3f);
        }
    }
}
