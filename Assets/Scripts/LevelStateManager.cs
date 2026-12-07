using UnityEngine;

/// <summary>
/// Состояние этажа/уровня для сценарных скриптов.
/// Пока хранится статически; позже сюда придут флаги затопления подвала и баррикад.
/// </summary>
public static class LevelStateManager
{
    public enum LevelState
    {
        Normal,
        BasementFlooded,
        FinalBarricades
    }

    public static LevelState Current { get; private set; } = LevelState.Normal;

    public static void Set(LevelState newState)
    {
        Current = newState;
        Debug.Log($"[LevelStateManager] Состояние уровня: {Current}");
    }

    public static void ResetToNormal()
    {
        Set(LevelState.Normal);
    }
}
