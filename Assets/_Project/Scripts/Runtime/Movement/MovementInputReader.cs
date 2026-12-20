using UnityEngine;
using UnityEngine.InputSystem;

namespace AetherBlade.Movement
{
    /// <summary>
    /// Reads WASD/Stick movement, Sprint, and Look inputs from InputSystem_Actions with a direct
    /// Keyboard.current fallback so movement works reliably regardless of PlayMode Domain Reload settings.
    /// Zero per-frame allocations.
    /// </summary>
    public sealed class MovementInputReader : MonoBehaviour
    {
        [SerializeField] private InputActionAsset m_InputActions;

        private InputActionAsset _runtimeActions;
        private InputActionMap _playerMap;
        private InputAction _moveAction;
        private InputAction _sprintAction;
        private InputAction _lookAction;
        private InputAction _attackAction;
        private bool _actionsBound;

        public Vector2 MoveInput
        {
            get
            {
                Vector2 actionVal = _moveAction != null ? _moveAction.ReadValue<Vector2>() : Vector2.zero;
                if (actionVal.sqrMagnitude > 1e-4f)
                {
                    return Vector2.ClampMagnitude(actionVal, 1.0f);
                }
                return ReadDirectKeyboardMove();
            }
        }

        public Vector2 LookInput
        {
            get
            {
                Vector2 actionVal = _lookAction != null ? _lookAction.ReadValue<Vector2>() : Vector2.zero;
                if (actionVal.sqrMagnitude > 1e-4f)
                {
                    return actionVal;
                }
                Mouse mouse = Mouse.current;
                return mouse != null ? mouse.delta.ReadValue() : Vector2.zero;
            }
        }

        public bool SprintHeld
        {
            get
            {
                if (_sprintAction != null && _sprintAction.IsPressed()) return true;
                Keyboard kb = Keyboard.current;
                return kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
            }
        }

        public bool ToggleHoverModePressedThisFrame
        {
            get
            {
                Keyboard kb = Keyboard.current;
                return kb != null && kb.leftAltKey.wasPressedThisFrame;
            }
        }

        public bool AttackPressedThisFrame
        {
            get
            {
                if (_attackAction != null && _attackAction.WasPressedThisFrame()) return true;
                Mouse mouse = Mouse.current;
                return mouse != null && mouse.leftButton.wasPressedThisFrame;
            }
        }

        public bool LockOnPressedThisFrame
        {
            get
            {
                Mouse mouse = Mouse.current;
                if (mouse != null && mouse.middleButton.wasPressedThisFrame) return true;
                Keyboard kb = Keyboard.current;
                return kb != null && kb.qKey.wasPressedThisFrame;
            }
        }

        public void SetInputAsset(InputActionAsset asset)
        {
            if (m_InputActions == asset && _actionsBound) return;
            UnbindActions();
            m_InputActions = asset;
            BindActions();
            if (isActiveAndEnabled && _playerMap != null)
            {
                _playerMap.Enable();
            }
        }

        private void Awake()
        {
            BindActions();
        }

        private void OnEnable()
        {
            if (!_actionsBound) BindActions();
            _playerMap?.Enable();
        }

        private void OnDisable()
        {
            _playerMap?.Disable();
        }

        private void OnDestroy()
        {
            UnbindActions();
        }

        private void BindActions()
        {
            InputActionAsset source = m_InputActions != null ? m_InputActions : InputSystem.actions;
            if (source == null) return;

            _runtimeActions = Instantiate(source);
            _playerMap = _runtimeActions.FindActionMap("Player", false);
            if (_playerMap == null)
            {
                Destroy(_runtimeActions);
                _runtimeActions = null;
                return;
            }

            _moveAction = _playerMap.FindAction("Move", false);
            _sprintAction = _playerMap.FindAction("Sprint", false);
            _lookAction = _playerMap.FindAction("Look", false);
            _attackAction = _playerMap.FindAction("Attack", false);
            _actionsBound = true;
        }

        private void UnbindActions()
        {
            _playerMap?.Disable();
            _playerMap = null;
            _moveAction = null;
            _sprintAction = null;
            _lookAction = null;
            _attackAction = null;
            _actionsBound = false;

            if (_runtimeActions != null)
            {
                Destroy(_runtimeActions);
                _runtimeActions = null;
            }
        }

        private static Vector2 ReadDirectKeyboardMove()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return Vector2.zero;

            float x = 0.0f;
            float y = 0.0f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) x += 1.0f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) x -= 1.0f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) y += 1.0f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) y -= 1.0f;

            Vector2 v = new Vector2(x, y);
            return v.sqrMagnitude > 1.0f ? v.normalized : v;
        }
    }
}
