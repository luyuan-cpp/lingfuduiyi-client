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

        public void FocusFirstActive()
        {
            if (focusOrder.Count == 0) return;
            for (int i = 0; i < focusOrder.Count; i++)
            {
                Selectable s = focusOrder[i];
                if (IsFocusable(s))
                {
                    _index = i;
                    EventSystem.current?.SetSelectedGameObject(s.gameObject);
                    return;
                }
            }
        }

        public void ActivateFocused()
        {
            if (focusOrder.Count == 0) return;
            Selectable cur = focusOrder[_index % focusOrder.Count];
            if (cur is Button btn && IsFocusable(btn))
            {
                btn.onClick.Invoke();
            }
        }

        private void MoveBy(int delta)
        {
            int count = focusOrder.Count;
            if (count == 0) return;
            for (int step = 1; step <= count; step++)
            {
                int cand = (_index + delta * step + count * 4) % count;
                Selectable target = focusOrder[cand];
                if (IsFocusable(target))
                {
                    _index = cand;
                    EventSystem.current?.SetSelectedGameObject(target.gameObject);
                    return;
                }
            }
        }

        private static bool IsFocusable(Selectable s) =>
            s != null && s.gameObject.activeInHierarchy && s.IsInteractable();
    }
}
