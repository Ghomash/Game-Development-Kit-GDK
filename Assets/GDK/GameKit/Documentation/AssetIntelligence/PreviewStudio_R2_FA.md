# GDK Asset Intelligence Studio — Release 2 / v1.1.0

بسته تجمعی شامل Release 1 v1.0.0 و توسعه Preview. مبنا: GDK commit f43c3977f9d76a85176ea5e4e974450fa59dc1f4 و Unity 6000.6.4f1.

## نصب و استفاده

1. از پروژه یا Git commit نسخه پشتیبان بگیرید. پوشه Assets بسته را در ریشه پروژه ادغام کنید؛ فایل‌های دارای نام یکسان در ماژول AssetIntelligenceStudio با نسخه جدید جایگزین شوند. فایل meta نسخه قبلی حفظ شده است. این بسته Release 1 را نیز شامل می‌شود؛ نصب جداگانه R1 لازم نیست.
2. پس از Import/Compile پنجره Ghomash > GDK > Assets > Knowledge > Asset Intelligence Studio را باز کنید.
3. در Scope پوشه‌ها را مشخص و Scan کنید. در Explorer Assetهای دقیق را انتخاب کنید. برای Sprite Sheet، Texture اصلی نمای کل شیت و Sprite sub-assets برش‌های مستقل را فراهم می‌کنند.
4. در تب Previews تنظیمات اندازه، تعداد فریم، سقف شبیه‌سازی، پس‌زمینه پیش‌نمایش، تعداد دارایی‌های هم‌زمان فعال (Concurrent assets، 1 تا 6) و در صورت نیاز rig را انتخاب کنید. Generate selected را بزنید.
5. برای مشاهده، روی رکورد در فهرست سمت چپ کلیک کنید و فریم‌ها را ورق بزنید. وضعیت آخرین تلاش و رسید موفق قبلی جدا هستند. اگر ورودی تغییر کند پیش‌نمایش قبلی به‌عنوان تاریخی نمایش داده می‌شود.
6. Force regenerate کش را دور می‌زند. دکمه Cancel preview queue و پنجره Progress بین مراحل/فریم‌ها لغو می‌کنند؛ یک عملیات Unity API یا GPU در حال اجرا را نمی‌توان وسط همان فراخوانی قطع کرد. پیش‌نمایش هر دارایی به‌محض پایان همان دارایی منتشر و قابل مشاهده می‌شود.
7. تست‌های داخل Unity: Ghomash > GDK > QA & Validation > Assets > Studio > Run Discovery Smoke Check و Run Preview Smoke Check. Fixtures صرفاً داخل پوشه‌ای با GUID یکتا ایجاد می‌شوند و فایل‌های همان تست پاک می‌شوند.

## دامنه Generatorها

| نوع | خروجی | محدودیت |
|---|---|---|
| Sprite | PNG با آلفا، نسبت ابعاد، UV و هندسه Sprite | Tight mesh بیرون هندسه شفاف است؛ رنگ/چرخش atlas در Unity هدف بررسی شود |
| Texture2D | PNG واردشده با آلفا، کوچک‌شده | Cubemap / RenderTexture / Texture3D پشتیبانی نشده |
| Sprite Sheet | Texture2D کل و Spriteهای مجزای انتخابی | Sprite Atlas asset اکنون contact sheet از Spriteهای قابل pack می‌سازد |
| Sprite Atlas | Contact sheet از Spriteهای عضو Atlas تا سقف 64 | Texture نهایی pack‌شده، rotation و padding در build ساخته می‌شوند و اینجا نمونه‌برداری نمی‌شوند؛ Atlas تودرتو تا عمق 2 و پوشه packable پشتیبانی می‌شود |
| Model / Prefab | چهار نمای ثابت، نور و Bounds مشترک؛ رکورد فرزند (GameObject یا Mesh) داخل prefab/model دقیقاً همان زیرشاخه را ایزوله رندر می‌کند | ریشه باید main asset باشد؛ missing script، ExecuteInEditMode/ExecuteAlways، VFX Graph و PlayableDirector متوقف می‌شوند؛ Animator/Animation/Camera/Light/AudioSource غیرفعال می‌شوند |
| Mesh | چهار نما با ماده پیش‌فرض؛ Mesh متعلق به فایل مدل از طریق مدل میزبان رندر می‌شود | Material اصلی مدل بازسازی نمی‌شود |
| Particle System | 3–12 فریم، پیش‌فرض 7، seed ثابت، فریم‌ها داخل بازهٔ واقعی visible lifetime توزیع می‌شوند | سقف 1–15 ثانیه؛ پیش‌فرض 8؛ حداکثر 64 سیستم و 250000 particle تنظیم‌شده؛ VFX Graph اجرا نمی‌شود؛ sub-emitterهای داخل clone پشتیبانی می‌شوند |
| UI Prefab | Canvas آزمایشی World Space، پیش‌فرض 1024 | استاتیک؛ responsive، رویداد و scriptهای سفارشی اجرا نمی‌شوند |
| Material / Shader | کالیبراسیون روی کره و صفحه | تمام keywordها و حالات زمانی پوشش داده نمی‌شوند |
| AnimationClip | 3–12 pose، پیش‌فرض 8، rig معتبر | rig هم‌فایل یا صریح داخل Scope؛ فقط bindingهای مجاز و غیرhumanoid؛ موارد unsupported بدون تصویر ساختگی |
| AudioClip | Waveform و Spectrogram با نمونه PCM و FFT 512 | PCM هنگام GetData به‌صورت on-demand بارگذاری می‌شود؛ PCM غیرقابل خواندن/streaming متوقف می‌شود؛ نمونه پنجره‌ای تقریبی؛ مدل بینایی برای معنای صوت کافی نیست |
| سایر | وضعیت unsupported | هیچ Thumbnail ساختگی به جای خروجی ارائه نمی‌شود |

