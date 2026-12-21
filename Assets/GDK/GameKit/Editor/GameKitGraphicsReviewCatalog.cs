#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Ghomash.GameKit.Editor
{
    /// <summary>
    /// Curated Persian descriptions and English labels for the graphics used by GDK mini-games,
    /// templates and pickups. Writes them into the Asset Library review store (AssetReviews.json)
    /// keyed by GUID + Local File ID, so they survive rescans, renames and moves, and are used by
    /// the Asset Library window, AI Gateway search ranking and role suggestions.
    /// </summary>
    public static class GameKitGraphicsReviewCatalog
    {
        private const string SpriteRoot = "Assets/GDK/Assets/GUI Kit Casual Game/ResourcesData/Sprite/";
        private const string EffectRoot = "Assets/GDK/Assets/Epic Toon FX/Prefabs/Interactive/";
        internal const string CatalogReportPath = GameKitAssetScanner.Root + "/GraphicsCatalog.md";

        private sealed class GraphicsEntry
        {
            public readonly string category;
            public readonly string path;
            public readonly string observedUse;
            public readonly string suggestedUse;
            public readonly string description;
            public readonly string[] labels;

            public GraphicsEntry(string category, string path, string observedUse, string suggestedUse,
                string description, params string[] labels)
            {
                this.category = category;
                this.path = path;
                this.observedUse = observedUse;
                this.suggestedUse = suggestedUse;
                this.description = description;
                this.labels = labels;
            }
        }

        private const string Ui = "رابط کاربری و کنترل‌های مشترک";
        private const string Runes = "رونی‌های Rune Cascade";
        private const string Shop = "فروشگاه و جواهرها";
        private const string Cards = "کارت‌ها و شانس";
        private const string Vfx = "افکت‌های تصویری (Epic Toon FX)";

        private static readonly GraphicsEntry[] Entries =
        {
            // ---------- Shared UI kit ----------
            new GraphicsEntry(Ui, SpriteRoot + "Common/button_green.png",
                "Rune Cascade and Memory Match primary action button (Play Again)",
                "primary action button", "دکمهٔ اصلی سبز با گوشه‌های گرد و لبهٔ برجسته؛ برای اقدام اصلی صفحه مثل «Play Again» و شروع دوبارهٔ دور.",
                "button", "primary", "green", "action", "confirm", "play-again", "ui"),
            new GraphicsEntry(Ui, SpriteRoot + "Common/button_yellow.png",
                "Rune Cascade mission claim button in the result panel",
                "secondary claim/reward button", "دکمهٔ زرد-نارنجی برای اقدام ثانویه؛ در پنل نتیجهٔ Rune Cascade برای دریافت پاداش مأموریت (Claim) استفاده شده است.",
                "button", "secondary", "yellow", "claim", "reward", "action", "ui"),
            new GraphicsEntry(Ui, SpriteRoot + "Common/ribbon_bg_yellow.png",
                "Title ribbon in Rune Cascade, Memory Match and Gem Rush",
                "screen title ribbon", "روبَان زرد ۹-برشی برای عنوان بالای صفحه؛ نام بازی روی آن نوشته می‌شود و در Rune Cascade، Memory Match و Gem Rush به کار رفته است.",
                "ribbon", "title", "banner", "header", "9-slice", "yellow", "ui"),
            new GraphicsEntry(Ui, SpriteRoot + "Common/common_white_box.png",
                "Board tiles/cells and UI cards in Rune Cascade, Memory Match and Gem Rush",
                "tile/card base panel", "کادر سفید گرد و ۹-برشی؛ پایهٔ خانه‌های صفحه، کاشی‌ها و کارت‌های UI که با رنگ‌دهی، ظاهر نهایی را می‌سازد.",
                "box", "tile", "cell", "panel", "9-slice", "white", "ui", "base"),
            new GraphicsEntry(Ui, SpriteRoot + "Common/common_dimed.png",
                "Result popup backdrop in Rune Cascade and Memory Match",
                "modal backdrop overlay", "لایهٔ تیرهٔ نیمه‌شفاف پشت پنل‌های پاپ‌آپ؛ هنگام نمایش پنل نتیجه، صفحهٔ بازی را تیره می‌کند.",
                "overlay", "dim", "backdrop", "modal", "popup", "mask", "ui"),
            new GraphicsEntry(Ui, SpriteRoot + "Common/reward_icon_gold.png",
                "Currency HUD and reward row in Rune Cascade and Memory Match",
                "currency/reward icon", "آیکن سکهٔ طلایی برای نمایش موجودی ارز در HUD و کنار متن پاداش پنل نتیجه.",
                "icon", "coin", "gold", "currency", "reward", "hud"),
            new GraphicsEntry(Ui, SpriteRoot + "Common/reward_icon_chest.png",
                "Reward popup role candidates in GDK templates",
                "chest/loot reward icon", "آیکن صندوق جایزه برای نمایش پاداش‌های جعبه‌ای یا لوت در فهرست جایزه‌ها و الگوهای پاداش.",
                "icon", "chest", "reward", "loot", "box"),
            new GraphicsEntry(Ui, SpriteRoot + "Common/reward_icon_energy.png",
                "Reward/energy resource role candidates in GDK templates",
                "energy/stamina resource icon", "آیکن انرژی (صاعقهٔ زرد) برای نمایش منابع مصرفی مثل انرژی در HUD و پاپ‌آپ پاداش.",
                "icon", "energy", "stamina", "lightning", "resource", "hud"),
            new GraphicsEntry(Ui, SpriteRoot + "Common/time_icon.png",
                "Moves counter in Rune Cascade and timer HUD in Memory Match",
                "timer/moves HUD icon", "آیکن کرنومتر برای شمارندهٔ حرکت یا زمان در HUD؛ در Rune Cascade کنار «Moves» و در Memory Match کنار زمان صفحه.",
                "icon", "timer", "clock", "stopwatch", "moves", "hud"),
            new GraphicsEntry(Ui, SpriteRoot + "Common/btn_icon_gem.png",
                "GemRush gem and Pickup visual role candidate",
                "gem currency/reward icon", "آیکن جواهر آبی-بنفش به‌عنوان ارز یا جایزه؛ در نقش‌های گرافیکی Gem Rush و Pickup پیشنهاد می‌شود.",
                "icon", "gem", "crystal", "currency", "reward", "shop", "blue"),
            new GraphicsEntry(Ui, SpriteRoot + "Common/top_status_bg_white.png",
                "Memory Match card face plate",
                "white status bar/card plate", "پلاک سفید مینیمال با گوشه‌های گرد؛ در Memory Match به‌عنوان صفحهٔ روشن پشت کارت‌ها استفاده شده است.",
                "plate", "status", "bar", "white", "background", "card", "ui"),
            new GraphicsEntry(Ui, SpriteRoot + "Play/play_bg_forest.png",
                "Rune Cascade gameplay background",
                "2D casual gameplay background", "پس‌زمینهٔ جنگلی با درختان تیره، مه و چمن سبز؛ زمینهٔ صفحهٔ Rune Cascade که رونی‌های رنگی روی آن خوانا هستند.",
                "background", "forest", "trees", "landscape", "nature", "gameplay", "blue"),
            new GraphicsEntry(Ui, SpriteRoot + "Lobby/lobby_bg.png",
                "Gem Rush and Memory Match background",
                "lobby/menu background", "پس‌زمینهٔ لابی با رنگ‌های آبی-سبز برای صفحه‌های منو و شروع بازی؛ در Gem Rush و Memory Match استفاده شده است.",
                "background", "lobby", "menu", "landscape", "casual", "blue"),
            new GraphicsEntry(Ui, SpriteRoot + "Popup/popup_bg.png",
                "Result popup panel in Rune Cascade and Memory Match",
                "modal popup/dialog background", "پس‌زمینهٔ پنل پاپ‌آپ آبی با گوشه‌های گرد و سایه؛ در Rune Cascade و Memory Match برای پنل نتیجه و دیالوگ‌ها.",
                "panel", "popup", "dialog", "frame", "blue", "result", "9-slice"),
            new GraphicsEntry(Ui, SpriteRoot + "Play_Continue_Pause_Result/result_star_large.png",
                "Score HUD icon in Rune Cascade and card emblem in Memory Match",
                "score/win star icon", "ستارهٔ درخشان طلایی برای امتیاز و نتیجه؛ در HUD کنار Score و در Memory Match به‌عنوان نقش پشت کارت‌ها.",
                "icon", "star", "score", "result", "win", "hud", "gold"),
            new GraphicsEntry(Ui, SpriteRoot + "RuneFuse/fusion_bg_glow.png",
                "Rune Cascade board glow backdrop",
                "soft glow/halo backdrop", "هالهٔ نورانی آبی-سفید با گوشه‌های گرد برای درخشش پشت صفحه یا پنل؛ در Rune Cascade پشت صفحهٔ بازی قرار گرفته است.",
                "glow", "halo", "light", "background", "backdrop", "vfx", "ui"),
            new GraphicsEntry(Ui, SpriteRoot + "Pass/pass_btn_collect.png",
                "Pickup Demo collect button and Gateway sample roles",
                "collect/claim action button", "دکمهٔ سبز «Collect/دریافت» با لبهٔ دندانه‌دار پایین؛ در Pickup Demo و نمونه‌های Gateway به‌عنوان دکمهٔ جمع‌آوری استفاده شده است.",
                "button", "collect", "claim", "green", "pass", "action"),

            // ---------- Rune Cascade runes ----------
            new GraphicsEntry(Runes, SpriteRoot + "RuneFuse/rune_sample_1.png",
                "Rune Cascade rune type 1 (purple)",
                "purple match-puzzle tile", "رونی بنفش با نشان دایرهٔ طلایی؛ نوع ۱ از ۵ نوع رونی Rune Cascade که با کاشی بنفش هم‌رنگ است.",
                "rune", "purple", "tile", "puzzle", "match", "rune-cascade"),
            new GraphicsEntry(Runes, SpriteRoot + "RuneFuse/rune_sample_6.png",
                "Rune Cascade rune type 2 (red)",
                "red match-puzzle tile", "رونی قرمز با نشان جمجمهٔ سفید؛ نوع ۲ از ۵ نوع رونی Rune Cascade که با کاشی قرمز-آجری هم‌رنگ است.",
                "rune", "red", "tile", "puzzle", "match", "rune-cascade"),
            new GraphicsEntry(Runes, SpriteRoot + "RuneFuse/rune_sample_12.png",
                "Rune Cascade rune type 3 (gold)",
                "gold match-puzzle tile", "رونی طلایی-نارنجی با نشان تاج؛ نوع ۳ از ۵ نوع رونی Rune Cascade که با کاشی خاکی-طلایی هم‌رنگ است.",
                "rune", "gold", "yellow", "tile", "puzzle", "match", "rune-cascade"),
            new GraphicsEntry(Runes, SpriteRoot + "RuneFuse/rune_sample_15.png",
                "Rune Cascade rune type 4 (green)",
                "green match-puzzle tile", "رونی سبز با نشان برگ؛ نوع ۴ از ۵ نوع رونی Rune Cascade که با کاشی سبز هم‌رنگ است.",
                "rune", "green", "tile", "puzzle", "match", "rune-cascade"),
            new GraphicsEntry(Runes, SpriteRoot + "RuneFuse/rune_sample_19.png",
                "Rune Cascade rune type 5 (blue)",
                "blue match-puzzle tile", "رونی آبی با نشان ستارهٔ سفید؛ نوع ۵ از ۵ نوع رونی Rune Cascade که با کاشی آبی هم‌رنگ است.",
                "rune", "blue", "tile", "puzzle", "match", "rune-cascade"),

            // ---------- Shop and gem art ----------
            new GraphicsEntry(Shop, SpriteRoot + "Shop/shop_icon_gem.png",
                "Shop Trial icon and shop icon role candidates",
                "gem shop currency icon", "آیکن جواهر صورتی-بنفش برای بخش فروشگاه و ارز جواهر؛ در Shop Trial و نقش shop icon استفاده می‌شود.",
                "icon", "gem", "diamond", "shop", "currency", "pink"),
            new GraphicsEntry(Shop, SpriteRoot + "Shop/shop_img_gem_0.png",
                "Gem Rush shop item art (small gem bundle)",
                "shop item art (small)", "تصویر چند جواهر بنفش کوچک؛ آیتم فروشگاه با ارزش کم در Gem Rush.",
                "gem", "shop", "item", "art", "purple", "crystal", "small"),
            new GraphicsEntry(Shop, SpriteRoot + "Shop/shop_img_gem_1.png",
                "Gem Rush shop item art (handful of gems)",
                "shop item art (medium)", "تصویر یک مشت جواهر بنفش؛ آیتم فروشگاه میان‌رده در Gem Rush.",
                "gem", "shop", "item", "art", "purple", "crystal", "medium"),
            new GraphicsEntry(Shop, SpriteRoot + "Shop/shop_img_gem_2.png",
                "Gem Rush shop item art (large gem pile)",
                "shop item art (large)", "تصویر تودهٔ بزرگ جواهرهای بنفش؛ آیتم فروشگاه پرارزش در Gem Rush.",
                "gem", "shop", "item", "art", "purple", "crystal", "large"),
            new GraphicsEntry(Shop, SpriteRoot + "Shop/shop_img_gem_3.png",
                "Gem Rush shop item art (leather pouch of gems)",
                "shop item art (pouch bundle)", "تصویر کیسهٔ چرمی پُر از جواهرهای بنفش؛ بستهٔ ویژهٔ جواهر در فروشگاه Gem Rush.",
                "gem", "shop", "item", "art", "purple", "pouch", "bag", "bundle"),
            new GraphicsEntry(Shop, SpriteRoot + "Shop/shop_img_gem_4.png",
                "Gem Rush shop item art (open safe full of gems)",
                "shop item art (mega bundle)", "تصویر گاوصندوق باز پُر از جواهرهای بنفش؛ بزرگ‌ترین بستهٔ فروشگاه در Gem Rush.",
                "gem", "shop", "item", "art", "purple", "safe", "chest", "mega"),

            // ---------- Cards and luck ----------
            new GraphicsEntry(Cards, SpriteRoot + "Character_List_Select/character_list_frame_blue.png",
                "Memory Match card back frame",
                "card back / vertical frame", "قاب کارت عمودی آبی-فیروزه‌ای با سربرگ تیره؛ در Memory Match به‌عنوان پشت کارت‌های حافظه استفاده شده است.",
                "frame", "card", "card-back", "blue", "memory", "puzzle"),
            new GraphicsEntry(Cards, SpriteRoot + "Roulette/roulette_icon_clover.png",
                "Reward and roulette icon lists in GDK templates and scenes",
                "luck/clover reward icon", "آیکن شبدر چهارپر سبز برای شانس و جایزه؛ در فهرست آیکن‌های جایزه و چرخ شانس استفاده می‌شود.",
                "icon", "clover", "four-leaf", "luck", "green", "roulette", "reward"),

            // ---------- Epic Toon FX prefabs ----------
            new GraphicsEntry(Vfx, EffectRoot + "Stars/StarPoof.prefab",
                "Rune Cascade pop effect; Memory Match flip and match effect",
                "small pop/burst feedback effect", "افکت انفجار ستاره‌ای کوچک؛ برای ترکیدن گروه رونی در Rune Cascade و برگرداندن/تطبیق کارت در Memory Match.",
                "vfx", "effect", "pop", "star", "burst", "particle", "feedback", "epic-toon-fx"),
            new GraphicsEntry(Vfx, EffectRoot + "Stars/StarExplosion.prefab",
                "Rune Cascade and Memory Match win celebration",
                "win celebration effect", "انفجار بزرگ ستاره‌ای برای جشن برد؛ در Rune Cascade و Memory Match هنگام باز شدن پنل برد پخش می‌شود.",
                "vfx", "effect", "win", "star", "celebration", "burst", "epic-toon-fx"),
            new GraphicsEntry(Vfx, EffectRoot + "Sparkle/SparkleArea/SparkleAreaYellow.prefab",
                "Rune Cascade cascade wave effect",
                "cascade/combo area sparkle effect", "درخشش نقطه‌ای زرد در یک ناحیه؛ افکت موج آبشاری Rune Cascade هنگام خودترکیدن گروه ۴ رونی یا بیشتر.",
                "vfx", "effect", "cascade", "sparkle", "area", "yellow", "combo", "epic-toon-fx"),
            new GraphicsEntry(Vfx, EffectRoot + "Money/MoneyCoinFountain.prefab",
                "Rune Cascade and Memory Match win reward burst",
                "coin fountain reward effect", "فوارهٔ سکه‌های طلایی برای جشن پاداش برد؛ همراه StarExplosion در پایان دور موفق پخش می‌شود.",
                "vfx", "effect", "win", "coin", "money", "fountain", "reward", "epic-toon-fx"),
            new GraphicsEntry(Vfx, EffectRoot + "Money/MoneyCoinBlast.prefab",
                "Rune Cascade mission claim and Memory Match reward claim",
                "claim/reward coin blast effect", "انفجار سکه‌ها هنگام دریافت جایزه؛ در دکمهٔ Claim مأموریت Rune Cascade و Claim پاداش Memory Match.",
                "vfx", "effect", "claim", "coin", "money", "blast", "reward", "epic-toon-fx"),
            new GraphicsEntry(Vfx, EffectRoot + "Loot/ItemSparkle/ItemSparkleYellow.prefab",
                "Shop Trial purchase effect",
                "item sparkle/purchase effect", "برق ملایم دور آیتم برای نشان‌دادن ارزش یا قابلیت دریافت؛ در Shop Trial به‌عنوان افکت خرید/آیتم.",
                "vfx", "effect", "sparkle", "item", "yellow", "purchase", "shop", "epic-toon-fx"),
            new GraphicsEntry(Vfx, EffectRoot + "Loot/GlowOrb/GlowOrbBlue.prefab",
                "Selected for pickup.effect and shoptrial.purchase_effect role suggestions",
                "glow orb/pickup effect", "گوی نورانی آبی برای جرقهٔ جادویی یا جایزه؛ در نقش‌های pickup.effect و shoptrial.purchase_effect پیشنهاد می‌شود.",
                "vfx", "effect", "orb", "glow", "blue", "magic", "loot", "epic-toon-fx")
        };

        [MenuItem("Ghomash/GDK/Visual Design/Graphics Reviews/Seed Missing Reviews", priority = 60)]
        public static void SeedMissingMenu()
        {
            Seed(false);
        }

        [MenuItem("Ghomash/GDK/Visual Design/Graphics Reviews/Refresh Curated Reviews", priority = 61)]
        public static void RefreshCuratedMenu()
        {
            Seed(true);
        }

        [MenuItem("Ghomash/GDK/Visual Design/Graphics Reviews/Export Graphics Catalog", priority = 62)]
        public static void ExportCatalogMenu()
        {
            ExportCatalog();
        }

        [MenuItem("Ghomash/GDK/QA & Validation/Assets/Verify Graphics Reviews", priority = 63)]
        public static void VerifyMenu()
        {
            Verify();
        }

        /// <summary>
        /// Checks every curated graphic has a live review with labels and a description, then probes the
        /// AI Gateway search ranking with label-based queries. Writes GraphicsReviewsReport.md.
        /// </summary>
        public static bool Verify()
        {
            GameKitAssetReviews reviews = GameKitAssetReviews.Load();
            var lines = new List<string>();
            int current = 0, inherited = 0, missing = 0;
            for (int i = 0; i < Entries.Length; i++)
            {
                GraphicsEntry entry = Entries[i];
                AssetMetadata asset = Resolve(entry.path);
                AssetMetadata described = asset == null ? null : reviews.Describe(asset);
                AssetReview review = described == null ? null : described.review;
                bool ok = review != null && review.labels != null && review.labels.Count > 0
                    && !string.IsNullOrEmpty(review.description);
                if (ok)
                {
                    if (described.reviewStatus == "current") current++;
                    else inherited++;
                }
                else missing++;
                lines.Add((ok ? "PASS " : "FAIL ") + entry.path + " | status="
                    + (described == null ? "missing" : described.reviewStatus) + " labels="
                    + (review == null || review.labels == null ? "none" : string.Join(",", review.labels.ToArray()))
                    + " description=" + (review == null || string.IsNullOrEmpty(review.description) ? "missing" : "present"));
            }

            var searches = new[]
            {
                new { query = "cascade combo sparkle", kind = "Prefab", label = "cascade" },
                new { query = "primary green button", kind = "Sprite", label = "primary" },
                new { query = "forest gameplay background", kind = "Sprite", label = "forest" }
            };
            int searchPassed = 0;
            for (int i = 0; i < searches.Length; i++)
            {
                AiGatewayResult result = GameKitAiGateway.SearchAssets(searches[i].query, 5, null, searches[i].kind);
                AssetMetadata hit = result.assets.FirstOrDefault(asset => asset != null && asset.review != null
                    && asset.review.labels != null
                    && asset.review.labels.Any(label => string.Equals(label, searches[i].label, StringComparison.OrdinalIgnoreCase)));
                bool ok = hit != null;
                if (ok) searchPassed++;
                lines.Add((ok ? "PASS " : "FAIL ") + "gateway_search_" + searches[i].query.Replace(" ", "_")
                    + " | kind=" + searches[i].kind + " hit=" + (hit == null ? "none" : hit.path)
                    + " top=" + (result.assets.Count == 0 ? "none" : result.assets[0].path));
            }

            bool allOk = missing == 0 && searchPassed == searches.Length;
            var builder = new StringBuilder();
            builder.AppendLine("# گزارش بازبینی گرافیک‌های GDK");
            builder.AppendLine();
            builder.AppendLine("تاریخ تولید (UTC): " + DateTime.UtcNow.ToString("o"));
            builder.AppendLine();
            builder.AppendLine("- مجموع گرافیک‌های فهرست: " + Entries.Length);
            builder.AppendLine("- بازبینی current: " + current);
            builder.AppendLine("- بازبینی inherited: " + inherited);
            builder.AppendLine("- بدون بازبینی: " + missing);
            builder.AppendLine("- جست‌وجوی Gateway موفق: " + searchPassed + " از " + searches.Length);
            builder.AppendLine("- نتیجهٔ کلی: " + (allOk ? "PASS" : "FAIL"));
            builder.AppendLine();
            builder.AppendLine("## جزئیات");
            builder.AppendLine();
            for (int i = 0; i < lines.Count; i++) builder.AppendLine("- " + lines[i]);
            string reportPath = GameKitAssetScanner.Root + "/GraphicsReviewsReport.md";
            string absolute = Path.Combine(Directory.GetCurrentDirectory(), reportPath);
            Directory.CreateDirectory(Path.GetDirectoryName(absolute));
            File.WriteAllText(absolute, builder.ToString(), new UTF8Encoding(false));
            AssetDatabase.ImportAsset(reportPath);
            Debug.Log("[GameKit][GraphicsReviews] verify=" + (allOk ? "passed" : "failed") + " total=" + Entries.Length
                + " current=" + current + " inherited=" + inherited + " missing=" + missing
                + " gatewaySearches=" + searchPassed + "/" + searches.Length + " report=" + reportPath);
            return allOk;
        }

        /// <summary>
        /// Writes curated reviews into AssetReviews.json. Existing manual notes are kept unless
        /// overwriteCurated is true (only the curated keys are replaced).
        /// </summary>
        public static int Seed(bool overwriteCurated)
        {
            GameKitAssetReviews reviews = GameKitAssetReviews.Load();
            var batch = new List<AssetReview>();
            var missing = new List<string>();
            int skipped = 0;
            for (int i = 0; i < Entries.Length; i++)
            {
                GraphicsEntry entry = Entries[i];
                AssetMetadata asset = Resolve(entry.path);
                if (asset == null || string.IsNullOrEmpty(asset.objectKey) || string.IsNullOrEmpty(asset.contentFingerprint))
                {
                    missing.Add(entry.path);
                    continue;
                }
                if (!overwriteCurated && reviews.Current(asset) != null)
                {
                    skipped++;
                    continue;
                }
                batch.Add(new AssetReview
                {
                    objectKey = asset.objectKey,
                    contentFingerprint = asset.contentFingerprint,
                    evidenceKind = "visual",
                    evidence = "Curated from GDK usage and visual inspection of the asset preview",
                    description = entry.description,
                    observedUse = entry.observedUse,
                    suggestedUse = entry.suggestedUse,
                    labels = new List<string>(entry.labels)
                });
            }
            if (batch.Count > 0) reviews.SaveBatch(batch);
            AssetDatabase.Refresh();
            Debug.Log("[GameKit][GraphicsReviews] saved=" + batch.Count + " skipped=" + skipped + " missing=" + missing.Count
                + " total=" + Entries.Length + (missing.Count > 0 ? " missingPaths=" + string.Join(",", missing.ToArray()) : string.Empty));
            return batch.Count;
        }

        /// <summary>Writes a human-readable catalog of the curated graphics, labels and review status.</summary>
        public static string ExportCatalog()
        {
            GameKitAssetReviews reviews = GameKitAssetReviews.Load();
            var builder = new StringBuilder();
            builder.AppendLine("# کاتالوگ گرافیک‌های GDK");
            builder.AppendLine();
            builder.AppendLine("تاریخ تولید (UTC): " + DateTime.UtcNow.ToString("o"));
            builder.AppendLine();
            builder.AppendLine("این فهرست از روی برچسب‌ها و توضیحات دستیِ ثبت‌شده در `Assets/GameKit/AI/AssetReviews.json` ساخته می‌شود.");
            builder.AppendLine("هر توضیح/لیبل با کلید GUID + Local File ID به Asset چسبیده و بعد از اسکن مجدد، تغییر نام یا جابه‌جایی حفظ می‌شود.");
            builder.AppendLine();

            int ready = 0, missing = 0;
            var categories = Entries.Select(entry => entry.category).Distinct().ToList();
            for (int c = 0; c < categories.Count; c++)
            {
                string category = categories[c];
                builder.AppendLine("## " + category);
                builder.AppendLine();
                for (int i = 0; i < Entries.Length; i++)
                {
                    GraphicsEntry entry = Entries[i];
                    if (entry.category != category) continue;
                    AssetMetadata asset = Resolve(entry.path);
                    AssetMetadata described = asset == null ? null : reviews.Describe(asset);
                    AssetReview review = described == null ? null : described.review;
                    string status = described == null ? "یافت نشد" : described.reviewStatus;
                    if (review != null) ready++; else missing++;
                    builder.AppendLine("### `" + Path.GetFileName(entry.path) + "`");
                    builder.AppendLine();
                    builder.AppendLine("- **مسیر:** `" + entry.path + "`");
                    builder.AppendLine("- **توضیح:** " + (review != null && !string.IsNullOrEmpty(review.description) ? review.description : entry.description));
                    builder.AppendLine("- **لیبل‌ها:** " + (review != null && review.labels != null && review.labels.Count > 0
                        ? string.Join(", ", review.labels.Select(label => "`" + label + "`").ToArray())
                        : "—"));
                    builder.AppendLine("- **کاربرد مشاهده‌شده:** " + (review != null && !string.IsNullOrEmpty(review.observedUse) ? review.observedUse : entry.observedUse));
                    builder.AppendLine("- **پیشنهاد کاربرد:** " + (review != null && !string.IsNullOrEmpty(review.suggestedUse) ? review.suggestedUse : entry.suggestedUse));
                    builder.AppendLine("- **وضعیت بازبینی:** `" + status + "`");
                    builder.AppendLine();
                }
            }
            builder.AppendLine("## خلاصه");
            builder.AppendLine();
            builder.AppendLine("- مجموع گرافیک‌های فهرست: " + Entries.Length);
            builder.AppendLine("- دارای توضیح و لیبل در فروشگاه بازبینی: " + ready);
            builder.AppendLine("- بدون بازبینی: " + missing);
            string markdown = builder.ToString();
            string absolute = Path.Combine(Directory.GetCurrentDirectory(), CatalogReportPath);
            Directory.CreateDirectory(Path.GetDirectoryName(absolute));
            File.WriteAllText(absolute, markdown, new UTF8Encoding(false));
            AssetDatabase.ImportAsset(CatalogReportPath);
            Debug.Log("[GameKit][GraphicsReviews] catalog=" + CatalogReportPath + " entries=" + Entries.Length + " reviewed=" + ready + " missing=" + missing);
            return CatalogReportPath;
        }

        /// <summary>
        /// Resolves a PNG to its Sprite sub-asset (the graphic the templates actually reference) and
        /// falls back to the main asset for prefabs or textures without sprites.
        /// </summary>
        internal static AssetMetadata Resolve(string path)
        {
            if (path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            {
                UnityEngine.Object[] all = AssetDatabase.LoadAllAssetsAtPath(path);
                string fileName = Path.GetFileNameWithoutExtension(path);
                Sprite sprite = all.OfType<Sprite>().FirstOrDefault(candidate => candidate != null
                        && string.Equals(candidate.name, fileName, StringComparison.OrdinalIgnoreCase))
                    ?? all.OfType<Sprite>().FirstOrDefault(candidate => candidate != null);
                if (sprite != null)
                {
                    string key = GameKitAssetScanner.ObjectKeyOf(sprite);
                    AssetMetadata resolved = string.IsNullOrEmpty(key) ? null : GameKitAssetScanner.InspectAsset(key);
                    if (resolved != null) return resolved;
                }
            }
            return GameKitAssetScanner.InspectAsset(path);
        }
    }
}
#endif
