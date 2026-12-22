# GDK Asset Intelligence Studio — Release 3 / Local AI Analysis

## دامنه این نسخه

این نسخه تحلیل معنایی دستی دارایی‌های انتخاب‌شده را با Ollama محلی اضافه می‌کند. این نسخه شامل ویرایش انسانی Metadata نیست؛ آن بخش در Release 4 انجام می‌شود.

## پیش‌نیازها

- Release 2 باید نصب و Preview تولید شده باشد.
- Unity Editor در Edit Mode باشد.
- Ollama روی همان سیستم در دسترس باشد.
- مدل پیش‌فرض نصب شده باشد:

```bash
ollama pull qwen3-vl:4b-instruct
```

- API محلی Ollama معمولاً روی `http://127.0.0.1:11434` اجرا می‌شود.

## گردش کار

1. Scope را بازبینی و اسکن تازه اجرا کنید.
2. Assetهای موردنظر را در Explorer انتخاب کنید.
3. در Previews برای همان انتخاب‌ها Preview تولید کنید.
4. به تب AI Analysis بروید.
5. Endpoint و نام مدل را بررسی کنید و Test local connection را بزنید.
6. پس از تأیید اتصال، Analyze selected with Ollama را به‌صورت صریح اجرا کنید.
7. نتیجه هر دارایی را در فهرست سمت چپ انتخاب و بررسی کنید.

تحلیل خودکار پس از اسکن یا تولید Preview وجود ندارد.

## ورودی تحلیل

برای هر Asset، Prompt تخصصی بر اساس دسته و اطلاعات زیر ساخته می‌شود:
- نام، مسیر و سلسله‌مراتب پوشه‌ها
- نوع Unity و دسته فنی
- نقش‌ها و کامپوننت‌های کشف‌شده
- ابعاد، در صورت وجود
- رسید Preview، Generator و برچسب/زمان فریم‌ها
- تصاویر Preview انتخاب‌شده به‌صورت چندتصویری

حداکثر ۸ تصویر قابل تنظیم است؛ پیش‌فرض ۴ تصویر. تصاویر PNG باید checksum معتبر داشته باشند. سقف Payload تصاویر هر Asset برابر ۱۲ MiB و سقف هر تصویر ۴ MiB است.

## محدودیت Audio

مدل Qwen3-VL در این گردش کار تصاویر Waveform و Spectrogram را دریافت می‌کند، نه صدای خام را. Prompt صریحاً مدل را از حدس زدن ساز، حس، محتوای گفتار یا معنای صوتی منع می‌کند. برای تحلیل معنایی واقعی Audio به مدل صوتی جداگانه نیاز است.

## خروجی

خروجی JSON شامل:
- caption
- category و subcategory
- tags و labels
- graphicStyle
- potentialUsage
- visualAttributes
- uncertainties
- confidence تخمینی مدل

Confidence احتمال کالیبره‌شده نیست. خروجی مدل پیش‌فرض تأییدشده محسوب نمی‌شود.

## اعتبارسنجی ورودی

پیش از شروع و پس از پاسخ مدل، سیستم موارد زیر را بررسی می‌کند:
- Asset همچنان در Scope فعال و در انتخاب صریح کاربر باشد.
- GUID، مسیر و dependency hash با Unity تطبیق داشته باشند.
- Preview receipt معتبر و همه PNGها checksum صحیح داشته باشند.
- نسخه Unity، Render Pipeline، Generator profile و fingerprint با ورودی Preview سازگار باشند.
- Rig استفاده‌شده برای Animation هنوز در Scope و بدون تغییر باشد.

اگر یکی از شروط نقض شود، نتیجه جدید ذخیره نمی‌شود.

## امنیت و شبکه

