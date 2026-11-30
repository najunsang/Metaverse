using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

internal sealed class IslandZoneDressing
{
    private const string Forest = "Assets/BluBlu Games/Low Poly Forest Mini Pack/Prefabs/";
    private const string Tropical = "Assets/LowPolyTropicalEnvironment_LITE/Prefabs/";
    private const string Dungeon = "Assets/Free Low Poly Dungeon Pack/Prefabs/";
    private const float WaterY = 0f;

    // Boundaries traced from the marked top view, in Main Island terrain coordinates.
    private static readonly Vector2[] BeachEdge = {
        new Vector2(.99f, .588f), new Vector2(.87f, .615f), new Vector2(.79f, .668f),
        new Vector2(.751f, .755f), new Vector2(.746f, .815f), new Vector2(.764f, .921f)
    };
    private static readonly Vector2[] ForestEdge = {
        new Vector2(.853f, .13f), new Vector2(.675f, .333f), new Vector2(.52f, .552f),
        new Vector2(.408f, .735f), new Vector2(.307f, .966f)
    };
    private static readonly Vector2[] HillEdge = {
        new Vector2(.38f, .025f), new Vector2(.38f, .204f), new Vector2(.355f, .337f),
        new Vector2(.296f, .423f), new Vector2(.22f, .523f), new Vector2(.125f, .618f),
        new Vector2(.015f, .625f)
    };

    private static readonly string[] InteriorPalette = {
        "SM_Crate_01", "SM_Book_Pile_Small", "SM_Bone_Pile_Small",
        "SM_Candle_Group_Small_Unlit", "SM_Table", "SM_Pillar_Stone_Full_TrimDouble"
    };

    private readonly Terrain terrain;
    private readonly Vector2[] points;
    private readonly List<Vector3> protectedPoints = new List<Vector3>();
    private readonly List<Bounds> obstacles = new List<Bounds>();
    private readonly Collider[] overlaps = new Collider[32];
    private readonly Dictionary<string, Prop> props = new Dictionary<string, Prop>(StringComparer.Ordinal);
    private readonly System.Random random = new System.Random(36873);

