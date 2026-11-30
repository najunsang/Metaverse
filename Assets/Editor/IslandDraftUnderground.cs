using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

internal sealed class IslandDraftUnderground
{
    private const float PassageHeight = 4.1f;
    private const float WallThickness = 0.3f;
    private const float EntranceApproachLength = 2.25f;

    private readonly Vector3 origin;
    private readonly Vector3 forward;
    private readonly Vector3 right;
    private readonly Lane[] lanes;
    private readonly float passageWidth;
    private readonly float hallFront;
    private readonly float hallBack;
    private readonly float hallLeft;
    private readonly float hallRight;
    private readonly float floorY;

    internal Quaternion Rotation => Quaternion.LookRotation(forward, Vector3.up);
    internal Vector3 GateThreshold => At((hallLeft + hallRight) * 0.5f, hallBack, floorY);
    internal Vector3 FinalLocation => GateThreshold + forward * 1.75f;

    internal IslandDraftUnderground(Terrain terrain, Vector2[] points, float waterY)
    {
        var starts = new Vector3[6];
        for (int i = 0; i < starts.Length; i++)
        {
            starts[i] = terrain.transform.position + new Vector3(points[i + 4].x, 0f, points[i + 4].y);
            starts[i].y = Surface(terrain, starts[i]);
            origin += new Vector3(starts[i].x, 0f, starts[i].z) / starts.Length;
        }

        Vector3 boundary = Vector3.ProjectOnPlane(starts[5] - starts[0], Vector3.up);
        if (boundary.sqrMagnitude < 1f)
            throw new InvalidOperationException("동굴 입구 1과 6을 경계의 양 끝에 배치하세요.");

        var hill = terrain.transform.position + new Vector3(points[3].x, 0f, points[3].y);
        forward = Vector3.Cross(boundary.normalized, Vector3.up);
        if (Vector3.Dot(forward, hill - origin) < 0f)
            forward = -forward;

        right = Vector3.Cross(Vector3.up, forward);
        floorY = Mathf.Min(waterY - PassageHeight - 6f, terrain.transform.position.y - 5.6f);
        lanes = new Lane[starts.Length];
        float latestRampEnd = float.NegativeInfinity;
        for (int i = 0; i < starts.Length; i++)
        {
            Vector3 offset = starts[i] - origin;
            float x = Vector3.Dot(offset, right);
            float z = Vector3.Dot(offset, forward);
            float rampEnd = z + Mathf.Max(9f, (starts[i].y - floorY) / 0.48f);
            Vector3 approach = starts[i] - forward * EntranceApproachLength;
            lanes[i] = new Lane(i + 1, x, z, starts[i].y, Surface(terrain, approach) + 0.06f, rampEnd);
            latestRampEnd = Mathf.Max(latestRampEnd, rampEnd);
        }

        Array.Sort(lanes, (first, second) => first.X.CompareTo(second.X));
        float minimumSpacing = float.PositiveInfinity;
        for (int i = 1; i < lanes.Length; i++)
            minimumSpacing = Mathf.Min(minimumSpacing, lanes[i].X - lanes[i - 1].X);

        passageWidth = Mathf.Min(4.75f, minimumSpacing - 1.2f);
        if (passageWidth < 2.6f)
            throw new InvalidOperationException("서로 독립된 통로를 만들 수 있도록 인접 입구를 더 떨어뜨려 주세요.");

        hallFront = latestRampEnd + 11f;
        hallBack = hallFront + 15f;
        hallLeft = lanes[0].X - passageWidth * 0.5f - 1.5f;
        hallRight = lanes[lanes.Length - 1].X + passageWidth * 0.5f + 1.5f;
    }

    internal void CutEntrances(Terrain terrain, TerrainData draft)
    {
        int resolution = draft.holesResolution;
        bool[,] solid = draft.GetHoles(0, 0, resolution, resolution);
        Vector3 terrainOrigin = terrain.transform.position;
        float cellX = draft.size.x / resolution;
        float cellZ = draft.size.z / resolution;
        float extra = Mathf.Max(cellX, cellZ) * 0.9f;

        for (int z = 0; z < resolution; z++)
        {
            for (int x = 0; x < resolution; x++)
            {
                if (!solid[z, x])
                    continue;

                var world = terrainOrigin + new Vector3((x + 0.5f) * cellX, 0f, (z + 0.5f) * cellZ);
                Vector3 offset = world - origin;
                float along = Vector3.Dot(offset, forward);
                float across = Vector3.Dot(offset, right);
                foreach (var lane in lanes)
                {
                    if (along < lane.Start - 0.45f || along > lane.RampEnd + 1f
                        || Mathf.Abs(across - lane.X) > passageWidth * 0.5f + WallThickness + extra)
                        continue;

                    float rampY = Mathf.Lerp(lane.StartY, floorY,
                        Mathf.InverseLerp(lane.Start, lane.RampEnd, along));
                    if (Surface(terrain, world) < rampY + PassageHeight + WallThickness + 0.15f)
                        solid[z, x] = false;
                    break;
                }
            }
        }

        draft.SetHoles(0, 0, solid);
    }

