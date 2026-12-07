using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Управление игроком: чтение ввода, выбор скорости и движение через Rigidbody2D.
/// Все ссылки и клавиатура кэшируются, чтобы не искать компоненты каждый кадр.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class PlayerController : MonoBehaviour
{
    [Header("Movement Speeds")]
    public float sneakSpeed = 1f;
    public float walkSpeed = 4f;
    public float sprintSpeed = 6.5f;

    /// <summary>
    /// Флаг для укрытий (HideSpot). В укрытии игрок не двигается и не шумит.
    /// </summary>
    public bool IsHidden { get; set; }

    /// <summary>
    /// Модификатор поверхности (мокрый кафель и т.п.).
    /// Выставляется компонентом SurfaceMovementModifier в Awake.
    /// </summary>
    public SurfaceMovementModifier MovementModifier { get; set; }

    private Rigidbody2D _rb;
    private Keyboard _keyboard;
    private Vector2 _moveInput;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
    }

    private void Update()
    {
        _keyboard = Keyboard.current;
        if (_keyboard == null)
        {
            _moveInput = Vector2.zero;
            return;
        }

        float moveX = 0f;
        float moveY = 0f;

        if (_keyboard.aKey.isPressed || _keyboard.leftArrowKey.isPressed) moveX -= 1f;
        if (_keyboard.dKey.isPressed || _keyboard.rightArrowKey.isPressed) moveX += 1f;
        if (_keyboard.wKey.isPressed || _keyboard.upArrowKey.isPressed) moveY += 1f;
        if (_keyboard.sKey.isPressed || _keyboard.downArrowKey.isPressed) moveY -= 1f;

        _moveInput = new Vector2(moveX, moveY).normalized;

        if (_keyboard.rKey.wasPressedThisFrame && GameManager.Instance != null)
        {
            GameManager.Instance.RestartLevel();
        }
    }

    private void FixedUpdate()
    {
        if (_rb == null)
        {
            return;
        }

        // В укрытии физика игрока полностью останавливается.
        if (IsHidden)
        {
            _rb.linearVelocity = Vector2.zero;
            return;
        }

        if (_keyboard == null)
        {
            _rb.linearVelocity = Vector2.zero;
            return;
        }

        float currentSpeed = walkSpeed;

        if (_keyboard.leftShiftKey.isPressed)
        {
            currentSpeed = sprintSpeed;
        }
        else if (_keyboard.leftCtrlKey.isPressed)
        {
            currentSpeed = sneakSpeed;
        }

        SurfaceMovementModifier modifier = MovementModifier;
        if (modifier != null)
        {
            currentSpeed *= modifier.SpeedMultiplier;
        }

        Vector2 desiredVelocity = _moveInput * currentSpeed;

        // Скольжение: на мокром кафеле скорость меняется плавно,
        // поэтому персонажа «заносит» при развороте и после отпускания ввода.
        if (modifier != null && modifier.IsSlippery)
        {
            _rb.linearVelocity = Vector2.MoveTowards(
                _rb.linearVelocity,
                desiredVelocity,
                modifier.Acceleration * Time.fixedDeltaTime);
            return;
        }

        _rb.linearVelocity = desiredVelocity;
    }
}
