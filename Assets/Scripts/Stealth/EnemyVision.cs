using UnityEngine;

/// <summary>
/// Конус видимости врага и шкала обнаружения.
///
/// Две зоны (ARCHITECTURE.md §3.1):
///  * ближняя: 180° / 2 м — мгновенная поимка (шкала заполняется сразу);
///  * дальняя: 60° / 7–10 м — плавное заполнение Detection Meter.
///
/// Стены слоя Obstacle блокируют зрение буферизованным Raycast.
/// Модуль не управляет движением: он только сообщает WatchmanAI,
/// что игрок замечен или потерян.
/// </summary>
[RequireComponent(typeof(WatchmanAI))]
[RequireComponent(typeof(Rigidbody2D))]
public class EnemyVision : MonoBehaviour
{
    [Header("Ссылки")]
    [SerializeField] private Transform player;
    [Tooltip("Слой Obstacle: стены, мебель, двери.")]
    [SerializeField] private LayerMask obstacleLayer;

    [Header("Ближняя зона — мгновенная поимка")]
    [SerializeField, Min(0f)] private float nearRadius = 2f;
    [SerializeField, Range(10f, 360f)] private float nearAngle = 180f;

    [Header("Дальний конус — заполнение шкалы")]
    [SerializeField, Min(0f)] private float farRadius = 8f;
    [SerializeField, Range(10f, 360f)] private float farAngle = 60f;

    [Header("Detection Meter")]
    [SerializeField] private DetectionMeter meter = new DetectionMeter();

    [Header("Множители обнаружения")]
    [Tooltip("Падение скорости заполнения на границе дальнего конуса.")]
    [SerializeField, Range(0f, 1f)] private float minDistanceFactor = 0.3f;

    [Tooltip("Множитель при выключенном свете (FuseBox).")]
    [SerializeField, Range(0f, 1f)] private float darknessFactor = 0.4f;

    [SerializeField, Range(0f, 1f)] private float walkMotionFactor = 0.7f;
    [SerializeField, Range(0f, 1f)] private float sneakMotionFactor = 0.4f;

    [Header("Отладка")]
    [SerializeField] private bool drawGizmos = true;

    private WatchmanAI _watchman;
    private PlayerController _playerController;
    private Rigidbody2D _playerBody;

    private ContactFilter2D _wallFilter;
    private readonly RaycastHit2D[] _wallBuffer = new RaycastHit2D[4];

    // 1 = свет включён. FuseBox выставит 0, и обнаружение замедлится.
    private float _lightFactor = 1f;

    // _sawPlayer — враг хоть раз видел игрока и ещё не «забыл» его.
    // Отдельный флаг нужен, потому что CanSeePlayerNow сбрасывается каждый кадр,
    // а шкала гаснет несколько секунд.
    private bool _sawPlayer;
    private bool _lostNotified;

    /// <summary>Враг видит игрока прямо сейчас (без учёта шкалы).</summary>
    public bool CanSeePlayerNow { get; private set; }

    /// <summary>Игрок в ближней зоне 180°/2 м.</summary>
    public bool PlayerInNearZone { get; private set; }

    public DetectionMeter Meter => meter;
    public WatchmanAI Watchman => _watchman;

    private void Awake()
    {
        _watchman = GetComponent<WatchmanAI>();

        if (player == null)
        {
            GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
            if (playerObject != null)
            {
                player = playerObject.transform;
            }
        }

        if (player != null)
        {
            _playerController = player.GetComponent<PlayerController>();
            _playerBody = player.GetComponent<Rigidbody2D>();
        }

        _wallFilter = new ContactFilter2D();
        _wallFilter.useTriggers = false;
        _wallFilter.SetLayerMask(obstacleLayer);
    }

    private void Update()
    {
        if (player == null || _watchman == null)
        {
            return;
        }

        if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameManager.GameState.Gameplay)
        {
            return;
        }

        // Пока вахтёрша «приходит в себя» после спавна, она никого не видит.
        if (_watchman.IsSpawnImmune)
        {
            return;
        }

        // Игрок в укрытии невидим; если HideSpot скомпрометирован,
        // враг получает команду сам (см. HideSpot).
        if (_playerController != null && _playerController.IsHidden)
        {
            CanSeePlayerNow = false;
            PlayerInNearZone = false;
            Decay();
            return;
        }

        Vector2 enemyPosition = transform.position;
        Vector2 toPlayer = (Vector2)player.position - enemyPosition;
        float distance = toPlayer.magnitude;

        PlayerInNearZone = false;
        CanSeePlayerNow = false;

