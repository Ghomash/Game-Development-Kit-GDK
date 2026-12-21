# GDK Lean Cleanup — نسخه مبنا fa83cbd (main)
نسخه جدید واقعاً با Git fetch دریافت شد. پچ روی سورس commit fa83cbd تهیه شده است؛ شاخه GitHub یا سیستم شما در این مرحله تغییر نکرده است. پاک‌سازی برای کیت توسعه قابل‌استفاده مجدد طراحی شده، نه برای بازی‌های نمونه قدیمی.

## نصب امن
1. Unity را ببندید. در پروژه یک commit پشتیبان تهیه کنید و یک شاخه تازه بسازید:
   git switch -c cleanup-gdk
2. ZIP را **بیرون پروژه** استخراج کنید (مثلاً D:\GDK-Cleanup). از PowerShell ریشه Unity:
```powershell
python "D:\GDK-Cleanup\apply_cleanup.py" plan --project .
python "D:\GDK-Cleanup\apply_cleanup.py" apply --project .
```
اجرای plan هیچ فایل پروژه را تغییر نمی‌دهد. اگر BLOCKED شد، apply نکنید. اسکریپت git apply --check --index و بررسی رشته GUID/type در Assets/ProjectSettings/Packages را انجام می‌دهد؛ اگر Scene/Prefab جدیدی به کلاس حذف‌شده وابسته باشد، متوقف می‌شود. در صورت وجود نسخه جداگانه Workbench V2 یا تغییرات جدید سورس که با پچ تطبیق ندارد، توقف عمدی است. فایل‌های تولیدشده Assets/GameKit/AI (کاتالوگ، گزارش و غیره) ممکن است ارجاع قدیمی داشته باشند؛ گزارش را بررسی و داده خود را پشتیبان بگیرید. بازبینی‌های دستی و انتخاب‌های Asset را حذف نکنید.
3. apply تغییرات را در index و working tree ثبت (stage) می‌کند. commit یا push خودکار ندارد:
```powershell
git diff --cached --stat
git diff --cached --check
```
4. Unity را باز کنید؛ Console، Workbench > Check Workbench Discovery، اسکن Asset، ساخت Manifest، Build Gem Shop Trial و Run Template Play Mode Checks را بررسی کنید. بررسی Stage 11 تا 14 برای سرویس‌ها حفظ شده است. سپس در صورت تأیید commit کنید.
5. برای بازگرداندن **قبل از commit یا بعد از آن در صورتی که فایل‌ها دقیقاً در وضعیت پچ باشند**:
```powershell
python "D:\GDK-Cleanup\apply_cleanup.py" restore --project .
```
یا در Git یک revert برای commit پاک‌سازی ایجاد کنید. restore از جایگزینی فایل‌های ناسازگار خودداری می‌کند.

## آمار
- ۲۰ README قدیمی روت + START_HERE و INSTALL_LOCAL_ASSET_V3 و GDK_Folder_Structure؛ ۲۳ سند قدیمی جمع‌آوری شدند.
- README.md واحد و Documentation/OPERATIONS_FA.md به جای آن‌ها؛ AGENTS.md اصلاح شده و MENU_MAP.md باقی است.
- Runtime: ۱۲۲ → ۱۱۳ فایل C# (۹ حذف). Editor: ۷۹ → ۷۰ فایل C# (۹ حذف).
- ۸۱ route Workbench → ۷۲؛ ۹ فرمان مربوط به قابلیت‌های حذف‌شده حذف شده‌اند.
- ۷۱ حذف فایل (شامل meta، اسناد و cache)، ۱۸ اصلاح، ۲ ایجاد. فهرست دقیق CHANGED_FILES.tsv.
- هیچ دارایی گرافیک/صدا، پلاگین Vendor، Package یا ProjectSettings حذف نشده است.

## Runtime حذف‌شده (همراه با .meta)
| مسیر نسبی Runtime | دلیل |
| --- | --- |
| MiniGame/MemoryMatchCard.cs, MemoryMatchGame.cs | نمونه‌گیم کامل اختصاصی، نه سیستم عمومی |
| MiniGame/RuneCascadeGame.cs, RuneCascadeRune.cs | نمونه پازل اختصاصی و وابسته به دمو |
| Debug/GameKitDemoController.cs | کنترلر دموی عمومی قدیمی |
| Audio/Stage12AudioFeedbackDemoController.cs | کنترلر نمایشی مخصوص دمو Stage 12؛ AudioManager و FeedbackManager باقی‌اند |
| AI/GameKitAiWorkflow.cs | ثبت Audit در حافظه Runtime، بدون جریان عملی Gateway؛ حذف اتصال از Wizard |
| Score/ScoreboardService.cs | جدول رتبه حافظه‌ای، بدون ماندگاری یا سرویس شبکه پیش‌فرض؛ حذف اتصال از Wizard (Leaderboard واقعی در آینده باید طراحی شود) |
| Platform/NotificationScheduler.cs | Wrapper ساده بدون Provider واقعی مخزن؛ حذف اتصال از Wizard. INotificationService/ConsentSystem/PlatformServices باقی‌ هستند |

## Editor حذف‌شده
- GameKitAssetCatalogBuilder.cs: پیاده‌سازی تکراری ضعیف‌تر، پاک کردن entries و فقط MainAsset؛ GameKitAssetScanner نگه داشته شد.
- GameKitDemoSceneWizard.cs: سازنده دموی عمومی قدیمی.
- GameKitMemoryMatchBuilder.cs, GameKitMemoryMatchChecks.cs, GameKitMemoryMatchVisualCheck.cs
- GameKitRuneCascadeBuilder.cs, GameKitRuneCascadeChecks.cs, GameKitRuneCascadeVisualCheck.cs
- Stage12/Stage12DemoBuilder.cs: دمو اختصاصی؛ AuthoringTools و QA صوت/Feedback باقی‌اند.
- GameKitProjectWizard و Stage11To14Checks اصلاح شدند؛ تست Input System برای GemRush باقی است. ۹ route، منوهای قدیمی در map و Skill عمودی اصلاح شدند.

