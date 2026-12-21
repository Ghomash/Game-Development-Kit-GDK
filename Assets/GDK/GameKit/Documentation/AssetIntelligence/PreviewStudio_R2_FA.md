# GDK Asset Intelligence Studio — Release 2 / v1.1.0

بسته تجمعی شامل Release 1 v1.0.0 و توسعه Preview. مبنا: GDK commit f43c3977f9d76a85176ea5e4e974450fa59dc1f4 و Unity 6000.6.4f1.

## نصب و استفاده

1. از پروژه یا Git commit نسخه پشتیبان بگیرید. پوشه Assets بسته را در ریشه پروژه ادغام کنید؛ فایل‌های دارای نام یکسان در ماژول AssetIntelligenceStudio با نسخه جدید جایگزین شوند. فایل meta نسخه قبلی حفظ شده است. این بسته Release 1 را نیز شامل می‌شود؛ نصب جداگانه R1 لازم نیست.
2. پس از Import/Compile پنجره Ghomash > GDK > Assets > Knowledge > Asset Intelligence Studio را باز کنید.
3. در Scope پوشه‌ها را مشخص و Scan کنید. در Explorer Assetهای دقیق را انتخاب کنید. برای Sprite Sheet، Texture اصلی نمای کل شیت و Sprite sub-assets برش‌های مستقل را فراهم می‌کنند.
4. در تب Previews تنظیمات اندازه، تعداد فریم، سقف شبیه‌سازی و در صورت نیاز rig را انتخاب کنید. Generate selected را بزنید.
5. برای مشاهده، روی رکورد در فهرست سمت چپ کلیک کنید و فریم‌ها را ورق بزنید. وضعیت آخرین تلاش و رسید موفق قبلی جدا هستند. اگر ورودی تغییر کند پیش‌نمایش قبلی به‌عنوان تاریخی نمایش داده می‌شود.
6. Force regenerate کش را دور می‌زند. دکمه Cancel queue بین دارایی‌ها و پنجره Progress قابل لغو بین مراحل/فریم‌ها کار می‌کند. یک عملیات Unity API یا GPU در حال اجرا را نمی‌توان وسط همان فراخوانی قطع کرد.
7. تست‌های داخل Unity: Ghomash > GDK > Assets > Knowledge > Run Discovery Smoke Check و Run Preview Smoke Check. Fixtures صرفاً داخل پوشه‌ای با GUID یکتا ایجاد می‌شوند و فایل‌های همان تست پاک می‌شوند.

## دامنه Generatorها

| نوع | خروجی | محدودیت |
|---|---|---|
| Sprite | PNG با آلفا، نسبت ابعاد، UV و هندسه Sprite | Tight mesh بیرون هندسه شفاف است؛ رنگ/چرخش atlas در Unity هدف بررسی شود |
| Texture2D | PNG واردشده با آلفا، کوچک‌شده | Cubemap / RenderTexture / Texture3D پشتیبانی نشده |
| Sprite Sheet | Texture2D کل و Spriteهای مجزای انتخابی | SpriteAtlas asset به‌خودی‌خود Generator ندارد |
| Model / Prefab | چهار نمای ثابت، نور و Bounds مشترک | فقط ریشه اصلی؛ اسکریپت غیرمجاز، Animator Controller، missing script متوقف می‌شوند |
| Mesh | چهار نما با ماده پیش‌فرض | Material اصلی مدل بازسازی نمی‌شود |
| Particle System | 3–12 فریم، پیش‌فرض 7، seed ثابت، زمان‌بندی برآورد طول عمر | سقف 1–15 ثانیه؛ پیش‌فرض 8؛ حداکثر 32 سیستم و 100000 particle تنظیم‌شده؛ VFX Graph اجرا نمی‌شود |
| UI Prefab | Canvas آزمایشی World Space، پیش‌فرض 1024 | استاتیک؛ responsive، رویداد و scriptهای سفارشی اجرا نمی‌شوند |
| Material / Shader | کالیبراسیون روی کره و صفحه | تمام keywordها و حالات زمانی پوشش داده نمی‌شوند |
| AnimationClip | 3–12 pose، پیش‌فرض 8، rig معتبر | rig هم‌فایل یا صریح داخل Scope؛ فقط bindingهای مجاز و غیرhumanoid؛ موارد unsupported بدون تصویر ساختگی |
| AudioClip | Waveform و Spectrogram با نمونه PCM و FFT 512 | PCM غیرقابل خواندن/streaming متوقف می‌شود؛ نمونه پنجره‌ای تقریبی؛ مدل بینایی برای معنای صوت کافی نیست |
| سایر | وضعیت unsupported | هیچ Thumbnail ساختگی به جای خروجی ارائه نمی‌شود |

