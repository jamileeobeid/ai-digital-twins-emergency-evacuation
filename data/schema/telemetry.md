# Simulation output format (Unity → backend / AI)

Each run writes a folder `runs/<run_id>/` (run_id = `<scenario>_seed<seed>_<yyyyMMdd_HHmmss>`).
All times are simulated seconds; positions are Unity world metres (y = up).

## telemetry.csv: virtual sensor samples (→ D3 TELEMETRY_LOGS)
| column | type | notes |
|---|---|---|
| run_id | string | |
| timestamp | float | seconds since run start, every `sampleInterval` (default 0.5 s) |
| agent_id | int | 0..N-1 |
| x, y, z | float | position (m) |
| velocity | float | speed (m/s) |
| status | enum | Waiting, Evacuating, Trapped (evacuated agents stop being sampled) |
| target_exit | string | exit the agent is currently heading to |

## agents.csv: one row per occupant
`run_id, agent_id, walk_speed, reaction_time, status, exit_id, exit_time`

## exits.csv: one row per exit
`run_id, exit_id, blocked_at_end, evacuees`

## summary.json: scenario + KPIs (→ D2 SCENARIOS, D4 ANALYSIS_KPIS)
`run_id, scenario{…all ScenarioConfig fields…}, total_occupants, evacuated, trapped, remaining,
total_evacuation_time_s, sim_duration_s`

Change this file *before* changing the format in code, and tell the team (O-10: agree data format early).
