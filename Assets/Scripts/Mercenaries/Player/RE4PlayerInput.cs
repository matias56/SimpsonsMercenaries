using UnityEngine;
using UnityEngine.InputSystem;

namespace SimpsonsMercenaries.Player
{
    /*Input del Jugador */
    public class RE4PlayerInput : MonoBehaviour
    {
        [Header("Sensibilidad del Apuntado")]
        public float mouseAimSensitivity = 0.14f;
        public float keyAimSpeed = 85f;
        public float gamepadAimSpeed = 135f;

        public float MoveForward { get; private set; }
        public float TurnInput { get; private set; }
        public bool RunHeld { get; private set; }
        public bool RunPressedThisFrame { get; private set; }
        public bool AimGunHeld { get; private set; }
        public bool AimKnifeHeld { get; private set; }
        public bool FireHeld { get; private set; }
        public bool FirePressedThisFrame { get; private set; }
        public bool ReloadPressedThisFrame { get; private set; }
        public bool ActionPressedThisFrame { get; private set; }
        public bool LightHealPressedThisFrame { get; private set; }
        public bool HeavyHealPressedThisFrame { get; private set; }
        public bool HealPressedThisFrame { get; private set; }
        public bool SpecialPressedThisFrame { get; private set; }
        public bool GrenadeShortcutPressed { get; private set; }
        public bool CycleGrenadePressedThisFrame { get; private set; }
        public bool Digit3PressedThisFrame { get; private set; }
        public bool Digit4PressedThisFrame { get; private set; }
        public bool ThrowGrenadePressedThisFrame { get; private set; }
        public bool PausePressedThisFrame { get; private set; }
        public bool SkinCyclePressedThisFrame { get; private set; }
        public Vector2 AimDelta { get; private set; }
        public int WeaponSlotPressed { get; private set; } = -1;
        public int WeaponScrollDelta { get; private set; }

        private void Update()
        {
            MoveForward = 0f;
            TurnInput = 0f;
            RunHeld = false;
            RunPressedThisFrame = false;
            AimGunHeld = false;
            AimKnifeHeld = false;
            FireHeld = false;
            FirePressedThisFrame = false;
            ReloadPressedThisFrame = false;
            ActionPressedThisFrame = false;
            LightHealPressedThisFrame = false;
            HeavyHealPressedThisFrame = false;
            HealPressedThisFrame = false;
            SpecialPressedThisFrame = false;
            GrenadeShortcutPressed = false;
            CycleGrenadePressedThisFrame = false;
            Digit3PressedThisFrame = false;
            Digit4PressedThisFrame = false;
            ThrowGrenadePressedThisFrame = false;
            PausePressedThisFrame = false;
            SkinCyclePressedThisFrame = false;
            AimDelta = Vector2.zero;
            WeaponSlotPressed = -1;
            WeaponScrollDelta = 0;

            var kb = Keyboard.current;
            var mouse = Mouse.current;
            var pad = Gamepad.current;

            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) MoveForward += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) MoveForward -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) TurnInput += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) TurnInput -= 1f;

                RunHeld |= kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                RunPressedThisFrame |= kb.leftShiftKey.wasPressedThisFrame || kb.rightShiftKey.wasPressedThisFrame;

                AimKnifeHeld |= kb.leftCtrlKey.isPressed;
                ReloadPressedThisFrame |= kb.rKey.wasPressedThisFrame;
                ActionPressedThisFrame |= kb.eKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame;
                ThrowGrenadePressedThisFrame |= kb.fKey.wasPressedThisFrame;
                LightHealPressedThisFrame |= kb.zKey.wasPressedThisFrame;
                HeavyHealPressedThisFrame |= kb.xKey.wasPressedThisFrame;
                HealPressedThisFrame |= kb.hKey.wasPressedThisFrame;
                SpecialPressedThisFrame |= kb.qKey.wasPressedThisFrame;
                GrenadeShortcutPressed |= kb.gKey.wasPressedThisFrame;
                Digit3PressedThisFrame |= kb.digit3Key.wasPressedThisFrame;
                Digit4PressedThisFrame |= kb.digit4Key.wasPressedThisFrame;
                CycleGrenadePressedThisFrame |= kb.digit3Key.wasPressedThisFrame;
                PausePressedThisFrame |= kb.escapeKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame;
                SkinCyclePressedThisFrame |= kb.cKey.wasPressedThisFrame;

                if (kb.digit1Key.wasPressedThisFrame) WeaponSlotPressed = 0;
                else if (kb.digit2Key.wasPressedThisFrame) WeaponSlotPressed = 1;
                else if (kb.digit5Key.wasPressedThisFrame) WeaponSlotPressed = 4;
            }

            if (mouse != null)
            {
                AimGunHeld |= mouse.rightButton.isPressed;
                FireHeld |= mouse.leftButton.isPressed;
                FirePressedThisFrame |= mouse.leftButton.wasPressedThisFrame;

                Vector2 mouseDelta = mouse.delta.ReadValue();
                AimDelta += mouseDelta * mouseAimSensitivity;

                float scrollY = mouse.scroll.ReadValue().y;
                if (scrollY > 1f) WeaponScrollDelta = -1;
                else if (scrollY < -1f) WeaponScrollDelta = 1;
            }

            // Classic RE4: while aiming, WASD also moves the laser aim if you prefer pure keyboard!
            if ((AimGunHeld || AimKnifeHeld) && kb != null)
            {
                float keyX = 0f;
                float keyY = 0f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) keyX += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) keyX -= 1f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) keyY += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) keyY -= 1f;
                AimDelta += new Vector2(keyX, keyY) * (keyAimSpeed * Time.deltaTime);
            }

            if (pad != null)
            {
                Vector2 ls = pad.leftStick.ReadValue();
                if (Mathf.Abs(ls.y) > 0.15f) MoveForward = Mathf.Clamp(MoveForward + ls.y, -1f, 1f);
                if (Mathf.Abs(ls.x) > 0.15f) TurnInput = Mathf.Clamp(TurnInput + ls.x, -1f, 1f);

                RunHeld |= pad.buttonEast.isPressed;
                RunPressedThisFrame |= pad.buttonEast.wasPressedThisFrame;
                AimGunHeld |= pad.rightTrigger.isPressed || pad.leftTrigger.isPressed;
                AimKnifeHeld |= pad.leftShoulder.isPressed;
                FireHeld |= pad.buttonSouth.isPressed && (AimGunHeld || AimKnifeHeld);
                FirePressedThisFrame |= pad.buttonSouth.wasPressedThisFrame && (AimGunHeld || AimKnifeHeld);
                ReloadPressedThisFrame |= pad.buttonWest.wasPressedThisFrame;
                ActionPressedThisFrame |= pad.buttonSouth.wasPressedThisFrame && !AimGunHeld && !AimKnifeHeld;
                HealPressedThisFrame |= pad.buttonNorth.wasPressedThisFrame;
                SpecialPressedThisFrame |= pad.rightShoulder.wasPressedThisFrame;
                PausePressedThisFrame |= pad.startButton.wasPressedThisFrame;

                Vector2 rs = pad.rightStick.ReadValue();
                if (rs.sqrMagnitude > 0.04f)
                {
                    AimDelta += rs * (gamepadAimSpeed * Time.deltaTime);
                }

                if (pad.dpad.right.wasPressedThisFrame) WeaponScrollDelta = 1;
                else if (pad.dpad.left.wasPressedThisFrame) WeaponScrollDelta = -1;
            }
        }
    }
}
