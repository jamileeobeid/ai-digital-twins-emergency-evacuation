# EvacTwin: AI-Driven Digital Twin for Emergency Evacuation

Senior Development Project, RIT Dubai. Team: Jamile Obeid, Ala'a Al Zein, Dimash Aidarbek, Yazan Irshaid.
Mentor: Dr. Ahmed Mustafa.

EvacTwin simulates what-if fire evacuations of the RIT Dubai campus in Unity, collects data through
virtual sensors, and uses AI models to recommend evidence-backed improvements on a web dashboard.

## Repository layout
```
unity/            Unity 6 project (simulation + 3D visualisation)
  Assets/Scripts/Simulation/   agents, exits, fire, scenario, virtual-sensor logger
  Assets/Scripts/Editor/       Revit model preparation tools
  Assets/BuildingModel/        ← NOT in git: put the exported FBX here (from Drive)
preprocessing/    Python: Revit schedules → building metadata (later)
data/schema/      Agreed data formats between Unity, backend and AI
docs/             How-tos and parameter sources
```

## Building data: confidential, not in this repo
Revit (`.rvt`), CAD (`.dwg`) and exported building models (`.fbx`) are **never committed**.
They live in the team Google Drive (`EvacTwin/BuildingModel/`). `.gitignore` blocks them.

## Getting started
1. Unity version: **Unity 6 LTS `6000.3.29f1`** ← *fill in the exact version the team installs*.
2. Follow [`docs/01-revit-to-unity.md`](docs/01-revit-to-unity.md).
3. Data format: [`data/schema/telemetry.md`](data/schema/telemetry.md).
4. Parameters and sources: [`docs/parameters.md`](docs/parameters.md).

## Working rules (from our Norms)
- Work on a branch, merge to `main` only through a **reviewed pull request**.
- Never commit API keys or building files.
- Only one person edits a given Unity **scene** at a time (scene merges are painful); say so in WhatsApp first.