    internal Mesh Build(Transform parent, Material stone, GameObject crate,
        List<Vector3> common, List<Vector3> rare)
    {
        var floor = new Walkway(parent, right);
        foreach (var lane in lanes)
        {
            var group = IslandPlayfieldDraft.MakeGroup($"동굴 통로 {lane.Number:00}", parent);
            Vector3 approach = At(lane.X, lane.Start - EntranceApproachLength, lane.ApproachY);
            Vector3 start = At(lane.X, lane.Start, lane.StartY);
            Vector3 bottom = At(lane.X, lane.RampEnd, floorY);
            Vector3 exit = At(lane.X, hallFront, floorY);
            floor.AddStrip(passageWidth + WallThickness * 2f, approach, start, bottom, exit);
            Passage(group, stone, start, bottom, coverStart: 1.1f);
            Passage(group, stone, bottom, exit, coverStart: 0f);

            float direction = lane.Number % 2 == 0 ? 1f : -1f;
            float z = Mathf.Lerp(lane.RampEnd, hallFront, 0.42f);
            var box = (GameObject)PrefabUtility.InstantiatePrefab(crate, group);
            box.transform.SetPositionAndRotation(At(lane.X + direction * (passageWidth * 0.25f), z, floorY),
                Rotation);
            box.transform.localScale *= 0.75f;
            PrefabUtility.RecordPrefabInstancePropertyModifications(box.transform);

            Vector3 chest = At(lane.X - direction * 0.65f, z + 2f, floorY + 0.06f);
            common.Add(chest);
            rare.Add(At(lane.X + direction * 0.65f, z + 4f, floorY + 0.06f));

            LightAt(group, At(lane.X, lane.RampEnd + 3f, floorY + 2.45f), 6f, 3f);
            if (hallFront - lane.RampEnd > 13f)
                LightAt(group, At(lane.X, hallFront - 3f, floorY + 2.45f), 6f, 3f);
        }

        var hall = IslandPlayfieldDraft.MakeGroup("공용 창고", parent);
        float middle = (hallLeft + hallRight) * 0.5f;
        floor.AddStrip(hallRight - hallLeft, At(middle, hallFront, floorY), At(middle, hallBack, floorY));
        HorizontalRoom(hall, stone, hallLeft, hallRight, hallFront, hallBack);
        float cursor = hallLeft;
        foreach (var lane in lanes)
        {
            float entryLeft = lane.X - passageWidth * 0.5f;
            Wall(hall, stone, cursor, entryLeft, hallFront, floorY, PassageHeight);
            cursor = lane.X + passageWidth * 0.5f;
        }

        Wall(hall, stone, cursor, hallRight, hallFront, floorY, PassageHeight);
        Wall(hall, stone, hallLeft, middle - 3f, hallBack, floorY, PassageHeight);
        Wall(hall, stone, middle + 3f, hallRight, hallBack, floorY, PassageHeight);
        Wall(hall, stone, middle - 3f, middle + 3f, hallBack, floorY + 2.46f, PassageHeight - 2.46f);

        for (float x = hallLeft + 3f; x < hallRight - 2f; x += 6f)
        {
            bool frontRow = Mathf.RoundToInt((x - hallLeft) / 6f) % 2 == 0;
            float z = hallFront + (frontRow ? 4f : 8f);
            var box = (GameObject)PrefabUtility.InstantiatePrefab(crate, hall);
            box.transform.SetPositionAndRotation(At(x, z, floorY), Rotation);
            PrefabUtility.RecordPrefabInstancePropertyModifications(box.transform);
            common.Add(At(x + 1.6f, z + 0.5f, floorY + 0.06f));
            LightAt(hall, At(x, hallFront + 7f, floorY + 2.55f), 8f, 4f);
        }

        rare.Add(At(middle - 2f, hallFront + 6.5f, floorY + 0.06f));
        rare.Add(At(middle + 2f, hallFront + 10.5f, floorY + 0.06f));

        var vault = IslandPlayfieldDraft.MakeGroup("최종 보물실", parent);
        floor.AddStrip(6.6f, At(middle, hallBack, floorY), At(middle, hallBack + 3.15f, floorY));
        Slab(vault, stone, middle - 3.3f, middle + 3.3f, hallBack, hallBack + 3.15f, floorY + 3.48f);
        Wall(vault, stone, middle - 3.3f, middle + 3.3f, hallBack + 3f, floorY + 2.46f, 0.98f);
        foreach (float x in new[] { middle - 3.15f, middle + 3.15f })
        {
            Box(vault, "보물실 상단 벽", stone, At(x, hallBack + 1.5f, floorY + 2.95f),
                new Vector3(WallThickness, 0.98f, 3.3f), Rotation);
        }
        LightAt(vault, FinalLocation + Vector3.up * 2.05f, 5f, 4f);
        return floor.Build(stone);
    }

