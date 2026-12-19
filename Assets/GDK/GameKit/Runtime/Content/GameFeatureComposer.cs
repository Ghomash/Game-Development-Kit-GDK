using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    public sealed class GameFeaturePlan
    {
        public GameFeatureRecipe recipe;
        public List<string> missingServices = new List<string>();
        public List<string> unresolvedReferences = new List<string>();
        public List<TemplateDefinition> resolvedTemplates = new List<TemplateDefinition>();
        public List<AssetMetadata> resolvedAssets = new List<AssetMetadata>();
        public bool IsValid { get { return missingServices.Count == 0 && unresolvedReferences.Count == 0; } }
    }

    public sealed class GameFeatureComposer : GameKitServiceBehaviour
    {
        public GameFeaturePlan Plan(GameFeatureRecipe recipe, TemplateLibrary templates, AssetCatalog assets)
        {
            GameFeaturePlan plan = new GameFeaturePlan { recipe = recipe };
            if (recipe == null) { plan.unresolvedReferences.Add("recipe"); return plan; }
            if (recipe.requiredServices != null)
                for (int i = 0; i < recipe.requiredServices.Count; i++) AddMissingService(plan, recipe.requiredServices[i]);
            if (recipe.steps == null) return plan;
            for (int i = 0; i < recipe.steps.Count; i++)
            {
                GameFeatureStep step = recipe.steps[i];
                if (step == null) { plan.unresolvedReferences.Add("step"); continue; }
                if (step.type == GameFeatureStepType.InstallTemplate) ResolveTemplate(plan, step.referenceId, templates, assets);
                else if (step.type == GameFeatureStepType.AddAsset) ResolveAsset(plan, step.referenceId, assets);
                else if (step.type == GameFeatureStepType.EnableService)
                {
                    if (string.IsNullOrEmpty(step.referenceId)) AddUnique(plan.unresolvedReferences, "service");
                    else AddMissingService(plan, step.referenceId);
                }
            }
            return plan;
        }

        public bool CanInstall(GameFeaturePlan plan) { return plan != null && plan.IsValid; }

        public bool HasService(string typeName)
        {
            if (Runtime == null || string.IsNullOrEmpty(typeName)) return false;
            Type type = ResolveType(typeName);
            return type != null && Runtime.Get(type) != null;
        }

        private void ResolveTemplate(GameFeaturePlan plan, string id, TemplateLibrary templates, AssetCatalog assets)
        {
            if (string.IsNullOrEmpty(id)) { AddUnique(plan.unresolvedReferences, "template"); return; }
            TemplateDefinition template = templates == null ? null : templates.Find(id);
            if (template == null)
            {
                AddUnique(plan.unresolvedReferences, id);
                return;
            }
            AddUnique(plan.resolvedTemplates, template);
            if (template.requiredServices != null)
                for (int i = 0; i < template.requiredServices.Count; i++) AddMissingService(plan, template.requiredServices[i]);
            if (template.assetIds != null)
                for (int i = 0; i < template.assetIds.Count; i++) ResolveAsset(plan, template.assetIds[i], assets);
            if (template.dependencies != null)
                for (int i = 0; i < template.dependencies.Count; i++)
                    if (templates == null || templates.Find(template.dependencies[i]) == null) AddUnique(plan.unresolvedReferences, template.dependencies[i]);
        }

        private static void ResolveAsset(GameFeaturePlan plan, string id, AssetCatalog assets)
        {
            if (string.IsNullOrEmpty(id)) { AddUnique(plan.unresolvedReferences, "asset"); return; }
            AssetMetadata asset = assets == null ? null : assets.Find(id);
            if (asset == null) AddUnique(plan.unresolvedReferences, id);
            else AddUnique(plan.resolvedAssets, asset);
        }

        private void AddMissingService(GameFeaturePlan plan, string typeName)
        {
            if (!HasService(typeName)) AddUnique(plan.missingServices, typeName);
        }

        private static Type ResolveType(string typeName)
        {
            Type type = Type.GetType(typeName);
            if (type != null) return type;
            type = Type.GetType("Ghomash.GameKit." + typeName + ", Ghomash.GameKit");
            if (type != null) return type;
            return Type.GetType(typeName + ", Ghomash.GameKit");
        }

        private static void AddUnique(List<string> list, string value)
        {
            if (!string.IsNullOrEmpty(value) && !list.Contains(value)) list.Add(value);
        }

        private static void AddUnique(List<TemplateDefinition> list, TemplateDefinition value)
        {
            if (value != null && !list.Contains(value)) list.Add(value);
        }

        private static void AddUnique(List<AssetMetadata> list, AssetMetadata value)
        {
            if (value != null && !list.Contains(value)) list.Add(value);
        }
    }
}
