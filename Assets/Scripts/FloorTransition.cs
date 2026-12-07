using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Триггер лестницы/двери. Показывает подсказку [E] при входе игрока в зону
/// и переводит на следующую сцену через SceneManagerEx.
/// </summary>
public class FloorTransition : MonoBehaviour
{
    [Header("Сцена для загрузки")]
    public string sceneToLoad;

    [Header("ID точки спавна в следующей сцене")]
    public string spawnPointOnNextScene;

    [Header("Режим перехода")]
    [Tooltip("Если включено — переносит сразу при заходе на лестницу без нажатия E")]
    public bool autoTriggerOnEnter = false;

    [Tooltip("Текст подсказки при входе в зону")]
    public string promptText = "[E] Перейти по лестнице";

    private bool _isPlayerInZone;
    private static GUIStyle _promptStyle;

    private void Update()
    {
        if (!_isPlayerInZone || string.IsNullOrWhiteSpace(sceneToLoad))
        {
            return;
        }

        if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameManager.GameState.Gameplay)
        {
            return;
        }

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.eKey.wasPressedThisFrame)
        {
            TriggerTransition();
        }
    }

    private void TriggerTransition()
    {
        if (SceneManagerEx.TryLoad(sceneToLoad, spawnPointOnNextScene))
        {
            _isPlayerInZone = false;
        }
    }

    private void OnDisable()
    {
        _isPlayerInZone = false;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!IsPlayer(other)) return;

        _isPlayerInZone = true;

        if (string.IsNullOrWhiteSpace(sceneToLoad))
        {
            Debug.LogWarning($"[FloorTransition] На объекте '{name}' не указана сцена (Scene To Load пустой).");
            return;
        }

        if (autoTriggerOnEnter)
        {
            TriggerTransition();
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (IsPlayer(other))
        {
            _isPlayerInZone = false;
        }
    }

    private void OnGUI()
    {
        if (!_isPlayerInZone || autoTriggerOnEnter || string.IsNullOrWhiteSpace(sceneToLoad))
        {
            return;
        }

        if (_promptStyle == null)
        {
            _promptStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 20,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _promptStyle.normal.textColor = Color.white;
        }

        float width = 300f;
        float height = 42f;
        Rect rect = new Rect((Screen.width - width) * 0.5f, Screen.height - 90f, width, height);
        GUI.Box(rect, promptText, _promptStyle);
    }

    private static bool IsPlayer(Collider2D other)
    {
        return other != null && other.GetComponentInParent<PlayerController>() != null;
    }
}
