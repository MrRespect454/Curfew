using UnityEngine;

/// <summary>
/// Профиль поверхности: параметры шума шага и модификаторы движения.
/// Данные вынесены в ScriptableObject, чтобы геймдизайнер менял баланс
/// без правки кода и пересборки сцен.
/// </summary>
[CreateAssetMenu(fileName = "SurfaceProfile", menuName = "CURFEW/Surface Profile")]
public class SurfaceProfile : ScriptableObject
{
    [Header("Идентификация")]
    [SerializeField] private SurfaceType surfaceType = SurfaceType.Carpet;

    [Header("Радиус слышимости шага, метры")]
    [Tooltip("Ходьба и крадущийся шаг.")]
    [SerializeField, Min(0f)] private float quietRadius = 1.5f;

    [Tooltip("Бег.")]
    [SerializeField, Min(0f)] private float loudRadius = 4f;

    [Header("Скрип (советский паркет)")]
    [Tooltip("Вероятность скрипа на одном шаге. 0 — поверхность не скрипит.")]
    [SerializeField, Range(0f, 1f)] private float creakChance = 0f;

    [Tooltip("Радиус слышимости скрипа. Не зависит от режима движения.")]
    [SerializeField, Min(0f)] private float creakRadius = 0f;

    [Tooltip("Пауза между скрипами, чтобы не спамить агр каждый шаг.")]
    [SerializeField, Min(0f)] private float creakCooldown = 2f;

    [Header("Модификаторы движения")]
    [Tooltip("Множитель скорости игрока на этой поверхности.")]
    [SerializeField, Range(0.2f, 1.5f)] private float speedMultiplier = 1f;

    [Tooltip("Ускорение, м/с². Малое значение даёт инерцию (мокрый кафель).")]
    [SerializeField, Min(0.5f)] private float acceleration = 60f;

    [Tooltip("Скольжение: скорость меняется плавно, а не мгновенно.")]
    [SerializeField] private bool slippery = false;

    public SurfaceType Type => surfaceType;
    public float QuietRadius => quietRadius;
    public float LoudRadius => loudRadius;
    public float CreakChance => creakChance;
    public float CreakRadius => creakRadius;
    public float CreakCooldown => creakCooldown;
    public float SpeedMultiplier => speedMultiplier;
    public float Acceleration => acceleration;
    public bool Slippery => slippery;

    /// <summary>
    /// Радиус шума для конкретного режима движения.
    /// </summary>
    public float GetNoiseRadius(bool isLoud)
    {
        return isLoud ? loudRadius : quietRadius;
    }

    /// <summary>
    /// Есть ли у поверхности скрип с ненулевым радиусом.
    /// </summary>
    public bool CanCreak => creakChance > 0f && creakRadius > 0f;
}
