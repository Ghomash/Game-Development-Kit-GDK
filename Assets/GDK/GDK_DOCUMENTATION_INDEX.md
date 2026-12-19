# مستندات ساختاری GDK

این پوشه مجموعه‌ای از مستندات تولیدشده بر اساس فایل‌های موجود در نسخه‌ی ارسالی `GDK` است. هدف آن این است که یک هوش مصنوعی یا توسعه‌دهنده بتواند بدون حدس‌زدن، نقش هر بخش، مرز وابستگی‌ها، APIهای اصلی و مسیر استفاده را تشخیص دهد.

## نقشه‌ی پکیج‌ها

| پکیج | مسیر واقعی | نقش | نوع | مستندات |
|---|---|---|---|---|
| `GameKit` | `GameKit/package.json` | هسته‌ی قابل‌استفاده‌ی مجدد برای بازی‌های کژوال Unity | Runtime + Editor | [`GameKit.md`](PackageDocs/GameKit.md) |
| `TaskManager` | `TaskManager/package.json` | مدیریت وظایف، برد، تاریخچه، قالب و اتصال به Unity Editor | Editor-only | [`TaskManager.md`](PackageDocs/TaskManager.md) |
| `Utility` | `Utility/package.json` | ابزارهای عمومی Runtime و Editor، Pool، Path، Persistence و UI | Runtime + Editor | [`Utility.md`](PackageDocs/Utility.md) |
| `Epic Toon FX` | `Assets/Epic Toon FX` | کتابخانه‌ی افکت‌های ذرات و VFX دوبعدی/سه‌بعدی | Asset library | [`Epic_Toon_FX.md`](PackageDocs/Epic_Toon_FX.md) |
| `GUI Kit Casual Game` | `Assets/GUI Kit Casual Game` | Prefabها و منابع آماده‌ی رابط کاربری بازی کژوال | Asset library | [`GUI_Kit_Casual_Game.md`](PackageDocs/GUI_Kit_Casual_Game.md) |
| `Adivery ADS` | `Plugins/Adivery ADS` | پل ارتباطی تبلیغات Adivery برای Android | Third-party adapter | [`Adivery_ADS.md`](PackageDocs/Adivery_ADS.md) |
| `AllIn1 Sprite Shader` | `Plugins/AllIn1SpriteShader` | Shader و ابزار Editor برای Sprite و UI | Third-party asset | [`AllIn1_Sprite_Shader.md`](PackageDocs/AllIn1_Sprite_Shader.md) |
| `Camera Filter Pack` | `Plugins/Camera Filter Pack` | مجموعه‌ی فیلترهای تصویری Camera | Third-party asset | [`Camera_Filter_Pack.md`](PackageDocs/Camera_Filter_Pack.md) |
| `DOTween` | `Plugins/DOTween` | Tweening و animation runtime/editor | Third-party library | [`DOTween.md`](PackageDocs/DOTween.md) |
| `Feel v5` | `Plugins/Feel v5` | MMFeedbacks، MMTools و Nice Vibrations | Third-party asset | [`Feel_v5.md`](PackageDocs/Feel_v5.md) |
| `RTLTMPro` | `Plugins/RTLTMPro` | نمایش متن راست‌به‌چپ برای TextMesh Pro | Third-party package | [`RTLTMPro.md`](PackageDocs/RTLTMPro.md) |

## مرزهای معماری

- کد محصول و Gameplay باید در پروژه‌ی بازی قرار بگیرد و به سرویس‌های `GameKit` از طریق API عمومی متصل شود.
- `GameKit` به‌صورت یک پکیج Unity با اسمبلی‌های `Ghomash.GameKit` و `Ghomash.GameKit.Editor` سازمان‌دهی شده است.
- `TaskManager` فقط در Editor اجرا می‌شود و نباید به Runtime Build راه پیدا کند.
- `Utility` ابزارهای عمومی و مستقل فراهم می‌کند و نباید منطق اختصاصی یک بازی را در خود جای دهد.
- پوشه‌ی `Plugins` شامل کد و Assetهای شخص ثالث است. تغییر آن‌ها باید با بررسی مجوز و سازگاری نسخه انجام شود.
- پوشه‌ی `Assets` عمدتاً محتوای آماده، Prefab، Texture، Material، Audio و Scene دارد و منبع منطق کسب‌وکار نیست.

