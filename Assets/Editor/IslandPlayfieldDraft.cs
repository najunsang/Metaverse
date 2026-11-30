using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

internal static class IslandPlayfieldDraft
{
    private const string ScenePath = "Assets/Scenes/Treasure Island.unity";
    private const string PlayfieldName = "Island Playfield Draft";
    private const string Willowwood = "Assets/BluBlu Games/Low Poly Forest Mini Pack/Prefabs/";
    private const string Dungeon = "Assets/Free Low Poly Dungeon Pack/Prefabs/";
    private const float WaterY = 0f;

    // The sketch shows the island within the tile, with the spawn island at +X/+Z.
    private static readonly Vector2[] Sketch = {
        new Vector2(.865f, .745f), new Vector2(.624f, .691f),
        new Vector2(.387f, .554f), new Vector2(.164f, .302f),
        new Vector2(.123f, .614f), new Vector2(.220f, .523f),
        new Vector2(.296f, .423f), new Vector2(.355f, .336f),
        new Vector2(.376f, .210f), new Vector2(.383f, .094f)
    };

    public static void ApplySavedScene()
    {
        if (!Application.isBatchMode)
            throw new InvalidOperationException("저장된 씬 적용은 Unity 배치 모드에서 실행하세요.");

        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var main = Find(scene, "Main Island").GetComponent<Terrain>();
        var spawn = Find(scene, "Spawn Island").GetComponent<Terrain>();
        Vector2[] points = ReadSketchPoints(main);
        Apply(scene, main, spawn, points);
        if (!EditorSceneManager.SaveScene(scene))
            throw new InvalidOperationException("Treasure Island 씬을 저장하지 못했습니다.");

        Debug.Log("TREASURE ISLAND PLAYFIELD SAVED");
    }

    public static void RefineSavedScene()
    {
        if (!Application.isBatchMode)
            throw new InvalidOperationException("저장된 씬 적용은 Unity 배치 모드에서 실행하세요.");

        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var main = Find(scene, "Main Island").GetComponent<Terrain>();
        var spawn = Find(scene, "Spawn Island").GetComponent<Terrain>();
        var root = Find(scene, PlayfieldName);
        var oldUnderground = root.Find("지하");
        var oldScenery = main.transform.Find("Island Draft Scenery");
        var bridge = root.Find("스폰 섬 연결 다리");
        var bridgeDeck = bridge != null ? bridge.Find(IslandMapCollisionRepair.BridgeDeckName) : null;
        if (bridgeDeck == null)
            bridgeDeck = root.Find(IslandMapCollisionRepair.BridgeDeckName);
        if (oldUnderground == null || oldScenery == null || bridge == null || bridgeDeck == null)
            throw new InvalidOperationException("기존에 생성된 지하, 나무·바위 또는 다리를 찾지 못했습니다.");

        var photon = Find(scene, "PhotonSession");
        var coop = new SerializedObject(photon.GetComponent("Coop"));
        var door = coop.FindProperty("lockedDoor").objectReferenceValue as GameObject;
        if (door == null || door.transform.parent == null || door.transform.parent.parent != root)
            throw new InvalidOperationException("기존 협동문 연결을 찾을 수 없습니다.");

        var treasure = new SerializedObject(photon.GetComponent("TreasureCollection"));
        var commonRoot = (Transform)treasure.FindProperty("commonSpawnSpots").objectReferenceValue;
        var rareRoot = (Transform)treasure.FindProperty("rareSpawnSpots").objectReferenceValue;
        var stone = RequireAsset<Material>("Assets/Marerials/IslandBlockout/Rock.mat");
        var crate = RequireAsset<GameObject>(Dungeon + "SM_Crate_01.prefab");
        Vector2[] points = ReadSketchPoints(main);
        var underground = new IslandDraftUnderground(main, points, WaterY);

        var common = new List<Vector3>();
        var rare = new List<Vector3>();
        Vector3 hint = ToWorld(main, points[0]);
        Vector3 spawnCenter = spawn.transform.position + new Vector3(spawn.terrainData.size.x, 0f,
            spawn.terrainData.size.z) * 0.5f;
        Vector3 direction = Vector3.ProjectOnPlane(hint - spawnCenter, Vector3.up).normalized;
        AddSurfaceSpots(main, points, FindShore(main, hint, -direction), direction, common, rare);

        oldUnderground.gameObject.SetActive(false);
        oldScenery.gameObject.SetActive(false);
        var replacement = MakeGroup("지하", root);
        Mesh floorMesh = underground.Build(replacement, stone, crate, common, rare);
        PositionCandidates(commonRoot, common, "MapCommon");
        PositionCandidates(rareRoot, rare, "MapRare");
        AlignCoopGate(door.transform.parent, door.transform, underground, Find(scene, "FinalChest"));

        UnityEngine.Object.DestroyImmediate(oldUnderground.gameObject);
        UnityEngine.Object.DestroyImmediate(oldScenery.gameObject);
        IslandDraftScenery.Place(main, points, new Vector4(18f, 34f, 28f, 34f), WaterY, 4f);
        IslandMapCollisionRepair.AlignBridgeDeck(bridge, bridgeDeck);
        Find(scene, "Main Camera").GetComponent<Camera>().nearClipPlane = 0.12f;

        var terrainCopy = CopyTerrain(main.terrainData);
        underground.CutEntrances(main, terrainCopy);
        AttachEntranceTerrain(main, terrainCopy);
        SaveFloorMesh(floorMesh);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
            throw new InvalidOperationException("보완한 Treasure Island 씬을 저장하지 못했습니다.");

        Debug.Log($"TREASURE ISLAND REFINEMENT SAVED: cellar floor Y={underground.GateThreshold.y:F1}, "
            + $"{commonRoot.childCount} common spots, {rareRoot.childCount} rare spots.");
    }

