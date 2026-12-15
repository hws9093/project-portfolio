using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

namespace Claw
{
    /// <summary>
    /// 입력 모음. 키보드·게임패드(Input System) + 화면 가상 조이스틱.
    /// PC: 클릭하면 마우스가 고정되어 둘러보기, WASD 걷기(기계 앞에서도), 방향키 집게, E 상호작용, Space 하강/시작,
    /// 우클릭·F 가까이 보기, 기계 앞 Q/E 몸 기울이기, Esc 나가기(걷는 중이면 마우스 풀기).
    /// </summary>
    public class InputHub : MonoBehaviour
    {
        public VirtualJoystick virtualJoystick;
        public HoldDirectionButton strafeLeft;
        public HoldDirectionButton strafeRight;

        InputAction _move, _claw, _interact, _drop, _exit;
        InputActionAsset _cameraActions;
        TouchControl _lookTouch;
        int _lookFinger;
        bool _waitForInteractRelease;
        readonly List<RaycastResult> _uiHits = new();

        public InputActionReference CameraLook { get; private set; }
        public InputActionReference CameraZoom { get; private set; }
        public bool HasTouch => Application.isMobilePlatform || Touchscreen.current != null;

        /// <summary>코드에서 넣는 이동 입력(자동 테스트·외부 컨트롤러용). 키보드·조이스틱 입력과 합쳐진다.</summary>
        public Vector2 SimulatedMove { get; set; }
        /// <summary>코드에서 넣는 집게 조작 입력(자동 테스트용).</summary>
        public Vector2 SimulatedClaw { get; set; }
        public Vector2 SimulatedLook { get; set; }
        public float SimulatedStrafe { get; set; }
        public bool SimulatedClose { get; set; }

        /// <summary>마우스가 화면에 고정된 동안의 마우스 이동 + 터치 드래그(픽셀).</summary>
        public Vector2 Look
        {
            get
            {
                var mouseDelta = Mouse.current != null && Cursor.lockState == CursorLockMode.Locked
                    ? CameraLook.action.ReadValue<Vector2>() : Vector2.zero;
                return SimulatedLook + mouseDelta + ReadTouchLook();
            }
        }

        /// <summary>가까이 보기(누르는 동안): 마우스 오른쪽 버튼, F, 게임패드 왼쪽 트리거.</summary>
        public bool CloseLook =>
            SimulatedClose ||
            (!PhoneOpen && Mouse.current != null && Mouse.current.rightButton.isPressed) ||
            (Keyboard.current != null && Keyboard.current.fKey.isPressed) ||
            (Gamepad.current != null && Gamepad.current.leftTrigger.isPressed);

        public bool PhoneOpen { get; set; }
        public bool CursorLocked => Cursor.lockState == CursorLockMode.Locked;

        public void ReleaseCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void Update()
        {
            // 게임 화면을 클릭하면 마우스를 고정해 1인칭으로 둘러본다(UI 버튼 위 클릭은 제외).
            if (PhoneOpen || HasTouch || Mouse.current == null || CursorLocked) return;
            if (Mouse.current.leftButton.wasPressedThisFrame && !OverControl(Mouse.current.position.ReadValue()))
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        public float Zoom
        {
            get
            {
                float delta = CameraZoom.action.ReadValue<float>();
                if (Application.platform is RuntimePlatform.WindowsEditor or RuntimePlatform.WindowsPlayer &&
                    InputSystem.settings.scrollDeltaBehavior == InputSettings.ScrollDeltaBehavior.KeepPlatformSpecificInputRange)
                    delta /= 120f;
                return delta;
            }
        }

        public float Strafe
        {
            get
            {
                if (PhoneOpen) return 0f;
                var keyboard = Keyboard.current;
                var pad = Gamepad.current;
                bool ePressed = keyboard != null && keyboard.eKey.isPressed;
                if (!ePressed) _waitForInteractRelease = false;
                bool left = (keyboard != null && keyboard.qKey.isPressed) ||
                    (pad != null && pad.leftShoulder.isPressed) || (strafeLeft != null && strafeLeft.Held);
                bool right = (ePressed && !_waitForInteractRelease) ||
                    (pad != null && pad.rightShoulder.isPressed) || (strafeRight != null && strafeRight.Held);
                return Mathf.Clamp((right ? 1f : 0f) - (left ? 1f : 0f) + SimulatedStrafe, -1, 1);
            }
        }

        public void BeginMachineControls() =>
            _waitForInteractRelease = Keyboard.current != null && Keyboard.current.eKey.isPressed;

        Vector2 ReadTouchLook()
        {
            var screen = Touchscreen.current;
            if (_lookTouch != null && (_lookTouch.device != screen || !_lookTouch.press.isPressed ||
                _lookTouch.touchId.ReadValue() != _lookFinger))
                _lookTouch = null;
            if (screen == null) return Vector2.zero;
            if (_lookTouch == null)
            {
                foreach (var touch in screen.touches)
                {
                    if (!touch.press.wasPressedThisFrame || !touch.press.isPressed) continue;
                    var start = touch.startPosition.ReadValue();
                    if (start.x < Screen.width * 0.5f || OverControl(start)) continue;
                    _lookTouch = touch;
                    _lookFinger = touch.touchId.ReadValue();
                    break;
                }
            }
            return _lookTouch != null ? _lookTouch.delta.ReadValue() : Vector2.zero;
        }

        bool OverControl(Vector2 position)
        {
            if (EventSystem.current == null) return false;
            _uiHits.Clear();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = position }, _uiHits);
            foreach (var hit in _uiHits)
                if (hit.gameObject.GetComponentInParent<Selectable>() != null ||
                    hit.gameObject.GetComponentInParent<VirtualJoystick>() != null)
                    return true;
            return false;
        }

