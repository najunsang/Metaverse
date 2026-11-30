using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class IslandMapCollisionRepair
{
    internal const string BridgeDeckName = "보행 충돌면";
    private const string BridgeMeshPath = "Assets/Island Bridge Walk Surface.asset";
    private const string Willowwood = "Assets/BluBlu Games/Low Poly Forest Mini Pack/";

    internal static string CheckFlowerMaterials(Scene scene)
    {
        const string paletteSlot = "Texture2D_CAD82441";
        var palette = AssetDatabase.LoadAssetAtPath<Texture2D>(Willowwood + "Textures/T_Atlas_01.png");
        if (palette == null)
            throw new InvalidOperationException("Willowwood 원본 꽃 팔레트를 찾지 못했습니다.");

        foreach (string name in new[] { "M_Foliage", "M_Foliage_LOD" })
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(Willowwood + "Materials/" + name + ".mat");
            if (material == null || !material.HasProperty(paletteSlot))
                throw new InvalidOperationException($"꽃 머티리얼의 팔레트 슬롯이 없습니다. {name}");

            if (material.GetTexture(paletteSlot) == null)
            {
                material.SetTexture(paletteSlot, palette);
                EditorUtility.SetDirty(material);
                AssetDatabase.SaveAssetIfDirty(material);
            }
        }

        int examined = 0;
        int repaired = 0;
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>())
            {
                string path = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(renderer);
                if (path != Willowwood + "Prefabs/SM_Flower_01.prefab"
                    && path != Willowwood + "Prefabs/SM_Flower_02.prefab")
                    continue;

                var source = PrefabUtility.GetCorrespondingObjectFromSource(renderer);
                if (source == null || source.sharedMaterials.Length == 0)
                    continue;

                examined++;
                var current = renderer.sharedMaterials;
                bool missing = current.Length == 0 || Array.Exists(current, IsMissingFlowerMaterial);
                if (!missing)
                    continue;

                renderer.sharedMaterials = source.sharedMaterials;
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                repaired++;
            }
        }

        return $"꽃 렌더러 {examined}개 확인, 씬 참조 복구 {repaired}개";
    }

    private static bool IsMissingFlowerMaterial(Material material)
    {
        const string paletteSlot = "Texture2D_CAD82441";
        return material == null || material.shader == null || material.shader.name == "Hidden/InternalErrorShader"
            || material.HasProperty(paletteSlot) && material.GetTexture(paletteSlot) == null;
    }

    internal static string AlignBridgeDeck(Transform bridge, Transform deck)
    {
        var modelCollider = bridge.GetComponent<MeshCollider>();
        var mesh = modelCollider != null ? modelCollider.sharedMesh : null;
        if (mesh == null)
            throw new InvalidOperationException("다리 상판을 확인할 원본 메시를 찾지 못했습니다.");

        Bounds bounds = mesh.bounds;
        bool alongX = bounds.size.x >= bounds.size.z;
        Vector3 along = alongX ? Vector3.right : Vector3.forward;
        Vector3 across = alongX ? Vector3.back : Vector3.right;
        float localLength = alongX ? bounds.size.x : bounds.size.z;
        float localWidth = alongX ? bounds.size.z : bounds.size.x;
        float alongScale = bridge.TransformVector(along).magnitude;
        float upScale = bridge.TransformVector(Vector3.up).magnitude;
        float[] levels = MeasureDeck(bridge, modelCollider, bounds, along, across, localLength, localWidth);
        float low = Mathf.Min(levels);
        float high = Mathf.Max(levels);
        float edge = localLength * 0.5f + 0.14f / alongScale;
        float halfWidth = localWidth * 0.415f;
        var box = deck.GetComponent<BoxCollider>();
        var priorMesh = deck.GetComponent<MeshCollider>();
        Vector3 oldCenter = box != null ? deck.TransformPoint(box.center) : deck.position;

        deck.SetParent(bridge, false);
        deck.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        deck.localScale = Vector3.one;
        if (high - low <= 0.14f / upScale)
        {
            if (box == null)
                box = deck.gameObject.AddComponent<BoxCollider>();

            float thickness = 0.26f / upScale;
            box.center = new Vector3(bounds.center.x,
                levels[levels.Length / 2] - thickness * 0.5f - 0.012f / upScale, bounds.center.z);
            box.size = alongX
                ? new Vector3(edge * 2f, thickness, halfWidth * 2f)
                : new Vector3(halfWidth * 2f, thickness, edge * 2f);
            box.isTrigger = false;
            box.enabled = true;
            if (priorMesh != null)
                priorMesh.enabled = false;
        }
        else
        {
            var walkMesh = CreateWalkingMesh(bounds, along, across, localLength, edge, halfWidth, levels, upScale);
            var asset = AssetDatabase.LoadAssetAtPath<Mesh>(BridgeMeshPath);
            if (asset == null)
            {
                AssetDatabase.CreateAsset(walkMesh, BridgeMeshPath);
                asset = walkMesh;
            }
            else
            {
                EditorUtility.CopySerialized(walkMesh, asset);
                UnityEngine.Object.DestroyImmediate(walkMesh);
                EditorUtility.SetDirty(asset);
                AssetDatabase.SaveAssetIfDirty(asset);
            }

            var collider = priorMesh != null ? priorMesh : deck.gameObject.AddComponent<MeshCollider>();
            collider.sharedMesh = null;
            collider.sharedMesh = asset;
            collider.convex = false;
            collider.isTrigger = false;
            collider.enabled = true;
            if (box != null)
                box.enabled = false;
        }

        Physics.SyncTransforms();
        float moved = Vector3.Distance(oldCenter, bridge.TransformPoint(new Vector3(
            bounds.center.x, levels[levels.Length / 2], bounds.center.z)));
        return $"다리 Collider 이동 약 {moved:F2}m, 상판 높이차 {(high - low) * upScale:F2}m";
    }

    private static float[] MeasureDeck(Transform bridge, MeshCollider source, Bounds bounds, Vector3 along,
        Vector3 across, float length, float width)
    {
        const int count = 9;
        var heights = new float[count];
        for (int i = 0; i < count; i++)
            heights[i] = float.NaN;

        source.enabled = true;
        try
        {
            Physics.SyncTransforms();
            var samples = new List<float>(9);
            for (int i = 0; i < count; i++)
            {
                samples.Clear();
                float station = Mathf.Lerp(-0.45f, 0.45f, i / (float)(count - 1));
                for (int alongOffset = -1; alongOffset <= 1; alongOffset++)
                {
                    for (int crossOffset = -1; crossOffset <= 1; crossOffset++)
                    {
                        Vector3 local = bounds.center + along * (station + alongOffset * 0.012f) * length
                            + across * (crossOffset * width * 0.16f);
                        local.y = bounds.max.y + 1f;
                        var ray = new Ray(bridge.TransformPoint(local), -bridge.up);
                        if (source.Raycast(ray, out var hit, bridge.TransformVector(
                            Vector3.up * (bounds.size.y + 2f)).magnitude))
                            samples.Add(bridge.InverseTransformPoint(hit.point).y);
                    }
                }

                if (samples.Count > 0)
                {
                    samples.Sort();
                    heights[i] = samples[samples.Count / 2];
                }
            }
        }
        finally
        {
            source.enabled = false;
            PrefabUtility.RecordPrefabInstancePropertyModifications(source);
        }

        int first = Array.FindIndex(heights, value => !float.IsNaN(value));
        if (first < 0)
            throw new InvalidOperationException("다리 메시에서 보행할 상판 높이를 읽지 못했습니다.");

        for (int i = 0; i < first; i++)
            heights[i] = heights[first];

        int previous = first;
        for (int i = first + 1; i < count; i++)
        {
            if (float.IsNaN(heights[i]))
                continue;

            for (int gap = previous + 1; gap < i; gap++)
                heights[gap] = Mathf.Lerp(heights[previous], heights[i], (gap - previous) / (float)(i - previous));
            previous = i;
        }

        for (int i = previous + 1; i < count; i++)
            heights[i] = heights[previous];

        return heights;
    }

    private static Mesh CreateWalkingMesh(Bounds bounds, Vector3 along, Vector3 across, float length,
        float edge, float halfWidth, float[] levels, float upScale)
    {
        var vertices = new Vector3[(levels.Length + 2) * 2];
        var indices = new int[(levels.Length + 1) * 6];
        Vector3 center = new Vector3(bounds.center.x, 0f, bounds.center.z);
        for (int section = 0; section < levels.Length + 2; section++)
        {
            int sample = Mathf.Clamp(section - 1, 0, levels.Length - 1);
            float station = Mathf.Lerp(-0.45f, 0.45f, sample / (float)(levels.Length - 1)) * length;
            if (section == 0 || section == levels.Length + 1)
                station = section == 0 ? -edge : edge;

            Vector3 row = center + along * station + Vector3.up * (levels[sample] - 0.012f / upScale);
            int v = section * 2;
            vertices[v] = row - across * halfWidth;
            vertices[v + 1] = row + across * halfWidth;
            if (section == 0)
                continue;

            int t = (section - 1) * 6;
            indices[t] = v - 2;
            indices[t + 1] = v;
            indices[t + 2] = v + 1;
            indices[t + 3] = v - 2;
            indices[t + 4] = v + 1;
            indices[t + 5] = v - 1;
        }

        var mesh = new Mesh { name = "Island Bridge Walk Surface" };
        mesh.vertices = vertices;
        mesh.triangles = indices;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    internal static string RepairLargeProps(Scene scene)
    {
        var fixedCounts = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var item in root.GetComponentsInChildren<Transform>())
            {
                if (!PrefabUtility.IsAnyPrefabInstanceRoot(item.gameObject)
                    || item.GetComponentInParent<TreasureChest>() != null)
                    continue;

                string path = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(item.gameObject);
                string name = System.IO.Path.GetFileNameWithoutExtension(path);
                if (!IsLargePropName(name) || !TryGetLocalBounds(item, out var bounds)
                    || !ShouldBlock(item, bounds, name))
                    continue;

                var colliders = item.GetComponentsInChildren<Collider>();
                if (Array.Exists(colliders, collider => collider.enabled && IsUsable(collider)))
                    continue;

                var solid = Array.Find(colliders, IsUsable);
                if (solid != null)
                {
                    solid.enabled = true;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(solid);
                }
                else
                {
                    AddSolidCollider(item, bounds, name);
                }

                fixedCounts.TryGetValue(name, out int count);
                fixedCounts[name] = count + 1;
            }
        }

        var details = new List<string>();
        int total = 0;
        foreach (var entry in fixedCounts)
        {
            total += entry.Value;
            details.Add($"{entry.Key} {entry.Value}");
        }

        return $"{total}개 ({string.Join(", ", details)})";
    }

    private static bool IsLargePropName(string name)
    {
        return !string.IsNullOrEmpty(name) && (name.StartsWith("SM_Rock", StringComparison.Ordinal)
            || name.StartsWith("SM_Tree", StringComparison.Ordinal)
            || name.StartsWith("SM_RuneStone_", StringComparison.Ordinal)
            || name == "Fir" || name == "PalmTree_05" || name == "Tent_01"
            || name == "Barrel_04" || name == "SM_Crate_01" || name == "SM_Table"
            || name == "SM_Pillar_Stone_Full_TrimDouble");
    }

    private static void AddSolidCollider(Transform item, Bounds bounds, string name)
    {
        if (name == "Fir" || name == "PalmTree_05" || name.StartsWith("SM_Tree", StringComparison.Ordinal))
        {
            var trunk = item.gameObject.AddComponent<CapsuleCollider>();
            float radius = Mathf.Min(bounds.extents.x, bounds.extents.z) * 0.2f;
            trunk.radius = radius;
            trunk.height = Mathf.Max(radius * 2f, bounds.size.y * 0.53f);
            trunk.center = new Vector3(0f, bounds.min.y + trunk.height * 0.5f, 0f);
            return;
        }

        if ((name.StartsWith("SM_Rock", StringComparison.Ordinal) || name == "Tent_01")
            && item.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh != null)
        {
            item.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
            return;
        }

        var box = item.gameObject.AddComponent<BoxCollider>();
        box.center = bounds.center;
        box.size = Vector3.Scale(bounds.size, new Vector3(0.9f, 0.96f, 0.9f));
    }

    private static bool ShouldBlock(Transform item, Bounds bounds, string name)
    {
        Vector3 size = Vector3.Scale(bounds.size, item.lossyScale);
        if (name.StartsWith("SM_Rock", StringComparison.Ordinal))
        {
            float widthScale = Mathf.Max(item.localScale.x, item.localScale.z);
            return item.localScale.y > widthScale * 0.55f
                && Mathf.Max(size.x, size.z) > 2.2f && size.y > 0.85f;
        }

        if (name == "Barrel_04")
            return Mathf.Max(size.x, size.z) >= 1.2f && size.y > 0.75f;

        if (name == "SM_Crate_01")
            return Mathf.Max(size.x, size.z) >= 0.92f && size.y > 0.55f;

        return size.y > 0.6f;
    }

    private static bool IsUsable(Collider collider)
    {
        if (collider.isTrigger)
            return false;

        if (collider is MeshCollider mesh)
            return mesh.sharedMesh != null;

        if (collider is BoxCollider box)
            return Mathf.Min(box.size.x, Mathf.Min(box.size.y, box.size.z)) > 0.01f;

        return collider is CapsuleCollider || collider is SphereCollider;
    }

    private static bool TryGetLocalBounds(Transform root, out Bounds bounds)
    {
        bounds = default;
        bool found = false;
        foreach (var filter in root.GetComponentsInChildren<MeshFilter>())
        {
            if (filter.sharedMesh == null || !filter.TryGetComponent<MeshRenderer>(out _))
                continue;

            RectifyBounds(root, filter, ref bounds, ref found);
        }

        return found && Mathf.Min(bounds.size.x, Mathf.Min(bounds.size.y, bounds.size.z)) > 0.01f;
    }

    private static void RectifyBounds(Transform root, MeshFilter filter, ref Bounds result, ref bool found)
    {
        Bounds model = filter.sharedMesh.bounds;
        Matrix4x4 matrix = root.worldToLocalMatrix * filter.transform.localToWorldMatrix;
        for (int corner = 0; corner < 8; corner++)
        {
            var point = new Vector3((corner & 1) == 0 ? model.min.x : model.max.x,
                (corner & 2) == 0 ? model.min.y : model.max.y,
                (corner & 4) == 0 ? model.min.z : model.max.z);
            Vector3 local = matrix.MultiplyPoint3x4(point);
            if (found)
                result.Encapsulate(local);
            else
            {
                result = new Bounds(local, Vector3.zero);
                found = true;
            }
        }
    }
}
