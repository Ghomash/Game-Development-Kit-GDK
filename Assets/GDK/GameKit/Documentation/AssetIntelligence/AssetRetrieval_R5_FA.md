# GDK Asset Intelligence Studio — R5 / 1.4.0
## Asset Grouping & Intelligent Retrieval
نسخه تجمعی R1 تا R5. پوشه Assets را با ریشه پروژه GDK ادغام کنید؛ فایل‌های meta قدیمی حفظ شده‌اند. پوشه Tools نیز ابزار اختیاری خط فرمان عامل را دارد.

### جریان کار
1. Scope را انتخاب و اسکن کنید؛ بعد از باز شدن دوباره پروژه اسکن تازه لازم است. Preview و AI Analysis طبق فازهای قبل فقط برای انتخاب صریح کاربر هستند. Human Review اصلاحات را ذخیره می‌کند.
2. در تب Retrieval، Build / refresh catalog کاتالوگ جاری را به صورت غیرهمزمان در Editor می‌سازد. Build & publish agent catalog پس از ساخت کامل، خروجی JSON را اتمیک با پشتیبان .bak منتشر می‌کند. لغو یا خطا نسخه قبلی را حفظ می‌کند.
3. گروه‌ها در ستون چپ، نتیجه رتبه‌بندی در ستون میانی و متادیتا و provenance و مرجع دقیق در سمت راست است. جستجوی گروه، فیلتر نوع Unity، Approved only، جستجوی کلمه/مفهوم، Find similar assets و انتقال به Human Review و افزودن به انتخاب موجود فراهم است.
4. عضویت گروه انسانی با Family فاز چهارم تعیین می‌شود و بر پیشنهاد خودکار اولویت دارد. در غیر این صورت ترکیب نوع Unity، استایل، دسته و زیردسته؛ و اگر اطلاعات کافی نیست، نوع Unity و مسیر پوشه. این گروه‌بندی قطعی و توضیح‌پذیر مبتنی بر متادیتاست؛ خوشه‌بندی پیکسل‌ها نیست. شناسه گروه SHA256 از مبنا و کلید نرمال است. گروه‌های انسانی در صورت تشابه نام ترکیب می‌شوند؛ نام منحصربه‌فرد برای خانواده‌های جدا انتخاب کنید.
5. مدل کلمه/مفهوم به نام، تگ، دسته، استایل، مسیر و کاربرد وزن می‌دهد، camelCase را جدا می‌کند و فرهنگ مترادف کوچک فارسی/انگلیسی دارد. امتیاز تأیید انسانی +0.08 و نیازمند بازبینی -0.06 است؛ نتیجه بدون ارتباط متنی نمایش داده نمی‌شود. مشابهت از همپوشانی وزنی و خانواده استفاده می‌کند.
6. Semantic search اختیاری: یک مدل embedding جداگانه، مثلاً embeddinggemma، در Ollama نصب کنید (ollama pull embeddinggemma). endpoint محلی R3 و مدل embedding را تنظیم کنید. Build embeddings با تأیید صریح، متن نام/مسیر و متادیتای مؤثر دارایی‌های موجود در کاتالوگ فعال را در دسته‌های حداکثر ۱۶تایی ارسال می‌کند. نه فایل اصلی، نه عکس، نه notes خصوصی ارسال می‌شود. از HTTP loopback و مسیر مستند /v1/embeddings بدون redirect استفاده می‌شود. مدل و ابعاد و هویت کاتالوگ اعتبارسنجی می‌شوند. هر ورودی حداکثر ۸۰۰۰ کاراکتر است. بعد از ساخت موفق، Semantic search پرس‌وجو را با همان مدل بردارسازی می‌کند. رتبه ترکیبی ۴۵٪ متن، ۵۵٪ cosine مثبت + ضریب اعتماد؛ آستانه ۰٫۳۵ برای پیشنهاد بدون تطابق واژگانی ابتدایی و قابل تنظیم در کد است و نیاز به ارزیابی کیفی دارد. تغییر مدل یا محتوای کاتالوگ نیازمند ساخت مجدد index است؛ اگر مدل با همان نام در Ollama جایگزین شود دستی دوباره بسازید.
   مرجع API: https://docs.ollama.com/api/openai-embeddings
