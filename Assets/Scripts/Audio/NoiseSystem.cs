using UnityEngine;

/// <summary>
/// Центральный обработчик акустики. Единственная точка, которая публикует
/// NoiseEvent и решает, кто его услышал.
///
/// Ключевые требования производительности (ARCHITECTURE.md, §2.6 и §6.2):
///  * буферы Collider2D[]/RaycastHit2D[] создаются один раз в полях класса;
///  * используются буферизованные перегрузки Physics2D (OverlapCircle + Raycast)
///    с ContactFilter2D — прямых аллокаций в горячем пути нет;
///  * NoiseEvent — struct, передаётся через `in`.
/// </summary>
public class NoiseSystem : MonoBehaviour
{
    [Header("Слои")]
    [Tooltip("Слой Obstacle (стены). Каждая стена ослабляет звук.")]
    [SerializeField] private LayerMask obstacleLayer;

    [Tooltip("Слой, на котором висят слушатели (враги). Пусто — искать по всем слоям.")]
    [SerializeField] private LayerMask listenerLayerMask = ~0;

    [Header("Ослабление стенами")]
    [Tooltip("0.4 — каждая стена режет звук на 60% (радиус умножается на 0.4).")]
    [SerializeField, Range(0.1f, 1f)] private float wallAttenuation = 0.4f;

    [Tooltip("Максимум стен, учитываемых в расчёте. Защита от шума в узких коридорах.")]
    [SerializeField, Range(0, 8)] private int maxWalls = 4;

    [Header("Диагностика")]
    [SerializeField] private bool logNoise;

    // Буферы фиксированного размера: ни одного new в Update/шаге.
    private readonly Collider2D[] _listenerBuffer = new Collider2D[32];
    private readonly INoiseListener[] _uniqueListeners = new INoiseListener[32];
    private readonly RaycastHit2D[] _wallBuffer = new RaycastHit2D[8];

    private ContactFilter2D _listenerFilter;
    private ContactFilter2D _wallFilter;

    public static NoiseSystem Instance { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("[NoiseSystem] В сцене больше одного NoiseSystem — лишний отключён.", this);
            enabled = false;
            return;
        }

        Instance = this;

        _listenerFilter = new ContactFilter2D();
        _listenerFilter.useTriggers = false;
        _listenerFilter.SetLayerMask(listenerLayerMask);

        _wallFilter = new ContactFilter2D();
        _wallFilter.useTriggers = false;
        _wallFilter.SetLayerMask(obstacleLayer);
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <summary>
    /// Публикация шума без ссылки на экземпляр. Если в сцене нет NoiseSystem,
    /// вызов тихо игнорируется — сцена не падает.
    /// </summary>
    public static void Emit(in NoiseEvent noise)
    {
        if (Instance != null)
        {
            Instance.EmitNoise(in noise);
        }
    }

    /// <summary>
    /// Рассчитать, кто услышал шум, и разослать событие слушателям.
    /// </summary>
    public void EmitNoise(in NoiseEvent noise)
    {
        if (noise.BaseRadius <= 0f)
        {
            return;
        }

        int listenerCount = Physics2D.OverlapCircle(
            noise.Position,
            noise.BaseRadius,
            _listenerFilter,
            _listenerBuffer);

        if (listenerCount <= 0)
        {
            return;
        }

        int uniqueCount = 0;

        for (int i = 0; i < listenerCount; i++)
        {
            Collider2D collider = _listenerBuffer[i];
            if (collider == null)
            {
                continue;
            }

            INoiseListener listener = collider.GetComponentInParent<INoiseListener>();
            if (listener == null || ContainsListener(listener, uniqueCount))
            {
                continue;
            }

            // Один враг может иметь несколько коллайдеров — реагируем один раз.
            if (uniqueCount < _uniqueListeners.Length)
            {
                _uniqueListeners[uniqueCount] = listener;
                uniqueCount++;
            }

            if (!CanHear(listener, in noise))
            {
                continue;
            }

            if (logNoise)
            {
                Debug.Log($"[NoiseSystem] {noise.Source} услышан: {((Component)listener).name}", this);
            }

            listener.OnNoiseHeard(in noise);
        }
    }

    /// <summary>
    /// Проверка слышимости конкретного слушателя с учётом стен.
    /// </summary>
    private bool CanHear(INoiseListener listener, in NoiseEvent noise)
    {
        Component component = listener as Component;
        if (component == null)
        {
            return false;
        }

        Vector2 listenerPosition = component.transform.position;
        Vector2 toNoise = noise.Position - listenerPosition;
        float distance = toNoise.magnitude;

        if (distance > noise.BaseRadius)
        {
            return false;
        }

        if (distance <= 0.01f)
        {
            return true;
        }

        // НеAlloc-рейкаст: считаем стены между слушателем и источником звука.
        int wallHits = Physics2D.Raycast(
            listenerPosition,
            toNoise / distance,
            _wallFilter,
            _wallBuffer,
            distance);

        int walls = Mathf.Min(wallHits, maxWalls);
        float effectiveRadius = noise.BaseRadius * Mathf.Pow(wallAttenuation, walls);

        return distance <= effectiveRadius;
    }

    private bool ContainsListener(INoiseListener listener, int count)
    {
        for (int i = 0; i < count; i++)
        {
            if (ReferenceEquals(_uniqueListeners[i], listener))
            {
                return true;
            }
        }

        return false;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.6f, 0f, 0.35f);
        Gizmos.DrawWireSphere(transform.position, 2f);
    }
}
