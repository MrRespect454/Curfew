using UnityEngine;

/// <summary>
/// Источник шума. Нужен, чтобы слушатели могли по-разному реагировать
/// на шаги игрока, скрип паркета или приманку.
/// </summary>
public enum NoiseSource
{
    Player,
    Decoy,
    Creak,
    Door,
    FuseBox
}

/// <summary>
/// Одноразовый импульс шума. Структура, а не класс: передаётся через `in`,
/// поэтому не создаёт мусора в куче при каждом шаге.
/// </summary>
public readonly struct NoiseEvent
{
    public readonly Vector2 Position;
    public readonly float BaseRadius;
    public readonly NoiseSource Source;
    public readonly bool IsCreak;

    public NoiseEvent(Vector2 position, float baseRadius, NoiseSource source, bool isCreak)
    {
        Position = position;
        BaseRadius = baseRadius;
        Source = source;
        IsCreak = isCreak;
    }
}

/// <summary>
/// Контракт слушателя шума. Реализуется врагами и любыми NPC,
/// которые должны реагировать на акустические события.
/// </summary>
public interface INoiseListener
{
    void OnNoiseHeard(in NoiseEvent noise);
}