## صف همکارانه و موازی‌سازی امن
- PreviewRenderUtility، رندر دوربین، خواندن PNG/Texture، ParticleSystem.Simulate، AssetDatabase و AudioClip.GetData فقط روی Main Thread امن هستند؛ بنابراین چند درخواست رندر واقعاً موازی روی Threadهای کارگر اجرا نمی‌شود.
- صف به‌جای موازی‌سازی اجباری، چند دارایی را هم‌زمان فعال نگه می‌دارد و در هر به‌روزرسانی Editor نوبتی یک برش کوتاه از یکی از آن‌ها را پیش می‌برد. Generatorهای صحنه/مدل/Particle، Animation و Audio بین مراحل و فریم‌ها yield می‌کنند؛ Sprite، Texture و SpriteAtlas در یک برش کامل می‌شوند.
- خروجی هر دارایی مستقل است: به‌محض پایان همان دارایی، رسید آن اعتبارسنجی و منتشر می‌شود و UI پیشرفت کل و پیشرفت/برچسب هر دارایی فعال را نشان می‌دهد.
- فقط محاسبات خالص CPU که هیچ شیء Unity را لمس نمی‌کنند (FFT و رندر Spectrogram/Waveform صوتی از بافرهای کپی‌شده) روی ThreadPool اجرا می‌شوند. خواندن PCM و ساخت Texture/PNG روی Main Thread می‌ماند.
- لغو صف، نشست‌های فعال را Dispose می‌کند، پوشه generation نیمه‌کاره را حذف می‌کند، رسید موفق قبلی را دست‌نخورده نگه می‌دارد و دارایی‌های شروع‌نشده را پردازش نمی‌کند. تغییر revision/import/pipeline همچنان کل صف را متوقف می‌کند.

## ایمنی و استقلال
- Preview Generator مستقل از Ollama است و هیچ درخواست شبکه‌ای ندارد.
- الگوی دوربین، محیط Preview و شبیه‌سازی Particle از پیاده‌سازی فعلی VisualExtractor GDK اقتباس شده؛ کد Legacy تغییر نکرده است. ورودی جدید دقیق ObjectKey است، نه CaptureSelected پوشه‌ای.
- PreviewRenderUtility.InstantiatePrefabInScene نمونه را در Scene پیش‌نمایش ایجاد می‌کند. قبل از آن همه Componentها بررسی می‌شوند؛ UI/TMP و MonoBehaviourهای معمولی که در Edit Mode اجرا نمی‌شوند پذیرفته می‌شوند؛ missing script، اسکریپت‌های ExecuteInEditMode/ExecuteAlways، VFX Graph و PlayableDirector متوقف می‌شوند. Animator، Animation، Camera، Light و AudioSource قبل از رندر غیرفعال می‌شوند. نمونه و منابع GPU پاک می‌شوند. این سیاست sandbox امنیتی کامل محسوب نمی‌شود؛ پروژه/Render Pipeline مورد اعتماد و تست روی Unity لازم است.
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

Fingerprint وابسته به ObjectKey، path، dependency hash، تنظیمات، generator، profile، Unity version، pipeline، rig hash و targetKey (مسیر زیرشاخهٔ رندرشده داخل prefab/model) است. تغییر پس‌زمینه فقط Generatorهای رندر صحنه را invalidate می‌کند و روی Sprite/Texture/Atlas/Audio اثری ندارد. بررسی hash PNG قبل از cache hit و نمایش انجام می‌شود. اگر تغییر import یا pipeline رخ دهد صف متوقف می‌شود.

## پس‌زمینه Preview

