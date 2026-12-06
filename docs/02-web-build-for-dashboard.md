# Unity Web export for the dashboard

The dashboard (Dimash's repo, `evactwin-prototype`) can show and run this Unity simulation in the browser.

## What is in this repo
- `unity/Assets/Scripts/Web/DashboardBridge.cs`: receives the dashboard's settings (people, seed, speed, blocked exits, fires, fire spread, people groups), starts and resets runs, and sends progress and results back.
- `unity/Assets/Plugins/WebGL/EvacTwinBridge.jslib`: passes Unity's messages to the web page.
- `unity/Assets/Scripts/Editor/WebBuild.cs`: adds **Tools > EvacTwin > Build for Dashboard (Web)**.

Nothing needs adding to a scene: in a Web export the bridge creates itself when the scene loads. Unity's own Start/Reset buttons keep working.

## Making an export
1. Install the **Web Build Support** module for Unity 6000.3.29f1.
2. Put `RIT_BLD-CD.fbx` from Drive in `unity/Assets/BuildingModel/` (never commit it).
3. Run **Tools > EvacTwin > Build for Dashboard (Web)**. The output goes to `web-build/evactwin/` (git-ignored).
4. Copy `build.json` and `Build/` into the dashboard's `unity/` folder.

The first export takes over an hour; later ones take a few minutes. If the building is missing from an export, delete `unity/Library/PlayerDataCache/WebGL` and export again.

The export contains the building model, so share it on the team Drive only, never on GitHub.
The message format is described in `UNITY.md` in the dashboard repo.

## Known limits (6 Dec 2026)
- Results only hold at 1x and 2x speed. At 5x they drift and at 20x people freeze.
- EXIT_05 is never used: no walking route reaches it.
- Walking speeds, reaction times and group speed factors are placeholders.