        public Vector2 Move
        {
            get
            {
                var v = _move != null ? _move.ReadValue<Vector2>() : Vector2.zero;
                if (SimulatedMove.sqrMagnitude > v.sqrMagnitude) v = SimulatedMove;
                if (virtualJoystick != null && virtualJoystick.Value.sqrMagnitude > v.sqrMagnitude) v = virtualJoystick.Value;
                return Vector2.ClampMagnitude(v, 1f);
            }
        }

        /// <summary>집게 레버: 방향키·게임패드 십자키.</summary>
        public Vector2 ClawMove
        {
            get
            {
                var v = _claw != null ? _claw.ReadValue<Vector2>() : Vector2.zero;
                if (SimulatedClaw.sqrMagnitude > v.sqrMagnitude) v = SimulatedClaw;
                return Vector2.ClampMagnitude(v, 1f);
            }
        }

        public bool InteractPressed => _interact != null && _interact.WasPressedThisFrame();
        public bool DropPressed => _drop != null && _drop.WasPressedThisFrame();
        public bool ExitPressed => _exit != null && _exit.WasPressedThisFrame();

        void Awake()
        {
            _cameraActions = ScriptableObject.CreateInstance<InputActionAsset>();
            var map = _cameraActions.AddActionMap("Camera");
            CameraLook = InputActionReference.Create(map.AddAction("Look", InputActionType.Value, "<Mouse>/delta"));
            CameraZoom = InputActionReference.Create(map.AddAction("Zoom", InputActionType.Value, "<Mouse>/scroll/y"));
        }

        void OnEnable()
        {
            _move = new InputAction("Move", InputActionType.Value);
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            _move.AddBinding("<Gamepad>/leftStick");

            _claw = new InputAction("Claw", InputActionType.Value);
            _claw.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            _claw.AddBinding("<Gamepad>/dpad");

            _interact = new InputAction("Interact", InputActionType.Button);
            _interact.AddBinding("<Keyboard>/e");
            _interact.AddBinding("<Keyboard>/enter");
            _interact.AddBinding("<Gamepad>/buttonWest");

            _drop = new InputAction("Drop", InputActionType.Button);
            _drop.AddBinding("<Keyboard>/space");
            _drop.AddBinding("<Gamepad>/buttonSouth");

            _exit = new InputAction("Exit", InputActionType.Button);
            _exit.AddBinding("<Keyboard>/escape");
            _exit.AddBinding("<Gamepad>/buttonEast");

            foreach (var a in new[] { _move, _claw, _interact, _drop, _exit }) a.Enable();
            _cameraActions.Enable();
        }

        void OnDisable()
        {
            foreach (var a in new[] { _move, _claw, _interact, _drop, _exit })
            {
                if (a == null) continue;
                a.Disable();
                a.Dispose();
            }
            _cameraActions.Disable();
            _lookTouch = null;
        }

        void OnDestroy()
        {
            Destroy(CameraLook);
            Destroy(CameraZoom);
            Destroy(_cameraActions);
        }
    }

}