    internal string DressExisting(Transform parent, IslandZoneDressing dressing)
    {
        var portals = IslandPlayfieldDraft.MakeGroup("동굴 입구 표식", parent);
        var interior = IslandPlayfieldDraft.MakeGroup("D 지하 장식", parent);
        int markerCount = 0;
        int tunnelCount = 0;

        foreach (var lane in lanes)
        {
            foreach (float side in new[] { -1f, 1f })
            {
                if (dressing.PlaceEntranceMarker(portals,
                    At(lane.X + side * (passageWidth * 0.5f + 1.25f), lane.Start - 1.25f, lane.StartY)))
                    markerCount++;

                int segment = 0;
                for (float z = lane.RampEnd + 1.1f; z < hallFront - 1.1f; z += 2.6f)
                {
                    float x = lane.X + side * (passageWidth * 0.5f - 0.76f);
                    int variant = (lane.Number + segment++ + (side > 0f ? 2 : 0)) % 4;
                    if (dressing.PlaceInterior(interior, At(x, z, floorY), variant, variant == 0 ? 0.94f : 0.5f))
                        tunnelCount++;
                }
            }
        }

        var hall = IslandPlayfieldDraft.MakeGroup("공용 창고 · 보물실 장식", interior);
        int hallCount = 0;
        float middle = (hallLeft + hallRight) * 0.5f;
        for (float x = hallLeft + 2f; x < hallRight - 1.5f; x += 3f)
        {
            int column = Mathf.RoundToInt((x - hallLeft) / 3f);
            if (dressing.PlaceInterior(hall, At(x, hallFront + 2.2f, floorY), column % 4, 0.82f))
                hallCount++;
            if (Mathf.Abs(x - middle) > 5.5f
                && dressing.PlaceInterior(hall, At(x, hallBack - 1.2f, floorY), column % 2 == 0 ? 5 : 0, 0.95f))
                hallCount++;
            if (Mathf.Abs(x - middle) > 7f
                && dressing.PlaceInterior(hall, At(x, hallFront + 10.2f, floorY), column % 2 == 0 ? 4 : 0, 1.35f))
                hallCount++;
        }

        foreach (float side in new[] { -1f, 1f })
        {
            if (dressing.PlaceInterior(hall, At(middle + side * 2.45f, hallBack + 1.8f, floorY), 3, 0.45f))
                hallCount++;
        }

        if (tunnelCount == 0 || hallCount == 0)
            throw new InvalidOperationException("지하 통로와 공용 창고의 소품을 배치하지 못했습니다.");

        return $"입구 표식 {markerCount}, 지하 통로 {tunnelCount}, 창고·보물실 {hallCount}";
    }

    internal void LightEntranceRamps(Transform underground)
    {
        if (underground.Find("입구 경사로 보조 조명") != null)
            return;

        var lights = IslandPlayfieldDraft.MakeGroup("입구 경사로 보조 조명", underground);
        foreach (var lane in lanes)
        {
            foreach (float progress in new[] { 0.39f, 0.73f })
            {
                float z = Mathf.Lerp(lane.Start, lane.RampEnd, progress);
                float y = Mathf.Lerp(lane.StartY, floorY, progress) + 2.9f;
                LightAt(lights, At(lane.X, z, y), 8.2f, 2.4f);
            }
        }
    }

    private void Passage(Transform parent, Material stone, Vector3 start, Vector3 end, float coverStart)
    {
        Vector3 delta = end - start;
        float length = delta.magnitude;
        Quaternion rotation = Quaternion.LookRotation(delta, Vector3.up);
        Vector3 up = rotation * Vector3.up;
        Vector3 center = (start + end) * 0.5f;
        foreach (float side in new[] { -1f, 1f })
        {
            Box(parent, "벽", stone, center + right * side * (passageWidth * 0.5f + 0.15f) + up * (PassageHeight * 0.5f),
                new Vector3(WallThickness, PassageHeight, length + 0.1f), rotation);
        }

        Box(parent, "천장", stone, center + delta.normalized * (coverStart * 0.5f) + up * (PassageHeight + 0.12f),
            new Vector3(passageWidth + WallThickness * 2f, 0.24f, length - coverStart + 0.08f), rotation);
    }