    internal IslandZoneDressing(Terrain terrain, Vector2[] points, Scene scene)
    {
        this.terrain = terrain;
        this.points = points;
        Physics.SyncTransforms();
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var item in root.GetComponentsInChildren<Transform>(true))
            {
                if (item.name == "TreasureSpawnSpots")
                {
                    foreach (Transform grade in item)
                    {
                        foreach (Transform spot in grade)
                            protectedPoints.Add(spot.position);
                    }
                }
                else if (item.name == "SpawnPointA" || item.name == "SpawnPointB"
                    || item.name == "PlateA" || item.name == "PlateB"
                    || item.name == "CoopDoor" || item.name == "FinalChest")
                {
                    protectedPoints.Add(item.position);
                }
                else if (item.name == IslandMapCollisionRepair.BridgeDeckName)
                {
                    PreserveBridgeApproaches(item);
                }
            }
        }
    }

    private void PreserveBridgeApproaches(Transform deck)
    {
        Bounds local;
        if (deck.TryGetComponent<MeshCollider>(out var mesh) && mesh.enabled && mesh.sharedMesh != null)
            local = mesh.sharedMesh.bounds;
        else if (deck.TryGetComponent<BoxCollider>(out var box) && box.enabled)
            local = new Bounds(box.center, box.size);
        else
            return;

        Vector3 alongX = deck.TransformVector(Vector3.right * local.extents.x);
        Vector3 alongZ = deck.TransformVector(Vector3.forward * local.extents.z);
        Vector3 along = alongX.sqrMagnitude > alongZ.sqrMagnitude ? alongX : alongZ;
        Vector3 center = deck.TransformPoint(local.center);
        Vector3 level = Vector3.ProjectOnPlane(along, Vector3.up).normalized;
        for (int i = 0; i < 3; i++)
        {
            protectedPoints.Add(center + along + level * (i * 1.5f));
            protectedPoints.Add(center - along - level * (i * 1.5f));
        }
    }

    internal string DressSurface(Transform parent)
    {
        int beach = FillZone(parent, 0, "A 해변", 8.2f, 3.3f,
            new[] { Tropical + "PalmTree_05", Tropical + "PalmTree_05", Tropical + "Tent_01", Tropical + "Barrel_04" },
            new[] { Tropical + "Plant_01", Tropical + "Plank_01", Tropical + "Barrel_04" });
        int forest = FillZone(parent, 1, "B 숲", 6.2f, 3.05f,
            new[] { Forest + "Fir", Forest + "SM_Tree_Green", Forest + "SM_Tree_Color" },
            new[] { Forest + "SM_Bush_01", Forest + "SM_Grass_01", Forest + "SM_Grass_02",
                Forest + "SM_Flower_01", Forest + "SM_Flower_02" });
        int rocks = FillZone(parent, 2, "C 바위 지대", 6.6f, 3.5f,
            new[] { Forest + "SM_Rock_06", Forest + "SM_Rock_07", Forest + "SM_RockWall_01" },
            new[] { Forest + "SM_Rock_06", Forest + "SM_RockWall_01", Forest + "SM_Grass_02" });
        int hill = FillZone(parent, 3, "D 바위 언덕", 7.0f, 3.4f,
            new[] { Forest + "SM_Rock_06", Forest + "SM_RockWall_01", Forest + "SM_RuneStone_02" },
            new[] { Forest + "SM_Rock_07", Forest + "SM_Bush_01", Forest + "SM_Grass_01" });

        if (beach == 0 || forest == 0 || rocks == 0 || hill == 0)
            throw new InvalidOperationException("지도에서 지상 네 구역의 장식을 모두 배치하지 못했습니다.");

        return $"A {beach}, B {forest}, C {rocks}, D 지상 {hill}";
    }

    internal string RebalanceRockZone(Transform area)
    {
        var small = new List<GameObject>();
        foreach (Transform item in area)
        {
            string source = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(item.gameObject);
            bool grass = source == Forest + "SM_Grass_02.prefab";
            bool flatRock = (source == Forest + "SM_Rock_06.prefab" || source == Forest + "SM_RockWall_01.prefab")
                && item.localScale.y < item.localScale.x * 0.5f;
            if (grass || flatRock)
                small.Add(item.gameObject);
        }

        int added = Scatter(area, 2, 5.25f,
            Load(new[] { Forest + "SM_Rock_06", Forest + "SM_Rock_07", Forest + "SM_RockWall_01" }), feature: true);
        if (added == 0)
            throw new InvalidOperationException("기존 상자와 입구 사이에서 큰 바위를 추가할 자리를 찾지 못했습니다.");

        int removed = 0;
        for (int i = 1; i < small.Count; i += 4)
        {
            UnityEngine.Object.DestroyImmediate(small[i]);
            removed++;
        }

        return $"큰 바위 {added}개 추가, 작은 장식 {removed}개 감소";
    }

    internal int AddBoulderClusters(Transform area)
    {
        const string groupName = "대형 바위 군집";
        const int targetCount = 18;
        var existing = area.Find(groupName);
        if (existing != null)
            return existing.childCount;

        var rocks = Load(new[] { Forest + "SM_Rock_06", Forest + "SM_Rock_07", Forest + "SM_RockWall_01" });
        var size = terrain.terrainData.size;
        var candidates = new List<Vector2>();
        const float step = 2.85f;
        for (float z = step; z < size.z - step; z += step)
        {
            for (float x = step; x < size.x - step; x += step)
            {
                var point = new Vector2(x + Jitter(step), z + Jitter(step));
                if (Zone(point.x / size.x, point.y / size.z) == 2)
                    candidates.Add(point);
            }
        }

        var group = IslandPlayfieldDraft.MakeGroup(groupName, area);
        for (int i = candidates.Count - 1; i >= 0 && group.childCount < targetCount; i--)
        {
            int pick = random.Next(i + 1);
            Vector2 point = candidates[pick];
            candidates[pick] = candidates[i];
            var rock = rocks[random.Next(rocks.Length)];
            Quaternion rotation = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f);
            float width = Mathf.Lerp(6.4f, 9.6f, (float)random.NextDouble());
            if (!TryPlaceBoulder(group, point, rock, rotation, width))
                TryPlaceBoulder(group, point, rock, rotation, Mathf.Lerp(5.2f, 6.4f, (float)random.NextDouble()));
        }

        if (group.childCount == 0)
            throw new InvalidOperationException("입구와 기존 이동 공간을 피해 놓을 대형 바위 자리를 찾지 못했습니다.");

        return group.childCount;
    }

    private bool TryPlaceBoulder(Transform parent, Vector2 point, Prop prop, Quaternion rotation, float width)
    {
        if (!TryGround(point, out var ground, out var normal) || normal.y < 0.74f)
            return false;

        float scale = width / prop.Width;
        float halfX = prop.Bounds.extents.x * scale;
        float halfZ = prop.Bounds.extents.z * scale;
        float radius = new Vector2(halfX, halfZ).magnitude;
        if (IsReserved(ground, radius, 1.5f) || NearEntrance(point, radius + 4.2f)
            || OverlapsScene(ground + Vector3.up * 1.25f,
                new Vector3(halfX + 1.4f, 1.18f, halfZ + 1.4f), rotation))
            return false;

        float low = ground.y;
        float high = ground.y;
        Vector3 size = terrain.terrainData.size;
        for (int i = 0; i < 4; i++)
        {
            Vector3 corner = rotation * new Vector3(i % 2 == 0 ? -halfX : halfX, 0f, i < 2 ? -halfZ : halfZ);
            Vector2 local = point + new Vector2(corner.x, corner.z);
            if (Zone(local.x / size.x, local.y / size.z) != 2 || !TryGround(local, out var cornerGround, out _))
                return false;

            low = Mathf.Min(low, cornerGround.y);
            high = Mathf.Max(high, cornerGround.y);
        }

        if (high - low > 2.2f)
            return false;

        ground.y = low;
        Place(prop, parent, ground, Vector3.up, width, 1f, 0.10f, solid: true, orientation: rotation);
        Physics.SyncTransforms();
        return true;
    }

    private int FillZone(Transform parent, int zone, string name, float featureStep, float coverStep,
        string[] featurePaths, string[] coverPaths)
    {
        var area = IslandPlayfieldDraft.MakeGroup(name, parent);
        int features = Scatter(area, zone, featureStep, Load(featurePaths), feature: true);
        int cover = Scatter(area, zone, coverStep, Load(coverPaths), feature: false);
        return features + cover;
    }

    private int Scatter(Transform parent, int zone, float step, Prop[] palette, bool feature)
    {
        var data = terrain.terrainData;
        var size = data.size;
        int count = 0;
        for (float z = step * 0.5f; z < size.z; z += step)
        {
            for (float x = step * 0.5f; x < size.x; x += step)
            {
                var local = new Vector2(x + Jitter(step), z + Jitter(step));
                if (Zone(local.x / size.x, local.y / size.z) != zone
                    || !TryGround(local, out var world, out var normal))
                    continue;

                var prop = palette[random.Next(palette.Length)];
                bool bedrock = !feature && prop.IsRock;
                float width = GetWidth(prop, feature, zone);
                float radius = feature ? (prop.IsTree ? 0.85f : width * 0.51f) : width * 0.32f;
                float footprint = feature ? radius + 0.95f : radius * 0.62f;
                if (feature && normal.y < (prop.IsRock ? 0.7f : 0.84f)
                    || feature && zone == 2 && TouchesForest(local, radius, size)
                    || NearEntrance(local, feature ? radius + 5f : 3.3f)
                    || IsReserved(world, footprint, feature ? 1.7f : 0.75f)
                    || IsOccupied(world, footprint, feature ? 2f : 0.6f))
                    continue;

                float yScale = bedrock ? 0.28f : 1f;
                Vector3 up = feature && !prop.IsRock ? Vector3.up : normal;
                Place(prop, parent, world, up, width, yScale,
                    bedrock ? 0.22f : prop.IsRock ? 0.15f : 0.025f, feature);
                if (feature)
                {
                    obstacles.Add(new Bounds(world + Vector3.up,
                        new Vector3(radius * 2f, 2f, radius * 2f)));
                }

                count++;
            }
        }

        return count;
    }

    private float GetWidth(Prop prop, bool feature, int zone)
    {
        float t = (float)random.NextDouble();
        if (prop.IsRock)
            return feature ? Mathf.Lerp(zone == 2 ? 4.8f : 3.9f, zone == 2 ? 8.3f : 7.3f, t)
                : Mathf.Lerp(2f, 3.6f, t);
        if (prop.IsTree)
            return Mathf.Lerp(3.6f, 6.2f, t);

        if (feature)
            return Mathf.Lerp(1.5f, zone == 0 ? 3.5f : 2f, t);

        return Mathf.Lerp(0.9f, 1.85f, t);
    }

    internal bool PlaceEntranceMarker(Transform parent, Vector3 hint)
    {
        Vector3 relative = hint - terrain.transform.position;
        if (!TryGround(new Vector2(relative.x, relative.z), out var world, out _)
            || IsOccupied(world, 0.55f, 1.5f) || IsReserved(world, 0.55f, 1.3f))
            return false;

        var stone = Load(new[] { Forest + "SM_RuneStone_02", Forest + "SM_RuneStone_03" });
        var prop = stone[random.Next(stone.Length)];
        Place(prop, parent, world, Vector3.up, 1.15f, 1f, 0.05f, solid: true);
        obstacles.Add(new Bounds(world + Vector3.up * 0.6f, new Vector3(1.15f, 1.2f, 1.15f)));
        return true;
    }

    internal bool PlaceInterior(Transform parent, Vector3 point, int variant, float width)
    {
        if (IsReserved(point, width * 0.5f, 0.9f)
            || IsOccupied(point, width * 0.35f, 0.42f))
            return false;

        var prop = GetProp(Dungeon + InteriorPalette[variant % InteriorPalette.Length]);
        if (prop == null)
            return false;

        Place(prop, parent, point, Vector3.up, width, 1f, 0f, solid: false);
        return true;
    }

    private void Place(Prop prop, Transform parent, Vector3 ground, Vector3 up,
        float width, float heightScale, float sink, bool solid, Quaternion? orientation = null)
    {
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prop.Prefab, parent);
        float scale = width / prop.Width;
        var scaled = new Vector3(scale, scale * heightScale, scale);
        Quaternion rotation = orientation ?? (Quaternion.FromToRotation(Vector3.up, up)
            * Quaternion.AngleAxis((float)random.NextDouble() * 360f, Vector3.up));
        Vector3 anchor = new Vector3(prop.Bounds.center.x, prop.Bounds.min.y, prop.Bounds.center.z);
        instance.transform.localScale = scaled;
        instance.transform.SetPositionAndRotation(ground - rotation * Vector3.Scale(anchor, scaled)
            - Vector3.up * sink, rotation);
        PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);

        foreach (var collider in instance.GetComponentsInChildren<Collider>(true))
        {
            bool enabled = solid && !collider.isTrigger && collider.enabled;
            if (collider.enabled != enabled)
            {
                collider.enabled = enabled;
                PrefabUtility.RecordPrefabInstancePropertyModifications(collider);
            }
        }

        foreach (var light in instance.GetComponentsInChildren<Light>(true))
        {
            light.enabled = false;
            PrefabUtility.RecordPrefabInstancePropertyModifications(light);
        }

    }

    private bool IsOccupied(Vector3 point, float radius, float height)
    {
        var volume = new Bounds(point + Vector3.up * (height * 0.5f + 0.1f),
            new Vector3(radius * 2f, height, radius * 2f));
        foreach (var obstacle in obstacles)
        {
            if (obstacle.Intersects(volume))
                return true;
        }

        return OverlapsScene(volume.center, volume.extents, Quaternion.identity);
    }

    private bool OverlapsScene(Vector3 center, Vector3 extents, Quaternion rotation)
    {
        Collider[] hits = overlaps;
        int count = Physics.OverlapBoxNonAlloc(center, extents, hits,
            rotation, Physics.AllLayers, QueryTriggerInteraction.Ignore);
        if (count == hits.Length)
        {
            hits = Physics.OverlapBox(center, extents, rotation,
                Physics.AllLayers, QueryTriggerInteraction.Ignore);
            count = hits.Length;
        }

        for (int i = 0; i < count; i++)
        {
            var hit = hits[i];
            if (hit != null && !(hit is TerrainCollider) && hit.name != "지하 연속 바닥")
                return true;
        }

        return false;
    }

    private bool IsReserved(Vector3 point, float radius, float clearance)
    {
        float distance = radius + clearance;
        foreach (var other in protectedPoints)
        {
            Vector3 delta = other - point;
            if (Mathf.Abs(delta.y) < 2.5f && delta.x * delta.x + delta.z * delta.z < distance * distance)
                return true;
        }

        return false;
    }

    private bool TryGround(Vector2 local, out Vector3 world, out Vector3 normal)
    {
        var data = terrain.terrainData;
        float u = local.x / data.size.x;
        float v = local.y / data.size.z;
        normal = Vector3.up;
        world = default;
        if (u <= 0f || u >= 1f || v <= 0f || v >= 1f)
            return false;

        world = terrain.transform.position + new Vector3(local.x, data.GetInterpolatedHeight(u, v), local.y);
        if (world.y < WaterY + 0.22f)
            return false;

        int resolution = data.holesResolution;
        if (data.IsHole(Mathf.FloorToInt(u * resolution), Mathf.FloorToInt(v * resolution)))
            return false;

        normal = data.GetInterpolatedNormal(u, v);
        return true;
    }

    private bool NearEntrance(Vector2 point, float clearance)
    {
        for (int i = 4; i < points.Length; i++)
        {
            if ((point - points[i]).sqrMagnitude < clearance * clearance)
                return true;
        }

        return false;
    }

    private static int Zone(float x, float z)
    {
        if (z >= BeachEdge[0].y && x >= BoundaryX(BeachEdge, z))
            return 0;
        if (x >= BoundaryX(ForestEdge, z))
            return 1;
        return z <= HillEdge[HillEdge.Length - 1].y && x < BoundaryX(HillEdge, z) ? 3 : 2;
    }

    private static bool TouchesForest(Vector2 point, float radius, Vector3 terrainSize)
    {
        float east = (point.x + radius) / terrainSize.x;
        float north = (point.y + radius) / terrainSize.z;
        return Zone(east, north) == 1;
    }

    private static float BoundaryX(Vector2[] line, float z)
    {
        if (z <= line[0].y)
            return line[0].x;

        for (int i = 1; i < line.Length; i++)
        {
            if (z <= line[i].y)
                return Mathf.Lerp(line[i - 1].x, line[i].x, Mathf.InverseLerp(line[i - 1].y, line[i].y, z));
        }

        return line[line.Length - 1].x;
    }

    private float Jitter(float step) => ((float)random.NextDouble() - 0.5f) * step * 0.68f;

    private Prop[] Load(string[] paths)
    {
        var result = new List<Prop>();
        foreach (string path in paths)
        {
            var prop = GetProp(path);
            if (prop != null)
                result.Add(prop);
        }

        if (result.Count == 0)
            throw new InvalidOperationException($"메시가 있는 기존 장식 프리팹을 찾을 수 없습니다. {paths[0]}");

        return result.ToArray();
    }

    private Prop GetProp(string path)
    {
        if (props.TryGetValue(path, out var cached))
            return cached;

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path + ".prefab");
        Prop prop = null;
        if (prefab != null && prefab.GetComponentsInChildren<MonoBehaviour>(true).Length == 0
            && TryGetBounds(prefab, out var bounds))
        {
            prop = new Prop(prefab, bounds);
        }

        props.Add(path, prop);
        return prop;
    }

    private static bool TryGetBounds(GameObject prefab, out Bounds bounds)
    {
        bounds = default;
        bool found = false;
        foreach (var filter in prefab.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.sharedMesh == null || !filter.TryGetComponent<MeshRenderer>(out _))
                continue;

            var meshBounds = filter.sharedMesh.bounds;
            var matrix = prefab.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            for (int corner = 0; corner < 8; corner++)
            {
                var point = new Vector3((corner & 1) != 0 ? meshBounds.max.x : meshBounds.min.x,
                    (corner & 2) != 0 ? meshBounds.max.y : meshBounds.min.y,
                    (corner & 4) != 0 ? meshBounds.max.z : meshBounds.min.z);
                Vector3 local = matrix.MultiplyPoint3x4(point);
                if (found)
                    bounds.Encapsulate(local);
                else
                {
                    bounds = new Bounds(local, Vector3.zero);
                    found = true;
                }
            }
        }

        return found && Mathf.Max(bounds.size.x, bounds.size.z) > 0.01f;
    }

    private sealed class Prop
    {
        internal Prop(GameObject prefab, Bounds bounds)
        {
            Prefab = prefab;
            Bounds = bounds;
            Width = Mathf.Max(bounds.size.x, bounds.size.z);
            IsRock = prefab.name.IndexOf("Rock", StringComparison.OrdinalIgnoreCase) >= 0;
            IsTree = prefab.name.IndexOf("Tree", StringComparison.OrdinalIgnoreCase) >= 0
                || prefab.name == "Fir";
        }

        internal GameObject Prefab { get; }
        internal Bounds Bounds { get; }
        internal float Width { get; }
        internal bool IsRock { get; }
        internal bool IsTree { get; }
    }
}
