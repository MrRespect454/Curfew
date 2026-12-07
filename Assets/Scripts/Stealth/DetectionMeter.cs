using UnityEngine;

/// <summary>
/// Шкала обнаружения врага (0..1). Не MonoBehaviour: это чистая модель,
/// которую сериализует EnemyVision и рисует UI.
///
/// Формула из ARCHITECTURE.md §3.2:
/// fillRate = baseFillRate * distanceFactor * lightFactor * motionFactor
/// </summary>
[System.Serializable]
public class DetectionMeter
{
    [Tooltip("Скорость заполнения в секунду при идеальных условиях (вблизи, при свете, бегом).")]
    [SerializeField, Range(0.05f, 5f)] private float baseFillRate = 0.6f;

    [Tooltip("За сколько секунд шкала полностью гаснет вне поля зрения.")]
    [SerializeField, Range(1f, 15f)] private float memoryTime = 4f;

    private float _value;

    /// <summary>Текущее значение 0..1.</summary>
    public float Value => _value;

    /// <summary>Шкала заполнена — враг переходит в Chase.</summary>
    public bool IsFull => _value >= 1f;

    /// <summary>Шкала пуста — враг окончательно теряет игрока.</summary>
    public bool IsEmpty => _value <= 0f;

    public float BaseFillRate => baseFillRate;
    public float MemoryTime => memoryTime;

    /// <summary>
    /// Заполнение за кадр/тик. Все множители уже посчитаны вызывающим кодом.
    /// </summary>
    public void Tick(float deltaTime, float distanceFactor, float lightFactor, float motionFactor)
    {
        float fillRate = baseFillRate * distanceFactor * lightFactor * motionFactor;
        _value = Mathf.Clamp01(_value + fillRate * deltaTime);
    }

    /// <summary>
    /// Затухание вне поля зрения. Полный сброс занимает memoryTime секунд.
    /// </summary>
    public void Decay(float deltaTime)
    {
        float decayRate = 1f / Mathf.Max(0.01f, memoryTime);
        _value = Mathf.Clamp01(_value - decayRate * deltaTime);
    }

    /// <summary>Мгновенное обнаружение (ближняя зона 180°/2 м).</summary>
    public void FillInstant()
    {
        _value = 1f;
    }

    public void Reset()
    {
        _value = 0f;
    }
}