## ترتیب مطالعه برای هوش مصنوعی

1. این فایل برای تشخیص نقشه‌ی کل پروژه.
2. `GameKit.md` برای قرارداد معماری و سرویس‌های مشترک.
3. مستندات ماژول‌های `GameKit/Documentation/Modules`.
4. `TaskManager.md` و `Utility.md` در صورت تغییر ابزارهای Editor یا Runtime.
5. مستندات Assetها و پلاگین‌ها فقط زمانی که قابلیت تصویری، صوتی، تبلیغات، Tween، RTL یا Camera لازم است.

## مستندات مرحله‌های پایه‌ی توسعه

| فایل | کاربرد |
|---|---|
| `GameKit/Documentation/00_PROJECT_AUDIT.md` | ممیزی وضعیت واقعی پروژه و خلأهای معماری |
| `GameKit/Documentation/01_ARCHITECTURE.md` | مرز پوشه‌ها، وابستگی‌ها و قرارداد Serviceها |
| `GameKit/Documentation/02_CORE_SYSTEMS.md` | روش استفاده از Runtime، Event Bus، Logger و Runtime Settings |
| `Skills/README_FA.md` | نقشه‌ی Skillهای Unity، MCP و GDK |
| `GameKit/Documentation/03_ASSET_INTELLIGENCE.md` | Catalog و Metadata برای انتخاب هوشمند Asset |
| `GameKit/Documentation/04_TEMPLATE_LIBRARY.md` | Templateهای استاندارد قابل استفاده توسط AI |
| `GameKit/Documentation/05_UI_TEMPLATE_SYSTEM.md` | Theme، UI State و اتصال Localization |
| `GameKit/Documentation/06_SHOP_INVENTORY_SYSTEM.md` | ظرفیت Inventory و تراکنش امن Shop |
| `GameKit/Documentation/07_FEEL_DOTWEEN_SYSTEM.md` | Presetهای Feel و Sequenceهای DOTween |
| `GameKit/Documentation/08_GRAPHICS_SHADER_VFX.md` | کنترل Shader، Material و VFX Pool |
| `GameKit/Documentation/09_AUDIO_SYSTEM.md` | AudioCue، SFX، Music و پخش سه‌بعدی |
| `GameKit/Documentation/10_AI_SKILL_SYSTEM.md` | قرارداد AI، MCP، Plan و DryRun |
| `GameKit/Documentation/11_VALIDATION_SYSTEM.md` | Quality Gate و گزارش Validation |
| `GameKit/Documentation/12_VERTICAL_SLICE.md` | Demo Scene و حلقه‌ی قابل بازی |

## روش تفسیر فایل‌های Asset

نام Prefab و مسیر آن معمولاً قرارداد استفاده را مشخص می‌کند. برای نمونه، Prefabهای `Combat` برای ضربه، سلاح و مرگ، Prefabهای `Environment` برای محیط و Prefabهای `Interactive` برای واکنش به تعامل هستند. جزئیات قابل تغییر باید در Inspector یا ScriptableObject تنظیم شود و کد Gameplay نباید به فایل‌های داخلی Shader یا Material وابسته شود.

## اطلاعات صحت

نام کلاس‌ها، مسیر فایل‌ها، نسخه‌ی پکیج‌های دارای `package.json` و فهرست ماژول‌ها از خود فایل‌های پروژه استخراج شده‌اند. برای وابستگی‌های شخص ثالثی که DLL، Shader کامپایل‌شده یا Asset Store content دارند، مستندات نقش و نقطه‌ی اتصال را توضیح می‌دهد و ادعای مالکیت یا نسخه‌ی بیرونی اضافه نمی‌کند.
