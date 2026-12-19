using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace PeakRallyTaskManagerV6
{
    [InitializeOnLoad]
    public static class TaskSceneOverlay
    {
        private static readonly Dictionary<string, Vector3> PositionCache = new Dictionary<string, Vector3>();
        static TaskSceneOverlay() { SceneView.duringSceneGui -= OnSceneGUI; SceneView.duringSceneGui += OnSceneGUI; TaskDataManager.OnDataChanged += ClearCache; }
        private static void ClearCache() => PositionCache.Clear();

        private static void OnSceneGUI(SceneView sceneView)
        {
            var data = TaskDataManager.Data; if (data?.boards == null) return; var board = data.boards.Find(b => b.id == data.activeBoardId); if (board == null || !board.showSceneMarkers) return;
            foreach (var list in board.lists) foreach (var card in list.cards) { if (card == null || card.archived) continue; foreach (var a in card.attachments) { if (a == null) continue; var obj = a.GetObject(); var go = obj as GameObject ?? (obj as Component)?.gameObject; if (go == null || !go.scene.IsValid()) continue; var pos = GetPosition(go, a); var old = Handles.color; Handles.color = PriorityColor(card.priority); Handles.DrawWireDisc(pos, Vector3.up, 0.28f); Handles.Label(pos + Vector3.up * 0.25f, card.title + " (" + list.name + ")", MarkerStyle(card.priority)); Handles.color = old; } }
        }

        private static Vector3 GetPosition(GameObject go, TaskAttachment a)
        {
            if (PositionCache.TryGetValue(a.globalObjectIdString, out var cached)) return cached; var renderers = go.GetComponentsInChildren<Renderer>(); if (renderers.Length == 0) cached = go.transform.position + Vector3.up * 0.5f; else { var bounds = renderers[0].bounds; for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds); cached = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z); } PositionCache[a.globalObjectIdString] = cached; return cached;
        }
        private static GUIStyle MarkerStyle(TaskPriority p) { var style = new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleCenter }; style.normal.textColor = PriorityColor(p); return style; }
        private static Color PriorityColor(TaskPriority p) => p switch { TaskPriority.Critical => new Color(1f, 0.25f, 0.25f), TaskPriority.High => new Color(1f, 0.65f, 0.2f), TaskPriority.Medium => new Color(0.35f, 0.7f, 1f), _ => new Color(0.55f, 0.55f, 0.6f) };
    }
}