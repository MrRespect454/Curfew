using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Ставит игрока в точку спавна после загрузки сцены.
/// Компонент в сцене больше не обязателен: GameManager вызывает ApplySpawn() централизованно.
/// </summary>
public class PlayerSpawner : MonoBehaviour
{
    private void Start()
    {
        // Страховка для запуска сцены без GameManager (например, точечный Play Mode).
        if (GameManager.Instance == null)
        {
            ApplySpawn();
        }
    }

    public static bool ApplySpawn()
    {
        PlayerController player = Object.FindAnyObjectByType<PlayerController>();
        if (player == null)
        {
            return false;
        }

        string requestedPointId = SceneManagerEx.ConsumePendingSpawnId();

        PlayerSpawnPoint[] allPoints = Object.FindObjectsByType<PlayerSpawnPoint>(FindObjectsInactive.Exclude);
        if (allPoints == null || allPoints.Length == 0)
        {
            if (!string.IsNullOrEmpty(requestedPointId))
            {
                Debug.LogWarning($"[PlayerSpawner] В сцене нет PlayerSpawnPoint, запрос '{requestedPointId}' потерян.");
            }
            return false;
        }

        PlayerSpawnPoint targetPoint = null;

        if (!string.IsNullOrEmpty(requestedPointId))
        {
            for (int i = 0; i < allPoints.Length; i++)
            {
                if (allPoints[i] != null && allPoints[i].pointName == requestedPointId)
                {
                    targetPoint = allPoints[i];
                    break;
                }
            }

            if (targetPoint == null)
            {
                Debug.LogWarning(
                    $"[PlayerSpawner] Точка '{requestedPointId}' не найдена в сцене " +
                    $"'{SceneManager.GetActiveScene().name}'. Использую точку по умолчанию.");
            }
        }

        if (targetPoint == null)
        {
            for (int i = 0; i < allPoints.Length; i++)
            {
                if (allPoints[i] != null && allPoints[i].isDefaultStart)
                {
                    targetPoint = allPoints[i];
                    break;
                }
            }
        }

        if (targetPoint == null)
        {
            targetPoint = allPoints[0];
        }

        if (targetPoint == null)
        {
            return false;
        }

        player.transform.position = targetPoint.transform.position;

        Rigidbody2D playerBody = player.GetComponent<Rigidbody2D>();
        if (playerBody != null)
        {
            playerBody.linearVelocity = Vector2.zero;
            playerBody.angularVelocity = 0f;
        }

        return true;
    }
}
