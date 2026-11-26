# Revit → Unity: first prototype (one building)

Goal for the Deliverable 3 prototype: **one building of the RIT Dubai campus in Unity, with simulated
occupants evacuating to the exits, an optional fire and blocked exit, and the run logged to CSV.**
The rest of the campus is added later with exactly the same steps.

---

## Part A: Revit (export one building)

The master model `RIT_Dubai_Campus_MASTER_2026-11-24_detached.rvt` (Revit 2027) is in the team Drive.
**Never commit it to GitHub** (team norm + it is ~100 MB, GitHub's hard limit).

Each building is on its own **workset** (BLD-A, BLD-B, …, BLD-MAIN, BLD-Parking, BLD-SITE…).

1. **Open all worksets.** Collaborate → Worksets → select all → **Open** → OK.
   (When opening the file next time: arrow next to *Open* → *Worksets: All*.)
2. **Make an export view.** Project Browser → 3D Views → right-click `{3D}` → *Duplicate View → Duplicate*.
   Rename it `Unity_Export_<BUILDING>` (e.g. `Unity_Export_BLD-MAIN`).
3. **Show only one building.** In that view: `VV` (Visibility/Graphics) → **Worksets** tab →
   set every workset to *Hide* except your building and `SHARED-Levels-Grids`.
4. **Hide what occupants don't walk on.** Same dialog, **Model Categories** tab, untick:
   Ceilings, Roofs, Furniture, Furniture Systems, Casework, Planting, Entourage, Generic Models,
   Site, Toposolid/Topography, Parking, Lighting Fixtures, Mechanical/Plumbing/Electrical equipment & fixtures,
   Specialty Equipment, Ducts, Pipes, Cable Trays. **Annotation Categories** tab: untick *Show annotation categories*.
   Keep: Walls, Floors, Doors, Windows, Stairs, Railings, Ramps, Columns, Structural Columns/Framing,
   Curtain Panels, Curtain Wall Mullions.
5. Bottom bar: **Detail Level = Medium**, Section box **off**.
6. **Export:** File → Export → **FBX** (exports the active 3D view).
   Save as `RIT_<BUILDING>.fbx` in the Drive folder `EvacTwin/BuildingModel/`.
7. *(Optional, useful later)* Door / Room / Stair **schedules** → File → Export → Reports → Schedule
   → save as `.txt` next to the FBX. These become the `BUILDING_ELEMENTS` table (D1).

---

## Part B: Unity setup (once per team member)

1. Unity Hub → install **Unity 6 LTS** (everyone must use the *same* version: write it in the README).
2. Clone the repo. Unity Hub → *New project* → template **Universal 3D** →
   Project name **`unity`**, location **the repo folder** (so the project ends up in `<repo>/unity`).
   If the `unity` folder already exists (because someone pushed it), use *Add → Add project from disk* instead.
3. **Window → Package Manager → Unity Registry → AI Navigation → Install.**
4. Edit → Project Settings → Editor: *Version Control = Visible Meta Files*, *Asset Serialization = Force Text*.
5. Copy `unity/Assets/Scripts/` from this starter kit if it isn't there yet.

---

## Part C: Build the prototype scene

1. **Import the model:** create `Assets/BuildingModel/` (git-ignored) and drag the FBX in from Drive.
   Select the FBX → Inspector → *Model* tab → tick **Generate Colliders** → Apply. Drag it into the scene.
2. **Check the scale (TC-02).** Create a default Cube (= 1 m). A door should be ~0.9–1 m wide and a storey ~3.5–4.5 m.
   If everything is ~3.28× too big, set *Scale Factor* = **0.3048** on the FBX (feet → metres) and Apply.
   Then select the model and set its position to (0,0,0).
3. **Prepare the model:** select the model in the Hierarchy → **Tools → EvacTwin → Prepare Revit Model for NavMesh**.
   This excludes door panels (Revit exports them *closed*), furniture etc. from the walkable area and prints how many
   doors / stairs / walls were found. If counts are 0, run *Tools → EvacTwin → List Object Names* and adjust the
   keywords in `RevitModelPrep.cs`.
4. **Agent size:** Window → AI → Navigation → *Agents* tab → Humanoid: **Radius 0.25, Height 1.8, Step Height 0.3,
   Max Slope 40** (so stairs are walkable).
5. **Bake the NavMesh:** GameObject → Create Empty `NavMesh` → Add Component **NavMesh Surface** →
   *Use Geometry: Render Meshes*, *Collect Objects: All* → **Bake**. The walkable area shows in blue.
   Check: every room is blue, doorways are connected, stairs are blue between floors, nothing on roofs.
6. **Exits:** for each external exit door, Create Empty just **outside** the door on the ground → Add Component
   **Exit Point** → set `exitId` (e.g. `MAIN_EXIT_01`). Green gizmo = open, red = blocked.
7. **Fire (optional):** Create Empty `Fire_01` on the floor of a room → Add Component **Fire Hazard**.
8. **Agent prefab:** GameObject → 3D Object → **Capsule** → remove its *Capsule Collider* → Add Component
   **NavMesh Agent** (Radius 0.25, Height 1.8) and **Evac Agent**. Drag it into `Assets/Prefabs/` to make a prefab,
   then delete it from the scene. If agents float or sink, adjust *Base Offset* on the NavMesh Agent.
9. **Spawn zones:** Create Empty `SpawnZone_GF` → Add Component **Box Collider** (*Is Trigger*). Size it to cover the
   rooms of one floor, ~2 m tall, sitting on that floor. Repeat per floor.
10. **Simulation manager:** Create Empty `SimulationManager` → Add Component **Simulation Manager** →
    drag in the agent prefab and the spawn zones → set *occupantCount*, *randomSeed*, *timeScale*.
11. **Press Play → "Start run".** Grey = reacting, blue = evacuating, green = out, red = trapped.
    When the run ends, the Console prints the results folder, e.g.
    `C:\Users\<you>\AppData\LocalLow\DefaultCompany\unity\runs\baseline_seed42_…`
    containing `telemetry.csv`, `agents.csv`, `exits.csv`, `summary.json`.

### Demo for the prototype presentation
1. Baseline run (all exits open), note the total evacuation time from `summary.json`.
2. Same seed, tick `isBlocked` on the busiest exit → run again → compare time and exit usage.
3. Same seed + fire near an exit → show agents re-routing and the exit turning red.

That is FR-01, FR-02, FR-03 and a first version of FR-07 working end-to-end.
