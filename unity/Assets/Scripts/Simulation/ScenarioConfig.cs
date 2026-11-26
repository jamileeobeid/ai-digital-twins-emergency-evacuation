using UnityEngine;

namespace EvacTwin.Simulation
{
    /// <summary>
    /// The what-if parameters for one run (matches the D2 SCENARIOS table).
    /// All default values are PLACEHOLDERS - replace each with a value from a cited source
    /// and record the source in docs/parameters.md (NFR-03).
    /// </summary>
    [System.Serializable]
    public class ScenarioConfig
    {
        public string scenarioName = "baseline";

        [Tooltip("Same seed + same parameters = same spawn positions, speeds and reaction times (NFR-04).")]
        public int randomSeed = 42;

        [Min(1)] public int occupantCount = 100;

        [Header("Walking speed (m/s) - normal distribution, clamped")]
        public float walkSpeedMean = 1.2f;
        public float walkSpeedStdDev = 0.2f;
        public float walkSpeedMin = 0.6f;
        public float walkSpeedMax = 1.8f;

        [Header("Reaction / pre-movement time (s) - uniform range")]
        public float reactionTimeMin = 5f;
        public float reactionTimeMax = 60f;

        [Header("Fire")]
        public bool igniteFireAtStart = true;

        [Header("Run control")]
        [Tooltip("Stop the run after this many simulated seconds even if people remain.")]
        public float maxDurationSeconds = 900f;
        [Tooltip("Virtual sensor sampling interval (s).")]
        public float sampleInterval = 0.5f;
        [Tooltip("1 = real time. Raise (e.g. 5-10) to finish runs faster.")]
        [Range(1f, 20f)] public float timeScale = 1f;

        /// <summary>Rejects physically invalid input before a run starts (TC-03 step 4).</summary>
        public bool Validate(out string error)
        {
            error = null;
            if (occupantCount <= 0) error = "Occupant count must be positive.";
            else if (walkSpeedMin <= 0 || walkSpeedMax < walkSpeedMin) error = "Walking speed range is invalid.";
            else if (reactionTimeMin < 0 || reactionTimeMax < reactionTimeMin) error = "Reaction time range is invalid.";
            else if (maxDurationSeconds <= 0) error = "Max duration must be positive.";
            else if (sampleInterval <= 0) error = "Sample interval must be positive.";
            return error == null;
        }
    }
}
