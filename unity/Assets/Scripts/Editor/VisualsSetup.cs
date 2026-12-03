using System;
using System.Collections.Generic;
using System.IO;
using EvacTwin.Simulation;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;

namespace EvacTwin.EditorTools
{
    /// <summary>
    /// One-click visual upgrades for the demo (simulation logic is unchanged):
    ///   Tools > EvacTwin > Add Visuals (Exit Signs + Fire Effects)
    ///   Tools > EvacTwin > Create Animated Occupants
    /// Needs the Unity Particle Pack (EffectExamples), the Mixamo character models (Models)
    /// and AgentAnimator.controller + AgentAnimator.cs in the project.
    /// </summary>
    public static class VisualsSetup
    {
        const string OccupantFolder = "Assets/Prefabs/Occupants";

        [MenuItem("Tools/EvacTwin/Add Visuals (Exit Signs + Fire Effects)")]
        static void AddVisuals()
        {
            int signs = 0, fires = 0;
            foreach (var exit in UnityEngine.Object.FindObjectsByType<ExitPoint>(FindObjectsSortMode.None))
                if (exit.GetComponent<ExitSign>() == null) { Undo.AddComponent<ExitSign>(exit.gameObject); signs++; }

            var flame = FindAsset<GameObject>("FlamesParticleEffect t:Prefab");
            var smoke = FindAsset<GameObject>("SmokeEffect t:Prefab");
            var crackle = FindAsset<AudioClip>("fire-crackling t:AudioClip");

            foreach (var fire in UnityEngine.Object.FindObjectsByType<FireHazard>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var v = fire.GetComponent<FireVisuals>();
                if (v == null) v = Undo.AddComponent<FireVisuals>(fire.gameObject);
                Undo.RecordObject(v, "Fire visuals");
                if (v.flamePrefab == null) v.flamePrefab = flame;
                if (v.smokePrefab == null) v.smokePrefab = smoke;
                if (v.crackleSound == null) v.crackleSound = crackle;
                EditorUtility.SetDirty(v);
                fires++;
            }

            EditorUtility.DisplayDialog("EvacTwin",
                $"Exit signs added: {signs}\nFires with visuals: {fires}\n\n" +
                $"Flame effect: {(flame ? flame.name : "NOT FOUND - copy the EffectExamples folder into Assets")}\n" +
                $"Smoke effect: {(smoke ? smoke.name : "NOT FOUND")}\n" +
                $"Fire sound: {(crackle ? crackle.name : "not found (optional)")}\n\nSave the scene (Ctrl+S).", "OK");
        }

        [MenuItem("Tools/EvacTwin/Create Animated Occupants")]
        static void CreateOccupants()
        {
            var controller = FindAsset<AnimatorController>("AgentAnimator t:AnimatorController");
            if (controller == null)
            {
                EditorUtility.DisplayDialog("EvacTwin", "AgentAnimator.controller not found. Copy it (and its .meta file) into the Assets folder.", "OK");
                return;
            }
            Type animScript = FindType("AgentAnimator");

            var models = new List<GameObject>();
            foreach (var guid in AssetDatabase.FindAssets("-agent t:Model"))
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                if (go != null && go.name.EndsWith("-agent")) models.Add(go);
            }
            if (models.Count == 0)
            {
                EditorUtility.DisplayDialog("EvacTwin", "No character models (*-agent.fbx) found. Copy the Models folder (with its .meta files) into the Assets folder, and check the .fbx files are several MB each (not 1 KB placeholders).", "OK");
                return;
            }

            Directory.CreateDirectory(OccupantFolder);
            var ringMat = AssetDatabase.LoadAssetAtPath<Material>($"{OccupantFolder}/StatusRing.mat");
            if (ringMat == null)
            {
                ringMat = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color"));
                AssetDatabase.CreateAsset(ringMat, $"{OccupantFolder}/StatusRing.mat");
            }

            var prefabs = new List<EvacAgent>();
            foreach (var model in models)
            {
                var root = new GameObject("Occupant_" + model.name.Replace("-agent", ""));
                var nav = root.AddComponent<NavMeshAgent>();
                nav.radius = 0.25f; nav.height = 1.8f; nav.baseOffset = 0f;
                nav.angularSpeed = 720f; nav.acceleration = 8f;
                nav.obstacleAvoidanceType = ObstacleAvoidanceType.MedQualityObstacleAvoidance;
                var evac = root.AddComponent<EvacAgent>();

                var body = (GameObject)PrefabUtility.InstantiatePrefab(model);
                body.transform.SetParent(root.transform, false);
                var anim = body.GetComponent<Animator>();
                if (anim == null) anim = body.AddComponent<Animator>();
                anim.runtimeAnimatorController = controller;
                anim.applyRootMotion = false;
                if (animScript != null && body.GetComponent(animScript) == null) body.AddComponent(animScript);

                var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                ring.name = "StatusRing";
                UnityEngine.Object.DestroyImmediate(ring.GetComponent<Collider>());
                ring.transform.SetParent(root.transform, false);
                ring.transform.localPosition = new Vector3(0f, 0.02f, 0f);
                ring.transform.localScale = new Vector3(0.7f, 0.005f, 0.7f);
                var rr = ring.GetComponent<Renderer>();
                rr.sharedMaterial = ringMat;
                evac.statusRenderer = rr;

                var saved = PrefabUtility.SaveAsPrefabAsset(root, $"{OccupantFolder}/{root.name}.prefab");
                UnityEngine.Object.DestroyImmediate(root);
                prefabs.Add(saved.GetComponent<EvacAgent>());
            }

