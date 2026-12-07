using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Вахтёрша: патруль, слух, зрение, погоня и поиск по дверям.
/// Все ссылки кэшируются в Awake, буферы поиска создаются один раз.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class WatchmanAI : MonoBehaviour, INoiseListener
{
    public enum WatchmanState
    {
        Patrol,
        Investigate,
        Chase,
        Search
    }

    [Header("Текущее состояние")]
    public WatchmanState currentState = WatchmanState.Patrol;

    [Header("Настройки скоростей")]
    public float patrolSpeed = 4f;
    public float chaseSpeed = 7f;
    public float searchSpeed = 4.5f;

    [Header("Точки патрулирования")]
    public Transform pointA;
    public Transform pointB;

    [Header("Зрение и стена")]
    public Transform player;
    public float sightDistance = 8f;
    public LayerMask obstacleLayer;
    public float catchRadius = 0.3f;

    [Header("Поиск и двери")]
    public int maxDoorsToCheck = 3;
    public float timeToKnock = 2f;

    [Header("Безопасная зона (комната игрока)")]
    public bool isPlayerInOwnRoom = false;

    [Header("Слух и стена")]
    public float hearingRadius = 6f;
    [Range(0.05f, 1f)]
    [Tooltip("1 = стена не глушит, 0.4 = звук ослабляется на 60% за каждой стеной")]
    public float wallSoundAttenuation = 0.4f;

    private Rigidbody2D _rb;
    private PlayerController _playerController;
    private Rigidbody2D _playerRb;
    private EnemyVision _enemyVision;
    private int _playerLayerMask;
    private ContactFilter2D _hearingFilter;

    private float _spawnImmunityTimer = 0.5f;
    private Vector2 _facingDirection = Vector2.right;
    private Vector3 _lastKnownPlayerPosition;

    private Transform _patrolTarget;
    private int _checkedDoorsCount;
    private bool _isExecutingAction;
    private Transform _currentTarget;

    private readonly List<Transform> _doors = new List<Transform>(64);
    private readonly List<Transform> _searchPlan = new List<Transform>(8);
    private readonly Collider2D[] _hearingBuffer = new Collider2D[16];
    private readonly RaycastHit2D[] _rayBuffer = new RaycastHit2D[16];

    private WaitForSeconds _knockWait;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
        _enemyVision = GetComponent<EnemyVision>();

        if (player != null)
        {
            _playerController = player.GetComponent<PlayerController>();
            _playerRb = player.GetComponent<Rigidbody2D>();
        }

        _playerLayerMask = LayerMask.GetMask("Player");
        if (_playerLayerMask == 0)
        {
            // Страховка для старых сцен: если слой ещё не создан, ищем по всем коллайдерам.
            _playerLayerMask = ~0;
        }

        _hearingFilter = new ContactFilter2D();
        _hearingFilter.useTriggers = true;
        _hearingFilter.SetLayerMask(_playerLayerMask);

        _knockWait = new WaitForSeconds(Mathf.Max(0.01f, timeToKnock));
    }

    private void Start()
    {
        RefreshDoorCache();

        if (pointA != null)
        {
            _patrolTarget = pointA;
        }
    }

    private void Update()
    {
        if (_spawnImmunityTimer > 0f)
        {
            _spawnImmunityTimer -= Time.deltaTime;
            return;
        }

        if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameManager.GameState.Gameplay)
        {
            if (_rb != null)
            {
                _rb.linearVelocity = Vector2.zero;
            }
            return;
        }

        UpdateFacingDirection();
        CheckCatchDistance();

        // Слух. Если в сцене есть NoiseSystem, шум приходит через INoiseListener
        // (OnNoiseHeard). Старый прямой расчёт остаётся фолбэком для сцен,
        // где NoiseSystem ещё не добавлен — постепенная миграция по §6.4.
        if (NoiseSystem.Instance == null)
        {
            CheckHearing();
        }

        // Зрение. С EnemyVision решение принимает шкала обнаружения:
        // в Chase враг переводится только когда DetectionMeter заполнен.
        bool canSeePlayer;
        if (_enemyVision != null)
        {
            canSeePlayer = _enemyVision.CanSeePlayerNow;
        }
        else
        {
            canSeePlayer = IsPlayerInSight();
            if (canSeePlayer && currentState != WatchmanState.Chase)
            {
                StartChase();
            }
        }

        if (_isExecutingAction)
        {
            if (_rb != null)
            {
                _rb.linearVelocity = Vector2.zero;
            }
            return;
        }

        switch (currentState)
        {
            case WatchmanState.Patrol:
                PatrolBehavior();
                break;
            case WatchmanState.Investigate:
                InvestigateBehavior();
                break;
            case WatchmanState.Chase:
                ChaseBehavior(canSeePlayer);
                break;
            case WatchmanState.Search:
                SearchBehavior();
                break;
        }
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        _isExecutingAction = false;

        if (_rb != null)
        {
            _rb.linearVelocity = Vector2.zero;
        }
    }

    // ================= НАПРАВЛЕНИЕ ВЗГЛЯДА =================

    private void UpdateFacingDirection()
    {
        if (_rb != null && _rb.linearVelocity.sqrMagnitude > 0.01f)
        {
            _facingDirection = _rb.linearVelocity.normalized;
        }
    }

    // ================= СЛУХ =================

    private void CheckHearing()
    {
        if (player == null || _playerController == null || _playerRb == null)
        {
            return;
        }

        if (_playerController.IsHidden)
        {
            return;
        }

        if (currentState == WatchmanState.Chase || currentState == WatchmanState.Search)
        {
            return;
        }

        float currentVelocity = _playerRb.linearVelocity.magnitude;
        if (currentVelocity <= _playerController.sneakSpeed + 0.1f)
        {
            return;
        }

        float currentNoiseRadius = currentVelocity > _playerController.walkSpeed + 0.1f
            ? hearingRadius * 1.5f
            : hearingRadius;

        // Буферизованный OverlapCircle: массив _hearingBuffer переиспользуется,
        // GC-мусора в Update нет. Это современная замена OverlapCircleNonAlloc.
        int count = Physics2D.OverlapCircle(
            (Vector2)transform.position,
            currentNoiseRadius,
            _hearingFilter,
            _hearingBuffer);

        bool playerFound = false;
        for (int i = 0; i < count; i++)
        {
            Collider2D hit = _hearingBuffer[i];
            if (hit == null)
            {
                continue;
            }

            if (hit.transform == player || hit.GetComponentInParent<PlayerController>() == _playerController)
            {
                playerFound = true;
                break;
            }
        }

        if (!playerFound)
        {
            return;
        }

        float distToPlayer = Vector2.Distance(transform.position, player.position);
        Vector2 directionToPlayer = ((Vector2)player.position - (Vector2)transform.position).normalized;

        // NonAlloc: считаем стены между игроком и вахтёршей, каждая режет звук на 60%.
        int wallHits = Physics2D.RaycastNonAlloc(
            (Vector2)transform.position,
            directionToPlayer,
            _rayBuffer,
            distToPlayer,
            obstacleLayer);

        float effectiveRadius = currentNoiseRadius * Mathf.Pow(Mathf.Clamp01(wallSoundAttenuation), wallHits);
        if (distToPlayer > effectiveRadius)
        {
            return;
        }

        _facingDirection = directionToPlayer;
        _lastKnownPlayerPosition = player.position;
        currentState = WatchmanState.Investigate;
    }

    // ================= ДВИЖЕНИЕ =================

    private void MoveSmartTowards(Vector3 targetPosition, float speed)
    {
        float distToTarget = Vector3.Distance(transform.position, targetPosition);
        if (distToTarget < 0.1f)
        {
            if (_rb != null)
            {
                _rb.linearVelocity = Vector2.zero;
            }
            return;
        }

        Vector2 dirToTarget = ((Vector2)targetPosition - (Vector2)transform.position).normalized;
        Vector3 destination = targetPosition;

        RaycastHit2D hitWall = Physics2D.Raycast(transform.position, dirToTarget, distToTarget, obstacleLayer);
        if (hitWall.collider != null)
        {
            Transform nearestDoor = FindNearestDoorTo(transform.position);
            if (nearestDoor != null && Vector3.Distance(transform.position, nearestDoor.position) > 0.1f)
            {
                destination = nearestDoor.position;
            }
        }

        Vector2 moveDir = ((Vector2)destination - (Vector2)transform.position).normalized;

        if (_rb != null)
        {
            _rb.linearVelocity = moveDir * speed;
        }
        else
        {
            transform.position = Vector3.MoveTowards(transform.position, destination, speed * Time.deltaTime);
        }
    }

    // ================= ПОВЕДЕНИЕ =================

    private void PatrolBehavior()
    {
        if (pointA == null || pointB == null)
        {
            return;
        }

        if (_patrolTarget == null)
        {
            _patrolTarget = pointA;
        }

        MoveSmartTowards(_patrolTarget.position, patrolSpeed);

        if (Vector3.Distance(transform.position, _patrolTarget.position) < 0.3f)
        {
            _patrolTarget = _patrolTarget == pointA ? pointB : pointA;
        }
    }

    private void InvestigateBehavior()
    {
        MoveSmartTowards(_lastKnownPlayerPosition, searchSpeed);

        if (Vector3.Distance(transform.position, _lastKnownPlayerPosition) < 0.8f)
        {
            StartSearch();
        }
    }

    private void ChaseBehavior(bool canSeePlayer)
    {
        if (player == null)
        {
            return;
        }

        if (canSeePlayer)
        {
            _lastKnownPlayerPosition = player.position;
            MoveSmartTowards(player.position, chaseSpeed);
        }
        else
        {
            MoveSmartTowards(_lastKnownPlayerPosition, chaseSpeed);

            if (Vector3.Distance(transform.position, _lastKnownPlayerPosition) < 1.2f)
            {
                StartSearch();
            }
        }
    }

    private void SearchBehavior()
    {
        if (_checkedDoorsCount >= maxDoorsToCheck)
        {
            currentState = WatchmanState.Patrol;
            return;
        }

        if (_currentTarget == null)
        {
            if (_searchPlan.Count > 0)
            {
                _currentTarget = _searchPlan[0];
                _searchPlan.RemoveAt(0);
            }
            else
            {
                currentState = WatchmanState.Patrol;
            }
        }
        else
        {
            MoveSmartTowards(_currentTarget.position, searchSpeed);

            if (Vector3.Distance(transform.position, _currentTarget.position) < 0.6f)
            {
                StartCoroutine(KnockAndCheckRoomRoutine());
            }
        }
    }

    // ================= ПОИМКА =================

    private bool CanCatchPlayer()
    {
        if (isPlayerInOwnRoom)
        {
            return currentState == WatchmanState.Chase || currentState == WatchmanState.Search;
        }

        return true;
    }

    private void CheckCatchDistance()
    {
        if (player == null || !CanCatchPlayer())
        {
            return;
        }

        if (Vector3.Distance(transform.position, player.position) <= catchRadius)
        {
            TriggerGameOver();
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (CanCatchPlayer() && IsPlayer(other))
        {
            TriggerGameOver();
        }
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (CanCatchPlayer() && IsPlayer(collision.collider))
        {
            TriggerGameOver();
        }
    }

    private bool IsPlayer(Component other)
    {
        if (other == null)
        {
            return false;
        }

        if (player != null && other.transform == player)
        {
            return true;
        }

        return other.GetComponentInParent<PlayerController>() != null;
    }

    private void TriggerGameOver()
    {
        if (GameManager.Instance != null && GameManager.Instance.CurrentState == GameManager.GameState.GameOver)
        {
            return;
        }

        if (GameOverManager.Instance != null)
        {
            GameOverManager.Instance.ShowGameOver();
            return;
        }

        GameOverManager manager = FindAnyObjectByType<GameOverManager>();
        if (manager != null)
        {
            manager.ShowGameOver();
        }
    }

    // ================= ЗРЕНИЕ =================

    private bool IsPlayerInSight()
    {
        if (player == null)
        {
            return false;
        }

        if (_playerController != null && _playerController.IsHidden)
        {
            return false;
        }

        if (isPlayerInOwnRoom && currentState != WatchmanState.Chase && currentState != WatchmanState.Search)
        {
            return false;
        }

        float distToPlayer = Vector3.Distance(transform.position, player.position);
        if (distToPlayer > sightDistance)
        {
            return false;
        }

        Vector2 directionToPlayer = ((Vector2)player.position - (Vector2)transform.position).normalized;

        // Сзади не видит: половина плоскости считается слепой зоной.
        if (Vector2.Dot(_facingDirection, directionToPlayer) < 0f)
        {
            return false;
        }

        RaycastHit2D hit = Physics2D.Raycast(transform.position, directionToPlayer, distToPlayer, obstacleLayer);
        return hit.collider == null;
    }

    // ================= ДВЕРИ И ПОИСК =================

    private void RefreshDoorCache()
    {
        _doors.Clear();

        GameObject[] doors = GameObject.FindGameObjectsWithTag("Door");
        for (int i = 0; i < doors.Length; i++)
        {
            if (doors[i] != null)
            {
                _doors.Add(doors[i].transform);
            }
        }
    }

    private Transform FindNearestDoorTo(Vector3 position)
    {
        Transform nearest = null;
        float minDist = float.PositiveInfinity;

        for (int i = 0; i < _doors.Count; i++)
        {
            Transform door = _doors[i];
            if (door == null)
            {
                continue;
            }

            float dist = Vector3.Distance(position, door.position);
            if (dist < minDist)
            {
                minDist = dist;
                nearest = door;
            }
        }

        return nearest;
    }

    private void CalculateRealRandomSearchPlan()
    {
        _searchPlan.Clear();
        _checkedDoorsCount = 0;
        _currentTarget = null;

        for (int i = 0; i < _doors.Count; i++)
        {
            if (_doors[i] != null)
            {
                _searchPlan.Add(_doors[i]);
            }
        }

        for (int i = 0; i < _searchPlan.Count; i++)
        {
            int randomIndex = Random.Range(i, _searchPlan.Count);
            Transform temp = _searchPlan[i];
            _searchPlan[i] = _searchPlan[randomIndex];
            _searchPlan[randomIndex] = temp;
        }

        int countToTake = Mathf.Min(maxDoorsToCheck, _searchPlan.Count);
        if (_searchPlan.Count > countToTake)
        {
            _searchPlan.RemoveRange(countToTake, _searchPlan.Count - countToTake);
        }
    }

    private IEnumerator KnockAndCheckRoomRoutine()
    {
        _isExecutingAction = true;

        if (_rb != null)
        {
            _rb.linearVelocity = Vector2.zero;
        }

        yield return _knockWait;

        _checkedDoorsCount++;
        _currentTarget = null;
        _isExecutingAction = false;
    }

    private void StartChase()
    {
        currentState = WatchmanState.Chase;
    }

    private void StartSearch()
    {
        currentState = WatchmanState.Search;
        CalculateRealRandomSearchPlan();
    }

    // ================= ВНЕШНИЕ СИСТЕМЫ (шум, зрение, укрытия) =================

    /// <summary>
    /// Текущее направление взгляда. Читает EnemyVision и HideSpot.
    /// </summary>
    public Vector2 FacingDirection => _facingDirection;

    /// <summary>
    /// Иммунитет после спавна: зрение не должно ловить игрока в первый кадр.
    /// </summary>
    public bool IsSpawnImmune => _spawnImmunityTimer > 0f;

    /// <summary>
    /// INoiseListener: импульс от NoiseSystem. Радиус и ослабление стенами
    /// уже посчитаны там, здесь только реакция AI.
    /// </summary>
    public void OnNoiseHeard(in NoiseEvent noise)
    {
        if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameManager.GameState.Gameplay)
        {
            return;
        }

        // Игрок в укрытии не шумит, а шум приманки/двери обрабатывается как есть.
        if (_playerController != null && _playerController.IsHidden)
        {
            return;
        }

        if (currentState == WatchmanState.Chase || currentState == WatchmanState.Search)
        {
            return;
        }

        _lastKnownPlayerPosition = noise.Position;
        _facingDirection = ((Vector2)noise.Position - (Vector2)transform.position).normalized;
        currentState = WatchmanState.Investigate;
    }

    /// <summary>
    /// EnemyVision сообщает, что шкала обнаружения заполнена.
    /// </summary>
    public void NotifySighted(Vector3 playerPosition)
    {
        _lastKnownPlayerPosition = playerPosition;
        _facingDirection = ((Vector2)playerPosition - (Vector2)transform.position).normalized;

        if (currentState != WatchmanState.Chase)
        {
            StartChase();
        }
    }

    /// <summary>
    /// Идти проверять точку (скомпрометированное укрытие, шум).
    /// В отличие от простого обновления lastKnown, принудительно переводит
    /// врага в Investigate — иначе после потери игрока он уйдёт в Search.
    /// </summary>
    public void InvestigatePoint(Vector3 position)
    {
        _lastKnownPlayerPosition = position;
        currentState = WatchmanState.Investigate;
    }

    /// <summary>
    /// Игрок окончательно потерян (шкала обнаружения упала до нуля).
    /// </summary>
    public void NotifyLostPlayer()
    {
        if (currentState == WatchmanState.Chase)
        {
            StartSearch();
        }
    }

    /// <summary>
    /// Видит ли враг конкретную точку: дистанция, полуплоскость 180°
    /// и отсутствие стен между точками.
    /// </summary>
    public bool CanSeePoint(Vector2 point)
    {
        Vector2 delta = point - (Vector2)transform.position;
        float distance = delta.magnitude;

        if (distance > sightDistance)
        {
            return false;
        }

        if (distance <= 0.01f)
        {
            return true;
        }

        Vector2 direction = delta / distance;

        if (Vector2.Dot(_facingDirection, direction) < 0f)
        {
            return false;
        }

        RaycastHit2D hit = Physics2D.Raycast(transform.position, direction, distance, obstacleLayer);
        return hit.collider == null;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, sightDistance);

        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, hearingRadius);
    }
}
