using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Only the Environment assets from Unity Standard Assets are needed. The
// original SpeedTree 7 materials keep their individual geometry keywords.
public static class RideTreeSetup
{
    const string Root = "Assets/Resources/RideTrees/";
    const string ShaderName = "Universal Render Pipeline/Nature/SpeedTree7";

    [MenuItem("Tools/Rides/Rebuild SpeedTree prefabs")]
    public static void Prepare()
    {
        foreach (string species in new[] { "Broadleaf", "Conifer", "Palm" })
            PrepareTree(species);
        AssetDatabase.SaveAssets();
        Debug.Log("[RideTrees] Prepared 3 URP SpeedTree prefabs.");
    }

    static void PrepareTree(string species)
    {
        string stem = Root + species + "/" + species + "_Desktop";
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(stem + ".spm");
        if (!model) throw new InvalidOperationException("SpeedTree import failed for " + stem);

        var preview = EditorSceneManager.NewPreviewScene();
        try
        {
            var tree = (GameObject)PrefabUtility.InstantiatePrefab(model, preview);
            PrefabUtility.UnpackPrefabInstance(tree, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            tree.name = species;
            foreach (var collider in tree.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(collider);
            // SpeedTree exports a separate transform per collision volume.
            // Route vegetation is decorative, so discard those empty leaves.
            foreach (var child in tree.GetComponentsInChildren<Transform>(true))
            {
                if (child.name.StartsWith("CollisionObject", StringComparison.Ordinal) &&
                    child.childCount == 0 && child.GetComponents<Component>().Length == 1)
                    UnityEngine.Object.DestroyImmediate(child.gameObject);
            }

            var group = tree.GetComponent<LODGroup>();
            var lods = group.GetLODs();
            // Three authored meshes, then the camera-facing multi-view atlas.
            // The project's Low quality tier uses a 0.4 LOD bias.
            float[] heights = { .44f, .20f, .055f, .0075f };
            if (lods.Length != heights.Length)
                throw new InvalidOperationException($"{species} has {lods.Length} LODs; expected 4.");
            int slots = 0;
            for (int i = 0; i < lods.Length; i++)
            {
                lods[i].screenRelativeTransitionHeight = heights[i];
                lods[i].fadeTransitionWidth = .22f;
                foreach (var renderer in lods[i].renderers)
                {
                    renderer.lightProbeUsage = LightProbeUsage.Off;
                    renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                    renderer.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
                    bool distant = renderer is BillboardRenderer;
                    renderer.shadowCastingMode = distant ? ShadowCastingMode.Off : ShadowCastingMode.On;
                    renderer.receiveShadows = !distant;
                    if (renderer is BillboardRenderer billboard)
                    {
                        BindBillboard(billboard, stem + " Materials/");
                        continue;
                    }

                    var materials = renderer.sharedMaterials;
                    for (int j = 0; j < materials.Length; j++)
                    {
                        // Use the matching external materials even if the local
                        // importer has embedded copies using built-in shaders.
                        string path = $"{stem} Materials/LOD{i}/{materials[j].name}.mat";
                        var external = AssetDatabase.LoadAssetAtPath<Material>(path);
                        if (external) materials[j] = external;
                        CheckMaterial(materials[j], path, false);
                        slots++;
                    }
                    renderer.sharedMaterials = materials;
                }
            }
            group.fadeMode = LODFadeMode.SpeedTree;
            group.animateCrossFading = true;
            group.SetLODs(lods);
            var bounds = lods[0].renderers[0].bounds;
            var saved = PrefabUtility.SaveAsPrefabAsset(tree, Root + species + ".prefab");
            if (!saved) throw new InvalidOperationException("Could not save tree prefab " + species);
            Debug.Log($"[RideTrees] {species}: {slots} mesh material slots, " +
                      $"4 LODs, bounds {bounds.size:F2} m, base Y {bounds.min.y:F2} m.");
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(preview);
        }
    }

    static void CheckMaterial(Material material, string path, bool billboard)
    {
        string expected = billboard ? ShaderName + " Billboard" : ShaderName;
        if (!material || material.shader.name != expected || !material.GetTexture("_MainTex"))
            throw new InvalidOperationException($"Missing URP SpeedTree shader or atlas at {path}.");
    }

    static void BindBillboard(BillboardRenderer renderer, string folder)
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(folder + "Billboard.mat");
        CheckMaterial(material, folder + "Billboard.mat", true);
        var source = renderer.billboard;
        if (source.material == material) return;

        // Never change the read-only billboard subasset inside the .spm.
        string path = folder + "URP Billboard.asset";
        var copy = AssetDatabase.LoadAssetAtPath<BillboardAsset>(path);
        if (!copy)
        {
            copy = UnityEngine.Object.Instantiate(source);
            AssetDatabase.CreateAsset(copy, path);
        }
        else EditorUtility.CopySerialized(source, copy);
        copy.material = material;
        EditorUtility.SetDirty(copy);
        renderer.billboard = copy;
    }
}
