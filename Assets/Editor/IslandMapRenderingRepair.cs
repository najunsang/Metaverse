using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class IslandMapRenderingRepair
{
    private const string BeachSource =
        "Assets/LowPolyTropicalEnvironment_LITE/Materials/TropicalEnvironmentLite_MAIN.mat";
    private const string BeachUrp = "Assets/Marerials/IslandBlockout/BeachProps_URP.mat";
    private const string CaveMaterial =
        "Assets/Free Low Poly Dungeon Pack/Materials/ImphenziaPixPal_URP.mat";

    internal static string Apply(Scene scene, Terrain terrain, Transform playfield, Vector2[] points)
    {
        var decoration = RequireChild(playfield, "구역 장식");
        var beach = RequireChild(decoration, "A 해변");
        var forest = RequireChild(decoration, "B 숲");
        var rocks = RequireChild(decoration, "C 바위 지대");
        var tunnelProps = RequireChild(decoration, "D 지하 장식");
        var underground = RequireChild(playfield, "지하");

        var original = AssetDatabase.LoadAssetAtPath<Material>(BeachSource);
        var cave = AssetDatabase.LoadAssetAtPath<Material>(CaveMaterial);
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        if (original == null || original.mainTexture == null || lit == null || cave == null
            || cave.shader == null || cave.shader.name == "Hidden/InternalErrorShader")
            throw new InvalidOperationException("해변 아틀라스와 복원한 던전 URP 머티리얼을 확인하세요.");

        int forestCount = forest.childCount;
        string rockResult = "기존에 조정한 바위 배치 사용";
        // The rock pass and these ramp lights are introduced by the same scene update.
        if (underground.Find("입구 경사로 보조 조명") == null)
        {
            rockResult = new IslandZoneDressing(terrain, points, scene).RebalanceRockZone(rocks);
            new IslandDraftUnderground(terrain, points, 0f).LightEntranceRamps(underground);
        }

        Material beachMaterial = GetOrCreateBeachMaterial(original, lit);
        int replacements = ReplaceMaterial(beach, original, beachMaterial);
        int treasureReplacements = RepairTreasureMaterials(scene, original, beachMaterial);
        int beachRenderers = Audit(beach);
        int caveRenderers = Audit(tunnelProps) + Audit(underground);

        return $"해변 머티리얼 {replacements}개 렌더러, 상자 {treasureReplacements}개 렌더러, 메시·재질 점검 해변 {beachRenderers}개"
            + $", 지하 {caveRenderers}개, 숲 {forestCount} → {forest.childCount}, {rockResult}";
    }

    private static int RepairTreasureMaterials(Scene scene, Material original, Material replacement)
    {
        int changed = 0;
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var chest in root.GetComponentsInChildren<TreasureChest>(true))
                changed += ReplaceMaterial(chest.transform, original, replacement);
        }

        return changed;
    }

    private static Material GetOrCreateBeachMaterial(Material original, Shader lit)
    {
        var existing = AssetDatabase.LoadAssetAtPath<Material>(BeachUrp);
        if (existing != null)
        {
            if (existing.shader != lit || existing.mainTexture != original.mainTexture)
                throw new InvalidOperationException("기존 BeachProps_URP 머티리얼의 설정을 확인하세요.");

            return existing;
        }

        var material = new Material(lit) { name = "BeachProps_URP" };
        material.SetTexture("_BaseMap", original.mainTexture);
        material.SetTextureScale("_BaseMap", original.mainTextureScale);
        material.SetTextureOffset("_BaseMap", original.mainTextureOffset);
        material.SetColor("_BaseColor", original.color);
        material.SetFloat("_Smoothness", original.GetFloat("_Glossiness"));
        material.SetFloat("_Metallic", original.GetFloat("_Metallic"));
        AssetDatabase.CreateAsset(material, BeachUrp);
        return material;
    }

    private static int ReplaceMaterial(Transform parent, Material before, Material after)
    {
        int changed = 0;
        foreach (var renderer in parent.GetComponentsInChildren<Renderer>(true))
        {
            var materials = renderer.sharedMaterials;
            bool edited = false;
            for (int i = 0; i < materials.Length; i++)
            {
                if (materials[i] != before)
                    continue;

                materials[i] = after;
                edited = true;
            }

            if (!edited)
                continue;

            renderer.sharedMaterials = materials;
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            changed++;
        }

        return changed;
    }

    private static int Audit(Transform parent)
    {
        var missing = new List<string>();
        var renderers = parent.GetComponentsInChildren<MeshRenderer>(true);
        foreach (var renderer in renderers)
        {
            var filter = renderer.GetComponent<MeshFilter>();
            var materials = renderer.sharedMaterials;
            if (filter == null || filter.sharedMesh == null || materials.Length == 0)
            {
                missing.Add(renderer.name);
                continue;
            }

            foreach (var material in materials)
            {
                if (material == null || material.shader == null
                    || material.shader.name == "Hidden/InternalErrorShader"
                    || material.shader.name == "Standard")
                {
                    missing.Add(renderer.name);
                    break;
                }
            }
        }

        if (missing.Count > 0)
            throw new InvalidOperationException($"{parent.name}의 메시 또는 머티리얼 누락 {missing.Count}개. "
                + string.Join(", ", missing.GetRange(0, Mathf.Min(8, missing.Count))));

        return renderers.Length;
    }

    private static Transform RequireChild(Transform parent, string name)
    {
        var child = parent.Find(name);
        if (child == null)
            throw new InvalidOperationException($"씬에 {name} 그룹이 없습니다.");

        return child;
    }
}
