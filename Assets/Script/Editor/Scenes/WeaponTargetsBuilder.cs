using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Собирает тестовые мишени для стрельбы: корень с PlayerHealth и зоны
// (голова, торс, ноги) с BodyPartHealth. Повторный запуск пересоздаёт площадку.
public static class WeaponTargetsBuilder
{
    private const string TargetPrefabPath = "Assets/Prefabs/Testing/Target.prefab";
    private const string MaterialsRoot = "Assets/Materials/Testing";
    private const string RootName = "TEST_WeaponTargets";

    [MenuItem("Tools/Contract/Build Weapon Test Targets")]
    public static void Build()
    {
        GameObject prefab = EnsureTargetPrefab();
        if (prefab == null) return;

        GameObject old = GameObject.Find(RootName);
        if (old != null) Object.DestroyImmediate(old);

        GameObject root = new GameObject(RootName);
        root.transform.position = Vector3.zero;

        SpawnTarget(prefab, root.transform, new Vector3(10f, 2.6f, 30f), "Target_1");
        SpawnTarget(prefab, root.transform, new Vector3(14f, 2.6f, 30f), "Target_2");
        SpawnTarget(prefab, root.transform, new Vector3(18f, 2.6f, 30f), "Target_3");

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        Debug.Log("Мишени построены: " + RootName);
    }

    private static void SpawnTarget(GameObject prefab, Transform parent, Vector3 position, string name)
    {
        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        instance.transform.SetParent(parent);
        instance.transform.position = position;
        instance.name = name;
    }

    private static GameObject EnsureTargetPrefab()
    {
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(TargetPrefabPath);
        if (existing != null) return existing;

        ItemPrefabPaths.EnsureFolder("Assets/Prefabs/Testing");

        Material headMat = CreateMaterial("TargetHead", Color.white);
        Material torsoMat = CreateMaterial("TargetTorso", new Color(0.8f, 0.2f, 0.15f));
        Material legMat = CreateMaterial("TargetLeg", new Color(0.35f, 0.4f, 0.5f));

        GameObject root = new GameObject("Target");
        PlayerHealth health = root.AddComponent<PlayerHealth>();

        CreateZone(root.transform, "Head", PrimitiveType.Sphere,
            new Vector3(0f, 1.55f, 0f), new Vector3(0.28f, 0.28f, 0.28f),
            BodyPartType.Head, headMat);
        CreateZone(root.transform, "Torso", PrimitiveType.Cube,
            new Vector3(0f, 0.95f, 0f), new Vector3(0.45f, 0.65f, 0.22f),
            BodyPartType.Torso, torsoMat);
        CreateZone(root.transform, "Leg_L", PrimitiveType.Cube,
            new Vector3(-0.13f, 0.3f, 0f), new Vector3(0.14f, 0.6f, 0.14f),
            BodyPartType.LeftThigh, legMat);
        CreateZone(root.transform, "Leg_R", PrimitiveType.Cube,
            new Vector3(0.13f, 0.3f, 0f), new Vector3(0.14f, 0.6f, 0.14f),
            BodyPartType.RightThigh, legMat);

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, TargetPrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        return saved;
    }

    private static void CreateZone(
        Transform parent, string name, PrimitiveType primitive,
        Vector3 localPosition, Vector3 localScale, BodyPartType partType, Material material)
    {
        GameObject part = GameObject.CreatePrimitive(primitive);
        part.name = name;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.transform.localScale = localScale;
        part.GetComponent<MeshRenderer>().sharedMaterial = material;

        Collider collider = part.GetComponent<Collider>();
        collider.isTrigger = true;

        BodyPartHealth bodyPart = part.AddComponent<BodyPartHealth>();
        SerializedObject so = new SerializedObject(bodyPart);
        so.FindProperty("partType").enumValueIndex = (int)partType;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Material CreateMaterial(string name, Color color)
    {
        ItemPrefabPaths.EnsureFolder(MaterialsRoot);
        string path = MaterialsRoot + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Standard"));
            AssetDatabase.CreateAsset(material, path);
        }

        material.color = color;
        EditorUtility.SetDirty(material);
        return material;
    }
}