            var mgr = UnityEngine.Object.FindFirstObjectByType<SimulationManager>();
            if (mgr != null)
            {
                Undo.RecordObject(mgr, "Animated occupants");
                mgr.agentVariants = prefabs.ToArray();
                EditorUtility.SetDirty(mgr);
            }

            EditorUtility.DisplayDialog("EvacTwin",
                $"Created {prefabs.Count} animated occupant prefabs in {OccupantFolder}." +
                (mgr != null ? "\nThey are assigned to the SimulationManager (Agent Variants)." : "\nNo SimulationManager in this scene - assign them to Agent Variants yourself.") +
                (animScript == null ? "\n\nWARNING: AgentAnimator.cs not found - copy it so the characters animate." : "") +
                "\n\nSave the scene (Ctrl+S).", "OK");
        }

        [MenuItem("Tools/EvacTwin/Set Up Demo Camera")]
        static void SetUpDemoCamera()
        {
            var cam = Camera.main;
            if (cam == null) { EditorUtility.DisplayDialog("EvacTwin", "No Main Camera in the scene.", "OK"); return; }

            // 1. Put the generated floors on their own layer and hide that layer from the camera
            int layer = EnsureLayer("NavFloors");
            var floors = GameObject.Find("GeneratedFloors");
            if (floors != null && layer >= 0)
                foreach (var t in floors.GetComponentsInChildren<Transform>(true))
                {
                    Undo.RecordObject(t.gameObject, "Demo camera");
                    t.gameObject.layer = layer;
                }

            Undo.RecordObject(cam, "Demo camera");
            Undo.RecordObject(cam.transform, "Demo camera");
            if (layer >= 0) cam.cullingMask &= ~(1 << layer);
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = Mathf.Max(cam.farClipPlane, 1000f);
            cam.fieldOfView = 60f;

            // 2. Aim at the fire (or the first exit) from about 30 m away, looking down at 50 degrees
            Vector3 target;
            var fire = UnityEngine.Object.FindFirstObjectByType<FireHazard>();
            var exit = UnityEngine.Object.FindFirstObjectByType<ExitPoint>();
            if (fire != null) target = fire.transform.position;
            else if (exit != null) target = exit.transform.position;
            else target = Vector3.zero;

            var rot = Quaternion.Euler(50f, 0f, 0f);
            cam.transform.rotation = rot;
            cam.transform.position = target - rot * Vector3.forward * 32f;

            // 3. Bigger exit labels so they read from the camera
            foreach (var sign in UnityEngine.Object.FindObjectsByType<ExitSign>(FindObjectsSortMode.None))
            {
                Undo.RecordObject(sign, "Demo camera");
                sign.labelSize = 0.35f;
                EditorUtility.SetDirty(sign);
            }

            EditorUtility.DisplayDialog("EvacTwin",
                $"Camera now looks at the {(fire != null ? "fire" : exit != null ? "first exit" : "scene centre")} from about 30 m at an angle.\n" +
                $"Generated floors are hidden from the camera (still walkable).\n\n" +
                "To fine-tune: frame the view you like in the Scene tab, select Main Camera, then GameObject > Align With View.\n\nSave the scene (Ctrl+S).", "OK");
        }

        /// <summary>Returns the index of a user layer with this name, creating it in the first free slot if needed.</summary>
        static int EnsureLayer(string name)
        {
            int existing = LayerMask.NameToLayer(name);
            if (existing >= 0) return existing;
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tagManager.FindProperty("layers");
            for (int i = 8; i < layers.arraySize; i++)
            {
                var sp = layers.GetArrayElementAtIndex(i);
                if (string.IsNullOrEmpty(sp.stringValue))
                {
                    sp.stringValue = name;
                    tagManager.ApplyModifiedProperties();
                    return i;
                }
            }
            return -1;
        }

        static T FindAsset<T>(string filter) where T : UnityEngine.Object
        {
            foreach (var guid in AssetDatabase.FindAssets(filter))
            {
                var a = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
                if (a != null) return a;
            }
            return null;
        }

        static Type FindType(string name)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                var t = asm.GetType(name);
                if (t != null && typeof(Component).IsAssignableFrom(t)) return t;
            }
            return null;
        }
    }
}
