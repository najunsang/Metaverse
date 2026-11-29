using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class IslandDraftScenery
{
    private const string PrefabFolder =
        "Assets/BluBlu Games/Low Poly Forest Mini Pack/Prefabs/";
    private const string GroupName = "Island Draft Scenery";
    private const string UndoName = "메인 섬 나무와 바위 배치";
    private const float TreeWalkingGap = 1.45f;
    private const float BoulderWalkingGap = 2.15f;

    private static readonly string[] TreeNames =
        { "Fir", "SM_Tree_Green", "SM_Tree_Color" };
    private static readonly string[] RockNames =
        { "SM_Rock_06", "SM_Rock_07", "SM_RockWall_01" };

    internal static void Place(Terrain terrain, Vector2[] points, Vector4 radii,
        float waterY, float entranceRadius)
    {
        if (terrain.transform.Find(GroupName) != null)
            throw new InvalidOperationException("Main Island 아래에 이미 생성한 배치 그룹이 있습니다.");

        var trees = LoadPrefabs(TreeNames);
        var rocks = LoadPrefabs(RockNames, boulders: true);
        var scene = terrain.gameObject.scene;
        var obstacles = new List<Bounds>();
        var protectedPoints = new List<Vector3>();
        ReadExistingPlacement(scene, obstacles, protectedPoints);

        var plan = new List<Placement>();
        var random = new System.Random(36027);
        FillRegion(plan, terrain, trees, random, points, radii, waterY,
            entranceRadius, obstacles, protectedPoints, scatterTrees: true);
        int treeCount = plan.Count;
        FillRegion(plan, terrain, rocks, random, points, radii, waterY,
            entranceRadius, obstacles, protectedPoints, scatterTrees: false);
        int rockCount = plan.Count - treeCount;

        if (treeCount == 0 || rockCount == 0)
            throw new InvalidOperationException(
                "숲 또는 바위 지대에 배치할 공간이 없습니다. 구역 중심과 반경을 확인하세요.");

        var group = CreateGroup(GroupName, terrain.transform);
        try
        {
            var treeGroup = CreateGroup("Trees", group.transform);
            var rockGroup = CreateGroup("Rocks", group.transform);
            for (int i = 0; i < plan.Count; i++)
            {
                var placement = plan[i];
                Transform parent = i < treeCount ? treeGroup.transform : rockGroup.transform;
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(placement.Prefab, parent);
                var instanceTransform = instance.transform;
                instanceTransform.SetPositionAndRotation(placement.Position, placement.Rotation);
                instanceTransform.localScale *= placement.Scale;
                PrefabUtility.RecordPrefabInstancePropertyModifications(instanceTransform);
            }

            Undo.RegisterCreatedObjectUndo(group, UndoName);
        }
        catch
        {
            UnityEngine.Object.DestroyImmediate(group);
            throw;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        SceneView.RepaintAll();
        Debug.Log($"메인 섬 장식 배치 완료. 나무 {treeCount}개, 바위 {rockCount}개.", group);
    }

    private static GameObject[] LoadPrefabs(string[] names, bool boulders = false)
    {
        var prefabs = new GameObject[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            string path = PrefabFolder + names[i] + ".prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
                throw new InvalidOperationException($"프리팹을 찾을 수 없습니다. {path}");

            if (boulders && (!prefab.TryGetComponent<MeshCollider>(out var rockCollider)
                || rockCollider.sharedMesh == null))
                throw new InvalidOperationException($"바위 프리팹의 원본 충돌 모델을 찾을 수 없습니다. {path}");

            prefabs[i] = prefab;
        }

        return prefabs;
    }

    private static void ReadExistingPlacement(Scene scene, List<Bounds> obstacles,
        List<Vector3> protectedPoints)
    {
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var collider in root.GetComponentsInChildren<Collider>())
            {
                if (collider.enabled && !(collider is TerrainCollider)
                    && !(collider is MeshCollider mesh && mesh.sharedMesh == null))
                {
                    obstacles.Add(collider.bounds);
                }
            }

            foreach (var item in root.GetComponentsInChildren<Transform>(true))
            {
                if (item.name == "TreasureSpawnSpots")
                {
                    foreach (Transform rankGroup in item)
                    {
                        foreach (Transform spot in rankGroup)
                            protectedPoints.Add(spot.position);
                    }
                }
                else if (item.name == "SpawnPointA" || item.name == "SpawnPointB")
                {
                    protectedPoints.Add(item.position);
                }
            }
        }
    }

    private static void FillRegion(List<Placement> plan, Terrain terrain,
        GameObject[] prefabs, System.Random random, Vector2[] points, Vector4 radii,
        float waterY, float entranceRadius, List<Bounds> obstacles,
        List<Vector3> protectedPoints, bool scatterTrees)
    {
        int ownIndex = scatterTrees ? 1 : 2;
        int otherIndex = scatterTrees ? 2 : 1;
        float radius = radii[ownIndex];
        int targetCount = Mathf.Clamp(
            Mathf.RoundToInt(Mathf.PI * radius * radius / (scatterTrees ? 31f : 120f)),
            1, scatterTrees ? 145 : 36);

        var origin = terrain.transform.position;
        var terrainData = terrain.terrainData;
        var size = terrainData.size;
        int placed = 0;

        for (int attempt = 0; attempt < targetCount * 45 && placed < targetCount; attempt++)
        {
            float angle = (float)random.NextDouble() * 2f * Mathf.PI;
            float distance = radius * Mathf.Sqrt((float)random.NextDouble());
            var point = points[ownIndex] + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
            float x = point.x / size.x;
            float z = point.y / size.z;
            if (x <= 0f || x >= 1f || z <= 0f || z >= 1f
                || Vector2.Distance(point, points[otherIndex]) / radii[otherIndex] < distance / radius)
            {
                continue;
            }

            var prefab = prefabs[random.Next(prefabs.Length)];
            float sizeVariation = (float)random.NextDouble();
            float scale = Mathf.Lerp(0.8f, 1.28f, sizeVariation);
            float footprint = 0.75f * scale;
            float verticalOffset = 0f;
            if (!scatterTrees)
            {
                Bounds bounds = prefab.GetComponent<MeshCollider>().sharedMesh.bounds;
                float width = Mathf.Max(bounds.size.x, bounds.size.z);
                scale = Mathf.Lerp(5.8f, 10.8f, sizeVariation) / width;
                footprint = BoulderFootprint(bounds) * scale;
                verticalOffset = -bounds.min.y * scale - 0.28f;
            }

            float y = terrainData.GetInterpolatedHeight(x, z);
            var position = origin + new Vector3(point.x, y, point.y);

            if (position.y < waterY + 0.6f
                || terrainData.GetSteepness(x, z) > (scatterTrees ? 28f : 34f)
                || Vector2.Distance(point, points[0]) < radii.x * 0.8f + footprint
                || IsNearEntrance(point, points, entranceRadius + 2f + footprint)
                || IsBlocked(position, footprint, obstacles, protectedPoints)
                || IsNearPlacement(position, footprint, scatterTrees, plan))
            {
                continue;
            }

            var rotation = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f);
            plan.Add(new Placement(prefab, position + Vector3.up * verticalOffset,
                rotation, scale, footprint, scatterTrees));
            placed++;
        }
    }

    private static float BoulderFootprint(Bounds bounds)
    {
        float x = Mathf.Max(Mathf.Abs(bounds.min.x), Mathf.Abs(bounds.max.x));
        float z = Mathf.Max(Mathf.Abs(bounds.min.z), Mathf.Abs(bounds.max.z));
        return new Vector2(x, z).magnitude;
    }

    private static bool IsNearEntrance(Vector2 point, Vector2[] points, float clearance)
    {
        for (int i = 4; i < points.Length; i++)
        {
            if ((point - points[i]).sqrMagnitude < clearance * clearance)
                return true;
        }

        return false;
    }

    private static bool IsBlocked(Vector3 position, float footprint,
        List<Bounds> obstacles, List<Vector3> protectedPoints)
    {
        float width = 2f * (footprint + 0.8f);
        var envelope = new Bounds(position + Vector3.up * 1.2f, new Vector3(width, 2.2f, width));
        foreach (var bounds in obstacles)
        {
            if (envelope.Intersects(bounds))
                return true;
        }

        float clearance = footprint + 2f;
        foreach (var point in protectedPoints)
        {
            if (HorizontalDistanceSquared(point, position) < clearance * clearance)
                return true;
        }

        return false;
    }

    private static bool IsNearPlacement(Vector3 position, float footprint, bool tree, List<Placement> plan)
    {
        foreach (var item in plan)
        {
            float gap = tree && item.IsTree ? TreeWalkingGap : BoulderWalkingGap;
            float clearance = footprint + item.Footprint + gap;
            if (HorizontalDistanceSquared(position, item.Position) < clearance * clearance)
                return true;
        }

        return false;
    }

    private static float HorizontalDistanceSquared(Vector3 first, Vector3 second)
    {
        float x = first.x - second.x;
        float z = first.z - second.z;
        return x * x + z * z;
    }

    private static GameObject CreateGroup(string name, Transform parent)
    {
        var group = new GameObject(name);
        var targetScene = parent.gameObject.scene;
        if (group.scene != targetScene)
            SceneManager.MoveGameObjectToScene(group, targetScene);

        group.transform.SetParent(parent, false);
        return group;
    }

    private readonly struct Placement
    {
        public Placement(GameObject prefab, Vector3 position, Quaternion rotation, float scale,
            float footprint, bool isTree)
        {
            Prefab = prefab;
            Position = position;
            Rotation = rotation;
            Scale = scale;
            Footprint = footprint;
            IsTree = isTree;
        }

        public GameObject Prefab { get; }
        public Vector3 Position { get; }
        public Quaternion Rotation { get; }
        public float Scale { get; }
        public float Footprint { get; }
        public bool IsTree { get; }
    }
}
