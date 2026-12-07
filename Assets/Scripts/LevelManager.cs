using UnityEngine;

/// <summary>
/// Совместимость со старым API LevelManager.targetSpawnPoint.
/// Реальное хранение перенесено в SceneManagerEx, чтобы не было двух источников истины.
/// </summary>
public static class LevelManager
{
    public static string targetSpawnPoint
    {
        get => SceneManagerEx.PendingSpawnId;
        set => SceneManagerEx.PendingSpawnId = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