        if (distance <= Mathf.Max(nearRadius, farRadius) && distance > 0.01f)
        {
            Vector2 direction = toPlayer / distance;
            float angle = Vector2.Angle(_watchman.FacingDirection, direction);

            bool hasLineOfSight = HasLineOfSight(enemyPosition, direction, distance);

            if (hasLineOfSight && distance <= nearRadius && angle <= nearAngle * 0.5f)
            {
                PlayerInNearZone = true;
                CanSeePlayerNow = true;
                _sawPlayer = true;
                _lostNotified = false;
                meter.FillInstant();
                _watchman.NotifySighted(player.position);
                return;
            }

            if (hasLineOfSight && distance <= farRadius && angle <= farAngle * 0.5f)
            {
                CanSeePlayerNow = true;
                _sawPlayer = true;
                _lostNotified = false;

                if (!meter.IsFull)
                {
                    meter.Tick(Time.deltaTime, GetDistanceFactor(distance), GetLightFactor(), GetMotionFactor());

                    if (meter.IsFull)
                    {
                        _watchman.NotifySighted(player.position);
                    }
                }

                return;
            }
        }

        Decay();
    }

    /// <summary>
    /// Вне поля зрения шкала гаснет за memoryTime, после чего враг
    /// официально теряет игрока и уходит в Search.
    /// </summary>
    private void Decay()
    {
        CanSeePlayerNow = false;
        PlayerInNearZone = false;
        meter.Decay(Time.deltaTime);

        // «Забывание» срабатывает один раз: шкала дошла до нуля,
        // и враг официально теряет игрока.
        if (_sawPlayer && !_lostNotified && meter.IsEmpty)
        {
            _lostNotified = true;
            _sawPlayer = false;
            _watchman.NotifyLostPlayer();
        }
    }

    private bool HasLineOfSight(Vector2 origin, Vector2 direction, float distance)
    {
        int hits = Physics2D.Raycast(origin, direction, _wallFilter, _wallBuffer, distance);
        return hits == 0;
    }

    private float GetDistanceFactor(float distance)
    {
        float t = farRadius > 0.01f ? Mathf.Clamp01(distance / farRadius) : 1f;
        return Mathf.Lerp(1f, minDistanceFactor, t);
    }

    private float GetMotionFactor()
    {
        if (_playerBody == null)
        {
            return walkMotionFactor;
        }

        float speed = _playerBody.linearVelocity.magnitude;
        float walkSpeed = _playerController != null ? _playerController.walkSpeed : 4f;
        float sprintSpeed = _playerController != null ? _playerController.sprintSpeed : 6.5f;
        float sneakSpeed = _playerController != null ? _playerController.sneakSpeed : 1f;

        if (speed >= (walkSpeed + sprintSpeed) * 0.5f)
        {
            return 1f;
        }

        if (speed <= sneakSpeed + 0.1f)
        {
            return sneakMotionFactor;
        }

        return walkMotionFactor;
    }

    private float GetLightFactor()
    {
        return Mathf.Approximately(_lightFactor, 1f) ? 1f : Mathf.Lerp(darknessFactor, 1f, _lightFactor);
    }

    /// <summary>
    /// Внешнее управление освещением: 1 — светло, 0 — темно.
    /// Вызывает FuseBox при отключении питания.
    /// </summary>
    public void SetLightLevel(float normalizedLight)
    {
        _lightFactor = Mathf.Clamp01(normalizedLight);
    }

    /// <summary>
    /// Сброс шкалы (перезапуск уровня).
    /// </summary>
    public void ResetDetection()
    {
        meter.Reset();
        _sawPlayer = false;
        _lostNotified = false;
        CanSeePlayerNow = false;
        PlayerInNearZone = false;
    }

    /// <summary>
    /// Рисует конусы в редакторе. Используется только для отладки,
    /// в рантайме ничего не стоит.
    /// </summary>
    private void OnDrawGizmosSelected()
    {
        if (!drawGizmos)
        {
            return;
        }

        Vector3 origin = transform.position;
        Vector2 facing = Application.isPlaying && _watchman != null ? _watchman.FacingDirection : (Vector2)transform.right;

        Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.8f);
        Gizmos.DrawWireSphere(origin, nearRadius);
        DrawCone(origin, facing, nearRadius, nearAngle);

        Gizmos.color = new Color(1f, 0.9f, 0.2f, 0.8f);
        Gizmos.DrawWireSphere(origin, farRadius);
        DrawCone(origin, facing, farRadius, farAngle);
    }

    private static void DrawCone(Vector3 origin, Vector2 facing, float radius, float angle)
    {
        float halfAngle = angle * 0.5f;
        Vector3 left = Quaternion.Euler(0f, 0f, halfAngle) * (Vector3)facing;
        Vector3 right = Quaternion.Euler(0f, 0f, -halfAngle) * (Vector3)facing;

        Gizmos.DrawLine(origin, origin + left * radius);
        Gizmos.DrawLine(origin, origin + right * radius);
    }
}
