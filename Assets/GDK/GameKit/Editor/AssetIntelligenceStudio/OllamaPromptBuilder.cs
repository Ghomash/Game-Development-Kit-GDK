#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Ghomash.GameKit.Editor.AssetIntelligenceStudio
{
    public static class OllamaPromptBuilder
    {
        public static string Build(DiscoveryRecord asset, PreviewReceipt receipt)
        {
            var folderParts = asset.path.Split('/');
            var hierarchy = string.Join(" > ", folderParts.Take(Math.Max(1, folderParts.Length - 1)));
            var b = new StringBuilder();
            b.AppendLine("You are analyzing one Unity game-development asset for a reusable asset knowledge catalog.");
            b.AppendLine("Use the supplied preview images as primary evidence. Technical metadata and folder hierarchy are context clues, not proof of visual content.");
            b.AppendLine("Do not invent details that cannot be observed. If uncertain, use an empty string/array and explain uncertainty.");
            b.AppendLine("Return ONLY valid JSON matching this shape: {\"caption\":string,\"category\":string,\"subcategory\":string,\"tags\":string[],\"labels\":string[],\"graphicStyle\":string,\"potentialUsage\":string[],\"visualAttributes\":{\"dominantColors\":string[],\"visualComplexity\":string,\"shapeLanguage\":string,\"composition\":string,\"motionDescription\":string},\"uncertainties\":string[],\"confidence\":{\"category\":number,\"style\":number,\"subject\":number,\"usage\":number}}.");
            b.AppendLine("Confidence values are subjective model estimates from 0 to 1, not calibrated probabilities. Do not use markdown or add fields.");
            b.AppendLine("Keep caption concise (one or two sentences). Tags should be short, reusable, lowercase where appropriate, and not duplicate category. Separate visual style from subject and intended use.");
            b.AppendLine("For potentialUsage, suggest plausible game uses only; do not claim that the asset is already configured for them.");
            b.AppendLine();
            b.AppendLine("ASSET CONTEXT:");
            b.AppendLine("Name: " + asset.name);
            b.AppendLine("Path: " + asset.path);
            b.AppendLine("Folder hierarchy: " + hierarchy);
            b.AppendLine("Unity category: " + asset.category);
            b.AppendLine("Unity type: " + asset.unityType);
            b.AppendLine("Roles: " + string.Join(", ", asset.roles));
            b.AppendLine("Components: " + string.Join(", ", asset.components.Take(40)));
            b.AppendLine("Dimensions: " + (asset.width > 0 ? asset.width + "x" + asset.height : "not applicable / unknown"));
            b.AppendLine("Preview generator: " + receipt.generator);
            b.AppendLine("Preview frames: " + receipt.frames.Count);
            foreach (var f in receipt.frames) b.AppendLine("- " + f.label + (f.seconds >= 0 ? " at " + f.seconds.ToString("0.00") + " seconds" : ""));
            if (asset.category == "Audio")
                b.AppendLine("IMPORTANT AUDIO LIMITATION: these are waveform/spectrogram visualizations, not audio playback. Describe only visible signal characteristics. Do not infer the sound, instrument, mood, or semantic audio content from these images.");
            if (asset.category == "VFX" || asset.roles.Contains("VFX") || asset.roles.Contains("Particle System"))
                b.AppendLine("For VFX, compare frames as a temporal sequence. Describe visible evolution and distinguish particle effect appearance from the underlying game mechanic.");
            if (asset.category == "Animation")
                b.AppendLine("For animation, infer only visible pose/motion from sampled frames. Do not assume a character identity or gameplay purpose without evidence.");
            if (asset.category == "3D Model" || asset.category == "Prefab")
                b.AppendLine("For 3D assets, use multiple views to distinguish silhouette, geometry, material appearance, and object identity.");
            return b.ToString();
        }

        public static string JsonOnly(string content)
        {
            if (string.IsNullOrWhiteSpace(content)) throw new InvalidDataException("Ollama returned an empty message.");
            var s = content.Trim();
            if (s.StartsWith("```", StringComparison.Ordinal)) {
                int first = s.IndexOf('\n');
                int last = s.LastIndexOf("```", StringComparison.Ordinal);
                if (first >= 0 && last > first) s = s.Substring(first + 1, last - first - 1).Trim();
            }
            int start = s.IndexOf('{'); int end = s.LastIndexOf('}');
            if (start < 0 || end <= start) throw new InvalidDataException("Model response did not contain a JSON object.");
            return s.Substring(start, end - start + 1);
        }

        public static void Validate(AiModelOutput value)
        {
            if (value == null) throw new InvalidDataException("No structured analysis was parsed.");
            value.caption = Clean(value.caption, 1200);
            value.category = Clean(value.category, 100);
            value.subcategory = Clean(value.subcategory, 120);
            value.graphicStyle = Clean(value.graphicStyle, 120);
            if (string.IsNullOrWhiteSpace(value.caption) || string.IsNullOrWhiteSpace(value.category))
                throw new InvalidDataException("Analysis must include caption and category.");
            value.tags = CleanArray(value.tags, 40, 64);
            value.labels = CleanArray(value.labels, 30, 64);
            value.potentialUsage = CleanArray(value.potentialUsage, 20, 120);
            value.uncertainties = CleanArray(value.uncertainties, 20, 300);
            if (value.visualAttributes == null) value.visualAttributes = new AiVisualAttributes();
            value.visualAttributes.dominantColors = CleanArray(value.visualAttributes.dominantColors, 12, 40);
            value.visualAttributes.visualComplexity = Clean(value.visualAttributes.visualComplexity, 80);
            value.visualAttributes.shapeLanguage = Clean(value.visualAttributes.shapeLanguage, 160);
            value.visualAttributes.composition = Clean(value.visualAttributes.composition, 160);
            value.visualAttributes.motionDescription = Clean(value.visualAttributes.motionDescription, 300);
            if (value.confidence == null) value.confidence = new AiConfidence();
            value.confidence.category = Confidence(value.confidence.category);
            value.confidence.style = Confidence(value.confidence.style);
            value.confidence.subject = Confidence(value.confidence.subject);
            value.confidence.usage = Confidence(value.confidence.usage);
        }
        static float Confidence(float v) => float.IsNaN(v) || float.IsInfinity(v) || v < 0 || v > 1 ? -1 : v;
        static string Clean(string s, int max) => string.IsNullOrWhiteSpace(s) ? "" : s.Trim().Substring(0, Math.Min(s.Trim().Length, max));
        static string[] CleanArray(string[] values, int count, int max) => (values ?? new string[0]).Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => Clean(x, max)).Where(x => x.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).Take(count).ToArray();
    }
}
#endif
