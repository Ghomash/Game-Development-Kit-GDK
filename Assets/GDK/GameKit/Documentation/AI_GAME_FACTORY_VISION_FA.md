# چشم‌انداز GDK به‌عنوان کارخانه‌ی توسعه‌ی بازی با هوش مصنوعی

## هدف اصلی

GDK باید از یک مجموعه‌ی سرویس و Asset به یک **سیستم تولید سریع بازی با کمک هوش مصنوعی** تبدیل شود. کاربر ایده‌ی بازی را توضیح می‌دهد، هوش مصنوعی نیازمندی‌ها را به ساختار فنی تبدیل می‌کند، Assetهای مناسب را از کتابخانه پیدا می‌کند و یک خروجی قابل اجرا شامل Gameplay، UI، افکت، صوت، Feedback و تنظیمات سرویس‌ها تولید می‌کند.

## تجربه‌ی مطلوب کاربر

```text
ایده‌ی بازی
    ↓
تحلیل ژانر و حلقه‌ی Gameplay
    ↓
انتخاب Template و Asset
    ↓
طراحی UI و Flow
    ↓
اتصال اقتصاد، Inventory و Shop
    ↓
اتصال Feel، DOTween، صوت و VFX
    ↓
تولید کد و تنظیمات Inspector
    ↓
ساخت Demo قابل بازی
    ↓
اعتبارسنجی و گزارش وابستگی‌ها
```

## نقش هوش مصنوعی

هوش مصنوعی باید بتواند موارد زیر را انجام دهد.

- تشخیص ژانر، دور Gameplay و نوع کنترل بازی
- تبدیل ایده به Feature List و Taskهای اجرایی
- انتخاب Templateهای مناسب برای Menu، Shop، Inventory، HUD، Popup و Tutorial
- جست‌وجو در Prefabها، Materialها، Shaderها، Textureها، Audioها و FXها
- تشخیص اینکه یک Asset برای UI، Gameplay، Combat، Environment یا Feedback مناسب است
- انتخاب `Feel` برای حس ضربه، برد، باخت، خرید، باز شدن صندوق و تغییر صفحه
- انتخاب `DOTween` برای Transition، Scale، Fade، Punch، Shake و Sequence
- انتخاب `Epic Toon FX` برای افکت‌های تصویری
- انتخاب `AllIn1SpriteShader` برای ظاهر Sprite و UI
- انتخاب `Camera Filter Pack` برای افکت Camera
- استفاده از `RTLTMPro` برای متن فارسی و عربی
- تولید کد Gameplay در پوشه‌ی مخصوص همان بازی
- تولید فهرست دقیق وابستگی‌های Inspector
- ساخت Demo Scene برای بررسی خروجی
- اجرای Validation و گزارش Assetهای مفقود یا ناسازگار

## مرز معماری

کد تولیدشده توسط هوش مصنوعی باید از APIهای `GameKit` استفاده کند. Assetهای شخص ثالث باید از طریق Adapterهای مشخص مصرف شوند. کد بازی نباید منطق داخلی Feel، DOTween، Shader یا Prefab را کپی کند.

```mermaid
flowchart TD
    A["درخواست کاربر"] --> B["AI Planner"]
    B --> C["Template Resolver"]
    B --> D["Asset Resolver"]
    C --> E["GameKit Services"]
    D --> F["UI / VFX / Audio / Shader"]
    E --> G["Generated Game Feature"]
    F --> G
    G --> H["Validation و Demo"]
```

## خروجی استاندارد هر Feature

هر Feature تولیدشده باید این موارد را داشته باشد.

- فایل‌های C# با مسیر مشخص
- Template یا Prefabهای استفاده‌شده
- ScriptableObjectهای موردنیاز
- Assetهای گرافیکی و صوتی انتخاب‌شده
- Feedback Cueها و شناسه‌ی آن‌ها
- Tweenها و Sequenceهای DOTween
- اتصال‌های Feel و Haptic
- Eventهای Analytics
- نیازمندی‌های Save و Load
- وابستگی‌های Inspector
- مراحل تست در Editor و Play Mode
- وضعیت کامل، ناقص یا نیازمند اتصال خارجی
