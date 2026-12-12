using System.IO;
using UnityEditor;
using UnityEngine;

// Рендерит иконку предмета из его 3D-модели и кладёт её в
// Textures/Items/<категория>/<имя>/<имя>_icon.png. Прозрачный фон, вид в 3/4.
public static class ItemIconRenderer
{
    private const int Size = 256;

    [MenuItem("Tools/Contract/Fit Item Icon To Cells (selected)")]
    public static void FitSelectedIcon()
    {
        ItemData data = Selection.activeObject as ItemData;
        if (data == null)
        {
            Debug.LogWarning("Выберите ассет ItemData в Project.");
            return;
        }

        FitIconToCells(data);
    }

    // Обрезает прозрачные поля иконки и подгоняет холст под пропорцию ячейки
    // (ширина:высота = size.y:size.x), чтобы иконка не искажалась в сетке.
    public static void FitIconToCells(ItemData data)
    {
        if (data.icon == null || data.size.x <= 0 || data.size.y <= 0)
        {
            Debug.LogWarning("У предмета нет иконки или размера.");
            return;
        }

        string path = AssetDatabase.GetAssetPath(data.icon);
        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
        if (importer == null)
        {
            Debug.LogWarning("Иконка не файл текстуры: " + path);
            return;
        }

        bool wasReadable = importer.isReadable;
        importer.isReadable = true;
        importer.SaveAndReimport();

        Texture2D source = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (source == null)
        {
            importer.isReadable = wasReadable;
            importer.SaveAndReimport();
            return;
        }

        Color32[] pixels = source.GetPixels32();
        int w = source.width;
        int h = source.height;

        int minX = w, minY = h, maxX = -1, maxY = -1;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                if (pixels[y * w + x].a > 8)
                {
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
        }

        if (maxX < minX || maxY < minY)
        {
            importer.isReadable = wasReadable;
            importer.SaveAndReimport();
            Debug.LogWarning("Иконка полностью прозрачна: " + path);
            return;
        }

        int contentW = maxX - minX + 1;
        int contentH = maxY - minY + 1;

        // Пропорция ячейки: ширина:высота = size.y:size.x
        float cellAspect = (float)data.size.y / data.size.x;

        int padX = Mathf.Max(2, (int)(contentW * 0.04f));
        int padY = Mathf.Max(2, (int)(contentH * 0.04f));

        float contentAspect = (float)(contentW + 2 * padX) / (contentH + 2 * padY);
        int canvasW, canvasH;
        if (contentAspect > cellAspect)
        {
            canvasW = contentW + 2 * padX;
            canvasH = Mathf.Max(1, Mathf.RoundToInt(canvasW / cellAspect));
        }
        else
        {
            canvasH = contentH + 2 * padY;
            canvasW = Mathf.Max(1, Mathf.RoundToInt(canvasH * cellAspect));
        }

        Texture2D result = new Texture2D(canvasW, canvasH, TextureFormat.RGBA32, false);
        Color32[] clear = new Color32[canvasW * canvasH];
        for (int i = 0; i < clear.Length; i++) clear[i] = new Color32(0, 0, 0, 0);
        result.SetPixels32(clear);

        int offsetX = (canvasW - contentW) / 2;
        int offsetY = (canvasH - contentH) / 2;
        for (int y = 0; y < contentH; y++)
        {
            for (int x = 0; x < contentW; x++)
            {
                result.SetPixel(offsetX + x, offsetY + y, source.GetPixel(minX + x, minY + y));
            }
        }
        result.Apply();

        File.WriteAllBytes(path, result.EncodeToPNG());
        Object.DestroyImmediate(result);

        importer.isReadable = wasReadable;
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        Debug.Log("Иконка подогнана под ячейки: " + canvasW + "x" + canvasH + " -> " + path);
    }

    [MenuItem("Tools/Contract/Render Item Icon (selected)")]
    public static void RenderSelected()
    {
        ItemData data = Selection.activeObject as ItemData;
        if (data == null)
        {
            Debug.LogWarning("Выберите ассет ItemData в Project.");
            return;
        }

        Render(data);
    }

    public static void Render(ItemData data)
    {
        GameObject source = data.sourceModel3D != null ? data.sourceModel3D : data.modelPrefab3D;
        if (source == null)
        {
            Debug.LogError("У предмета нет 3D-модели для иконки.");
            return;
        }

        GameObject model = PrefabUtility.InstantiatePrefab(source) as GameObject;
        if (model == null) model = Object.Instantiate(source);
        model.name = "IconTemp_" + data.prefabName;
        model.transform.position = Vector3.zero;
        model.transform.rotation = Quaternion.Euler(15f, 30f, 0f);

        Renderer renderer = model.GetComponentInChildren<Renderer>(true);
        if (renderer == null)
        {
            Object.DestroyImmediate(model);
            Debug.LogError("У модели нет Renderer.");
            return;
        }

        Bounds bounds = renderer.bounds;
        float maxExtent = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
        Vector3 center = bounds.center;
        center.y -= bounds.size.y * 0.08f;

        // Камера
        GameObject camObj = new GameObject("IconCamera");
        Camera cam = camObj.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = maxExtent * 0.62f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
        cam.nearClipPlane = 0.01f;
        cam.farClipPlane = 20f;
        cam.allowHDR = false;
        camObj.transform.position = center + new Vector3(0f, 0f, -3f);
        camObj.transform.LookAt(center);

        // Свет
        Light key = new GameObject("IconLight").AddComponent<Light>();
        key.type = LightType.Directional;
        key.intensity = 1.2f;
        key.transform.rotation = Quaternion.Euler(45f, -35f, 0f);

        Light fill = new GameObject("IconFill").AddComponent<Light>();
        fill.type = LightType.Directional;
        fill.intensity = 0.5f;
        fill.transform.rotation = Quaternion.Euler(15f, 140f, 0f);

        // Рендер в текстуру
        RenderTexture rt = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32);
        rt.antiAliasing = 4;
        cam.targetTexture = rt;
        cam.Render();

        RenderTexture.active = rt;
        Texture2D tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0f, 0f, Size, Size), 0, 0);
        tex.Apply();
        RenderTexture.active = null;

        string folder = "Assets/Textures/Items/" + ItemPrefabPaths.GetCategoryFolder(data)
            + "/" + ItemPrefabPaths.SanitizeFileName(ItemPrefabPaths.GetPrefabName(data));
        ItemPrefabPaths.EnsureFolder(folder);
        string iconPath = folder + "/"
            + ItemPrefabPaths.SanitizeFileName(ItemPrefabPaths.GetPrefabName(data)) + "_icon.png";

        File.WriteAllBytes(iconPath, tex.EncodeToPNG());
        AssetDatabase.ImportAsset(iconPath);

        TextureImporter texImporter = (TextureImporter)AssetImporter.GetAtPath(iconPath);
        texImporter.textureType = TextureImporterType.Sprite;
        texImporter.alphaIsTransparency = true;
        texImporter.spritePixelsPerUnit = 100;
        texImporter.SaveAndReimport();

        // Уборка
        cam.targetTexture = null;
        rt.Release();
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(camObj);
        Object.DestroyImmediate(key.gameObject);
        Object.DestroyImmediate(fill.gameObject);
        Object.DestroyImmediate(model);

        data.icon = AssetDatabase.LoadAssetAtPath<Sprite>(iconPath);
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();
        Debug.Log("Иконка сохранена: " + iconPath);
    }
}
