using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lingfu.InputSystemBridge
{
    /// <summary>
    /// Reserved Console & Gamepad UI focus navigator (Switch / Switch 2 / PS5 / Xbox / Steam Deck)
    /// ensuring full playability without assuming mouse-only pointer input.
    /// </summary>
    public sealed class LingfuUiFocusNavigator : MonoBehaviour
    {
        public List<Selectable> focusOrder = new List<Selectable>();
        private int _index;

        public void Register(Selectable s)
        {
            if (s != null && !focusOrder.Contains(s))
            {
                focusOrder.Add(s);
            }
        }

        public void MoveNext() => MoveBy(1);
        public void MovePrev() => MoveBy(-1);

        public void ActivateFocused()
        {
            if (focusOrder.Count == 0) return;
            Selectable cur = focusOrder[_index % focusOrder.Count];
            if (cur is Button btn && btn.interactable)
            {
                btn.onClick.Invoke();
            }
        }

        private void MoveBy(int delta)
        {
            if (focusOrder.Count == 0) return;
            _index = (_index + delta + focusOrder.Count) % focusOrder.Count;
            Selectable target = focusOrder[_index];
            if (target != null && EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(target.gameObject);
            }
        }
    }
}