    public static void PopulateSavedScene()
    {
        if (!Application.isBatchMode)
            throw new InvalidOperationException("저장된 씬 적용은 Unity 배치 모드에서 실행하세요.");

        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var main = Find(scene, "Main Island").GetComponent<Terrain>();
        var root = Find(scene, PlayfieldName);
        if (root.Find("지하") == null || root.Find("구역 장식") != null)
            throw new InvalidOperationException("기존 지하와 구역 장식 상태를 확인하세요.");

        Vector2[] points = ReadSketchPoints(main);
        var underground = new IslandDraftUnderground(main, points, WaterY);
        var dressing = new IslandZoneDressing(main, points, scene);
        var decoration = MakeGroup("구역 장식", root);
        string interior = underground.DressExisting(decoration, dressing);
        string surface = dressing.DressSurface(decoration);

        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
            throw new InvalidOperationException("구역을 채운 Treasure Island 씬을 저장하지 못했습니다.");

        Debug.Log($"TREASURE ISLAND ZONES SAVED: {surface}, {interior}");
    }

    public static void RepairSavedSceneRendering()
    {
        if (!Application.isBatchMode)
            throw new InvalidOperationException("저장된 씬 적용은 Unity 배치 모드에서 실행하세요.");

        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var main = Find(scene, "Main Island").GetComponent<Terrain>();
        var root = Find(scene, PlayfieldName);
        var points = ReadSketchPoints(main);
        string result = IslandMapRenderingRepair.Apply(scene, main, root, points);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
            throw new InvalidOperationException("렌더링을 보완한 Treasure Island 씬을 저장하지 못했습니다.");

        Debug.Log($"TREASURE ISLAND RENDER REPAIR SAVED: {result}");
    }

    public static void ExpandSavedRockField()
    {
        if (!Application.isBatchMode)
            throw new InvalidOperationException("저장된 씬 적용은 Unity 배치 모드에서 실행하세요.");

        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var main = Find(scene, "Main Island").GetComponent<Terrain>();
        var root = Find(scene, PlayfieldName);
        var area = root.Find("구역 장식/C 바위 지대");
        if (area == null)
            throw new InvalidOperationException("씬에서 C 바위 지대를 찾지 못했습니다.");

        int count = new IslandZoneDressing(main, ReadSketchPoints(main), scene).AddBoulderClusters(area);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
            throw new InvalidOperationException("대형 바위를 추가한 Treasure Island 씬을 저장하지 못했습니다.");

        Debug.Log($"TREASURE ISLAND LARGE BOULDERS SAVED: {count}");
    }

