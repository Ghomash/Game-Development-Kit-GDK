# راهنمای واحد عملیات GDK

## Editor
- Reusable UI typography lives in Assets/GDK/Assets/Shared Fonts. Use the Noto Serif Bold and Nunito Regular SDF assets with RTLTextMeshPro. Their shared Persian fallback also lives in that folder.
- Start Here lists context export, asset indexing, template discovery, scene bootstrap and validation. Search on Start Here covers the full Workbench. Asset Intelligence Studio smoke checks are under QA & Validation > Assets > Studio.
- Open Workbench در Ghomash > GDK، Asset Library، Template Library و دسته‌های موضوعی را باز می‌کند. دکمه Run صرفاً dispatch است؛ گزارش خود ابزار را بررسی کنید.
- Assets > Index > Scan All Assets (GameKitAssetScanner) کاتالوگ را می‌سازد. Build Asset Manifest گزارش را صادر می‌کند. پس از تغییر دارایی ابتدا اسکن تازه انجام دهید. از Build Asset Catalog قدیمی استفاده نکنید؛ حذف شده چون زیر-دارایی‌ها را کامل ثبت نمی‌کرد.
- شناسه دقیق GUID:localFileID، scope، kind و اثرانگشت محتوا را برای بررسی و جست‌وجو استفاده کنید. بازبینی‌های دستی در Assets/GameKit/AI/AssetReviews.json نگهداری می‌شوند؛ با تغییر fingerprint بازبینی stale می‌شود.
- Workbench V1 در مخزن موجود است. مسیر منوها در MENU_MAP.md است؛ در صورت نیاز python Tools/EditorWorkbench/migrate_menus.py plan اجرا و فقط بعد از بررسی apply کنید. Restore نیازمند backup همان مهاجرت است.
- Asset Inventory 3: python Tools/gdk_inventory_compat.py --project "<Unity project>" --check. اصلاح فقط اگر نسخه و الگوی مورد انتظار تطبیق دارد. سازگاری و preview در Unity را تست کنید.

For read-only investigation of one asset file, use GameKitAssetScanner.InspectFileObjects(assetPath). It reports the main object and imported sub-assets with exact object keys and leaves the shared catalog and previews alone. InspectAsset(objectKey) selects a specific object when an exact identity is already known.

## Visual Intelligence
- مستندات مسیر Assets/GDK/Documentation/PackageDocs/VisualIntelligence/README.md و LocalAssetEngineV3.md. Local Asset Analyzer: انتخاب scope پوشه، preview، تنظیم Ollama محلی، تحلیل و سپس Asset Knowledge Dashboard. اطلاعات مدل استنباطی‌اند؛ بررسی فنی و نقش با Gateway ضروری است.
- جست‌وجوی Precomputed مستقل: python Tools/VisualIntelligence/precomputed_search.py --query "gold coin" --package gui_kit --kind sprite --limit 10
- در Precomputed Asset Browser از Verify source & locate استفاده کنید. هش فایل، meta و شناخت sub-asset باید تطبیق داشته باشند. Reference image دارایی قابل اتصال نیست.
- اتصال اختیاری Precomputed به موتور V3: python Tools/VisualIntelligence/integrate_precomputed.py --check؛ قبل از apply بکاپ تهیه کنید. خروجی‌های محلی و پیش‌نمایش‌ها در Library/GDKVisualIntelligence نگهداری می‌شوند و با پاک‌سازی Library ممکن است از بین بروند.
- داده آماده مستقل از SQLite Ollama است. مشاهده تصویر منبع برابر رندر واقعی Prefab/VFX نیست.

## CLI (Unity بسته باشد)
```powershell
python Tools/gdk_gateway.py --unity "<Unity executable>" --project "<Unity project>" --request Tools/requests/scan.json --log unity-scan.log
python Tools/gdk_smoke.py --unity "<Unity executable>" --project "<Unity project>" --out gdk-smoke-01
python Tools/gdk_template_suite.py --unity "<Unity>" --project "<Project>" --out gdk-templates-01 --play
```
خروجی تازه انتخاب کنید. با --edit-only آزمون smoke بدون Play Mode اجرا می‌شود. درخواست‌های scan, search, preview, build, inspect, review و compare در Tools/requests هستند. گزارش partial یا planned موفقیت نیست. نقش‌های asset و query را برای انتخاب دقیق تنظیم کنید. gdk_search_eval.py، gdk_portability.py و gdk_pickup_plan.py را با --help و مستندات API بررسی کنید.
برای نمونه Pickup از plan و apply جداگانه با gdk_pickup_plan.py و مسیر scene تازه استفاده کنید. قبل از apply شناسه‌های طرح را بررسی کنید.

## آزمون واقعی
- Build Gem Shop Trial: ابتدا ۱۰۰ سکه؛ خرید ۶۰، جلوگیری از خرید تکراری و رد خرید ۵۰ به دلیل کسری. Run Template Play Mode Checks وضعیت را گزارش می‌دهد.
- Build and Verify Asset Templates و Verify Saved Asset Templates برای آزمون ارجاع دقیق Sprite/Audio/Effect؛ Imported Graphics Trial برای پکیج جدید.
- سایر QAهای سیستم‌های Save، Progression، Scene Flow، Ads Configuration و Release را حفظ کنید. تست local/mock به معنی اتصال Backend واقعی نیست.
- Memory Match، Rune Cascade، دموی عمومی و دموی Audio/Feedback قدیمی از مسیر اصلی حذف شده‌اند. از بازسازی آن‌ها صرفاً برای نمونه‌سازی پرهیز کنید؛ تاریخچه Git برای بازیابی در دسترس است.

## پاک‌سازی دوم
Stage16 (offline planner, dashboard, safe generator) و Windows Player fresh/relaunch قدیمی حذف شدند؛ GameFeatureRecipe، Template Engine و QA اصلی باقی‌اند. MissionSystem، AudioManager، ObjectPoolService و GameSceneManager را مستقیماً استفاده کنید. RemoteConfigService حفظ شده و Cloud/Auth اختصاصی حذف شده‌اند.
