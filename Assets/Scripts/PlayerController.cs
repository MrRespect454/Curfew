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
    /// Флаг для будущих укрытий (HideSpot). Пока выставляется только внешними системами.
    /// </summary>
    public bool IsHidden { get; set; }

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

        _rb.linearVelocity = _moveInput * currentSpeed;
    }
}