    public static void AdjustSavedMapColliders()
    {
        if (!Application.isBatchMode)
            throw new InvalidOperationException("저장된 씬 적용은 Unity 배치 모드에서 실행하세요.");

        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = Find(scene, PlayfieldName);
        var bridge = root.Find("스폰 섬 연결 다리");
        if (bridge == null)
            throw new InvalidOperationException("현재 씬의 스폰 섬 연결 다리를 찾을 수 없습니다.");

        var deck = bridge.Find(IslandMapCollisionRepair.BridgeDeckName)
            ?? root.Find(IslandMapCollisionRepair.BridgeDeckName);
        if (deck == null)
            deck = MakeGroup(IslandMapCollisionRepair.BridgeDeckName, bridge);

        string bridgeResult = IslandMapCollisionRepair.AlignBridgeDeck(bridge, deck);
        string propResult = IslandMapCollisionRepair.RepairLargeProps(scene);
        string flowerResult = IslandMapCollisionRepair.CheckFlowerMaterials(scene);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
            throw new InvalidOperationException("Collider를 수정한 씬을 저장하지 못했습니다.");

        Debug.Log($"TREASURE ISLAND COLLIDERS SAVED: {bridgeResult}, 기물 {propResult}, {flowerResult}");
    }

    private static Vector2[] ReadSketchPoints(Terrain main)
    {
        var data = main.terrainData;
        var points = new Vector2[Sketch.Length];
        for (int i = 0; i < Sketch.Length; i++)
        {
            Vector2 uv = Sketch[i];
            for (int step = 0; step <= 8; step++)
            {
                uv = Vector2.Lerp(Sketch[i], Vector2.one * 0.5f, step * 0.04f);
                if (main.transform.position.y + data.GetInterpolatedHeight(uv.x, uv.y) > WaterY + 0.12f)
                    break;
            }

            points[i] = Vector2.Scale(uv, new Vector2(data.size.x, data.size.z));
        }

        return points;
    }

