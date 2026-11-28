using UnityEditor;
using UnityEngine;

namespace EvacTwin.EditorTools
{
    /// <summary>
    /// Some buildings in the Revit model have walls and stairs but no floor slabs.
    /// This tool measures the area covered by the building's walls and creates one
    /// flat walkable floor per level, so the NavMesh can be baked.
    ///
    /// Usage: select the imported building in the Hierarchy, then
    ///        Tools > EvacTwin > Create Floor Slabs
    /// Undo (Ctrl+Z) removes them again.
    /// </summary>
    public static class FloorSlabGenerator
    {
        // Revit campus levels in metres: Level 1 = 0, Level 2 = 5, Level 3 = 10, Level 4 = 15.
        // Change this list for buildings with different storeys.
        static readonly float[] LevelHeights = { 0f, 5f, 10f, 15f };

        const float Thickness = 0.2f;  // slab thickness (m); the TOP of each slab sits exactly at the level height
        const float Margin    = 0.3f;  // extra width around the outer walls (m)

        [MenuItem("Tools/EvacTwin/Create Floor Slabs")]
        static void Create()
        {
            var root = Selection.activeGameObject;
            if (root == null)
            {
                EditorUtility.DisplayDialog("EvacTwin", "Select the imported building (e.g. RIT_BLD-CD) in the Hierarchy first.", "OK");
                return;
            }

            // Measure the building using its walls only (ignores ground surfaces, trees, etc.)
            bool found = false;
            Bounds b = default;
            int wallCount = 0;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.gameObject.name.ToLowerInvariant().Contains("wall")) continue;
                if (!found) { b = r.bounds; found = true; }
                else b.Encapsulate(r.bounds);
                wallCount++;
            }

            if (!found)
            {
                EditorUtility.DisplayDialog("EvacTwin", "No walls found in the selected object. Did you select the building?", "OK");
                return;
            }

            var parent = new GameObject("GeneratedFloors");
            Undo.RegisterCreatedObjectUndo(parent, "Create Floor Slabs");

            for (int i = 0; i < LevelHeights.Length; i++)
            {
                var slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
                slab.name = $"Floor_L{i + 1}";
                slab.transform.SetParent(parent.transform, false);
                slab.transform.position = new Vector3(b.center.x, LevelHeights[i] - Thickness / 2f, b.center.z);
                slab.transform.localScale = new Vector3(b.size.x + 2 * Margin, Thickness, b.size.z + 2 * Margin);
                Undo.RegisterCreatedObjectUndo(slab, "Create Floor Slabs");
            }

            Selection.activeGameObject = parent;

            string report =
                $"[EvacTwin] Created {LevelHeights.Length} floor slabs from {wallCount} walls.\n" +
                $"  Building footprint: {b.size.x:F1} m x {b.size.z:F1} m\n" +
                $"  Walls go from height {b.min.y:F1} m to {b.max.y:F1} m (total {b.size.y:F1} m)\n" +
                "  Check: footprint should be tens of metres, and total height ~15-25 m for 4 storeys.\n" +
                "  If the numbers are ~3x too large, the FBX Scale Factor needs to be 0.3048.";
            Debug.Log(report);

            EditorUtility.DisplayDialog("EvacTwin",
                $"Created {LevelHeights.Length} floors (GeneratedFloors).\n\n" +
                $"Footprint: {b.size.x:F1} x {b.size.z:F1} m\n" +
                $"Wall heights: {b.min.y:F1} to {b.max.y:F1} m\n\n" +
                "Now select NavMesh and click Bake.", "OK");
        }
    }
}
