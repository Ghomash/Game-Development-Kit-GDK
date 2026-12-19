#if UNITY_EDITOR
using System;
using System.IO;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Ghomash.GameKit.Editor
{
    public static class GameKitAiBatch
    {
        [Serializable]
        private sealed class Request
        {
            public int schemaVersion;
            public string operation;
            public string scope;
            public string query;
            public int limit;
            public string assetKey;
            public string scenePath;
            public string secondScenePath;
            public string pickupKey;
            public int pickupCount;
            public string soundKey;
            public string effectKey;
            public string assetKind;
            public List<AssetReview> reviews;
        }

        public static void Run()
        {
            if (!Application.isBatchMode)
                throw new InvalidOperationException("Run the gateway with Unity -batchmode.");

            string responsePath = null;
            int exitCode = 1;
            bool delegated = false;
            try
            {
                responsePath = ReadArgument("-gdkResponse");
                string requestPath = ReadArgument("-gdkRequest");
                if (string.Equals(requestPath, responsePath, StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException("Request and response must use distinct files.");

                Request request = JsonUtility.FromJson<Request>(File.ReadAllText(requestPath, Encoding.UTF8));
                if (request == null || request.schemaVersion != 1)
                    throw new ArgumentException("Expected a request with schemaVersion 1.");

                if (request.operation == "playPickup")
                {
                    GameKitPickupPlayCheck.Begin(Require(request.scenePath, "scenePath"), responsePath);
                    delegated = true;
                    return;
                }

                AiGatewayResult result = Execute(request);
                SaveResponse(responsePath, result);
                exitCode = result.status == "error" ? 1 : 0;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                if (responsePath != null && !File.Exists(responsePath))
                {
                    var error = new AiGatewayResult { status = "error", tool = "GameKitAiBatch", message = exception.Message };
                    error.validation.errors.Add(exception.Message);
                    try { SaveResponse(responsePath, error); }
                    catch (Exception writeError) { Debug.LogException(writeError); }
                }
            }
            finally
            {
                if (!delegated) EditorApplication.Exit(exitCode);
            }
        }

        private static AiGatewayResult Execute(Request request)
        {
            int limit = request.limit == 0 ? 20 : Mathf.Clamp(request.limit, 1, 100);
            switch (request.operation)
            {
                case "scan":
                    return GameKitAiGateway.ScanProject(string.IsNullOrEmpty(request.scope) ? "Assets" : request.scope);
                case "search":
                    return GameKitAiGateway.SearchAssets(request.query, limit, request.scope, request.assetKind);
                case "inspect":
                    return GameKitAiGateway.InspectAsset(Require(request.assetKey, "assetKey"));
                case "reviewCandidates":
                    return GameKitAiGateway.FindReviewCandidates(request.scope, request.assetKind, limit);
                case "recordReviews":
                    return GameKitAiGateway.RecordAssetReviews(request.reviews);
                case "templates":
                    return GameKitAiGateway.SearchTemplates(request.query ?? "", limit);
                case "previewPickup":
                case "buildPickup":
                    bool apply = request.operation == "buildPickup";
                    if (string.IsNullOrEmpty(request.scenePath) && request.pickupCount <= 1)
                        return GameKitAiGateway.BuildPickupDemo(apply, request.pickupKey, request.soundKey, request.effectKey);
                    return GameKitAiGateway.BuildPickupVariant(request.scenePath, apply,
                        request.pickupKey, request.soundKey, request.effectKey, request.pickupCount == 0 ? 1 : request.pickupCount);
                case "validatePickup":
                    return GameKitAiGateway.ValidatePickupScene(Require(request.scenePath, "scenePath"));
                case "compareScenes":
                    return GameKitAiGateway.CompareSceneDependencies(Require(request.scenePath, "scenePath"),
                        Require(request.secondScenePath, "secondScenePath"));
                case "validateDependencies":
                    return GameKitAiGateway.ValidateDependencies();
                default:
                    throw new ArgumentException("Unknown gateway operation: " + request.operation);
            }
        }

        private static string Require(string value, string name)
        {
            if (string.IsNullOrWhiteSpace(value)) throw new ArgumentException("Missing request field: " + name);
            return value;
        }

        private static string ReadArgument(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, name);
            if (index < 0 || index + 1 >= args.Length || !Path.IsPathRooted(args[index + 1]))
                throw new ArgumentException("Expected an absolute path after " + name);
            return Path.GetFullPath(args[index + 1]);
        }

        internal static void SaveResponse(string path, AiGatewayResult result)
        {
            string temporary = path + ".tmp";
            File.WriteAllText(temporary, JsonUtility.ToJson(result, true), new UTF8Encoding(false));
            try { File.Move(temporary, path); }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
    }
}
#endif