    private static void Apply(Scene scene, Terrain main, Terrain spawn, Vector2[] points)
    {
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.name == PlayfieldName)
                throw new InvalidOperationException("씬에 기존 맵 초안 그룹이 있습니다.");
        }

        var photon = Find(scene, "PhotonSession");
        var coop = new SerializedObject(photon.GetComponent("Coop"));
        if (coop.FindProperty("lockedDoor").objectReferenceValue != null)
            throw new InvalidOperationException("기존 협동문 연결을 확인한 뒤 맵 초안을 생성하세요.");

        var treasure = new SerializedObject(photon.GetComponent("TreasureCollection"));
        var commonRoot = (Transform)treasure.FindProperty("commonSpawnSpots").objectReferenceValue;
        var rareRoot = (Transform)treasure.FindProperty("rareSpawnSpots").objectReferenceValue;
        var network = new SerializedObject(photon.GetComponent("Network"));
        var spawnA = (Transform)network.FindProperty("spawnPointA").objectReferenceValue;
        var spawnB = (Transform)network.FindProperty("spawnPointB").objectReferenceValue;
        var finalChest = Find(scene, "FinalChest");
        var water = Find(scene, "Plane");
        if (commonRoot == null || rareRoot == null || spawnA == null || spawnB == null
            || !water.TryGetComponent<MeshFilter>(out var waterFilter)
            || !water.TryGetComponent<MeshCollider>(out var waterCollider))
            throw new InvalidOperationException("기존 스폰·상자 후보·바다 연결을 찾을 수 없습니다.");

        var bridgeAsset = RequireAsset<GameObject>(Willowwood + "SM_Bridge.prefab");
        var crateAsset = RequireAsset<GameObject>(Dungeon + "SM_Crate_01.prefab");
        var gateAsset = RequireAsset<GameObject>("Assets/Prefabs/CoopGatePuzzle.prefab");
        var stone = RequireAsset<Material>("Assets/Marerials/IslandBlockout/Rock.mat");
        var underground = new IslandDraftUnderground(main, points, WaterY);

        Vector3 landingHint = ToWorld(main, points[0]);
        Vector3 spawnCenter = spawn.transform.position + new Vector3(spawn.terrainData.size.x, 0f,
            spawn.terrainData.size.z) * 0.5f;
        Vector3 direction = Vector3.ProjectOnPlane(landingHint - spawnCenter, Vector3.up).normalized;
        Vector3 start = FindShore(spawn, spawnCenter, direction);
        Vector3 end = FindShore(main, landingHint, -direction);
        if (Vector3.Dot(end - start, direction) <= 0.5f)
            throw new InvalidOperationException("두 섬 사이의 다리 연결 지점을 찾을 수 없습니다.");

        var rootTransform = new GameObject(PlayfieldName).transform;
        BuildBridge(rootTransform, bridgeAsset, start, end);
        PositionPlayerSpawns(spawn, spawnCenter, direction, spawnA, spawnB);

        var common = new List<Vector3>();
        var rare = new List<Vector3>();
        AddSurfaceSpots(main, points, end, direction, common, rare);
        Mesh floorMesh = underground.Build(MakeGroup("지하", rootTransform), stone, crateAsset, common, rare);
        ConnectCoopGate(rootTransform, gateAsset, underground, coop, finalChest);
        PositionCandidates(commonRoot, common, "MapCommon");
        PositionCandidates(rareRoot, rare, "MapRare");

        if (main.transform.Find("Island Draft Scenery") == null)
            IslandDraftScenery.Place(main, points, new Vector4(18f, 34f, 28f, 34f), WaterY, 4f);

        var entranceTerrain = CopyTerrain(main.terrainData);
        underground.CutEntrances(main, entranceTerrain);
        AttachEntranceTerrain(main, entranceTerrain);
        SaveFloorMesh(floorMesh);

        var waterMesh = MakeWaterMesh(waterFilter, main, spawn);
        AssetDatabase.CreateAsset(waterMesh,
            AssetDatabase.GenerateUniqueAssetPath("Assets/Island Water Surface.asset"));
        waterFilter.sharedMesh = waterMesh;
        waterCollider.sharedMesh = waterMesh;
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"TREASURE ISLAND DRAFT: six passages, {commonRoot.childCount} common spots, "
            + $"{rareRoot.childCount} rare spots. Bridge {Vector3.Distance(start, end):F1} units.");
    }

    private static TerrainData CopyTerrain(TerrainData source)
    {
        string destination = AssetDatabase.GenerateUniqueAssetPath("Assets/Main Island Playfield.asset");
        if (!AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(source), destination))
            throw new InvalidOperationException("입구를 위한 TerrainData 복제본을 만들지 못했습니다.");

        return RequireAsset<TerrainData>(destination);
    }

    private static void AttachEntranceTerrain(Terrain main, TerrainData entranceTerrain)
    {
        main.terrainData = entranceTerrain;
        main.GetComponent<TerrainCollider>().terrainData = entranceTerrain;
        main.Flush();
        EditorUtility.SetDirty(entranceTerrain);
        AssetDatabase.SaveAssetIfDirty(entranceTerrain);
    }

    private static void SaveFloorMesh(Mesh floorMesh)
    {
        string path = AssetDatabase.GenerateUniqueAssetPath("Assets/Island Underground Walkway.asset");
        AssetDatabase.CreateAsset(floorMesh, path);
    }

    private static Vector3 FindShore(Terrain terrain, Vector3 land, Vector3 towardWater)
    {
        if (!IsDry(terrain, land, 0.12f))
        {
            var center = terrain.transform.position + terrain.terrainData.size * 0.5f;
            for (int i = 1; i <= 20 && !IsDry(terrain, land, 0.12f); i++)
                land = Vector3.MoveTowards(land, center, 1f);
        }

        if (!IsDry(terrain, land, 0.12f))
            throw new InvalidOperationException($"마른 해변을 찾을 수 없습니다. {terrain.name}");

        Vector3 edge = land;
        for (int i = 0; i < 160; i++)
        {
            Vector3 next = edge + towardWater * 0.35f;
            if (!IsDry(terrain, next, 0.12f))
                break;

            edge = next;
        }

        return OnSurface(terrain, edge, 0.04f);
    }

    private static void PositionPlayerSpawns(Terrain spawn, Vector3 center, Vector3 forward,
        Transform spawnA, Transform spawnB)
    {
        var right = Vector3.Cross(Vector3.up, forward);
        var rotation = Quaternion.LookRotation(forward);
        spawnA.SetPositionAndRotation(OnSurface(spawn, center - right * 1.25f, 0.08f), rotation);
        spawnB.SetPositionAndRotation(OnSurface(spawn, center + right * 1.25f, 0.08f), rotation);
    }

    private static void BuildBridge(Transform parent, GameObject asset, Vector3 start, Vector3 end)
    {
        var bridge = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
        bridge.name = "스폰 섬 연결 다리";
        Bounds bounds = bridge.GetComponent<MeshFilter>().sharedMesh.bounds;
        bool alongX = bounds.size.x >= bounds.size.z;
        Vector3 span = end - start;
        float length = span.magnitude + 0.95f;
        Quaternion orientation = Quaternion.LookRotation(span.normalized, Vector3.up);
        Quaternion meshRotation = orientation * Quaternion.Euler(0f, alongX ? -90f : 0f, 0f);
        Vector3 scale = alongX
            ? new Vector3(length / bounds.size.x, 1f, 3.5f / bounds.size.z)
            : new Vector3(3.5f / bounds.size.x, 1f, length / bounds.size.z);
        Vector3 mid = (start + end) * 0.5f;
        bridge.transform.localScale = scale;
        bridge.transform.SetPositionAndRotation(mid - meshRotation * Vector3.Scale(
            new Vector3(bounds.center.x, bounds.center.y, bounds.center.z), scale), meshRotation);
        PrefabUtility.RecordPrefabInstancePropertyModifications(bridge.transform);

        var deck = MakeGroup(IslandMapCollisionRepair.BridgeDeckName, bridge.transform);
        IslandMapCollisionRepair.AlignBridgeDeck(bridge.transform, deck);
    }

    private static void ConnectCoopGate(Transform parent, GameObject prefab,
        IslandDraftUnderground underground, SerializedObject coop, Transform finalChest)
    {
        var gate = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        var door = gate.transform.Find("CoopDoor");
        AlignCoopGate(gate.transform, door, underground, finalChest);
        coop.FindProperty("plateA").objectReferenceValue = gate.transform.Find("PlateA").GetComponent<BoxCollider>();
        coop.FindProperty("plateB").objectReferenceValue = gate.transform.Find("PlateB").GetComponent<BoxCollider>();
        coop.FindProperty("lockedDoor").objectReferenceValue = door.gameObject;
        coop.FindProperty("plateAIndicator").objectReferenceValue = gate.transform.Find("PlateAIndicator").gameObject;
        coop.FindProperty("plateBIndicator").objectReferenceValue = gate.transform.Find("PlateBIndicator").gameObject;
        coop.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void AlignCoopGate(Transform gate, Transform door, IslandDraftUnderground underground,
        Transform finalChest)
    {
        Vector3 doorOffset = door.localPosition;
        doorOffset.y = 0f;
        gate.SetPositionAndRotation(underground.GateThreshold - underground.Rotation * doorOffset,
            underground.Rotation);
        PrefabUtility.RecordPrefabInstancePropertyModifications(gate);
        finalChest.SetPositionAndRotation(underground.FinalLocation + Vector3.up * 0.06f,
            underground.Rotation);
        if (PrefabUtility.IsPartOfPrefabInstance(finalChest))
            PrefabUtility.RecordPrefabInstancePropertyModifications(finalChest);
    }

    private static void AddSurfaceSpots(Terrain main, Vector2[] points, Vector3 landing, Vector3 forward,
        List<Vector3> common, List<Vector3> rare)
    {
        var right = Vector3.Cross(Vector3.up, forward);
        AddOnSurface(main, landing + forward * 4.5f - right * 1.6f, common);
        AddOnSurface(main, landing + forward * 5.5f + right * 1.6f, rare);

        for (int region = 1; region <= 2; region++)
        {
            var center = ToWorld(main, points[region]);
            AddOnSurface(main, center + right * 3.2f, rare);
            for (int i = 0; i < 6; i++)
            {
                float angle = (i + region * 0.33f) * Mathf.PI / 3f;
                float radius = i % 2 == 0 ? 9f : 15f;
                var offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                AddOnSurface(main, center + offset, common);
            }
        }
    }

    private static void AddOnSurface(Terrain terrain, Vector3 point, List<Vector3> spots)
    {
        if (IsDry(terrain, point, 0.38f))
            spots.Add(OnSurface(terrain, point, 0.06f));
    }

    private static void PositionCandidates(Transform root, List<Vector3> positions, string prefix)
    {
        if (positions.Count < root.childCount)
            throw new InvalidOperationException($"기존 {prefix} 후보를 배치할 위치가 부족합니다.");

        for (int i = 0; i < positions.Count; i++)
        {
            Transform point;
            if (i < root.childCount)
            {
                point = root.GetChild(i);
            }
            else
            {
                point = MakeGroup($"{prefix}_{i + 1:00}", root);
            }

            point.position = positions[i];
        }
    }

    private static Mesh MakeWaterMesh(MeshFilter filter, Terrain main, Terrain spawn)
    {
        const int tiles = 180;
        const int stride = tiles + 1;
        Bounds extents = filter.sharedMesh.bounds;
        var vertices = new Vector3[stride * stride];
        var uv = new Vector2[vertices.Length];
        var dry = new bool[vertices.Length];
        for (int z = 0; z <= tiles; z++)
        {
            for (int x = 0; x <= tiles; x++)
            {
                int index = z * stride + x;
                uv[index] = new Vector2(x / (float)tiles, z / (float)tiles);
                vertices[index] = new Vector3(Mathf.Lerp(extents.min.x, extents.max.x, uv[index].x), 0f,
                    Mathf.Lerp(extents.min.z, extents.max.z, uv[index].y));
                Vector3 world = filter.transform.TransformPoint(vertices[index]);
                dry[index] = IsDry(main, world, 0.08f) || IsDry(spawn, world, 0.08f);
            }
        }

        var triangles = new List<int>(tiles * tiles * 6);
        for (int z = 0; z < tiles; z++)
        {
            for (int x = 0; x < tiles; x++)
            {
                int nearLeft = z * stride + x;
                int nearRight = nearLeft + 1;
                int farLeft = nearLeft + stride;
                int farRight = farLeft + 1;
                if (dry[nearLeft] && dry[nearRight] && dry[farLeft] && dry[farRight])
                    continue;

                triangles.Add(nearLeft);
                triangles.Add(farLeft);
                triangles.Add(farRight);
                triangles.Add(nearLeft);
                triangles.Add(farRight);
                triangles.Add(nearRight);
            }
        }

        var mesh = new Mesh { name = "섬 아래를 비운 바다", indexFormat = IndexFormat.UInt32 };
        mesh.vertices = vertices;
        mesh.uv = uv;
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static bool IsDry(Terrain terrain, Vector3 position, float aboveWater)
    {
        var local = position - terrain.transform.position;
        var data = terrain.terrainData;
        if (local.x < 0f || local.x > data.size.x || local.z < 0f || local.z > data.size.z)
            return false;

        return IslandDraftUnderground.Surface(terrain, position) > WaterY + aboveWater;
    }

    private static Vector3 ToWorld(Terrain terrain, Vector2 position) =>
        terrain.transform.position + new Vector3(position.x, 0f, position.y);

    private static Vector3 OnSurface(Terrain terrain, Vector3 point, float offset)
    {
        point.y = IslandDraftUnderground.Surface(terrain, point) + offset;
        return point;
    }

    internal static Transform MakeGroup(string name, Transform parent)
    {
        var group = new GameObject(name).transform;
        group.SetParent(parent, false);
        return group;
    }

    private static Transform Find(Scene scene, string name)
    {
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var item in root.GetComponentsInChildren<Transform>(true))
            {
                if (item.name == name)
                    return item;
            }
        }

        throw new InvalidOperationException($"씬 개체를 찾을 수 없습니다. {name}");
    }

    private static T RequireAsset<T>(string path) where T : UnityEngine.Object
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset == null)
            throw new InvalidOperationException($"에셋을 찾을 수 없습니다. {path}");

        return asset;
    }
}
