#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

namespace Ghomash.GameKit.Editor.AssetIntelligenceStudio
{
    public static class AiAnalysisSmokeCheck
    {
        [MenuItem("Ghomash/GDK/QA & Validation/Assets/Studio/Run AI Analysis Smoke Check")]
        public static void Run()
        {
            var settings = new OllamaSettings();
            settings.Validate();
            bool rejectedRemote = false;
            try { new OllamaSettings { endpoint = "http://example.com:11434" }.Validate(); }
            catch (ArgumentException) { rejectedRemote = true; }
            if (!rejectedRemote) throw new InvalidOperationException("Remote endpoint was not rejected.");

            var parsed = JsonUtility.FromJson<AiModelOutput>(OllamaPromptBuilder.JsonOnly(
                "```json\n{\"caption\":\"A stylized fire effect\",\"category\":\"VFX\",\"subcategory\":\"Fire\",\"tags\":[\"fire\",\"magic\"],\"labels\":[],\"graphicStyle\":\"Stylized\",\"potentialUsage\":[\"Spell effect\"],\"visualAttributes\":{\"dominantColors\":[\"orange\"],\"visualComplexity\":\"medium\",\"shapeLanguage\":\"radial\",\"composition\":\"centered\",\"motionDescription\":\"expanding\"},\"uncertainties\":[],\"confidence\":{\"category\":0.9,\"style\":0.8,\"subject\":0.9,\"usage\":0.7}}\n```"));
            OllamaPromptBuilder.Validate(parsed);
            if (parsed.category != "VFX" || parsed.tags.Length != 2) throw new InvalidOperationException("JSON parsing/validation failed.");

            bool rejectedBadJson = false;
            try { OllamaPromptBuilder.JsonOnly("not json"); }
            catch (System.IO.InvalidDataException) { rejectedBadJson = true; }
            if (!rejectedBadJson) throw new InvalidOperationException("Invalid JSON was not rejected.");
            Debug.Log("GDK AI Analysis smoke check PASS: loopback-only endpoint, JSON extraction, schema validation and invalid response rejection.");
        }
    }
}
#endif
