using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public sealed class IslandTerrainDraftWindow : EditorWindow
{
    private const string IslandScenePath = "Assets/Scenes/Treasure Island.unity";
    private const string LayerFolder =
        "Assets/LowPolyTropicalEnvironment_LITE/Terrain/TerrainLayer/";
    private const int EntranceStartIndex = 4;

    private static readonly string[] PointNames =
    {
        "A 해변 상륙점", "B 숲 중심", "C 바위 지대 중심", "D 언덕 중심",
        "동굴 입구 1", "동굴 입구 2", "동굴 입구 3",
        "동굴 입구 4", "동굴 입구 5", "동굴 입구 6"
    };

    [SerializeField] private Terrain terrain;
    [SerializeField] private TerrainData sourceData;
    [SerializeField] private TerrainLayer grass;
    [SerializeField] private TerrainLayer sand;
    [SerializeField] private Vector2[] points = new Vector2[PointNames.Length];
    [SerializeField] private bool[] placed = new bool[PointNames.Length];
    [SerializeField] private Vector4 regionRadii = new Vector4(18f, 34f, 28f, 34f);
    [SerializeField] private float waterY;
    [SerializeField] private float hillRise = 3f;
    [SerializeField] private float entranceRadius = 4f;

    private int picking = -1;
    private Vector2 scroll;

    [MenuItem("Tools/Treasure Island/Terrain Draft")]
    private static void Open()
    {
        var window = GetWindow<IslandTerrainDraftWindow>("Terrain Draft");
        var selected = Selection.activeGameObject;

        if (selected != null && selected.name == "Main Island"
            && selected.scene.path == IslandScenePath
            && selected.TryGetComponent<Terrain>(out var selectedTerrain))
        {
            window.SetTerrain(selectedTerrain);
        }
    }

    private void OnEnable()
    {
        minSize = new Vector2(420f, 460f);
        if (grass == null)
            grass = AssetDatabase.LoadAssetAtPath<TerrainLayer>(LayerFolder + "Grass_Lite.terrainlayer");
        if (sand == null)
            sand = AssetDatabase.LoadAssetAtPath<TerrainLayer>(LayerFolder + "Sand_Lite.terrainlayer");

        SceneView.duringSceneGui += OnSceneGUI;
    }

    private void OnDisable()
    {
        SceneView.duringSceneGui -= OnSceneGUI;
    }

    private void SetTerrain(Terrain value)
    {
        if (terrain == value)
            return;

        terrain = value;
        sourceData = value != null ? value.terrainData : null;
        Array.Clear(placed, 0, placed.Length);
        picking = -1;
        SceneView.RepaintAll();
    }

    private void OnGUI()
    {
        using (var view = new EditorGUILayout.ScrollViewScope(scroll))
        {
            scroll = view.scrollPosition;
            SetTerrain((Terrain)EditorGUILayout.ObjectField("Main Island", terrain, typeof(Terrain), true));
            sourceData = (TerrainData)EditorGUILayout.ObjectField(
                "원본 TerrainData", sourceData, typeof(TerrainData), false);
            grass = (TerrainLayer)EditorGUILayout.ObjectField("잔디", grass, typeof(TerrainLayer), false);
            sand = (TerrainLayer)EditorGUILayout.ObjectField("모래", sand, typeof(TerrainLayer), false);
            waterY = EditorGUILayout.FloatField("수면 월드 Y", waterY);
            regionRadii = EditorGUILayout.Vector4Field("반경 A / B / C / D", regionRadii);
            hillRise = EditorGUILayout.FloatField("D 언덕 높이 추가", hillRise);
            entranceRadius = EditorGUILayout.FloatField("입구 평지 반경", entranceRadius);

            EditorGUILayout.Space();
            EditorGUILayout.HelpBox(
                picking < 0 ? "위치 지정 버튼을 누른 뒤 Scene 뷰에서 지면을 클릭하세요."
                            : $"{PointNames[picking]} 위치를 클릭하세요. Esc로 취소합니다.",
                MessageType.Info);

            if (terrain == null)
                return;

            var origin = terrain.transform.position;
            for (int i = 0; i < PointNames.Length; i++)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(PointNames[i], GUILayout.Width(130f));
                    EditorGUILayout.LabelField(placed[i]
                        ? $"X {origin.x + points[i].x:F1} / Z {origin.z + points[i].y:F1}"
                        : "미지정");

                    if (GUILayout.Button("위치 지정", GUILayout.Width(75f)))
                    {
                        picking = i;
                        SceneView.lastActiveSceneView?.Focus();
                    }
                }
            }

            EditorGUILayout.Space();
            if (GUILayout.Button("복제 지형 생성 및 연결"))
                Generate();

            if (GUILayout.Button("숲 나무와 바위 배치"))
                PlaceScenery();
        }
    }

    private void OnSceneGUI(SceneView view)
    {
        if (terrain == null || terrain.terrainData == null)
            return;

        var current = Event.current;
        var origin = terrain.transform.position;
        if (current.type == EventType.Repaint)
        {
            for (int i = 0; i < PointNames.Length; i++)
            {
                if (!placed[i])
                    continue;

                var point = points[i];
                var world = origin + new Vector3(
                    point.x, SampleHeight(terrain.terrainData, point) + 0.5f, point.y);
                Handles.DrawWireDisc(world, Vector3.up, 1f);
                Handles.Label(world, PointNames[i]);
            }
        }

        if (picking < 0)
            return;

        if (current.type == EventType.Layout)
            HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));

        if (current.type == EventType.KeyDown && current.keyCode == KeyCode.Escape)
        {
            picking = -1;
            current.Use();
            Repaint();
            return;
        }

        if (current.type != EventType.MouseDown || current.button != 0 || current.alt)
            return;

        var collider = terrain.GetComponent<TerrainCollider>();
        var ray = HandleUtility.GUIPointToWorldRay(current.mousePosition);
        if (collider != null && collider.Raycast(ray, out var hit, 10000f))
        {
            var local = hit.point - origin;
            points[picking] = new Vector2(local.x, local.z);
            placed[picking] = true;
            picking = -1;
            Repaint();
            view.Repaint();
        }

        current.Use();
    }

    private void Generate()
    {
        string error = ValidateLayout();
        if (error != null)
        {
            EditorUtility.DisplayDialog("지형 초안", error, "확인");
            return;
        }

        string draftPath = AssetDatabase.GenerateUniqueAssetPath("Assets/Main Island Draft.asset");
        if (!AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(sourceData), draftPath))
        {
            EditorUtility.DisplayDialog("지형 초안", "TerrainData를 복제하지 못했습니다.", "확인");
            return;
        }

        TerrainData draft;
        try
        {
            draft = AssetDatabase.LoadAssetAtPath<TerrainData>(draftPath);
            if (draft == null)
                throw new InvalidOperationException("복제한 TerrainData를 불러오지 못했습니다.");

            ShapeTerrain(draft);
            PaintTerrain(draft);
            EditorUtility.SetDirty(draft);
            AssetDatabase.SaveAssetIfDirty(draft);
        }
        catch (Exception exception)
        {
            AssetDatabase.DeleteAsset(draftPath);
            Debug.LogException(exception);
            return;
        }

        var collider = terrain.GetComponent<TerrainCollider>();
        Undo.RecordObjects(new UnityEngine.Object[] { terrain, collider }, "메인 섬 초안 연결");
        terrain.terrainData = draft;
        collider.terrainData = draft;
        terrain.Flush();
        EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
        SceneView.RepaintAll();
        Debug.Log($"메인 섬 TerrainData 초안 연결 완료: {draftPath}", terrain);
    }

    private void PlaceScenery()
    {
        string error = ValidateLayout(sceneryOnly: true);
        if (error != null)
        {
            EditorUtility.DisplayDialog("나무와 바위 배치", error, "확인");
            return;
        }

        try
        {
            IslandDraftScenery.Place(terrain, points, regionRadii, waterY, entranceRadius);
        }
        catch (InvalidOperationException exception)
        {
            EditorUtility.DisplayDialog("나무와 바위 배치", exception.Message, "확인");
        }
    }

    private string ValidateLayout(bool sceneryOnly = false)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return "Play Mode를 종료한 뒤 실행하세요.";

        if (terrain == null || terrain.name != "Main Island"
            || terrain.gameObject.scene.path != IslandScenePath)
            return "Treasure Island 씬의 Main Island를 지정하세요.";

        var collider = terrain.GetComponent<TerrainCollider>();
        if (collider == null || !collider.enabled || terrain.terrainData == null
            || collider.terrainData != terrain.terrainData)
            return "Main Island의 활성 Terrain Collider에 같은 TerrainData를 연결하세요.";

        if (terrain.transform.rotation != Quaternion.identity
            || terrain.transform.lossyScale != Vector3.one)
            return "Main Island의 회전은 0, Scale은 1이어야 합니다.";

        if (!sceneryOnly)
        {
            if (sourceData == null || !AssetDatabase.GetAssetPath(sourceData).StartsWith("Assets/")
                || sourceData.size != terrain.terrainData.size)
                return "같은 크기의 프로젝트 원본 TerrainData를 지정하세요.";

            if (grass == null || sand == null || grass == sand)
                return "잔디와 모래 Terrain Layer를 각각 지정하세요.";
        }

        if (Mathf.Min(Mathf.Min(regionRadii.x, regionRadii.y), Mathf.Min(regionRadii.z, regionRadii.w)) <= 0f
            || entranceRadius <= 0f || hillRise < 0f)
            return "모든 반경은 0보다 커야 하고 언덕 높이 추가 값은 0 이상이어야 합니다.";

        var layoutData = sceneryOnly ? terrain.terrainData : sourceData;
        float waterHeight = waterY - terrain.transform.position.y;
        if (waterHeight < 0f || waterHeight >= layoutData.size.y)
            return "수면 월드 Y가 Main Island의 높이 범위에 있어야 합니다.";

        for (int i = 0; i < PointNames.Length; i++)
        {
            var point = points[i];
            if (!placed[i] || point.x < 0f || point.x > layoutData.size.x
                || point.y < 0f || point.y > layoutData.size.z
                || SampleHeight(layoutData, point) <= waterHeight)
                return $"{PointNames[i]}을 지형의 수면 위 위치에 지정하세요.";
        }

        return null;
    }

    private void ShapeTerrain(TerrainData draft)
    {
        int resolution = sourceData.heightmapResolution;
        var original = sourceData.GetHeights(0, 0, resolution, resolution);
        var result = (float[,])original.Clone();
        var size = sourceData.size;
        float waterHeight = waterY - terrain.transform.position.y;
        float waterNormalized = waterHeight / size.y;
        var targets = new float[PointNames.Length];
        for (int i = 0; i < targets.Length; i++)
            targets[i] = SampleHeight(sourceData, points[i]);

        for (int z = 1; z < resolution - 1; z++)
        {
            float localZ = size.z * z / (resolution - 1);
            for (int x = 1; x < resolution - 1; x++)
            {
                float before = original[z, x] * size.y;
                // Keep every sample next to a submerged sample to preserve the shoreline.
                if (before <= waterHeight + 0.35f || TouchesWater(original, x, z, waterNormalized))
                    continue;

                var point = new Vector2(size.x * x / (resolution - 1), localZ);
                float noise = Mathf.PerlinNoise(point.x * 0.085f, point.y * 0.085f) * 2f - 1f;
                float height = before + noise * 0.9f * Weight(point, points[1], regionRadii.y);
                height = Mathf.Lerp(height, targets[2], 0.7f * Weight(point, points[2], regionRadii.z));
                height += hillRise * Weight(point, points[3], regionRadii.w);
                height = Mathf.Lerp(height, targets[0], Weight(point, points[0], regionRadii.x * 0.55f));
                height = FlattenEntrances(point, height, targets);

                float coastBlend = Mathf.SmoothStep(0f, 1f, (before - waterHeight - 0.35f) / 1.5f);
                height = Mathf.Lerp(before, height, coastBlend);
                result[z, x] = Mathf.Clamp(height, waterHeight + 0.1f, size.y) / size.y;
            }
        }

        draft.SetHeights(0, 0, result);
    }

    private float FlattenEntrances(Vector2 point, float height, float[] targets)
    {
        float totalWeight = 0f;
        float strongest = 0f;
        float weightedHeight = 0f;
        for (int i = EntranceStartIndex; i < PointNames.Length; i++)
        {
            float weight = Weight(point, points[i], entranceRadius);
            totalWeight += weight;
            strongest = Mathf.Max(strongest, weight);
            weightedHeight += weight * targets[i];
        }

        if (totalWeight == 0f)
            return height;

        return Mathf.Lerp(height, weightedHeight / totalWeight, strongest);
    }

    private void PaintTerrain(TerrainData draft)
    {
        draft.terrainLayers = new[] { grass, sand };
        int width = draft.alphamapWidth;
        int height = draft.alphamapHeight;
        var weights = new float[height, width, 2];

        for (int z = 0; z < height; z++)
        {
            float localZ = draft.size.z * z / (height - 1);
            for (int x = 0; x < width; x++)
            {
                var point = new Vector2(draft.size.x * x / (width - 1), localZ);
                float sandWeight = Weight(point, points[0], regionRadii.x);
                weights[z, x, 0] = 1f - sandWeight;
                weights[z, x, 1] = sandWeight;
            }
        }

        draft.SetAlphamaps(0, 0, weights);
    }

    private static bool TouchesWater(float[,] heights, int x, int z, float water)
    {
        for (int dz = -1; dz <= 1; dz++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if (heights[z + dz, x + dx] <= water)
                    return true;
            }
        }

        return false;
    }

    private static float SampleHeight(TerrainData data, Vector2 point)
    {
        return data.GetInterpolatedHeight(point.x / data.size.x, point.y / data.size.z);
    }

    private static float Weight(Vector2 point, Vector2 center, float radius)
    {
        float distance = Vector2.Distance(point, center);
        float blend = Mathf.InverseLerp(radius * 0.45f, radius, distance);
        return 1f - Mathf.SmoothStep(0f, 1f, blend);
    }
}
