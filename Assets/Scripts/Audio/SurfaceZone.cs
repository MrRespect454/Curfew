using UnityEngine;

/// <summary>
/// Маркер поверхности на полу. Вешается на объект с коллайдером
/// (тайлмап/деколь) и указывает, какой профиль шума использовать.
/// Сам по себе ничего не считает — только отдаёт данные.
/// </summary>
[DisallowMultipleComponent]
public class SurfaceZone : MonoBehaviour
{
    [SerializeField] private SurfaceProfile profile;

    public SurfaceProfile Profile => profile;

    /// <summary>
    /// Позволяет Editor-инструментам и спавнерам выставлять профиль программно.
    /// </summary>
    public void SetProfile(SurfaceProfile newProfile)
    {
        profile = newProfile;
    }
}
