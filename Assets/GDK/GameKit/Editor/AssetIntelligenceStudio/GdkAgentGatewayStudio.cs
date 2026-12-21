#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;
namespace Ghomash.GameKit.Editor.AssetIntelligenceStudio
{
    public sealed partial class DiscoveryWindow
    {
        bool agentGatewayEnabled;
        string agentGatewayMessage = "Stopped";
        double nextGatewayPoll;
        void TickAgentGateway()
        {
            if (!agentGatewayEnabled || EditorApplication.timeSinceStartup < nextGatewayPoll) return;
            nextGatewayPoll = EditorApplication.timeSinceStartup + .25;
            try {
                int count = GdkAgentGateway.Process(state, () => Fresh && retrievalCatalog != null && retrievalCatalog.inputSignature == RetrievalRepository.InputSignature(), 4);
                if (count > 0) agentGatewayMessage = "Processed " + count + " agent request(s).";
            } catch (Exception ex) { agentGatewayMessage = "Gateway error: " + ex.Message; }
        }
        void AgentGatewayGUI()
        {
            EditorGUILayout.LabelField("GDK AI Agent Gateway", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("A local file-queue bridge between external GDK agents and the Unity Editor. Read-only actions only; every request is checked against the fresh scan, published catalog, exact GUID/localId and source dependency hash. No TCP listener or remote endpoint is opened.", MessageType.Info);
            EditorGUILayout.LabelField("Bridge folder", GdkAgentGateway.Root, EditorStyles.wordWrappedLabel);
            EditorGUILayout.LabelField("Python client", "Tools/GDK/agent_gateway.py", EditorStyles.wordWrappedLabel);
            EditorGUILayout.LabelField("Status", agentGatewayMessage);
            EditorGUILayout.BeginHorizontal();
            using (new EditorGUI.DisabledScope(!Fresh || !retrievalVerified || retrievalCatalog == null || retrievalCatalog.inputSignature != RetrievalRepository.InputSignature()))
                if (!agentGatewayEnabled && GUILayout.Button("Start local Agent Gateway", GUILayout.Height(28))) {
                    agentGatewayEnabled = true; nextGatewayPoll = 0;
                    GdkAgentGateway.WriteStatus(true, "Unity Editor gateway active; read-only actions only.");
                    agentGatewayMessage = "Running. Waiting for local agent requests.";
                }
            if (agentGatewayEnabled && GUILayout.Button("Stop Gateway", GUILayout.Height(28))) {
                agentGatewayEnabled = false; GdkAgentGateway.WriteStatus(false, "Stopped by user."); agentGatewayMessage = "Stopped.";
            }
            if (GUILayout.Button("Open bridge folder", GUILayout.Width(130))) { GdkAgentGateway.EnsureFolders(); EditorUtility.RevealInFinder(GdkAgentGateway.Root); }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Supported operations", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("capabilities · search · groups · get_asset · similar · validate_asset", EditorStyles.wordWrappedLabel);
            EditorGUILayout.HelpBox("Default policy: only Approved assets are returned. The client must explicitly request --include-unapproved to inspect drafts/needs-review assets. Rejected assets are never returned. This bridge cannot create, delete, move, import, or modify project assets.", MessageType.Warning);
        }
    }
}
#endif
