using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Глобальное состояние игры. Живёт между сценами и управляет timeScale.
/// Здесь же происходит применение точки спавна после загрузки сцены.
/// </summary>
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    public enum GameState
    {
        Gameplay,
        Pause,
        GameOver
    }

    public GameState CurrentState { get; private set; }

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded += OnSceneLoaded;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void Start()
    {
        SetState(GameState.Gameplay);
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Instance = null;
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        SetState(GameState.Gameplay);
        PlayerSpawner.ApplySpawn();
    }

    public void SetState(GameState newState)
    {
        CurrentState = newState;

        switch (CurrentState)
        {
            case GameState.Gameplay:
                Time.timeScale = 1f;
                break;

            case GameState.Pause:
                Time.timeScale = 0f;
                break;

            case GameState.GameOver:
                Time.timeScale = 0f;
                break;
        }
    }

    public void RestartLevel()
    {
        SetState(GameState.Gameplay);

        if (!SceneManagerEx.ReloadCurrentScene())
        {
            Debug.LogError("[GameManager] Не удалось перезапустить текущую сцену. Проверьте Build Settings.");
        }
    }
}
