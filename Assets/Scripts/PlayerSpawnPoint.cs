using UnityEngine;

/// <summary>
/// Точка появления игрока. Имя должно совпадать с spawnPointOnNextScene у FloorTransition.
/// </summary>
public class PlayerSpawnPoint : MonoBehaviour
{
    [Header("Уникальный ID точки в сцене")]
    public string pointName;

    [Header("Стартовая точка по умолчанию")]
    public bool isDefaultStart;

    private void OnValidate()
    {
        if (!string.IsNullOrEmpty(pointName))
        {
            pointName = pointName.Trim();
        }
    }
}
