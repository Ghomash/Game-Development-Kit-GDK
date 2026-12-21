#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Ghomash.GameKit.Editor
{
    /// <summary>Search, filter, preview and annotate project assets. Manual notes are stored by GUID + Local File ID.</summary>
    internal sealed class GameKitAssetLibraryWindow : EditorWindow
    {
        private enum TypeFilter { All, Sprite, Audio, Prefab, Animation, Effect, Texture }
        private enum ViewMode { Library, Suggestions }

        private ViewMode viewMode = ViewMode.Library;
        private AssetRoleTemplate suggestionTemplate;
        private AssetRoleSpec suggestionRole;
        private string suggestionQuery = string.Empty;
        private string suggestionSignature = string.Empty;
        private AssetRoleSuggestionResult suggestionResult;
        private string suggestionSelectedKey = string.Empty;
        private UnityEngine.Object manualAsset;
        private string suggestionStatus = string.Empty;
        private MessageType suggestionStatusType = MessageType.Info;

        private readonly List<AssetMetadata> entries = new List<AssetMetadata>();
        private GameKitAssetReviews reviews;
        private AssetCatalog catalog;
        private string query = string.Empty;
        private TypeFilter typeFilter;
        private Vector2 listScroll;
        private Vector2 detailScroll;
        private string selectedKey = string.Empty;
        private AssetMetadata selected;
        private string labelsText = string.Empty;
        private string descriptionText = string.Empty;
        private string status = string.Empty;
        private MessageType statusType = MessageType.Info;
        private Texture preview;
        private string previewKey = string.Empty;
        private int previewTicks;
        private AudioClip playingClip;
        private string catalogStamp = string.Empty;

        [MenuItem("Ghomash/GDK/Assets/Browse Asset Library", priority = 15)]
        public static void Open()
        {
            var window = GetWindow<GameKitAssetLibraryWindow>("Asset Library");
            window.minSize = new Vector2(820f, 520f);
            window.Show();
        }

        /// <summary>Opens the Suggestions tab on one template role. Used by the Template Library window.</summary>
        internal static void OpenSuggestions(string templateId, string roleId)
        {
            var window = GetWindow<GameKitAssetLibraryWindow>("Asset Library");
            window.minSize = new Vector2(820f, 520f);
            window.viewMode = ViewMode.Suggestions;
            window.suggestionTemplate = GameKitAssetRoleRecommender.FindTemplate(templateId);
            window.suggestionRole = window.suggestionTemplate == null ? null : window.suggestionTemplate.FindRole(roleId);
            window.suggestionSignature = string.Empty;
            window.suggestionResult = null;
            window.suggestionStatus = string.Empty;
            window.Show();
            window.Repaint();
        }

        private void OnEnable()
        {
            Reload();
        }

        private void Reload()
        {
            catalog = AssetDatabase.LoadAssetAtPath<AssetCatalog>(GameKitAssetScanner.CatalogPath);
            reviews = GameKitAssetReviews.Load();
            entries.Clear();
            if (catalog != null && catalog.entries != null)
            {
                foreach (AssetMetadata entry in catalog.entries)
                {
                    if (entry == null) continue;
                    if (entry.asset == null) continue; // deleted or broken reference
                    entries.Add(reviews.Describe(entry));
                }
            }
            catalogStamp = catalog == null ? "No catalog yet. Press Rescan." : "Catalog version " + catalog.version + " | " + entries.Count + " assets";
            if (!string.IsNullOrEmpty(selectedKey))
            {
                selected = entries.Find(item => item.objectKey == selectedKey);
                if (selected == null) selectedKey = string.Empty;
                else LoadEditFields(selected);
            }
        }

        private void OnGUI()
        {
            DrawToolbar();
            if (viewMode == ViewMode.Suggestions)
            {
                DrawSuggestions();
                return;
            }
            if (entries.Count == 0)
            {
                EditorGUILayout.HelpBox(catalog == null
                    ? "Asset catalog not found at " + GameKitAssetScanner.CatalogPath + ". Press Rescan."
                    : "No assets in the catalog. Press Rescan.", MessageType.Info);
                return;
            }

            List<AssetMetadata> filtered = Filtered();
            EditorGUILayout.BeginHorizontal();
            DrawList(filtered);
            DrawDetails();
            EditorGUILayout.EndHorizontal();
        }

        private void DrawToolbar()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            if (GUILayout.Toggle(viewMode == ViewMode.Library, "Library", EditorStyles.toolbarButton, GUILayout.Width(85f))) viewMode = ViewMode.Library;
            if (GUILayout.Toggle(viewMode == ViewMode.Suggestions, "Suggestions", EditorStyles.toolbarButton, GUILayout.Width(90f))) viewMode = ViewMode.Suggestions;
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (GUILayout.Button("Rescan Assets", EditorStyles.toolbarButton, GUILayout.Width(110f))) Rescan();
            }
            query = GUILayout.TextField(query, EditorStyles.toolbarSearchField, GUILayout.MinWidth(220f));
            if (GUILayout.Button("Clear", EditorStyles.toolbarButton, GUILayout.Width(45f))) query = string.Empty;
            typeFilter = (TypeFilter)EditorGUILayout.EnumPopup(typeFilter, EditorStyles.toolbarPopup, GUILayout.Width(95f));
            GUILayout.FlexibleSpace();
            GUILayout.Label(catalogStamp, EditorStyles.miniLabel);
            EditorGUILayout.EndHorizontal();
            if (!string.IsNullOrEmpty(status)) EditorGUILayout.HelpBox(status, statusType);
        }

        private void Rescan()
        {
            try
            {
                AssetDatabase.SaveAssets();
                GameKitAssetScanner.ScanAssets("Assets");
                Reload();
                statusType = MessageType.Info;
                status = "Scan finished. Catalog has " + entries.Count + " assets. Manual notes are kept.";
            }
            catch (Exception exception)
            {
                statusType = MessageType.Error;
                status = "Scan failed: " + exception.Message;
                Debug.LogException(exception);
            }
        }

        private List<AssetMetadata> Filtered()
        {
            string q = string.IsNullOrWhiteSpace(query) ? string.Empty : query.Trim().ToLowerInvariant();
            var result = new List<AssetMetadata>();
            for (int i = 0; i < entries.Count; i++)
            {
                AssetMetadata item = entries[i];
                if (!MatchesType(item, typeFilter)) continue;
                if (q.Length > 0 && !MatchesQuery(item, q)) continue;
                result.Add(item);
            }
            return result;
        }

        private static bool MatchesType(AssetMetadata item, TypeFilter filter)
        {
            switch (filter)
            {
                case TypeFilter.All: return true;
                case TypeFilter.Sprite: return item.assetType == GdkAssetType.Sprite;
                case TypeFilter.Audio: return item.assetType == GdkAssetType.Audio;
                case TypeFilter.Prefab: return item.assetType == GdkAssetType.Prefab || item.assetType == GdkAssetType.PrefabVariant;
                case TypeFilter.Animation: return item.assetType == GdkAssetType.Animation;
                case TypeFilter.Effect: return IsEffect(item);
                case TypeFilter.Texture: return item.assetType == GdkAssetType.Texture;
                default: return true;
            }
        }

        private static bool IsEffect(AssetMetadata item)
        {
            // The project already groups effects in the "vfx" domain or by a ParticleSystem component.
            return item.vfxSystems != null && item.vfxSystems.Count > 0
                || string.Equals(item.domain, "vfx", StringComparison.OrdinalIgnoreCase);
        }

        private static bool MatchesQuery(AssetMetadata item, string query)
        {
            if (item.Matches(query)) return true;
            if (item.review != null)
            {
                for (int i = 0; i < item.review.labels.Count; i++)
                    if (!string.IsNullOrEmpty(item.review.labels[i]) && item.review.labels[i].ToLowerInvariant().Contains(query)) return true;
                if (!string.IsNullOrEmpty(item.review.description) && item.review.description.ToLowerInvariant().Contains(query)) return true;
            }
            return false;
        }

        private void DrawList(List<AssetMetadata> filtered)
        {
            EditorGUILayout.BeginVertical(GUILayout.Width(320f));
            EditorGUILayout.LabelField(filtered.Count + " of " + entries.Count + " assets", EditorStyles.boldLabel);
            listScroll = EditorGUILayout.BeginScrollView(listScroll);
            for (int i = 0; i < filtered.Count; i++)
            {
                AssetMetadata item = filtered[i];
                string label = (item.objectName ?? item.path) + "  [" + TypeLabel(item) + "]";
                if (item.review != null && item.review.labels != null && item.review.labels.Count > 0) label += " *";
                bool isSelected = item.objectKey == selectedKey;
                if (GUILayout.Toggle(isSelected, label, "Button"))
                {
                    if (!isSelected) Select(item);
                }
            }
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
        }

        private static string TypeLabel(AssetMetadata item)
        {
            if (IsEffect(item)) return "Effect";
            return item.assetType.ToString();
        }

        private void Select(AssetMetadata item)
        {
            selectedKey = item.objectKey ?? string.Empty;
            selected = item;
            preview = null;
            previewKey = string.Empty;
            previewTicks = 0;
            LoadEditFields(item);
        }

        private void LoadEditFields(AssetMetadata item)
        {
            labelsText = item.review == null || item.review.labels == null ? string.Empty : string.Join(", ", item.review.labels.ToArray());
            descriptionText = item.review == null ? string.Empty : item.review.description;
        }

        private void DrawDetails()
        {
            EditorGUILayout.BeginVertical();
            if (selected == null)
            {
                EditorGUILayout.HelpBox("Select an asset from the list to see its details, preview and notes.", MessageType.Info);
                EditorGUILayout.EndVertical();
                return;
            }
            detailScroll = EditorGUILayout.BeginScrollView(detailScroll);
            EditorGUILayout.LabelField(selected.objectName, EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Path", selected.path);
            EditorGUILayout.LabelField("Type", TypeLabel(selected) + (selected.assetType == GdkAssetType.Sprite ? " / " + selected.assetType : string.Empty));
            EditorGUILayout.LabelField("GUID", selected.guid ?? string.Empty);
            EditorGUILayout.LabelField("Local File ID", selected.localFileId.ToString());
            if (!string.IsNullOrEmpty(selected.fileGuid) && selected.fileGuid != selected.guid)
                EditorGUILayout.LabelField("File GUID", selected.fileGuid);
            if (selected.reviewStatus == "stale")
                EditorGUILayout.HelpBox("The asset content changed after the note was saved. Save the note again to refresh it.", MessageType.Warning);
            if (selected.reviewStatus == "inherited")
                EditorGUILayout.HelpBox("Showing the note saved on the source file.", MessageType.None);

            EditorGUILayout.Space();
            DrawPreview();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Manual notes", EditorStyles.boldLabel);
            labelsText = EditorGUILayout.TextField("Labels (comma separated)", labelsText);
            EditorGUILayout.LabelField("Description");
            descriptionText = EditorGUILayout.TextArea(descriptionText, GUILayout.MinHeight(60f));
            EditorGUILayout.BeginHorizontal();
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (GUILayout.Button("Save Notes", GUILayout.Width(120f))) SaveNotes();
            }
            if (GUILayout.Button("Select in Project", GUILayout.Width(140f)))
            {
                if (selected.asset != null)
                {
                    Selection.activeObject = selected.asset;
                    EditorGUIUtility.PingObject(selected.asset);
                }
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
        }

        private void DrawPreview()
        {
            if (selected == null) return;
            DrawPreviewFor(selected.asset, selected.objectKey);
        }

        private void DrawPreviewFor(UnityEngine.Object asset, string key)
        {
            if (asset == null) return;
            if (asset is AudioClip clip)
            {
                EditorGUILayout.LabelField("Audio preview");
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Play", GUILayout.Width(70f))) PlayClip(clip);
                if (GUILayout.Button("Stop", GUILayout.Width(70f))) StopClip();
                GUILayout.Label(Mathf.RoundToInt(clip.length * 1000f) + " ms | " + clip.frequency + " Hz | " + clip.channels + " ch", EditorStyles.miniLabel);
                EditorGUILayout.EndHorizontal();
                return;
            }
            if (!(asset is Texture) && !(asset is Sprite) && !(asset is GameObject)) return;
            if (previewKey != key)
            {
                preview = AssetPreview.GetAssetPreview(asset);
                previewKey = key;
                previewTicks = 0;
            }
            if (preview == null && previewTicks < 60)
            {
                preview = AssetPreview.GetAssetPreview(asset);
                previewTicks++;
                Repaint();
            }
            if (preview != null)
            {
                Rect area = GUILayoutUtility.GetRect(180f, 180f, GUILayout.ExpandWidth(false));
                EditorGUI.DrawPreviewTexture(area, preview, null, ScaleMode.ScaleToFit);
            }
            else
            {
                EditorGUILayout.HelpBox("No thumbnail yet. The asset preview is created during the next rescan, or when Unity finishes loading it.", MessageType.Info);
            }
        }

        private void SaveNotes()
        {
            if (selected == null) return;
            try
            {
                List<string> labels = labelsText.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(value => value.Trim().ToLowerInvariant())
                    .Where(value => value.Length > 0)
                    .Distinct()
                    .ToList();
                reviews.SaveManual(selected.objectKey, labels, descriptionText);
                labelsText = string.Join(", ", labels.ToArray());
                AssetDatabase.Refresh();
                reviews = GameKitAssetReviews.Load();
                for (int i = 0; i < entries.Count; i++)
                {
                    if (entries[i].objectKey != selected.objectKey) continue;
                    entries[i] = reviews.Describe(entries[i]);
                    selected = entries[i];
                    break;
                }
                statusType = MessageType.Info;
                status = "Notes saved for " + selected.objectName + " (" + selected.guid + ").";
            }
            catch (Exception exception)
            {
                statusType = MessageType.Error;
                status = "Could not save notes: " + exception.Message;
                Debug.LogException(exception);
            }
        }

        private void DrawSuggestions()
        {
            IReadOnlyList<AssetRoleTemplate> templates = GameKitAssetRoleRecommender.Templates;
            if (suggestionTemplate == null && templates.Count > 0) suggestionTemplate = templates[0];
            if (suggestionTemplate != null && (suggestionRole == null || suggestionRole.templateId != suggestionTemplate.id))
                suggestionRole = suggestionTemplate.roles.Count > 0 ? suggestionTemplate.roles[0] : null;

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PrefixLabel("Template");
            int templateIndex = Mathf.Max(0, IndexOfTemplate(templates, suggestionTemplate == null ? string.Empty : suggestionTemplate.id));
            int newTemplateIndex = EditorGUILayout.Popup(templateIndex,
                templates.Select(item => item.displayName + " (" + item.component + ")").ToArray(), GUILayout.Width(260f));
            if (newTemplateIndex != templateIndex && newTemplateIndex >= 0 && newTemplateIndex < templates.Count)
            {
                suggestionTemplate = templates[newTemplateIndex];
                suggestionRole = suggestionTemplate.roles.Count > 0 ? suggestionTemplate.roles[0] : null;
                suggestionSelectedKey = string.Empty;
            }
            EditorGUILayout.EndHorizontal();

            if (suggestionTemplate != null)
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.PrefixLabel("Role");
                int roleIndex = Mathf.Max(0, suggestionTemplate.roles.IndexOf(suggestionRole));
                int newRoleIndex = EditorGUILayout.Popup(roleIndex,
                    suggestionTemplate.roles.Select(item => item.displayName).ToArray(), GUILayout.Width(260f));
                if (newRoleIndex != roleIndex && newRoleIndex >= 0 && newRoleIndex < suggestionTemplate.roles.Count)
                {
                    suggestionRole = suggestionTemplate.roles[newRoleIndex];
                    suggestionSelectedKey = string.Empty;
                }
                EditorGUILayout.EndHorizontal();
            }
            if (suggestionTemplate == null || suggestionRole == null)
            {
                EditorGUILayout.HelpBox("No template roles are defined.", MessageType.Info);
                return;
            }
            EditorGUILayout.LabelField("Field", suggestionRole.sourceField + " | Required: " + suggestionRole.conditionText);
            suggestionQuery = EditorGUILayout.TextField("Filter (name, path, tag, note)", suggestionQuery);

            // Suggestions come from the current catalog only. A new role or filter never starts a project scan.
            string signature = suggestionTemplate.id + "|" + suggestionRole.roleId + "|" + suggestionQuery;
            if (signature != suggestionSignature || suggestionResult == null)
            {
                suggestionSignature = signature;
                suggestionResult = GameKitAssetRoleRecommender.Suggest(suggestionTemplate.id, suggestionRole.roleId, 12, suggestionQuery);
                suggestionSelectedKey = suggestionResult.suggestions.Count > 0 ? suggestionResult.suggestions[0].objectKey : string.Empty;
            }

            if (suggestionResult.status != "ok") EditorGUILayout.HelpBox(suggestionResult.message, MessageType.Error);
            else EditorGUILayout.LabelField(suggestionResult.message);
            if (!string.IsNullOrEmpty(suggestionStatus)) EditorGUILayout.HelpBox(suggestionStatus, suggestionStatusType);

            string resolveMessage;
            GameKitAssetRoleSelections.Resolve(suggestionTemplate.id, suggestionRole.roleId, out resolveMessage);
            EditorGUILayout.LabelField("Stored selection", resolveMessage);

            if (suggestionResult.suggestions.Count > 0)
            {
                AssetRoleSuggestion chosen = suggestionResult.suggestions.FirstOrDefault(item => item.objectKey == suggestionSelectedKey) ?? suggestionResult.suggestions[0];
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.BeginVertical(GUILayout.Width(360f));
                listScroll = EditorGUILayout.BeginScrollView(listScroll);
                for (int i = 0; i < suggestionResult.suggestions.Count; i++)
                {
                    AssetRoleSuggestion option = suggestionResult.suggestions[i];
                    string label = "#" + (i + 1) + " " + option.assetName + "  (" + option.score.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + ")";
                    bool isSelected = option.objectKey == suggestionSelectedKey;
                    if (GUILayout.Toggle(isSelected, label, "Button") && !isSelected) suggestionSelectedKey = option.objectKey;
                }
                EditorGUILayout.EndScrollView();
                EditorGUILayout.EndVertical();

                EditorGUILayout.BeginVertical();
                detailScroll = EditorGUILayout.BeginScrollView(detailScroll);
                EditorGUILayout.LabelField(chosen.assetName, EditorStyles.boldLabel);
                EditorGUILayout.LabelField("Path", chosen.path);
                EditorGUILayout.LabelField("Asset key", chosen.objectKey);
                EditorGUILayout.LabelField("Type", chosen.assetType);
                EditorGUILayout.LabelField("Note", chosen.hasOwnNote ? "Own manual note" : chosen.inheritedNote ? "File-level note (inherited)" : "No manual note");
                EditorGUILayout.LabelField("Reason", chosen.reason);
                AssetMetadata entry = entries.FirstOrDefault(item => item.objectKey == chosen.objectKey);
                DrawPreviewFor(entry == null ? null : entry.asset, "suggestion:" + chosen.objectKey);
                if (GUILayout.Button("Use This Asset", GUILayout.Width(160f)))
                {
                    string error;
                    if (GameKitAssetRoleSelections.Select(suggestionTemplate.id, suggestionRole.roleId, chosen.objectKey, out error))
                    {
                        suggestionStatusType = MessageType.Info;
                        suggestionStatus = "Selected: " + suggestionRole.roleId + " = " + chosen.objectKey;
                    }
                    else
                    {
                        suggestionStatusType = MessageType.Error;
                        suggestionStatus = "Not selected: " + error;
                    }
                }
                EditorGUILayout.EndScrollView();
                EditorGUILayout.EndVertical();
                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Manual asset selection (same conditions apply)", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            manualAsset = EditorGUILayout.ObjectField(manualAsset, typeof(UnityEngine.Object), false, GUILayout.Width(320f));
            if (GUILayout.Button("Use Manual Asset", GUILayout.Width(140f)))
            {
                string key = GameKitAssetScanner.ObjectKeyOf(manualAsset);
                string error;
                if (GameKitAssetRoleSelections.Select(suggestionTemplate.id, suggestionRole.roleId, key, out error))
                {
                    suggestionStatusType = MessageType.Info;
                    suggestionStatus = "Manual selection saved: " + suggestionRole.roleId + " = " + key;
                }
                else
                {
                    suggestionStatusType = MessageType.Error;
                    suggestionStatus = "Manual asset rejected: " + error;
                }
            }
            EditorGUILayout.EndHorizontal();
        }

        private static int IndexOfTemplate(IReadOnlyList<AssetRoleTemplate> templates, string id)
        {
            for (int i = 0; i < templates.Count; i++) if (templates[i].id == id) return i;
            return 0;
        }

        private void PlayClip(AudioClip clip)
        {
            try
            {
                Type audioUtil = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.AudioUtil");
                MethodInfo play = audioUtil == null ? null : audioUtil.GetMethod("PlayPreviewClip",
                    BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null,
                    new[] { typeof(AudioClip), typeof(int), typeof(bool) }, null);
                if (play == null)
                {
                    MethodInfo legacy = audioUtil == null ? null : audioUtil.GetMethod("PlayClip",
                        BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { typeof(AudioClip), typeof(bool), typeof(long) }, null);
                    if (legacy != null) { legacy.Invoke(null, new object[] { clip, false, 0L }); playingClip = clip; return; }
                    statusType = MessageType.Warning;
                    status = "Audio preview is not available in this Unity version. Use the speaker button on the asset preview.";
                    return;
                }
                StopClip();
                play.Invoke(null, new object[] { clip, 0, false });
                playingClip = clip;
            }
            catch (Exception exception)
            {
                statusType = MessageType.Warning;
                status = "Audio preview failed: " + exception.Message;
            }
        }

        private void StopClip()
        {
            playingClip = null;
            try
            {
                Type audioUtil = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.AudioUtil");
                MethodInfo stop = audioUtil == null ? null : audioUtil.GetMethod("StopPreviewClip", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
                if (stop != null) { stop.Invoke(null, null); return; }
                MethodInfo legacy = audioUtil == null ? null : audioUtil.GetMethod("StopAllClips", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
                if (legacy != null) legacy.Invoke(null, null);
            }
            catch (Exception) { }
        }

        private void OnDisable()
        {
            if (playingClip != null) StopClip();
        }
    }
}
#endif
