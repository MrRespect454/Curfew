using UnityEngine;

/// <summary>
/// Экран поражения. Не меняет timeScale напрямую — это делает GameManager,
/// чтобы состояние игры оставалось единым.
/// </summary>
public class GameOverManager : MonoBehaviour
{
    public static GameOverManager Instance { get; private set; }

    [Header("Ссылки UI")]
    public GameObject gameOverPanel;

    [Header("Сцена выбора уровня")]
    public string levelSelectSceneName = "LevelSelect";

    private void Awake()
    {
        Time.timeScale = 1f;

        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    public void ShowGameOver()
    {
        if (GameManager.Instance != null &&
            GameManager.Instance.CurrentState == GameManager.GameState.GameOver)
        {
            return;
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.SetState(GameManager.GameState.GameOver);
        }
        else
        {
            Time.timeScale = 0f;
        }

        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(true);
        }
    }

    public void RestartLevel()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.RestartLevel();
            return;
        }

        Time.timeScale = 1f;
        SceneManagerEx.ReloadCurrentScene();
    }

    public void GoToLevelSelect()
    {
        Time.timeScale = 1f;

        if (SceneManagerEx.TryLoad(levelSelectSceneName, null))
        {
            return;
        }

        Debug.LogWarning(
            $"[GameOverManager] Сцена выбора уровня '{levelSelectSceneName}' не настроена. " +
            "Перезапускаю текущий уровень.");
        SceneManagerEx.ReloadCurrentScene();
    }
}