پس‌زمینه فقط روی Generatorهای مبتنی بر رندر صحنه اعمال می‌شود: Prefab/Model، Particle System، AnimationClip، Material/Shader/Mesh calibration و UI Canvas. Sprite، Texture، Sprite Atlas و Audio تغییری نمی‌کنند و امضای آن‌ها مستقل از پس‌زمینه است.

- **Auto**: برای VFX/Particle رنگ مشکی (`#000000`) تا افکت‌های Additive و درخشش واضح‌تر دیده شوند؛ برای هندسه سه‌بعدی (MeshRenderer/SkinnedMeshRenderer) خاکستری خنثی (`#404040`)؛ برای سایر رندرها Dark Slate legacy.
- **Black / Neutral Gray / Light Gray / Dark Slate (legacy)** و **Custom color**: انتخاب صریح رنگ ثابت برای همهٔ رندرهای صحنه.
- رنگ واقعی و مقدار Auto در فیلد `background` رسید ذخیره می‌شود و در تب Previews زیر اطلاعات تصویر نمایش داده می‌شود.
- سازگاری legacy: اگر `preview_settings.json` فیلد پس‌زمینه نداشته باشد، مقدار Dark Slate legacy در نظر گرفته می‌شود تا fingerprint رسیدهای قبلی تغییر نکند. تغییر پس‌زمینه، Previewهای صحنهٔ قدیمی را historical/outdated می‌کند و با Generate selected دوباره ساخته می‌شوند؛ لایه‌های Sprite/Texture/Audio از cache خوانده می‌شوند.

## قرارداد برای Release 3
از رسید موفق استفاده کنید، اما فقط بعد از بررسی:
1. کلید دقیق در discovery.json فعال و صریحاً انتخاب شده باشد؛ scope فعلی و revision تازه باشد.
2. هویت و dependency hash با Unity تطبیق داشته باشد؛ fingerprint و همه SHA256های receipt درست باشند.
3. در صورت rig بررسی مسیر/هویت و hash آن نیز انجام شود.
4. تصاویر فقط پس از دستور صریح کاربر برای تحلیل به Ollama ارسال شوند. وضعیت unsupported، failed، stale یا historical داده قابل تحلیل پیش‌فرض نیست.

هیچ نتیجه معنایی/AI در این نسخه تولید نشده است.

## اعتبارسنجی
- کامپایل پروژه در Unity 6000.6.4f1 بدون خطا و هشدار Console انجام شد (compilationFailed=false، consoleErrors=0).
- Run Preview Smoke Check شامل FFT و نسبت تصویر، انتخاب دقیق Sprite در مقابل Texture مشترک، ابعاد و alpha/pixel، cache، ابطال تنظیمات، cancel، رد revision قدیمی، **رکورد فرزند ParticleSystem داخل prefab با targetKey**، **نمونه‌برداری واقعی particle**، **contact sheet برای SpriteAtlas**، **هم‌زمانی همکارانه چند دارایی**، **گزارش پیشرفت هر دارایی**، **لغو در حین کار فعال**، **تحلیل پس‌زمینه Audio** و **انتخاب پس‌زمینه Auto/Black/Gray/Custom، تثبیت رنگ پیکسل پس‌زمینه و سازگاری fingerprint legacy** با موفقیت PASS شد.
- اصلاحات روی دارایی‌های واقعی پروژه هم بررسی شد: prefabهای Epic Toon FX (ریشه و فرزند ParticleSystem)، `Character_Passive.spriteatlas` (29 Sprite)، FBXهای `Epic Toon FX/Models` (رندر مدل سه‌بعدی) و AudioClip واقعی. در اجرای هم‌کارانه، هر 5 دارایی واقعی (سه prefab ذره‌ای، Atlas و Audio) بدون خطا آماده شدند و بیش از یک دارایی هم‌زمان فعال بود. خروجی PNG ها به‌صورت بصری بازبینی شد؛ cache موقت پس از تست بازگردانده شد.
- محدودیت‌های باقی‌مانده: VFX Graph، اجرای Play Mode/Timeline، بازسازی Material اصلی مدل، texture نهایی pack‌شدهٔ SpriteAtlas در build، و سوگیری/کیفیت شبیه‌سازی ذرات نیازمند بازبینی انسانی هستند. موازی‌سازی واقعی رندر/GPU انجام نمی‌شود و Generatorهای تک‌برشی بین همان فراخوانی Unity قابل قطع نیستند. Preview همچنان جایگزین تست Play Mode و Quality Gate نیست.
- تست‌های پیشنهادی بعدی: Sprite Atlas با rotation/padding متفاوت، مدل SkinnedMesh با blendShape، ParticleSystem با sub-emitter خارجی، UI با callback و shader سفارشی URP.
