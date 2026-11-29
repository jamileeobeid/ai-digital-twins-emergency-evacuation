using System.Collections.Generic;
using System.Text.RegularExpressions;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace EvacTwin.EditorTools
{
    /// <summary>
    /// Connects the floors through every staircase with NavMesh Links, so occupants on
    /// upper floors can walk down the stairs to the exits. This is a common simplification in
    /// evacuation models: each stair flight between two levels becomes a walkable connection
    /// traversed at the occupant's walking speed.
    ///
    /// Usage (after baking the NavMesh): select the building (e.g. RIT_BLD-CD), then
    ///        Tools > EvacTwin > Create Stair Links
    /// Running it again replaces the previous links.
    /// </summary>
    public static class StairLinkGenerator
    {
        static readonly float[] LevelHeights = { 0f, 5f, 10f, 15f };
        static readonly Regex AssemblyId = new Regex(@"\[(\d+)\]");

        [MenuItem("Tools/EvacTwin/Create Stair Links")]
        static void Create()
        {
            var root = Selection.activeGameObject;
            if (root == null)
            {
                EditorUtility.DisplayDialog("EvacTwin", "Select the imported building (e.g. RIT_BLD-CD) in the Hierarchy first.", "OK");
                return;
            }

            // 1. Group stair geometry by Revit stair (the first [id] in the object name)
            var stairs = new Dictionary<string, Bounds>();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.gameObject.name;
                if (!n.ToLowerInvariant().Contains("stair")) continue;
                var m = AssemblyId.Match(n);
                string key = m.Success ? m.Groups[1].Value : n;
                if (stairs.TryGetValue(key, out var b)) { b.Encapsulate(r.bounds); stairs[key] = b; }
                else stairs[key] = r.bounds;
            }
            if (stairs.Count == 0)
            {
                EditorUtility.DisplayDialog("EvacTwin", "No stairs found in the selected object.", "OK");
                return;
            }

            // 2. Replace previous links
            var old = GameObject.Find("StairLinks");
            if (old != null) Undo.DestroyObjectImmediate(old);
            var parent = new GameObject("StairLinks");
            Undo.RegisterCreatedObjectUndo(parent, "Create Stair Links");

            int made = 0, skipped = 0;
            var log = new System.Text.StringBuilder("[EvacTwin] Stair links:\n");

            foreach (var kv in stairs)
            {
                Bounds sb = kv.Value;
                for (int i = 0; i < LevelHeights.Length - 1; i++)
                {
                    float lo = LevelHeights[i], hi = LevelHeights[i + 1];
                    // Does this staircase span from level i to level i+1?
                    if (sb.min.y > lo + 0.6f || sb.max.y < hi - 0.6f) continue;

                    if (!FindPointOnLevel(sb, lo, out Vector3 a) || !FindPointOnLevel(sb, hi, out Vector3 c))
                    {
                        skipped++;
                        log.AppendLine($"  stair {kv.Key}: L{i + 1}->L{i + 2} skipped (no walkable floor found next to the stair)");
                        continue;
                    }

                    var go = new GameObject($"StairLink_{kv.Key}_L{i + 1}-L{i + 2}");
                    go.transform.SetParent(parent.transform, false);
                    go.transform.position = a;
                    var link = go.AddComponent<NavMeshLink>();
                    link.startPoint = Vector3.zero;
                    link.endPoint = c - a;
                    link.width = 1.0f;
                    link.bidirectional = true;
                    link.autoUpdate = false;
                    Undo.RegisterCreatedObjectUndo(go, "Create Stair Links");
                    made++;
                    log.AppendLine($"  stair {kv.Key}: L{i + 1}->L{i + 2} linked ({Vector3.Distance(a, c):F1} m)");
                }
            }

            Debug.Log(log.ToString());
            Selection.activeGameObject = parent;
            EditorUtility.DisplayDialog("EvacTwin",
                $"Created {made} stair links between floors ({skipped} skipped).\n\n" +
                "No re-bake needed. Press Play, then Start run, and check the\n'Occupants per spawn zone' line in the Console.", "OK");
        }

        /// <summary>Finds a walkable point on the given level close to the staircase.</summary>
        static bool FindPointOnLevel(Bounds stair, float level, out Vector3 best)
        {
            best = Vector3.zero;
            float bestD = float.MaxValue;
            var c = stair.center;
            float ex = stair.extents.x + 1.0f, ez = stair.extents.z + 1.0f;
            var candidates = new List<Vector3>();
            for (int ix = -2; ix <= 2; ix++)
                for (int iz = -2; iz <= 2; iz++)
                    candidates.Add(new Vector3(c.x + ex * ix / 2f, level + 0.3f, c.z + ez * iz / 2f));

            foreach (var p in candidates)
            {
                if (!NavMesh.SamplePosition(p, out var hit, 2.0f, NavMesh.AllAreas)) continue;
                if (Mathf.Abs(hit.position.y - level) > 0.6f) continue;      // must be on this level
                float d = new Vector2(hit.position.x - c.x, hit.position.z - c.z).sqrMagnitude;
                if (d < bestD) { bestD = d; best = hit.position; }
            }
            return bestD < float.MaxValue;
        }
    }
}