## اسناد روت
README_B/C/D: دستور پچ‌های قدیمی؛ حذف. READMEهای AssetInventory, AssetReview, Batch, Portability, SearchQuality: اطلاعات عملی فشرده شد. READMEهای Pickup/ThreeCrystals/GemShop/ImportedGraphics/TemplateSuite/UnityEditorTemplates و PlayMode/Smoke: راهنمای عملیات و تست واحد جایگزین شد. README_GDK_WORKBENCH و README_PRECOMPUTED و INSTALL_LOCAL_ASSET_V3: در راهنمای واحد خلاصه و به مستندات اصلی لینک داده شد. فایل‌های تاریخچه در Git قابل بازیابی هستند.
AGENTS.md، README.md، MENU_MAP.md باقی بمانند؛ MENU_MAP برای مهاجرت/تفسیر مسیرها مفید است. Validation تاریخی به معنی تأیید نسخه فعلی نیست.

## کاندید پاک‌سازی دوم (فعلاً عمداً حذف نشده)
- Backups/Stage15_PreMigration_2026-12-18 حدود 48.6 MB فایل دارد؛ AssetCatalog/Manifest/ScanReport قابل تولید مجدد اما AssetReviews و AssetRoleSelections ممکن است دانش دستی ارزشمند داشته باشند. ابتدا فایل‌ها را جداگانه خارج از Git ذخیره و تأیید کنید. سپس اگر نسخه جاری دیگر نیاز ندارد، فولدر Backup را از index حذف و ignore کنید. پچ به آن دست نمی‌زند.
- ArchiveEvidence_B.json و ArchivePathCorrections.json تاریخچه آرشیو قدیمی‌اند و در منابع فعال بررسی‌شده فراخوانی نشدند. انتقال به آرشیو خارج از روت منطقی است؛ کوچک و قابل نگهداری‌اند.
- GameKitProductionSystems.cs: QuestService موازی MissionSystem، تعریف‌های خام Character/Enemy/Skill و wrapperهای Obsolete برای Audio/Scene/Pool. حذف یکجا ممکن است API آینده را از بین ببرد؛ Test Stage11To14 به GameKitPoolService وابسته است. پس از تعیین دامنه بازی‌ها و مهاجرت تست و Contract جدا کنید.
- CloudAndRemoteServices.cs، IAP و Notification Provider contracts: اتصال سرویس واقعی ندارد؛ به جای حذف کور، از Bootstrap پیش‌فرض به ماژول انتخابی منتقل شود.
- Stage16 Game Builder در وضعیت plan/config است؛ حذف نمی‌شود چون مرحله ۴ نقشه راه به آن وابسته است. نباید به‌عنوان تولیدکننده واقعی Scene معرفی شود.
- GameKitStage8SelfCheck.cs (Runtime) و Stage12PoolLifecycleProbe تست‌اند، نه Gameplay. انتقال به assembly تست با حفظ آزمون Player روی Build واقعی پیشنهاد می‌شود.
- GemRush، Pickup، ShopTrial، TemplateSceneBuilder و Stage11Demo به آزمون‌های واقعی/تمپلیت‌های باقی‌مانده وصل‌اند؛ حذف در این بسته باعث شکست ابزارها می‌شود. هسته اقتصاد/Inventory/Save/Reward/Progression/Feedback/UI و Role Recommender حفظ شده است.
- EditorAssetInventoryBridge، VisualIntelligence، Precomputed، Local/Ollama حفظ شوند؛ ممکن است در مرحله ۲ موتور جست‌وجو ادغام شود.
- GameKitProjectWizard هنوز سرویس‌های زیادی را به‌صورت پیش‌فرض اضافه می‌کند؛ مرحله بعد باید Bootstrap ماژولار بسازد.
- حذف پوشه‌های نمونهٔ افزونه‌های خریداری‌شده بدون بررسی وابستگی‌های پکیج، License و GUID پیشنهاد نمی‌شود.

## اعتبارسنجی
- Git baseline: ۸۹ blob قبلی پچ با commit fa83cbd مقایسه شدند؛ همه دقیقاً مطابق.
- ۲۰۳ فایل C# GameKit شامل Integration بررسی شدند؛ پس از اصلاح، هیچ ارجاع شناخته‌شده به نام کلاس‌های اصلی حذف‌شده در فایل‌های باقی‌مانده GameKit پیدا نشد.
- ۱٬۰۴۵ فایل Unity serialized فعال در Git (scene/prefab/asset/controller/anim و ...) با GUIDهای حذف‌شده کنترل شدند؛ صفر تطبیق. Backup خارج Assets دارای ارجاع تاریخی است و عمداً دست‌نخورده باقی ماند.
- روی نسخه جدا از baseline، plan/apply/restore با git apply --check --index موفق. restore تغییری نسبت به baseline باقی نگذاشت. تست prefab با GUID حذفی شبیه‌سازی شد و guard قبل از حذف متوقف شد.
- ۴ آزمون Python مهاجرت منو موفق شدند.
- Unity در محیط اجرای فعلی در دسترس نبود؛ compile، Play Mode، reflection، فایل‌های باینری ناشناخته و تمام ارجاعات پروژه محلی شما نیازمند بررسی نهایی هستند. guard محلی جایگزین کامپایل نیست.
