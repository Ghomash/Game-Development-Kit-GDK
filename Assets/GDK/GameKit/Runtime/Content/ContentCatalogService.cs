using System.Collections.Generic;

namespace Ghomash.GameKit
{
    public sealed class ContentCatalogService : GameKitServiceBehaviour
    {
        private AssetCatalog assetCatalog;
        private TemplateLibrary templateLibrary;

        public AssetCatalog AssetCatalog { get { return assetCatalog; } }
        public TemplateLibrary TemplateLibrary { get { return templateLibrary; } }

        public void SetCatalogs(AssetCatalog assets, TemplateLibrary templates)
        {
            assetCatalog = assets;
            templateLibrary = templates;
        }

        public List<AssetMetadata> SearchAssets(string query, int limit = 20)
        {
            return assetCatalog == null ? new List<AssetMetadata>() : assetCatalog.Search(query, limit);
        }

        public List<TemplateDefinition> SearchTemplates(string query, int limit = 20)
        {
            return templateLibrary == null ? new List<TemplateDefinition>() : templateLibrary.Search(query, limit);
        }
    }
}
