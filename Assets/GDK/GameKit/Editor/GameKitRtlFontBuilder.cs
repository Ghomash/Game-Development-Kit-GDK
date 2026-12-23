using System;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace Ghomash.GameKit.Editor
{
    /// <summary>Creates a scene-localizable TMP font from an imported font with Arabic-script coverage.</summary>
    public static class GameKitRtlFontBuilder
    {
        public static TMP_FontAsset LoadOrCreateDynamic(Font source, string assetPath)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));

            TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
            if (existing != null)
            {
                if (existing.atlasPopulationMode != AtlasPopulationMode.Dynamic || existing.sourceFontFile != source)
                    throw new InvalidOperationException("The font asset already exists with a different source or atlas mode: " + assetPath);
                return existing;
            }

            TMP_FontAsset font = TMP_FontAsset.CreateFontAsset(source);
            if (font == null)
                throw new InvalidOperationException("Unable to create a TMP font from " + source.name);

            font.name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            AssetDatabase.CreateAsset(font, assetPath);
            AssetDatabase.AddObjectToAsset(font.material, font);
            foreach (Texture2D atlas in font.atlasTextures)
                AssetDatabase.AddObjectToAsset(atlas, font);
            EditorUtility.SetDirty(font);
            return font;
        }
    }
}