7. بعد از تغییر اسکن، Scope، تحلیل، بازبینی، پریویو یا انتخاب ذخیره‌شده دوباره Build کنید. snapshot قدیمی برای مرور خواندنی است. بررسی شواهد در لحظه Build انجام می‌شود، نه پایش همیشگی فایل‌های preview. عملیات Unity روی نتیجه با کنترل دوباره هویت GUID/localId و hash dependency انجام می‌شود.

### داده و قابلیت اعتماد
ProjectSettings/GDK/AssetIntelligence/agent_catalog.json خروجی انتشار است؛ retrieval_embeddings.json کش محلی اختیاری است. هردو خارج از Assets و بدون import و build inclusion هستند. از cache یا catalog منتشرشده به عنوان وضعیت زنده پروژه استفاده نکنید. inputSignature از hash فایل‌های discovery، ai_analysis، human_review ساخته می‌شود (تغییر انتخاب نیز محافظه‌کارانه آن را منقضی می‌کند). contentSignature از محتوای projection ساخته می‌شود و مدل embedding را به همان محتوای کاتالوگ متصل می‌کند. شاخص freshness خارج از Unity فقط تغییر این سه فایل را می‌سنجد، نه تغییر مستقیم asset یا preview. برای کار واقعی، عامل باید GUID/localId و asset dependency hash را در Unity اعتبارسنجی کند.

کاتالوگ فقط دارایی‌های واقعی و فعلی Scope را در هنگام ساخت وارد می‌کند. rejected و source نامعتبر حذف می‌شوند. خروجی AI قدیمی که شواهد فعلی را ندارد حذف می‌شود، override انسانی صریح حفظ و approval منقضی مشخص می‌شود. approved مبنای ترجیحی عامل است؛ draft/unreviewed/needs review فرض قطعی نیستند. AI legacy R3 مشخص شده، دقت سابقه فریم‌های ارسالی محدود است. notes، raw model response و متن تاریخچه در خروجی نیستند. موارد uncertainty در جستجو وزن ندارند اما در فیلدهای متادیتا قابل مشاهده‌اند. فهرست نتیجه در Editor حداکثر ۱۰۰۰ و صفحه‌بندی ۶۰تایی است.

### استفاده توسط عامل GDK
از ریشه پروژه، پس از Build & publish agent catalog:
```bash
python Tools/GDK/asset_retrieval.py --query "cartoon gold coin"
python Tools/GDK/asset_retrieval.py --query "fire effect" --include-unapproved --limit 10
python Tools/GDK/asset_retrieval.py --groups
python Tools/GDK/asset_retrieval.py --similar "EXACT_OBJECT_KEY" --include-unapproved
python Tools/GDK/asset_retrieval.py --query "reward for shop purchase" --semantic
```
پیش‌فرض خط فرمان فقط approved است؛ --include-unapproved برای پیشنهادها و دارایی‌های صرفاً فنی است. --semantic فقط query را به Ollama محلی ارسال می‌کند و cache باید با catalog منتشرشده منطبق باشد. برای پروژه دیگر از --project استفاده کنید. خروجی JSON شامل score، دلایل، status، نوع Unity، GUID/localId، objectKey و مسیر و provenance است. عامل نباید نام یا مسیر حدسی بسازد، فایل‌ها را تغییر دهد یا داده خام AI را معادل تأیید انسانی بداند. این ابزار یک رابط آماده برای عامل است؛ به‌صورت خودکار به Gateway قبلی متصل نشده است.

### آزمون پذیرش
Menu > Ghomash > GDK > Assets > Knowledge > Run Asset Retrieval Smoke Check برای تست‌های projection، منقضی شدن شواهد، حذف rejected، خانواده، رتبه‌بندی، فیلتر، cosine و validation بردار. همچنین در Unity واقعی یک Sprite تاییدشده، یک draft و یک مدل 3D اسکن/بازبینی و منتشر کنید؛ query مرتبط و نامرتبط، گروه، similar، ping دقیق sub-asset، لغو build، تغییر scope و rebuild را بررسی کنید. سپس embedding model را نصب کنید و پرسش هم‌معنی بدون کلمه مشترک مقایسه کنید. Unity/Ollama در محیط تهیه بسته اجرا نشده‌اند.
