using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Тип укрытия. Влияет только на визуал/анимацию, правила одинаковые.
/// </summary>
public enum HideSpotType
{
    Wardrobe,
    Bed,
    Curtain
}

/// <summary>
/// Укрытие (шкаф, кровать, занавеска). Игрок входит/выходит по E.
///
/// Правила из ARCHITECTURE.md §3.3:
///  * внутри игрок не двигается, шум шагов = 0, спрайт полупрозрачный;
///  * если враг не в Chase — игрок не обнаруживается;
///  * если враг в Chase и видел вход — укрытие скомпрометировано,
///    враг подходит проверять;
///  * если враг в Chase, но вход не видел — теряет игрока и уходит в Search
///    (это делает WatchmanAI, когда перестаёт видеть игрока).
/// </summary>
[DisallowMultipleComponent]
public class HideSpot : MonoBehaviour
{
    [Header("Тип и точки")]
    [SerializeField] private HideSpotType hideSpotType = HideSpotType.Wardrobe;
    [Tooltip("Куда поставить игрока внутри укрытия. Пусто — остаётся на месте входа.")]
    [SerializeField] private Transform hidePoint;

    [Header("Ссылки")]
    [SerializeField] private Transform player;
    [Tooltip("Необязательная подсказка «Нажмите E». Показывается, когда игрок рядом.")]
    [SerializeField] private GameObject interactPrompt;

    [Header("Визуал")]
    [SerializeField, Range(0f, 1f)] private float hiddenAlpha = 0.35f;

    [Header("Проверка на компрометацию")]
    [Tooltip("Радиус поиска врагов, которые могли видеть вход.")]
    [SerializeField, Min(0f)] private float witnessRadius = 6f;
    [SerializeField] private LayerMask enemyLayerMask = ~0;

    private PlayerController _controller;
    private Rigidbody2D _body;
    private Collider2D[] _playerColliders;
    private SpriteRenderer[] _playerSprites;
    private Color[] _originalColors;

    private ContactFilter2D _enemyFilter;
    private readonly Collider2D[] _enemyBuffer = new Collider2D[8];

    private bool _playerInRange;

    public bool IsOccupied { get; private set; }
    public bool IsCompromised { get; private set; }
    public HideSpotType Type => hideSpotType;

    private void Awake()
    {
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
            _controller = player.GetComponent<PlayerController>();
            _body = player.GetComponent<Rigidbody2D>();
            _playerColliders = player.GetComponentsInChildren<Collider2D>();
            _playerSprites = player.GetComponentsInChildren<SpriteRenderer>();
            _originalColors = new Color[_playerSprites.Length];

            for (int i = 0; i < _playerSprites.Length; i++)
            {
                _originalColors[i] = _playerSprites[i].color;
            }
        }

        _enemyFilter = new ContactFilter2D();
        _enemyFilter.useTriggers = false;
        _enemyFilter.SetLayerMask(enemyLayerMask);

        SetPromptVisible(false);

