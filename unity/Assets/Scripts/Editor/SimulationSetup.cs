using System.Collections.Generic;
using EvacTwin.Simulation;
using UnityEditor;
using UnityEngine;

namespace EvacTwin.EditorTools
{
    /// <summary>
    /// One-click helpers so a building scene can be set up without manual typing.
    ///   Tools > EvacTwin > Add Exit at View Centre
    ///   Tools > EvacTwin > Set Up Simulation
    /// </summary>
    public static class SimulationSetup
    {
        const string AgentPrefabPath = "Assets/Prefabs/Capsule.prefab";

        // ------------------------------------------------------------------
        // Exits
        // ------------------------------------------------------------------
        [MenuItem("Tools/EvacTwin/Add Exit at View Centre")]
        static void AddExit()
        {
            var view = SceneView.lastActiveSceneView;
            if (view == null)
            {
                EditorUtility.DisplayDialog("EvacTwin", "Click inside the Scene view first.", "OK");
                return;
            }

            int n = Object.FindObjectsByType<ExitPoint>(FindObjectsSortMode.None).Length + 1;
            var go = new GameObject($"Exit_{n:D2}");
            Undo.RegisterCreatedObjectUndo(go, "Add Exit");

            Vector3 p = view.pivot;   // centre of the Scene view
            p.y = 0f;                 // ground level
            go.transform.position = p;

            var exit = go.AddComponent<ExitPoint>();
            exit.exitId = $"EXIT_{n:D2}";
            exit.arrivalRadius = 1.5f;

            Selection.activeGameObject = go;
            Debug.Log($"[EvacTwin] Added {go.name} at ({p.x:F1}, 0, {p.z:F1}).");
        }

        // ------------------------------------------------------------------
        // Spawn zones + SimulationManager + camera
        // ------------------------------------------------------------------
        [MenuItem("Tools/EvacTwin/Set Up Simulation")]
        static void SetUp()
        {
            var floorsRoot = GameObject.Find("GeneratedFloors");
            if (floorsRoot == null)
            {
                EditorUtility.DisplayDialog("EvacTwin", "No 'GeneratedFloors' found. Run Tools > EvacTwin > Create Floor Slabs first.", "OK");
                return;
            }

            var prefab = AssetDatabase.LoadAssetAtPath<EvacAgent>(AgentPrefabPath);
            if (prefab == null)
            {
                EditorUtility.DisplayDialog("EvacTwin", $"Agent prefab not found at {AgentPrefabPath}.", "OK");
                return;
            }

            // 1. Spawn zones: one box per floor, 2 m tall, sitting on the floor
            var old = GameObject.Find("SpawnZones");
            if (old != null) Undo.DestroyObjectImmediate(old);
            var zonesRoot = new GameObject("SpawnZones");
            Undo.RegisterCreatedObjectUndo(zonesRoot, "Set Up Simulation");

            var zones = new List<BoxCollider>();
            Bounds all = default;
            bool first = true;
            foreach (Transform floor in floorsRoot.transform)
            {
                // A level may be one slab or several pieces (around stair openings): use their combined bounds
                var rends = floor.GetComponentsInChildren<Renderer>(true);
                if (rends.Length == 0) continue;
                Bounds b = rends[0].bounds;
                foreach (var r in rends) b.Encapsulate(r.bounds);

                float top = b.max.y;
                var z = new GameObject("SpawnZone_" + floor.name.Replace("Floor_", ""));
                z.transform.SetParent(zonesRoot.transform, false);
                z.transform.position = new Vector3(b.center.x, top + 1f, b.center.z);
                var box = z.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = new Vector3(b.size.x, 2f, b.size.z);
                zones.Add(box);

                if (first) { all = b; first = false; } else all.Encapsulate(b);
            }

            // 2. Simulation manager
            var mgr = Object.FindFirstObjectByType<SimulationManager>();
            if (mgr == null)
            {
                var go = new GameObject("SimulationManager");
                Undo.RegisterCreatedObjectUndo(go, "Set Up Simulation");
                mgr = go.AddComponent<SimulationManager>();
            }
            Undo.RecordObject(mgr, "Set Up Simulation");
            mgr.agentPrefab = prefab;
            mgr.spawnZones = zones.ToArray();
            mgr.scenario.scenarioName = "bld-cd_baseline";
            mgr.scenario.occupantCount = 100;
            mgr.scenario.timeScale = 5f;
            EditorUtility.SetDirty(mgr);

            // 3. Camera straight above the building
            var cam = Camera.main;
            if (cam != null)
            {
                Undo.RecordObject(cam.transform, "Set Up Simulation");
                float h = Mathf.Max(all.size.x, all.size.z) * 1.1f + 20f;
                cam.transform.position = new Vector3(all.center.x, all.max.y + h, all.center.z);
                cam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                cam.farClipPlane = Mathf.Max(cam.farClipPlane, h * 3f);
            }

            int exits = Object.FindObjectsByType<ExitPoint>(FindObjectsSortMode.None).Length;
            Selection.activeGameObject = mgr.gameObject;
            EditorUtility.DisplayDialog("EvacTwin",
                $"Done.\n\n- {zones.Count} spawn zones (one per floor)\n- SimulationManager ready (100 occupants, x5 speed)\n- Camera placed above the building\n- Exits in scene: {exits}" +
                (exits == 0 ? "\n\nWARNING: add at least one exit before pressing Play." : "\n\nPress Play, then Start run."), "OK");
        }
    }
}
