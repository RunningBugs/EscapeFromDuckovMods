using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static BossLiveMapMod.V2.Ui;

namespace BossLiveMapMod.V2
{
    // Use the game's own TMP input path, including IME composition, selection,
    // paste and text editing. Keep a typed M, R or Tab out of gameplay.
    internal sealed class SearchBox : MonoBehaviour
    {
        private TMP_InputField field;
        private Tile clear;
        private readonly List<InputAction> suspended = new List<InputAction>(18);
        private static readonly string[] Keys = {
            "UI_Map", "UI_Inventory", "UI_Quest", "Reload", "Interact", "ToggleView", "ToggleNightVision",
            "Quack", "PutAway", "SwitchBulletType", "Skill_1_StartAim", "ItemShortcut_Melee",
            "ItemShortcut1", "ItemShortcut2", "ItemShortcut3", "ItemShortcut4",
            "ItemShortcut5", "ItemShortcut6", "ItemShortcut7", "ItemShortcut8"
        };

        internal static SearchBox Create(RectTransform parent, string id, string hint, float x, float y, float width, Action<string> changed, bool hex = false)
        {
            var root = Ui.Rect(parent, "BLM_" + id, x, y, width, 42);
            root.gameObject.SetActive(false);
            var fill = Surface(root, new Color32(32,51,67,255), true);
            if (hex) Label(root, "HexTag", "HEX", 8, 1, 36, 40, 14, Muted, TextAlignmentOptions.Center, true);
            else MapShapes.Stamp(root, Shape.Search, Muted, 11, 10, 22);
            var clip = Ui.Rect(root, "Viewport", hex ? 51 : 42, 1, width - (hex ? 97 : 92), 40);
            clip.gameObject.AddComponent<RectMask2D>();
            var text = Label(clip, "SearchText", "", 0, 0, width - 92, 40, 18, Ink);
            text.enableAutoSizing = false;
            text.overflowMode = TextOverflowModes.Overflow;
            var placeholder = Label(clip, "SearchHint", hint, 0, 0, width - 92, 40, 17, Muted);
            var box = root.gameObject.AddComponent<SearchBox>();
            var input = box.field = root.gameObject.AddComponent<TMP_InputField>();
            input.textViewport = clip;
            input.textComponent = text;
            input.placeholder = placeholder;
            input.targetGraphic = fill;
            input.navigation = NoNav;
            input.richText = false;
            input.restoreOriginalTextOnEscape = false;
            input.characterLimit = 80;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.customCaretColor = true;
            input.caretColor = Green;
            input.caretWidth = 2;
            input.selectionColor = new Color(.2f, .76f, .63f, .38f);
            var clear = box.clear = new Tile(root, "BLM_Clear" + id, "×", width - 40, 3, 36, 36,
                () => { input.text = ""; input.ActivateInputField(); }, 23);
            clear.Visible(false);
            input.onSelect.AddListener(_ => box.Suspend());
            input.onDeselect.AddListener(_ => box.Restore());
            input.onEndEdit.AddListener(_ => box.Restore());
            input.onValueChanged.AddListener(s =>
            {
                clear.Visible(s.Length != 0);
                changed(s);
            });
            root.gameObject.SetActive(true);
            return box;
        }

        internal void SetValue(string value)
        {
            field.SetTextWithoutNotify(value);
            clear.Visible(value.Length != 0);
        }

        private void Suspend()
        {
            if (suspended.Count != 0 || GameManager.MainPlayerInput == null) return;
            var actions = GameManager.MainPlayerInput.actions;
            if (actions == null) return;
            foreach (string key in Keys)
            {
                var action = actions.FindAction(key, false);
                if (action == null || !action.enabled) continue;
                action.Disable();
                suspended.Add(action);
            }
        }
        private void Restore()
        {
            foreach (var action in suspended)
                if (!action.enabled && action.actionMap != null && action.actionMap.enabled) action.Enable();
            suspended.Clear();
        }
        internal bool Blur()
        {
            if (field == null || (!field.isFocused && suspended.Count == 0)) return false;
            field.DeactivateInputField();
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject)
                EventSystem.current.SetSelectedGameObject(null);
            Restore();
            return true;
        }
        private void OnDisable() => Restore();
    }
}
