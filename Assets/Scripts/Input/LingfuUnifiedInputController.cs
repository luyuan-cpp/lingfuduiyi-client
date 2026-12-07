using System;
using UnityEngine;

namespace Lingfu.InputSystemBridge
{
    /// <summary>Unified keyboard + mouse + gamepad + touch shortcut dispatcher.</summary>
    public sealed class LingfuUnifiedInputController : MonoBehaviour
    {
        public LingfuUiFocusNavigator focusNavigator;

        public event Action OnEndTurnRequested;
        public event Action OnHeroPowerRequested;
        public event Action OnReconnectRequested;
        public event Action OnFireworkRequested;

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.RightArrow))
            {
                focusNavigator?.MoveNext();
            }
            else if (Input.GetKeyDown(KeyCode.LeftArrow))
            {
                focusNavigator?.MovePrev();
            }
            else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.JoystickButton0))
            {
                focusNavigator?.ActivateFocused();
            }
            else if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.JoystickButton3))
            {
                OnEndTurnRequested?.Invoke();
            }
            else if (Input.GetKeyDown(KeyCode.H) || Input.GetKeyDown(KeyCode.JoystickButton2))
            {
                OnHeroPowerRequested?.Invoke();
            }
            else if (Input.GetKeyDown(KeyCode.R))
            {
                OnReconnectRequested?.Invoke();
            }
            else if (Input.GetKeyDown(KeyCode.F) || Input.GetKeyDown(KeyCode.JoystickButton1))
            {
                OnFireworkRequested?.Invoke();
            }
        }
    }
}