## ایمنی و استقلال
- Preview Generator مستقل از Ollama است و هیچ درخواست شبکه‌ای ندارد.
- الگوی دوربین، محیط Preview و شبیه‌سازی Particle از پیاده‌سازی فعلی VisualExtractor GDK اقتباس شده؛ کد Legacy تغییر نکرده است. ورودی جدید دقیق ObjectKey است، نه CaptureSelected پوشه‌ای.
- PreviewRenderUtility.InstantiatePrefabInScene نمونه را در Scene پیش‌نمایش ایجاد می‌کند. قبل از آن همه Componentها بررسی می‌شوند؛ UI/TMP از فهرست مجاز نوع و اسمبلی پذیرفته می‌شوند؛ callbacks سریال‌شده، کد سفارشی، missing script، Animator Controller، VFX Graph و PlayableDirector متوقف می‌شوند. نمونه و منابع GPU پاک می‌شوند. این سیاست sandbox امنیتی کامل محسوب نمی‌شود؛ پروژه/Render Pipeline مورد اعتماد و تست روی Unity لازم است.
- Preview نمی‌تواند مطمئن باشد که خروجی Shader یا Render Pipeline سفارشی دقیقاً شبیه Runtime است. در صورت کنتراست بسیار کم، رسید هشدار Review دارد. نمایش PNG به‌تنهایی تضمین کیفیت نیست.
- هیچ SaveAssets، تغییر importer، تغییر فایل اصلی، ذخیره Scene یا اجرای Play Mode توسط موتور تولید انجام نمی‌شود. Smoke Check صرفاً importer فایل آزمایشی خودش را تنظیم می‌کند.
- اعتبارسنجی scope و import revision در آغاز و هر دارایی و فریم انجام می‌شود. هیچ دارایی خارج Include/Exclude برای پردازش مستقل انتخاب نمی‌شود. وابستگی‌های Unity ممکن است هنگام رندر دارایی مجاز بارگذاری شوند. Rig انتخابی باید در Scope کشف و فعال باشد.

## ذخیره‌سازی و نسخه‌گذاری

داخل ریشه پروژه و خارج Assets:
- GDKGenerated/AssetIntelligence/Previews/[sha256(objectKey)]/receipt.json
- GDKGenerated/AssetIntelligence/Previews/[sha256(objectKey)]/attempt.json
- GDKGenerated/AssetIntelligence/Previews/[sha256(objectKey)]/generation-[GUID]/frame_000.png

تنظیمات پایدار: ProjectSettings/GDK/AssetIntelligence/preview_settings.json.
Catalog فاز اول و schema نسخه 1 بدون migration حفظ می‌شود. پوشه تولیدی خارج Assets است تا Unity آن را import نکند و وارد Build نشود. پیشنهاد: پوشه GDKGenerated در .gitignore پروژه قرار گیرد؛ بسته به نیاز تیم، receipts را جداگانه export کنید.

رسید موفق JSON شامل objectKey، مسیر، dependency hash، fingerprint، مدل Generator، profile، تنظیمات، Unity/pipeline، rig، timestamp، محدودیت‌ها و فهرست frame شامل زمان، ابعاد، alpha و SHA256 است. Attempt وضعیت ready/cached/failed/unsupported/cancelled را ثبت می‌کند. فایل‌های جدید فقط پس از اعتبارسنجی منتشر می‌شوند؛ در خطا یا لغو رسید موفق قبلی باقی می‌ماند. بعد از انتشار موفق، generationهای قدیمی همان کلید پاک می‌شوند. رسید نامعتبر cache hit نمی‌شود.

Fingerprint وابسته به ObjectKey، path، dependency hash، تنظیمات، generator، profile، Unity version، pipeline و rig hash است. بررسی hash PNG قبل از cache hit و نمایش انجام می‌شود. تغییر هر تنظیم Preview فعلاً کل fingerprint را ابطال می‌کند. اگر تغییر import یا pipeline رخ دهد صف متوقف می‌شود.

## قرارداد برای Release 3
از رسید موفق استفاده کنید، اما فقط بعد از بررسی:
1. کلید دقیق در discovery.json فعال و صریحاً انتخاب شده باشد؛ scope فعلی و revision تازه باشد.
2. هویت و dependency hash با Unity تطبیق داشته باشد؛ fingerprint و همه SHA256های receipt درست باشند.
3. در صورت rig بررسی مسیر/هویت و hash آن نیز انجام شود.
4. تصاویر فقط پس از دستور صریح کاربر برای تحلیل به Ollama ارسال شوند. وضعیت unsupported، failed، stale یا historical داده قابل تحلیل پیش‌فرض نیست.

هیچ نتیجه معنایی/AI در این نسخه تولید نشده است.

## اعتبارسنجی
- syntax ده فایل C# با tree-sitter بررسی شده است. تست استاتیک مرزهای پردازش و سلامت ZIP نیز انجام شده است.
- Unity در محیط تولید پکیج نصب نبود؛ Compile، اجرای Smoke Check و صحت بصری رندرها هنوز تأیید نشده‌اند.
- تست‌های پیشنهادی برای پذیرش: Sprite شفاف، rotated atlas، texture non-readable، مدل/Prefab با و بدون script، ParticleSystem burst و loop، UI با/بدون callbacks، ماده و shader در URP، clip با rig هم‌فایل و capture standalone، AudioClip PCM و streaming، تغییر فایل پس از scan، cancellation و خراب شدن PNG.
- Test Preview Smoke Check شامل FFT و نسبت تصویر، انتخاب دقیق Sprite در مقابل Texture مشترک، ابعاد و alpha/pixel، cache، ابطال تنظیمات، cancel و رد revision قدیمی است.
