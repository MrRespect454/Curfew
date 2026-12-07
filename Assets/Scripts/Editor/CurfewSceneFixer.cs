using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class CurfewSceneFixer : EditorWindow
{
    [MenuItem("Tools/CURFEW/Fix Colliders, Stairs & GameOver UI")]
    public static void FixAllScenes()
    {
        string[] sceneGuids = AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Scenes" });
        int fixedCount = 0;

        foreach (string guid in sceneGuids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            bool modified = false;

            // 1. Уменьшаем коллайдеры Player и Watchman для удобного прохода в двери
            foreach (string targetName in new[] { "Player", "Watchman" })
            {
                GameObject obj = GameObject.Find(targetName);
                if (obj != null)
                {
                    var box = obj.GetComponent<BoxCollider2D>();
                    if (box != null)
                    {
                        box.size = new Vector2(0.55f, 0.55f);
                        box.offset = new Vector2(0f, -0.15f);
                        EditorUtility.SetDirty(box);
                        modified = true;
                    }
                    var circle = obj.GetComponent<CircleCollider2D>();
                    if (circle != null)
                    {
                        circle.radius = 0.28f;
                        circle.offset = new Vector2(0f, -0.15f);
                        EditorUtility.SetDirty(circle);
                        modified = true;
                    }
                }
            }

            // 2. Расширяем триггеры лестниц
            foreach (var col in Object.FindObjectsByType<BoxCollider2D>(FindObjectsInactive.Exclude))
            {
                if (col.isTrigger && (col.gameObject.name.Contains("Trigger_") || col.gameObject.name.Contains("Stair") || col.gameObject.name.Contains("Transition")))
                {
                    if (col.size.x < 1.8f || col.size.y < 1.8f)
                    {
                        col.size = new Vector2(Mathf.Max(col.size.x, 1.8f), Mathf.Max(col.size.y, 1.8f));
                        EditorUtility.SetDirty(col);
                        modified = true;
                    }
                }
            }

            // 3. Делаем аккуратную вёрстку окна поражения ("ВАС ПОЙМАЛИ!")
            var gameOverObj = GameObject.Find("GameOverManager");
            if (gameOverObj != null)
            {
                var panel = gameOverObj.GetComponentInChildren<Image>(true);
                if (panel != null && panel.gameObject != gameOverObj)
                {
                    RectTransform panelRt = panel.GetComponent<RectTransform>();
                    panel.color = new Color(0.08f, 0.08f, 0.11f, 0.94f);
                    panelRt.anchorMin = new Vector2(0.5f, 0.5f);
                    panelRt.anchorMax = new Vector2(0.5f, 0.5f);
                    panelRt.pivot = new Vector2(0.5f, 0.5f);
                    panelRt.sizeDelta = new Vector2(460f, 340f);
                    panelRt.anchoredPosition = Vector2.zero;

                    var vlg = panel.GetComponent<VerticalLayoutGroup>();
                    if (vlg == null) vlg = panel.gameObject.AddComponent<VerticalLayoutGroup>();
                    vlg.padding = new RectOffset(35, 35, 35, 35);
                    vlg.spacing = 22f;
                    vlg.childAlignment = TextAnchor.MiddleCenter;
                    vlg.childControlWidth = true;
                    vlg.childControlHeight = false;
                    vlg.childForceExpandWidth = true;
                    vlg.childForceExpandHeight = false;

                    foreach (var tmp in panel.GetComponentsInChildren<TextMeshProUGUI>(true))
                    {
                        if (tmp.transform.parent == panel.transform)
                        {
                            tmp.alignment = TextAlignmentOptions.Center;
                            tmp.fontSize = 36f;
                            tmp.color = new Color(0.95f, 0.25f, 0.25f, 1f);
                            var le = tmp.GetComponent<LayoutElement>() ?? tmp.gameObject.AddComponent<LayoutElement>();
                            le.preferredHeight = 60f;
                        }
                    }

                    foreach (var btn in panel.GetComponentsInChildren<Button>(true))
                    {
                        var img = btn.GetComponent<Image>();
                        if (img != null) img.color = new Color(0.22f, 0.24f, 0.30f, 1f);

                        var le = btn.GetComponent<LayoutElement>() ?? btn.gameObject.AddComponent<LayoutElement>();
                        le.preferredHeight = 52f;

                        var btnText = btn.GetComponentInChildren<TextMeshProUGUI>(true);
                        if (btnText != null)
                        {
                            btnText.alignment = TextAlignmentOptions.Center;
                            btnText.fontSize = 22f;
                            btnText.color = Color.white;
                        }
                    }

                    EditorUtility.SetDirty(panel.gameObject);
                    modified = true;
                }
            }

            if (modified)
            {
                EditorSceneManager.SaveScene(scene);
                fixedCount++;
            }
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"[CURFEW] Успешно обновлено сцен: {fixedCount}");
    }
}
