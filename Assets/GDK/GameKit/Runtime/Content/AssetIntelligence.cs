using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    public enum GdkAssetType { Unknown, Prefab, Material, Shader, Texture, Sprite, Audio, Scene, ScriptableObject, Font, Animation, Other, Model, PrefabVariant, SpriteAtlas, AnimatorController, Script, PackageArchive }

    [Serializable]
    public sealed class AssetReview
    {
        public string objectKey;
        public string contentFingerprint;
        public string evidenceKind;
        public string evidence;
        public string description;
        public string observedUse;
        public string suggestedUse;
        public List<string> labels = new List<string>();
        public string recordedAtUtc;
    }

    [Serializable]
    public sealed class AssetMetadata
    {
        public string id;
        public string schemaVersion = "1.0.0";
        public string contentVersion = "1.0.0";
        public string path;
        public GdkAssetType assetType;
        public string domain;
        public string style;
        public string platform;
        public bool supports2D;
        public bool supports3D;
        public bool poolable;
        public float confidence = 1f;
        public float qualityScore = 1f;
        public float performanceScore = 1f;
        public bool deprecated;
        public List<string> tags = new List<string>();
        public List<string> recommendedUse = new List<string>();
        public List<string> dependencies = new List<string>();
        public string guid;
        public long localFileId;
        public string objectKey;
        public string fileGuid;
        public string fileObjectKey;
        public string objectName;
        public string scanFingerprint;
        public string contentFingerprint;
        public Rect spriteRect;
        public AssetReview review;
        public string reviewStatus;
        public string visualDescription;
        public string semanticEvidence;
        public float audioSeconds;
        public int audioChannels;
        public int audioFrequency;
        public bool loopsParticles;
        public bool isSubAsset;
        public string inspectionError;
        public List<string> referenceEvidence = new List<string>();
        public string fileExtension;
        public long fileSizeBytes;
        public string thumbnailPath;
        public string sourcePackage;
        public string license;
        public string licenseSource;
        public bool referencedByProject;
        public bool duplicateCandidate;
        public bool unusedCandidate;
        public int prefabComponentCount;
        public List<string> components = new List<string>();
        public List<string> animationClips = new List<string>();
        public List<string> vfxSystems = new List<string>();
        public List<string> previewDimensions = new List<string>();
        public UnityEngine.Object asset;

        public bool Matches(string query)
        {
            if (string.IsNullOrEmpty(query)) return true;
            string normalized = query.ToLowerInvariant();
            if (Contains(id, normalized) || Contains(path, normalized) || Contains(domain, normalized) || Contains(style, normalized)) return true;
            for (int i = 0; i < tags.Count; i++) if (Contains(tags[i], normalized)) return true;
            for (int i = 0; i < recommendedUse.Count; i++) if (Contains(recommendedUse[i], normalized)) return true;
            return false;
        }

        private static bool Contains(string value, string query) { return !string.IsNullOrEmpty(value) && value.ToLowerInvariant().Contains(query); }
    }

    public enum GdkTemplateType { UI, Shop, Inventory, Gameplay, Dialog, Quest, Feedback, Bootstrap, Other }

    public enum TemplateParameterType { String, Integer, Float, Boolean, AssetReference, PrefabReference }

    [Serializable]
    public sealed class TemplateParameter
    {
        public string key;
        public TemplateParameterType type;
        public string defaultValue;
        public bool required;
        public string description;
    }

    [Serializable]
    public sealed class TemplateDefinition
    {
        public string id;
        public string version = "1.0.0";
        public string schemaVersion = "1.0.0";
        public GdkTemplateType type;
        public string description;
        public GameObject prefab;
        public List<string> requiredServices = new List<string>();
        public List<string> tags = new List<string>();
        public List<string> feedbackCueIds = new List<string>();
        public List<string> assetIds = new List<string>();
        public List<string> generatedAssetPaths = new List<string>();
        public List<TemplateParameter> parameters = new List<TemplateParameter>();
        public List<string> dependencies = new List<string>();
        public List<string> validationRules = new List<string>();
        public bool supportsDryRun = true;
        public bool supportsRollback = true;
        public bool supportsRTL = true;
        public bool supportsSafeArea = true;
        public string purpose;
        public string usage;
        public string inputContract;
        public string outputContract;
        public string lifecycle;
        public string examplePrompt;
        public List<string> setupSteps = new List<string>();
        public List<string> events = new List<string>();
        public List<string> failureModes = new List<string>();
    }

    [CreateAssetMenu(menuName = "Ghomash/GameKit/Template Library")]
    public sealed class TemplateLibrary : ScriptableObject
    {
        public string version = "1.1.0";
        public string schemaVersion = "1.0.0";
        public List<TemplateDefinition> templates = new List<TemplateDefinition>();

        public TemplateDefinition Find(string id)
        {
            for (int i = 0; i < templates.Count; i++) if (templates[i] != null && templates[i].id == id) return templates[i];
            return null;
        }

        public List<TemplateDefinition> Search(string query, int limit = 20)
        {
            List<TemplateDefinition> result = new List<TemplateDefinition>();
            string normalized = string.IsNullOrEmpty(query) ? string.Empty : query.ToLowerInvariant();
            for (int i = 0; i < templates.Count && result.Count < Mathf.Max(1, limit); i++)
            {
                TemplateDefinition template = templates[i];
                if (template == null) continue;
                if (string.IsNullOrEmpty(normalized) || Contains(template.id, normalized) || Contains(template.description, normalized) || ContainsTags(template.tags, normalized)) result.Add(template);
            }
            return result;
        }

        private static bool Contains(string value, string query) { return !string.IsNullOrEmpty(value) && value.ToLowerInvariant().Contains(query); }
        private static bool ContainsTags(List<string> tags, string query)
        {
            for (int i = 0; i < tags.Count; i++) if (Contains(tags[i], query)) return true;
            return false;
        }
    }

    public enum GameFeatureStepType { InstallTemplate, AddAsset, EnableService, Configure, Validate }

    [Serializable]
    public sealed class GameFeatureStep
    {
        public string id;
        public GameFeatureStepType type;
        public string referenceId;
        public string configurationJson;
    }

    [CreateAssetMenu(menuName = "Ghomash/GameKit/Feature Recipe")]
    public sealed class GameFeatureRecipe : ScriptableObject
    {
        public string id;
        public string version = "1.0.0";
        public string description;
        public List<string> requiredServices = new List<string>();
        public List<GameFeatureStep> steps = new List<GameFeatureStep>();
        public List<string> generatedPaths = new List<string>();
        public bool supportsDryRun = true;
        public bool supportsRollback = true;
    }

    [Serializable]
    public sealed class PackageCapability
    {
        public string packageId;
        public string displayName;
        public string version;
        public string rootPath;
        public List<string> capabilities = new List<string>();
        public List<string> assemblies = new List<string>();
        public List<string> dependencies = new List<string>();
    }

    [Serializable]
    public sealed class ValidationResult
    {
        public string status = "success";
        public List<string> errors = new List<string>();
        public List<string> warnings = new List<string>();
        public List<string> missing = new List<string>();
        public bool IsValid { get { return errors.Count == 0; } }
    }
}
