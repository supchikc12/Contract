using UnityEditor;
using UnityEngine;

// Создаёт объект верстака в активной сцене (триггер + UI).
public static class WorkbenchSceneSetup
{
    [MenuItem("Tools/Contract/Build Workbench")]
    public static void Build()
    {
        if (GameObject.Find("Workbench") != null)
        {
            Debug.Log("Верстак уже есть в сцене.");
            return;
        }

        GameObject go = new GameObject("Workbench");
        go.transform.position = Vector3.zero;

        BoxCollider box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(2.5f, 2.5f, 2.5f);
        box.center = new Vector3(0f, 1.25f, 0f);

        Rigidbody body = go.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;

        go.AddComponent<WorkbenchUI>();
        go.AddComponent<Workbench>();

        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(
            UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene());
        Debug.Log("Верстак создан в сцене. Переместите его к нужному месту и сохраните сцену.");
    }
}
