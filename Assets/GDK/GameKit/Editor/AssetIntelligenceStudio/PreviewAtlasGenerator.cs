#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.U2D;
using Object = UnityEngine.Object;

namespace Ghomash.GameKit.Editor.AssetIntelligenceStudio
{
    // A SpriteAtlas asset owns no texture until the build packs it. In the Editor the honest
    // evidence is the atlas membership: a contact sheet of every sprite the atlas packs.
    public sealed class SpriteAtlasImageGenerator : IAssetPreviewGenerator
    {
        const int MaxMembers = 64;
        public string Id => "sprite-atlas-contact-sheet";
        public bool CanGenerate(Object asset) => asset is SpriteAtlas;

        public void Generate(PreviewContext ctx)
        {
            var atlas = (SpriteAtlas)ctx.asset;
            var members = Members(atlas, out int total);
            if (members.Count == 0)
                throw new PreviewUnsupportedException("Sprite atlas has no resolvable sprite members in the Editor. Add sprites or sprite textures to the atlas.");
            int size = Mathf.Clamp(ctx.settings.uiSize, 256, 2048);
            int columns = Mathf.CeilToInt(Mathf.Sqrt(members.Count));
            int rows = Mathf.CeilToInt(members.Count / (float)columns);
            var materials = new Dictionary<Texture, Material>();
            try
            {
                PreviewPixels.Render(ctx, size, size, "Sprite atlas · " + members.Count + " packed sprites", () =>
                {
                    GL.PushMatrix();
                    try
                    {
                        GL.LoadOrtho();
                        for (int i = 0; i < members.Count; i++)
                        {
                            var sprite = members[i];
                            if (sprite.texture == null || sprite.rect.width <= 0 || sprite.rect.height <= 0) continue;
                            if (!materials.TryGetValue(sprite.texture, out var material))
                            {
                                material = PreviewPixels.CopyMaterial(sprite.texture);
                                if (sprite.associatedAlphaSplitTexture != null)
                                {
                                    material.SetTexture("_AlphaTex", sprite.associatedAlphaSplitTexture);
                                    material.SetFloat("_UseAlphaTex", 1);
                                }
                                materials[sprite.texture] = material;
                            }
                            int column = i % columns, row = i / columns;
                            var cell = new Rect(column / (float)columns, 1f - (row + 1) / (float)rows, 1f / columns, 1f / rows);
                            Draw(material, sprite, Fit(cell, sprite.rect.width / sprite.rect.height));
                        }
                    }
                    finally { GL.PopMatrix(); }
                });
            }
            finally
            {
                foreach (var material in materials.Values) Object.DestroyImmediate(material);
            }
            ctx.receipt.evidence = "Editor-side SpriteAtlas packable membership; each tile uses the exact source sprite mesh and texture.";
            ctx.receipt.message = "Contact sheet of " + members.Count + " of " + total + " packed sprites (max " + MaxMembers +
                "). The packed atlas texture, rotation and padding are produced at build time and are not sampled here.";
        }

        static Rect Fit(Rect cell, float aspect)
        {
            float pad = Mathf.Min(cell.width, cell.height) * .06f;
            cell = new Rect(cell.x + pad, cell.y + pad,
                Mathf.Max(.0001f, cell.width - 2 * pad), Mathf.Max(.0001f, cell.height - 2 * pad));
            float cellAspect = cell.width / cell.height;
            if (aspect > cellAspect)
            {
                float height = cell.width / aspect;
                return new Rect(cell.x, cell.y + (cell.height - height) * .5f, cell.width, height);
            }
            float width = cell.height * aspect;
            return new Rect(cell.x + (cell.width - width) * .5f, cell.y, width, cell.height);
        }

        static void Draw(Material material, Sprite sprite, Rect cell)
        {
            var vertices = sprite.vertices; var uv = sprite.uv; var triangles = sprite.triangles;
            if (vertices.Length == 0 || uv.Length != vertices.Length || triangles.Length == 0) return;
            if (!material.SetPass(0)) throw new InvalidOperationException("Sprite copy pass unavailable.");
            GL.Begin(GL.TRIANGLES);
            try
            {
                foreach (ushort index in triangles)
                {
                    Vector2 pixel = vertices[index] * sprite.pixelsPerUnit + sprite.pivot;
                    GL.TexCoord2(uv[index].x, uv[index].y);
                    GL.Vertex3(cell.x + pixel.x / sprite.rect.width * cell.width,
                        cell.y + pixel.y / sprite.rect.height * cell.height, 0);
                }
            }
            finally { GL.End(); }
        }

        static List<Sprite> Members(SpriteAtlas atlas, out int total)
        {
            var sprites = new List<Sprite>();
            var seen = new HashSet<string>();
            var visited = new HashSet<SpriteAtlas>();
            void Add(Sprite sprite)
            {
                if (sprite == null) return;
                var key = GameKitAssetScanner.ObjectKeyOf(sprite);
                if (string.IsNullOrEmpty(key) || !seen.Add(key)) return;
                sprites.Add(sprite);
            }
            void Collect(SpriteAtlas current, int depth)
            {
                if (current == null || depth > 2 || !visited.Add(current)) return;
                int before = sprites.Count;
                foreach (var packable in UnityEditor.U2D.SpriteAtlasExtensions.GetPackables(current))
                {
                    if (packable == null) continue;
                    var path = AssetDatabase.GetAssetPath(packable);
                    if (string.IsNullOrEmpty(path)) continue;
                    if (packable is Sprite single) { Add(single); continue; }
                    if (packable is SpriteAtlas nested) { Collect(nested, depth + 1); continue; }
                    if (packable is Texture2D) { foreach (var s in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()) Add(s); continue; }
                    if (AssetDatabase.IsValidFolder(path))
                    {
                        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { path }))
                            foreach (var s in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(guid)).OfType<Sprite>()) Add(s);
                        continue;
                    }
                    if (packable is GameObject prefab)
                        foreach (var renderer in prefab.GetComponentsInChildren<SpriteRenderer>(true)) Add(renderer.sprite);
                }
                // Variant atlases inherit their packable set from the master atlas.
                if (sprites.Count == before && current.isVariant)
                {
                    var master = UnityEditor.U2D.SpriteAtlasExtensions.GetMasterAtlas(current);
                    if (master != null) Collect(master, depth + 1);
                }
            }
            Collect(atlas, 0);
            total = sprites.Count;
            return sprites.OrderBy(s => s.name, StringComparer.OrdinalIgnoreCase).Take(MaxMembers).ToList();
        }
    }
}
#endif
