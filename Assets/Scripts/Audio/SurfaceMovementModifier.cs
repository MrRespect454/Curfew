using UnityEngine;

/// <summary>
/// Применяет модификаторы движения текущей поверхности к игроку:
/// множитель скорости, ускорение и скольжение (мокрый кафель).
/// Данные берёт из SurfaceProfile через FootstepAudioSystem, чтобы
/// поверхность определялась в одном месте.
/// </summary>
[RequireComponent(typeof(FootstepAudioSystem))]
public class SurfaceMovementModifier : MonoBehaviour
{
    [Header("Значения по умолчанию (когда профиль не найден)")]
    [SerializeField, Range(0.2f, 1.5f)] private float defaultSpeedMultiplier = 1f;
    [SerializeField, Min(1f)] private float defaultAcceleration = 60f;

    private FootstepAudioSystem _footsteps;
    private PlayerController _controller;

    public float SpeedMultiplier
    {
        get
        {
            SurfaceProfile profile = _footsteps != null ? _footsteps.CurrentProfile : null;
            return profile != null ? profile.SpeedMultiplier : defaultSpeedMultiplier;
        }
    }

    public float Acceleration
    {
        get
        {
            SurfaceProfile profile = _footsteps != null ? _footsteps.CurrentProfile : null;
            return profile != null ? profile.Acceleration : defaultAcceleration;
        }
    }

    public bool IsSlippery
    {
        get
        {
            SurfaceProfile profile = _footsteps != null ? _footsteps.CurrentProfile : null;
            return profile != null && profile.Slippery;
        }
    }

    private void Awake()
    {
        _footsteps = GetComponent<FootstepAudioSystem>();
        _controller = GetComponent<PlayerController>();

        if (_controller != null)
        {
            _controller.MovementModifier = this;
        }
    }

    private void OnDestroy()
    {
        if (_controller != null && ReferenceEquals(_controller.MovementModifier, this))
        {
            _controller.MovementModifier = null;
        }
    }
}