- Endpoint فقط HTTP loopback مجاز است: localhost، 127.0.0.1 یا ::1.
- ارسال به آدرس شبکه، سرور راه دور یا سرویس ابری از این پنل مسدود است.
- API key یا credential در این نسخه پشتیبانی نمی‌شود.
- درخواست فقط پس از کلیک صریح کاربر ارسال می‌شود.
- صف ترتیبی است؛ یک Asset در هر لحظه ارسال می‌شود.
- در Human Review برای Asset جاری دکمهٔ تحلیل مجدد مستقیم وجود دارد که فقط همان Asset را با `skipCurrent=false` به صف تک‌عضوی می‌فرستد و انتخاب Explorer را تغییر نمی‌دهد؛ دکمهٔ بازسازی Preview نیز همان Asset را با تنظیمات فعلی دوباره می‌سازد.
- در تحلیل دسته‌ای، Previewهای موجود با رسید معتبر و checksum درست حتی اگر با تنظیمات پس‌زمینهٔ متفاوت ساخته شده باشند قابل استفاده‌اند؛ برای هر Asset تنظیمات ذخیره‌شده در رسید همان Preview مبنای اعتبارسنجی fingerprint است.
- Assetهایی که با همان مدل، endpoint، نسخه Prompt، dependency hash، fingerprint و هویت شواهد Preview تحلیل شده‌اند، در اجرای دوباره Skip می‌شوند؛ بنابراین توقف و اجرای مجدد، کار انجام‌شده را تکرار نمی‌کند. Assetهای بدون Preview معتبر جداگانه شمرده می‌شوند.
- هویت فایل‌های Preview و checksum آن‌ها پیش از ارسال و پس از دریافت پاسخ دوباره بررسی می‌شود؛ اگر Preview در میانهٔ کار تغییر کند، نتیجه ذخیره نمی‌شود.
- لغو صف، درخواست در حال اجرا را Abort می‌کند. تحلیل‌های قبلی حفظ می‌شوند.

## ذخیره‌سازی

فایل‌های زیر خارج Assets نگهداری می‌شوند:

```text
ProjectSettings/GDK/AssetIntelligence/
├── ollama_settings.json
└── ai_analysis.json
```

هر رکورد تحلیل شامل هویت Asset، مدل، endpoint محلی، تاریخ، dependency hash، preview fingerprint، هویت شواهد Preview (`previewEvidenceIdentity`)، فهرست فایل‌های ارسالی (`previewFiles`)، نسخه Prompt، پاسخ خام مدل و خروجی ساختاریافته است. تلاش‌های ناموفق در همان کاتالوگ ثبت می‌شوند؛ نتیجه موفق قبلی با خطا جایگزین نمی‌شود.

## نصب

این ZIP تجمعی است و Release 1 و 2 را نیز شامل می‌شود. از پروژه نسخه پشتیبان بگیرید و پوشه Assets بسته را با Assets پروژه ادغام کنید. فایل‌های هم‌نام ماژول AssetIntelligenceStudio با نسخه جدید جایگزین شوند؛ فایل‌های meta ارائه‌شده را نیز حفظ کنید.

## تست

منوی زیر را اجرا کنید:

`Ghomash > GDK > Assets > Knowledge > Run AI Analysis Smoke Check`

این تست loopback-only validation، استخراج JSON، اعتبارسنجی ساختاری و رد JSON نامعتبر را بررسی می‌کند. تست زنده به Ollama نصب‌شده و اجرای دستی تحلیل در Unity نیاز دارد.

## وضعیت اعتبارسنجی

- تست استاتیک و سلامت ZIP در بسته انتشار ثبت می‌شود.
- Unity compile، ارتباط واقعی با Ollama، کیفیت معنایی مدل و مصرف حافظه/زمان در این محیط اجرا نشده‌اند و باید روی پروژه هدف آزمایش شوند.


## ????? ???? (Agent-assisted analysis)

- ?? ??????? ?????? ????????? ???? ?? `analysisSource = "agent"` ? ??? ???? ??? ??????? ? ?? ????? ???? Ollama (`analysisSource = "ollama"` ?? ???? ?? ???????? ?????) ?????? ????? ????????.
- ?? ????? ???? ?? ???? ????? ????? Preview ?????? ???: `sourceDependencyHash`? `previewFingerprint`? `previewEvidenceIdentity`? ????? `previewFiles` (???????? ?????????? ?? ??????? `maxImagesPerAsset`) ? `promptVersion`.
- ?? Ollama ?? ???? ???? ????? ????? current ?? Skip ?????? ?? ??? ?????? ????? ????? ?? Human Review ?????? ??????? ???? ???? Asset ????? ???? Ollama ?? ?? `skipCurrent=false` ???? ???.
- ????? ???? ??? ??? ????? ??? ?? ????? ?????? ??? ? ?????????? Gateway? ????? ?????? ?? ??? Play Mode ????? ???????.
