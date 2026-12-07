using UnityEngine;

/// <summary>
/// Шаги игрока: определение поверхности под ногами и публикация шума
/// в NoiseSystem. Работает по накопленной дистанции, а не по таймеру,
/// поэтому частота шагов автоматически зависит от скорости.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class FootstepAudioSystem : MonoBehaviour
{
    [Header("Ссылки")]
    [SerializeField] private Rigidbody2D body;
    [SerializeField] private PlayerController controller;
    [SerializeField] private AudioSource stepSource;

    [Header("Профили поверхностей")]
    [Tooltip("Профиль по умолчанию, если под ногами нет SurfaceZone.")]
    [SerializeField] private SurfaceProfile fallbackProfile;

    [Header("Клипы (индекс = SurfaceType)")]
    [SerializeField] private AudioClip[] surfaceStepClips = new AudioClip[5];
    [SerializeField] private AudioClip creakClip;

    [Header("Шаги")]
    [Tooltip("Дистанция между шагами в метрах.")]
    [SerializeField, Min(0.1f)] private float stepDistance = 0.8f;

    [Tooltip("Как часто перепроверять поверхность под ногами.")]
    [SerializeField, Min(0.05f)] private float surfaceCheckInterval = 0.15f;

    [Tooltip("Смещение точки проверки вниз — на уровень стоп.")]
    [SerializeField] private Vector2 footOffset = new Vector2(0f, -0.2f);

    [SerializeField] private LayerMask surfaceLayerMask = ~0;
    [SerializeField, Range(0f, 1f)] private float stepVolume = 0.6f;

    private ContactFilter2D _surfaceFilter;
    private readonly Collider2D[] _surfaceBuffer = new Collider2D[4];

    private SurfaceProfile _currentProfile;
    private Vector2 _lastPosition;
    private float _distanceAccumulator;
    private float _surfaceTimer;
    private float _creakCooldownTimer;

    /// <summary>Профиль под ногами. Читают SurfaceMovementModifier и отладка.</summary>
    public SurfaceProfile CurrentProfile => _currentProfile;

    /// <summary>Скользит ли текущая поверхность.</summary>
    public bool IsSlippery => _currentProfile != null && _currentProfile.Slippery;

    private void Awake()
    {
        if (body == null)
        {
            body = GetComponent<Rigidbody2D>();
        }

        if (controller == null)
        {
            controller = GetComponent<PlayerController>();
        }

        _surfaceFilter = new ContactFilter2D();
        _surfaceFilter.useTriggers = true;
        _surfaceFilter.SetLayerMask(surfaceLayerMask);

        _lastPosition = body.position;
    }

    private void Update()
    {
        if (body == null)
        {
            return;
        }

        if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameManager.GameState.Gameplay)
        {
            return;
        }

        // В укрытии игрок не двигается и не шумит.
        if (controller != null && controller.IsHidden)
        {
            _distanceAccumulator = 0f;
            _lastPosition = body.position;
            return;
        }

        Vector2 position = body.position;
        _distanceAccumulator += Vector2.Distance(position, _lastPosition);
        _lastPosition = position;

        if (_surfaceTimer > 0f)
        {
            _surfaceTimer -= Time.deltaTime;
        }
        else
        {
            RefreshSurface(position);
            _surfaceTimer = surfaceCheckInterval;
        }

        if (_creakCooldownTimer > 0f)
        {
            _creakCooldownTimer -= Time.deltaTime;
        }

        if (_distanceAccumulator < stepDistance)
        {
            return;
        }

        _distanceAccumulator = 0f;
        EmitStep(position);
    }

    /// <summary>
    /// Определение поверхности под ногами: буферизованный OverlapPoint,
    /// первый найденный SurfaceZone побеждает.
    /// </summary>
    private void RefreshSurface(Vector2 position)
    {
        int count = Physics2D.OverlapPoint(position + footOffset, _surfaceFilter, _surfaceBuffer);

        for (int i = 0; i < count; i++)
        {
            Collider2D collider = _surfaceBuffer[i];
            if (collider == null)
            {
                continue;
            }

            SurfaceZone zone = collider.GetComponentInParent<SurfaceZone>();
            if (zone != null && zone.Profile != null)
            {
                _currentProfile = zone.Profile;
                return;
            }
        }

        _currentProfile = fallbackProfile;
    }

    private void EmitStep(Vector2 position)
    {
        SurfaceProfile profile = _currentProfile;
        if (profile == null)
        {
            return;
        }

        float speed = body.linearVelocity.magnitude;
        float runThreshold = controller != null ? controller.walkSpeed + 0.75f : 4.75f;
        bool isLoud = speed >= runThreshold;

        NoiseSystem.Emit(new NoiseEvent(
            position,
            profile.GetNoiseRadius(isLoud),
            NoiseSource.Player,
            false));

        PlayClip(profile.Type, isLoud);

        // Скрип проверяется на каждом шаге, но с cooldown из профиля.
        if (_creakCooldownTimer <= 0f && profile.CanCreak && Random.value < profile.CreakChance)
        {
            _creakCooldownTimer = profile.CreakCooldown;

            NoiseSystem.Emit(new NoiseEvent(
                position,
                profile.CreakRadius,
                NoiseSource.Creak,
                true));

            if (stepSource != null && creakClip != null)
            {
                stepSource.PlayOneShot(creakClip, stepVolume);
            }
        }
    }

    private void PlayClip(SurfaceType type, bool isLoud)
    {
        if (stepSource == null || surfaceStepClips == null)
        {
            return;
        }

        int index = (int)type;
        if (index < 0 || index >= surfaceStepClips.Length)
        {
            return;
        }

        AudioClip clip = surfaceStepClips[index];
        if (clip != null)
        {
            stepSource.PlayOneShot(clip, isLoud ? stepVolume : stepVolume * 0.6f);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere((Vector2)transform.position + footOffset, 0.1f);
    }
}
