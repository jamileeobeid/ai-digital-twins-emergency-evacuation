using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace EvacTwin.EditorTools
{
    /// <summary>
    /// Some buildings in the Revit model have walls and stairs but no floor slabs.
    /// This tool measures the area covered by the building's walls and creates one
    /// walkable floor per level, with OPENINGS above every staircase so occupants have
    /// head-room to walk up/down the stairs (a solid slab would cut the stairs off).
    ///
    /// Usage: select the imported building in the Hierarchy, then
    ///        Tools > EvacTwin > Create Floor Slabs
    /// Running it again replaces the previous floors. Undo (Ctrl+Z) removes them.
    /// </summary>
    public static class FloorSlabGenerator
    {
        // Revit campus levels in metres: Level 1 = 0, Level 2 = 5, Level 3 = 10, Level 4 = 15.
        static readonly float[] LevelHeights = { 0f, 5f, 10f, 15f };

        const float Thickness = 0.2f;   // slab thickness (m); TOP of each slab = level height
        const float Margin    = 0.3f;   // extra width around the outer walls (m)
        const float HoleMargin = 0.15f; // extra space around each stair opening (m)
        const float HeadRoom  = 2.2f;   // stair parts within this distance below a level need an opening

        struct Rect2 { public float x0, z0, x1, z1; public bool Contains(float x, float z) => x > x0 && x < x1 && z > z0 && z < z1; }

        [MenuItem("Tools/EvacTwin/Create Floor Slabs")]
        static void Create()
        {
            var root = Selection.activeGameObject;
            if (root == null)
            {
                EditorUtility.DisplayDialog("EvacTwin", "Select the imported building (e.g. RIT_BLD-CD) in the Hierarchy first.", "OK");
                return;
            }

            // 1. Footprint from the walls
            bool found = false; Bounds b = default; int wallCount = 0;
            var stairParts = new List<Bounds>();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.gameObject.name.ToLowerInvariant();
                if (n.Contains("wall"))
                {
                    if (!found) { b = r.bounds; found = true; } else b.Encapsulate(r.bounds);
                    wallCount++;
                }
                if (n.Contains("stair") || n.Contains("stringer")) stairParts.Add(r.bounds);
            }
            if (!found)
            {
                EditorUtility.DisplayDialog("EvacTwin", "No walls found in the selected object. Did you select the building?", "OK");
                return;
            }

            // 2. Replace any previous floors
            var old = GameObject.Find("GeneratedFloors");
            if (old != null) Undo.DestroyObjectImmediate(old);
            var parent = new GameObject("GeneratedFloors");
            Undo.RegisterCreatedObjectUndo(parent, "Create Floor Slabs");

            var floor = new Rect2 { x0 = b.min.x - Margin, z0 = b.min.z - Margin, x1 = b.max.x + Margin, z1 = b.max.z + Margin };
            int totalPieces = 0, totalHoles = 0;

            for (int i = 0; i < LevelHeights.Length; i++)
            {
                float h = LevelHeights[i];

                // 3. Openings: stair parts that rise into this level from below
                var holes = new List<Rect2>();
                foreach (var s in stairParts)
                {
                    if (s.min.y < h - 0.05f && s.max.y > h - HeadRoom)
                        holes.Add(new Rect2 {
                            x0 = Mathf.Max(floor.x0, s.min.x - HoleMargin), z0 = Mathf.Max(floor.z0, s.min.z - HoleMargin),
                            x1 = Mathf.Min(floor.x1, s.max.x + HoleMargin), z1 = Mathf.Min(floor.z1, s.max.z + HoleMargin) });
                }
                totalHoles += holes.Count;

                var level = new GameObject($"Floor_L{i + 1}");
                level.transform.SetParent(parent.transform, false);

                // 4. Split the floor rectangle into strips around the openings
                var xs = new SortedSet<float> { floor.x0, floor.x1 };
                var zs = new SortedSet<float> { floor.z0, floor.z1 };
                foreach (var hR in holes) { xs.Add(hR.x0); xs.Add(hR.x1); zs.Add(hR.z0); zs.Add(hR.z1); }
                var X = new List<float>(xs); var Z = new List<float>(zs);

                for (int zi = 0; zi < Z.Count - 1; zi++)
                {
                    float za = Z[zi], zb = Z[zi + 1];
                    if (zb - za < 0.01f) continue;
                    int start = -1;
                    for (int xi = 0; xi <= X.Count - 1; xi++)
                    {
                        bool solid = false;
                        if (xi < X.Count - 1 && X[xi + 1] - X[xi] >= 0.01f)
                        {
                            float cx = (X[xi] + X[xi + 1]) / 2f, cz = (za + zb) / 2f;
                            solid = true;
                            foreach (var hR in holes) if (hR.Contains(cx, cz)) { solid = false; break; }
                        }
                        if (solid && start < 0) start = xi;
                        if (!solid && start >= 0)
                        {
                            MakePiece(level.transform, X[start], X[xi], za, zb, h);
                            totalPieces++;
                            start = -1;
                        }
                    }
                }
                Undo.RegisterCreatedObjectUndo(level, "Create Floor Slabs");
            }

            Selection.activeGameObject = parent;
            string report =
                $"[EvacTwin] Created floors on {LevelHeights.Length} levels ({totalPieces} pieces) with {totalHoles} stair openings, from {wallCount} walls and {stairParts.Count} stair parts.\n" +
                $"  Building footprint: {b.size.x:F1} m x {b.size.z:F1} m, walls {b.min.y:F1} to {b.max.y:F1} m.";
            Debug.Log(report);
            EditorUtility.DisplayDialog("EvacTwin",
                $"Created floors on {LevelHeights.Length} levels with {totalHoles} stair openings.\n\n" +
                "Next: select NavMesh and click Bake, then run Tools > EvacTwin > Set Up Simulation again.", "OK");
        }

        static void MakePiece(Transform parent, float x0, float x1, float z0, float z1, float h)
        {
            var slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            slab.name = "Slab";
            slab.transform.SetParent(parent, false);
            slab.transform.position = new Vector3((x0 + x1) / 2f, h - Thickness / 2f, (z0 + z1) / 2f);
            slab.transform.localScale = new Vector3(x1 - x0, Thickness, z1 - z0);
        }
    }
}