        Collider2D ownCollider = GetComponent<Collider2D>();
        if (ownCollider == null)
        {
            Debug.LogWarning("[HideSpot] На объекте нет Collider2D — взаимодействие по E не сработает.", this);
        }
        else if (!ownCollider.isTrigger)
        {
            Debug.LogWarning("[HideSpot] Collider2D должен быть Is Trigger, иначе игрок в него не войдёт.", this);
        }
    }

    private void Update()
    {
        if (!_playerInRange && !IsOccupied)
        {
            return;
        }

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || !keyboard.eKey.wasPressedThisFrame)
        {
            return;
        }

        if (IsOccupied)
        {
            ExitHideSpot();
        }
        else
        {
            EnterHideSpot();
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!IsPlayer(other))
        {
            return;
        }

        _playerInRange = true;
        SetPromptVisible(!IsOccupied);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (!IsPlayer(other))
        {
            return;
        }

        _playerInRange = false;
        SetPromptVisible(false);
    }

    private bool IsPlayer(Collider2D other)
    {
        if (other == null || player == null)
        {
            return false;
        }

        return other.transform == player || other.GetComponentInParent<PlayerController>() != null;
    }

    /// <summary>
    /// Вход в укрытие: отключаем коллайдеры, физику, шум и делаем спрайт прозрачным.
    /// </summary>
    private void EnterHideSpot()
    {
        if (IsOccupied || player == null)
        {
            return;
        }

        IsOccupied = true;
        IsCompromised = false;
        SetPromptVisible(false);

        if (hidePoint != null)
        {
            player.position = hidePoint.position;
        }

        if (_body != null)
        {
            _body.linearVelocity = Vector2.zero;
            _body.simulated = false;
        }

        SetPlayerCollidersEnabled(false);

        if (_controller != null)
        {
            _controller.IsHidden = true;
        }

        SetPlayerAlpha(hiddenAlpha);

        CheckWitnessesOnEntry();
    }

    /// <summary>
    /// Выход: возвращаем всё как было.
    /// </summary>
    private void ExitHideSpot()
    {
        if (!IsOccupied)
        {
            return;
        }

        IsOccupied = false;
        IsCompromised = false;

        SetPlayerCollidersEnabled(true);

        if (_body != null)
        {
            _body.simulated = true;
            _body.linearVelocity = Vector2.zero;
        }

        if (_controller != null)
        {
            _controller.IsHidden = false;
        }

        SetPlayerAlpha(-1f);
        SetPromptVisible(_playerInRange);
    }

    /// <summary>
    /// Проверяем, видел ли кто-то из врагов вход. Срабатывает только для Chase:
    /// в остальных состояниях укрытие надёжное.
    /// </summary>
    private void CheckWitnessesOnEntry()
    {
        Vector3 spotPosition = hidePoint != null ? hidePoint.position : transform.position;
        int count = Physics2D.OverlapCircle(spotPosition, witnessRadius, _enemyFilter, _enemyBuffer);
        bool compromised = false;

        for (int i = 0; i < count; i++)
        {
            Collider2D collider = _enemyBuffer[i];
            if (collider == null)
            {
                continue;
            }

            WatchmanAI watchman = collider.GetComponentInParent<WatchmanAI>();
            if (watchman == null)
            {
                continue;
            }

            if (watchman.currentState != WatchmanAI.WatchmanState.Chase)
            {
                continue;
            }

            // Важно: проверяем именно момент входа, а не текущее состояние.
            if (!watchman.CanSeePoint(spotPosition))
            {
                continue;
            }

            compromised = true;
            watchman.InvestigatePoint(spotPosition);
        }

        IsCompromised = compromised;
    }

    private void SetPlayerCollidersEnabled(bool value)
    {
        if (_playerColliders == null)
        {
            return;
        }

        for (int i = 0; i < _playerColliders.Length; i++)
        {
            Collider2D collider = _playerColliders[i];
            if (collider != null)
            {
                collider.enabled = value;
            }
        }
    }

    /// <summary>
    /// alpha &lt; 0 — восстановить исходные цвета.
    /// </summary>
    private void SetPlayerAlpha(float alpha)
    {
        if (_playerSprites == null)
        {
            return;
        }

        for (int i = 0; i < _playerSprites.Length; i++)
        {
            SpriteRenderer sprite = _playerSprites[i];
            if (sprite == null)
            {
                continue;
            }

            Color color = alpha < 0f ? _originalColors[i] : new Color(
                _originalColors[i].r,
                _originalColors[i].g,
                _originalColors[i].b,
                Mathf.Min(_originalColors[i].a, alpha));

            sprite.color = color;
        }
    }

    private void SetPromptVisible(bool value)
    {
        if (interactPrompt != null && interactPrompt.activeSelf != value)
        {
            interactPrompt.SetActive(value);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.3f, 0.9f, 1f, 0.6f);
        Gizmos.DrawWireSphere(transform.position, witnessRadius);

        if (hidePoint != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(hidePoint.position, 0.2f);
        }
    }
}
