using UnityEngine;
using UnityEngine.InputSystem;

namespace Inanna.Player
{
    [DefaultExecutionOrder(-100)]
    public class PlayerInputReader : MonoBehaviour
    {
        [SerializeField] string selectWeaponBinding = "<Keyboard>/1";
        [SerializeField] string selectPotionBinding = "<Keyboard>/2";
        [SerializeField] string usePotionBinding = "<Keyboard>/r";
        [SerializeField] string useMantleBinding = "<Keyboard>/q";

        InputAction _move, _point, _attack, _throw, _dodge, _interact, _inventory, _weaponScroll;
        InputAction _selectWeapon, _selectPotion, _usePotion, _useMantle;

        bool GameplayInputEnabled => !PauseState.IsPaused && !InputLock.IsLocked;

        public Vector2 Move => GameplayInputEnabled ? _move.ReadValue<Vector2>() : Vector2.zero;
        public Vector2 PointerPosition => _point.ReadValue<Vector2>();
        public bool AttackPressed => GameplayInputEnabled && _attack.WasPressedThisFrame();
        public bool AttackHeld => GameplayInputEnabled && _attack.IsPressed();
        public bool ThrowPressed => GameplayInputEnabled && _throw.WasPressedThisFrame();
        public bool ThrowHeld => GameplayInputEnabled && _throw.IsPressed();
        public bool ThrowReleased => GameplayInputEnabled && _throw.WasReleasedThisFrame();
        public bool DodgePressed => GameplayInputEnabled && _dodge.WasPressedThisFrame();
        public bool InteractPressed => GameplayInputEnabled && _interact.WasPressedThisFrame();
        public bool InventoryPressed => _inventory.WasPressedThisFrame();
        public bool SelectWeaponPressed => GameplayInputEnabled && _selectWeapon.WasPressedThisFrame();
        public bool SelectPotionPressed => GameplayInputEnabled && _selectPotion.WasPressedThisFrame();
        public bool UsePotionPressed => GameplayInputEnabled && _usePotion.WasPressedThisFrame();
        public bool MantlePressed => GameplayInputEnabled && _useMantle.WasPressedThisFrame();
        public int WeaponScroll => !GameplayInputEnabled ? 0 : (int)Mathf.Sign(_weaponScroll.ReadValue<Vector2>().y) *
                                    (Mathf.Abs(_weaponScroll.ReadValue<Vector2>().y) > 0.01f ? 1 : 0);

        void Awake()
        {
            _move = new InputAction("Move", InputActionType.Value, expectedControlType: "Vector2");
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            _move.AddBinding("<Gamepad>/leftStick");
            _point = new InputAction("Point", InputActionType.Value, "<Mouse>/position", expectedControlType: "Vector2");
            _attack = new InputAction("Attack", InputActionType.Button);
            _attack.AddBinding("<Mouse>/leftButton");
            _attack.AddBinding("<Gamepad>/buttonWest");
            _throw = new InputAction("Throw", InputActionType.Button);
            _throw.AddBinding("<Mouse>/rightButton");
            _throw.AddBinding("<Gamepad>/rightTrigger");
            _dodge = new InputAction("Dodge", InputActionType.Button);
            _dodge.AddBinding("<Keyboard>/space");
            _dodge.AddBinding("<Gamepad>/buttonSouth");
            _interact = new InputAction("Interact", InputActionType.Button);
            _interact.AddBinding("<Keyboard>/e");
            _interact.AddBinding("<Gamepad>/buttonNorth");
            _inventory = new InputAction("Inventory", InputActionType.Button, "<Keyboard>/i");
            _inventory.AddBinding("<Gamepad>/start");
            _weaponScroll = new InputAction("WeaponScroll", InputActionType.Value, "<Mouse>/scroll", expectedControlType: "Vector2");
            _selectWeapon = new InputAction("SelectWeapon", InputActionType.Button);
            if (!string.IsNullOrEmpty(selectWeaponBinding)) _selectWeapon.AddBinding(selectWeaponBinding);
            _selectWeapon.AddBinding("<Gamepad>/dpadUp");
            _selectPotion = new InputAction("SelectPotion", InputActionType.Button);
            if (!string.IsNullOrEmpty(selectPotionBinding)) _selectPotion.AddBinding(selectPotionBinding);
            _selectPotion.AddBinding("<Gamepad>/dpadDown");
            _usePotion = new InputAction("UsePotion", InputActionType.Button);
            if (!string.IsNullOrEmpty(usePotionBinding)) _usePotion.AddBinding(usePotionBinding);
            _usePotion.AddBinding("<Gamepad>/buttonEast");
            _useMantle = new InputAction("UseMantle", InputActionType.Button);
            if (!string.IsNullOrEmpty(useMantleBinding)) _useMantle.AddBinding(useMantleBinding);
            _useMantle.AddBinding("<Gamepad>/leftShoulder");
        }

        void OnEnable()
        {
            _move.Enable(); _point.Enable(); _attack.Enable(); _throw.Enable();
            _dodge.Enable(); _interact.Enable(); _inventory.Enable(); _weaponScroll.Enable();
            _selectWeapon.Enable(); _selectPotion.Enable(); _usePotion.Enable(); _useMantle.Enable();
        }

        void OnDisable()
        {
            _move.Disable(); _point.Disable(); _attack.Disable(); _throw.Disable();
            _dodge.Disable(); _interact.Disable(); _inventory.Disable(); _weaponScroll.Disable();
            _selectWeapon.Disable(); _selectPotion.Disable(); _usePotion.Disable(); _useMantle.Disable();
        }

        void OnDestroy()
        {
            _move?.Dispose(); _point?.Dispose(); _attack?.Dispose(); _throw?.Dispose();
            _dodge?.Dispose(); _interact?.Dispose(); _inventory?.Dispose(); _weaponScroll?.Dispose();
            _selectWeapon?.Dispose(); _selectPotion?.Dispose(); _usePotion?.Dispose(); _useMantle?.Dispose();
        }
    }
}
