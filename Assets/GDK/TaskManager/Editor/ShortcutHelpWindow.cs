using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace PeakRallyTaskManagerV6
{
    public sealed class ShortcutHelpWindow : EditorWindow
    {
        [MenuItem("Tools/Task Manager/Keyboard Shortcuts")]
        public static void ShowWindow() { var w = GetWindow<ShortcutHelpWindow>(true, "Task Manager Shortcuts"); w.minSize = new Vector2(400, 290); w.CreateGUI(); }
        private void CreateGUI()
        {
            rootVisualElement.Clear(); rootVisualElement.style.paddingLeft = 12; rootVisualElement.style.paddingRight = 12; rootVisualElement.style.paddingTop = 12;
            rootVisualElement.Add(new Label("Task Manager Keyboard Shortcuts") { style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 14, marginBottom = 10 } });
            Add("Ctrl + Alt + N", "New task"); Add("Ctrl + Alt + K", "Quick Capture"); Add("Ctrl + Alt + F", "Focus search"); Add("Ctrl + Alt + Z", "Undo"); Add("Ctrl + Alt + Shift + Z", "Redo"); Add("Ctrl + Alt + S", "Save now"); Add("Ctrl + Alt + Delete", "Delete selected task"); Add("Enter", "Open selected task"); Add("Esc", "Clear selection");
        }
        private void Add(string key, string desc) { var row = new VisualElement { style = { flexDirection = FlexDirection.Row, marginBottom = 5 } }; row.Add(new Label(key) { style = { width = 180, unityFontStyleAndWeight = FontStyle.Bold } }); row.Add(new Label(desc)); rootVisualElement.Add(row); }
    }
}