using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Единая точка входа для переходов между сценами.
/// Хранит отложенный ID точки спавна, проверяет наличие сцены в Build Settings
/// и защищает от двойной загрузки.
/// </summary>
public static class SceneManagerEx
{
    public static string PendingSpawnId { get; set; }

    public static bool IsLoading { get; private set; }

    /// <summary>
    /// Загружает сцену по имени и запоминает точку появления игрока.
    /// Возвращает false, если сцена недоступна или загрузка уже идёт.
    /// </summary>
    public static bool TryLoad(string sceneName, string spawnPointId)
    {
        if (string.IsNullOrWhiteSpace(sceneName))
        {
            Debug.LogWarning("[SceneManagerEx] Пустое имя сцены. Переход отменён.");
            return false;
        }

        string normalizedSceneName = sceneName.Trim();
        string normalizedSpawnId = string.IsNullOrWhiteSpace(spawnPointId)
            ? null
            : spawnPointId.Trim();

        if (IsLoading)
        {
            Debug.LogWarning($"[SceneManagerEx] Загрузка уже идёт. Запрос '{normalizedSceneName}' проигнорирован.");
            return false;
        }

        if (!Application.CanStreamedLevelBeLoaded(normalizedSceneName))
        {
            Debug.LogError(
                $"[SceneManagerEx] Сцена '{normalizedSceneName}' недоступна. " +
                "Добавьте её в Build Settings (File → Build Profiles → Scene List).");
            return false;
        }

        PendingSpawnId = normalizedSpawnId;
        IsLoading = true;

        AsyncOperation operation = SceneManager.LoadSceneAsync(normalizedSceneName);
        if (operation == null)
        {
            IsLoading = false;
            PendingSpawnId = null;
            Debug.LogError($"[SceneManagerEx] Unity не смогла начать загрузку сцены '{normalizedSceneName}'.");
            return false;
        }

        operation.completed += _ => IsLoading = false;
        return true;
    }

    public static bool ReloadCurrentScene()
    {
        Scene activeScene = SceneManager.GetActiveScene();
        PendingSpawnId = null;
        return TryLoad(activeScene.name, null);
    }

    /// <summary>
    /// Забирает отложенный ID точки спавна и очищает состояние.
    /// Повторный вызов возвращает null — это защищает от «залипшего» спавна.
    /// </summary>
    public static string ConsumePendingSpawnId()
    {
        string result = PendingSpawnId;
        PendingSpawnId = null;
        return result;
    }
}
