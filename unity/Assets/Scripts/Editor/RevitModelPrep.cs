using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;

namespace EvacTwin.EditorTools
{
    /// <summary>
    /// First, rule-based version of the "semantic tagger": reads the object names that Revit
    /// writes into the FBX (category + family + element ID) and prepares the model for the NavMesh.
    ///
    /// Usage: select the imported building model in the Hierarchy, then
    ///        Tools > EvacTwin > Prepare Revit Model for NavMesh
    ///
    /// - Doors:   Revit exports door panels CLOSED, which would wall off every room.
    ///            They are excluded from the NavMesh bake (NavMeshModifier.ignoreFromBuild).
    /// - Furniture / planting / generic models / ceilings / roofs that slipped through the export:
    ///            also excluded, so agents don't walk on top of them.
    /// - Prints a count per category so you can check the export (e.g. "no stairs found" = problem).
    /// </summary>
    public static class RevitModelPrep
    {
        // Lower-case substrings that Revit uses in exported object names.
        static readonly string[] IgnoreKeywords =
        {
            "door", "furniture", "casework", "planting", "entourage", "generic model",
            "ceiling", "roof", "lighting", "plumbing", "mechanical", "specialty", "parking",
        };

        static readonly string[] CountKeywords =
        {
            "door", "stair", "railing", "ramp", "wall", "floor", "column", "curtain", "window",
        };

        [MenuItem("Tools/EvacTwin/Prepare Revit Model for NavMesh")]
        static void Prepare()
        {
            var root = Selection.activeGameObject;
            if (root == null)
            {
                EditorUtility.DisplayDialog("EvacTwin", "Select the imported building model in the Hierarchy first.", "OK");
                return;
            }

            var counts = new Dictionary<string, int>();
            foreach (var k in CountKeywords) counts[k] = 0;
            int ignored = 0;

            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t == root.transform) continue;
                string n = t.name.ToLowerInvariant().Replace('_', ' ').Replace('-', ' ');

                foreach (var k in CountKeywords)
                    if (n.Contains(k)) { counts[k]++; break; }

                bool ignore = false;
                foreach (var k in IgnoreKeywords)
                    if (n.Contains(k)) { ignore = true; break; }

                if (!ignore) continue;
                var mod = t.GetComponent<NavMeshModifier>();
                if (mod == null) mod = Undo.AddComponent<NavMeshModifier>(t.gameObject);
                mod.ignoreFromBuild = true;
                ignored++;
            }

            var report = new System.Text.StringBuilder();
            report.AppendLine($"[EvacTwin] Prepared '{root.name}'. Objects excluded from NavMesh: {ignored}");
            foreach (var kv in counts) report.AppendLine($"  {kv.Key,-8}: {kv.Value}");
            if (counts["stair"] == 0) report.AppendLine("  WARNING: no stairs found - floors will not be connected.");
            if (counts["door"] == 0) report.AppendLine("  WARNING: no doors found - check the FBX object names.");
            Debug.Log(report.ToString());

            EditorUtility.DisplayDialog("EvacTwin",
                $"Excluded {ignored} objects (doors, furniture, etc.) from the NavMesh.\n" +
                "See the Console for counts per category.\n\nNow re-bake the NavMeshSurface.", "OK");
        }

        [MenuItem("Tools/EvacTwin/List Object Names (first 200)")]
        static void ListNames()
        {
            var root = Selection.activeGameObject;
            if (root == null) { Debug.LogWarning("Select the building model first."); return; }
            int i = 0;
            var sb = new System.Text.StringBuilder("[EvacTwin] Object names in model:\n");
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                sb.AppendLine(t.name);
                if (++i >= 200) break;
            }
            Debug.Log(sb.ToString());
        }
    }
}
