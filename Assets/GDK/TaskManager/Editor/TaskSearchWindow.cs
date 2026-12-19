#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace PeakRallyTaskManagerV6
{
    public sealed class TaskSearchWindow : EditorWindow
    {
        private string query = "";
        private Vector2 scroll;
        [MenuItem("Tools/Task Manager/Search Tasks")]
        public static void Open() { GetWindow<TaskSearchWindow>("Task Search"); }
        private void OnGUI()
        {
            EditorGUILayout.LabelField("Search Tasks", EditorStyles.boldLabel);
            query = EditorGUILayout.TextField("Query", query);
            EditorGUILayout.HelpBox("Examples: type:bug priority:high assignee:amir", MessageType.Info);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (var card in TaskSearchService.Search(query))
            {
                if (GUILayout.Button(card.title, EditorStyles.linkLabel)) { Selection.activeObject = null; EditorGUIUtility.PingObject(AssetDatabase.LoadMainAssetAtPath(card.sourceAssetPath)); }
                EditorGUILayout.LabelField(card.type + " / " + card.priority + " / " + card.assignee);
            }
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