    private void HorizontalRoom(Transform parent, Material stone, float left, float rightEdge,
        float front, float back)
    {
        Slab(parent, stone, left, rightEdge, front, back, floorY + PassageHeight + 0.12f);
        foreach (float x in new[] { left, rightEdge })
        {
            Box(parent, "측면 벽", stone, At(x, (front + back) * 0.5f, floorY + PassageHeight * 0.5f),
                new Vector3(WallThickness, PassageHeight, back - front + WallThickness), Rotation);
        }
    }

    private void Slab(Transform parent, Material stone, float left, float rightEdge, float front, float back, float y)
    {
        Box(parent, "석재 판", stone, At((left + rightEdge) * 0.5f, (front + back) * 0.5f, y),
            new Vector3(rightEdge - left, 0.3f, back - front + 0.06f), Rotation);
    }

    private void Wall(Transform parent, Material stone, float left, float rightEdge,
        float z, float baseY, float height)
    {
        if (rightEdge - left <= 0.01f)
            return;

        Box(parent, "칸막이", stone, At((left + rightEdge) * 0.5f, z, baseY + height * 0.5f),
            new Vector3(rightEdge - left, height, WallThickness), Rotation);
    }

    private Vector3 At(float x, float z, float y) => origin + right * x + forward * z + Vector3.up * y;

    internal static float Surface(Terrain terrain, Vector3 world)
    {
        Vector3 origin = terrain.transform.position;
        TerrainData data = terrain.terrainData;
        float x = Mathf.Clamp01((world.x - origin.x) / data.size.x);
        float z = Mathf.Clamp01((world.z - origin.z) / data.size.z);
        return origin.y + data.GetInterpolatedHeight(x, z);
    }

    private static void Box(Transform parent, string name, Material material,
        Vector3 center, Vector3 size, Quaternion rotation)
    {
        var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
        block.name = name;
        block.transform.SetParent(parent, false);
        block.transform.SetPositionAndRotation(center, rotation);
        block.transform.localScale = size;
        block.GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    private static void LightAt(Transform parent, Vector3 position, float range, float intensity)
    {
        var lightObject = IslandPlayfieldDraft.MakeGroup("조명", parent);
        lightObject.position = position;
        var light = lightObject.gameObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.range = range;
        light.intensity = intensity;
        light.color = new Color(1f, 0.74f, 0.48f);
    }

    private readonly struct Lane
    {
        internal Lane(int number, float x, float start, float startY, float approachY, float rampEnd)
        { Number = number; X = x; Start = start; StartY = startY; ApproachY = approachY; RampEnd = rampEnd; }
        internal int Number { get; }
        internal float X { get; }
        internal float Start { get; }
        internal float StartY { get; }
        internal float ApproachY { get; }
        internal float RampEnd { get; }
    }

    private sealed class Walkway
    {
        private readonly Transform parent;
        private readonly Vector3 right;
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector2> uv = new List<Vector2>();
        private readonly List<int> triangles = new List<int>();

        internal Walkway(Transform parent, Vector3 right)
        {
            this.parent = parent;
            this.right = right;
        }

        internal void AddStrip(float width, params Vector3[] centerline)
        {
            Vector3 halfWidth = right * (width * 0.5f);
            for (int i = 0; i < centerline.Length; i++)
            {
                int first = vertices.Count;
                AddVertex(centerline[i] - halfWidth);
                AddVertex(centerline[i] + halfWidth);
                if (i == 0)
                    continue;

                triangles.Add(first - 2);
                triangles.Add(first);
                triangles.Add(first + 1);
                triangles.Add(first - 2);
                triangles.Add(first + 1);
                triangles.Add(first - 1);
            }
        }

        private void AddVertex(Vector3 position)
        {
            vertices.Add(parent.InverseTransformPoint(position));
            uv.Add(new Vector2(position.x, position.z) * 0.5f);
        }

        internal Mesh Build(Material material)
        {
            var mesh = new Mesh { name = "지하 연속 충돌 바닥" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var group = IslandPlayfieldDraft.MakeGroup("지하 연속 바닥", parent).gameObject;
            group.AddComponent<MeshFilter>().sharedMesh = mesh;
            group.AddComponent<MeshRenderer>().sharedMaterial = material;
            group.AddComponent<MeshCollider>().sharedMesh = mesh;
            return mesh;
        }
    }
}
