using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace EvacTwin.Simulation
{
    /// <summary>
    /// "Virtual sensor" layer: samples every agent at a fixed interval and writes CSV files
    /// matching the D3 TELEMETRY_LOGS format in the report (agent_id, timestamp, x, y, z, velocity, status).
    /// Output folder: Application.persistentDataPath/runs/&lt;run_id&gt;/  (path is printed to the Console).
    /// </summary>
    public class TelemetryLogger
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public string RunFolder { get; }
        readonly StreamWriter _telemetry;
        readonly string _runId;

        public TelemetryLogger(string runId)
        {
            _runId = runId;
            RunFolder = Path.Combine(Application.persistentDataPath, "runs", runId);
            Directory.CreateDirectory(RunFolder);
            _telemetry = new StreamWriter(Path.Combine(RunFolder, "telemetry.csv"), false, Encoding.UTF8);
            _telemetry.WriteLine("run_id,timestamp,agent_id,x,y,z,velocity,status,target_exit");
        }

        public void Sample(float simTime, IReadOnlyList<EvacAgent> agents)
        {
            foreach (var a in agents)
            {
                if (a.Status == AgentStatus.Evacuated) continue; // already out; final record is in agents.csv
                Vector3 p = a.transform.position;
                _telemetry.WriteLine(string.Join(",",
                    _runId,
                    simTime.ToString("F2", Inv),
                    a.AgentId.ToString(Inv),
                    p.x.ToString("F3", Inv), p.y.ToString("F3", Inv), p.z.ToString("F3", Inv),
                    a.Velocity.magnitude.ToString("F3", Inv),
                    a.Status.ToString(),
                    a.ExitId));
            }
        }

        public void WriteResults(ScenarioConfig cfg, IReadOnlyList<EvacAgent> agents, float simTime)
        {
            _telemetry.Flush();
            _telemetry.Close();

            // Per-agent outcome
            using (var w = new StreamWriter(Path.Combine(RunFolder, "agents.csv"), false, Encoding.UTF8))
            {
                w.WriteLine("run_id,agent_id,walk_speed,reaction_time,status,exit_id,exit_time");
                foreach (var a in agents)
                    w.WriteLine(string.Join(",", _runId, a.AgentId.ToString(Inv),
                        a.WalkSpeed.ToString("F3", Inv), a.ReactionTime.ToString("F2", Inv),
                        a.Status.ToString(), a.ExitId,
                        a.ExitTime >= 0 ? a.ExitTime.ToString("F2", Inv) : ""));
            }

            // Per-exit usage
            using (var w = new StreamWriter(Path.Combine(RunFolder, "exits.csv"), false, Encoding.UTF8))
            {
                w.WriteLine("run_id,exit_id,blocked_at_end,evacuees");
                foreach (var e in ExitPoint.All)
                    w.WriteLine(string.Join(",", _runId, e.exitId, e.isBlocked ? "1" : "0", e.evacueeCount.ToString(Inv)));
            }

            // Scenario + KPIs (JSON, easy to load in Python / the backend)
            int evacuated = 0, trapped = 0;
            float lastExit = 0f;
            foreach (var a in agents)
            {
                if (a.Status == AgentStatus.Evacuated) { evacuated++; lastExit = Mathf.Max(lastExit, a.ExitTime); }
                else if (a.Status == AgentStatus.Trapped) trapped++;
            }
            var kpi = new RunSummary
            {
                run_id = _runId,
                scenario = cfg,
                total_occupants = agents.Count,
                evacuated = evacuated,
                trapped = trapped,
                remaining = agents.Count - evacuated - trapped,
                total_evacuation_time_s = lastExit,
                sim_duration_s = simTime,
            };
            File.WriteAllText(Path.Combine(RunFolder, "summary.json"), JsonUtility.ToJson(kpi, true));
        }

        [System.Serializable]
        class RunSummary
        {
            public string run_id;
            public ScenarioConfig scenario;
            public int total_occupants;
            public int evacuated;
            public int trapped;
            public int remaining;
            public float total_evacuation_time_s;
            public float sim_duration_s;
        }
    }
}
