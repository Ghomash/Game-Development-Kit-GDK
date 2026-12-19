# معماری استاندارد GDK

## مرزهای معماری

```text
Game Feature
    ↓
GameKit Services و Event Bus
    ↓
Core Runtime
    ↓
Unity و Plugin Adapters
```

Gameplay اختصاصی بازی باید از سرویس‌های GDK استفاده کند و به پیاده‌سازی داخلی DOTween، Feel، Audio، Shader یا Assetهای شخص ثالث وابسته نشود.

## نگاشت پوشه‌ها

| مسئولیت | مسیر استاندارد |
|---|---|
| هسته، Runtime، Event و Service Locator | `GameKit/Runtime/Core` |
| سرویس‌های عمومی قابل تزریق | `GameKit/Runtime/Services` |
| Gameplay عمومی | `GameKit/Runtime/Game`، `Economy`، `Inventory` و ماژول‌های موجود |
| Input و Adapterهای کنترل | `GameKit/Runtime/Input` |
| Shader، Material و Graphics Adapter | `GameKit/Runtime/Graphics` |
| UI عمومی و Flow | `GameKit/Runtime/UI` |
| Audio | `GameKit/Runtime/Audio` |
| Feedback و Feel | `GameKit/Runtime/Feedback` |
| ابزارهای Editor و Validation | `GameKit/Editor` |
| داده‌ها و Templateهای قابل تولید | `GameKit/Samples~` و مسیرهای Asset بازی |
| Skillهای قابل استفاده توسط AI | `Skills` |

## قوانین وابستگی

- Runtime به Editor وابسته نمی‌شود.
- Gameplay به UI وابسته نمی‌شود.
- UI برای اقتصاد و Inventory فقط از API و Event استفاده می‌کند.
- Pluginهای خارجی فقط از طریق APIهای GDK مصرف می‌شوند.
- داده‌ی قابل تغییر در ScriptableObject یا Save Participant قرار می‌گیرد.
- هر Feature باید بتواند با Eventهای مشخص، تست و گزارش شود.

## قرارداد ثبت Service

هر Service اجرایی باید از `GameKitServiceBehaviour` ارث‌بری کند یا `IGameKitService` را پیاده‌سازی کند. Service در زمان Initialize خودش را در `GameKitRuntime` ثبت می‌کند. برای داده‌ی قابل ذخیره، `IGameKitSaveParticipant` نیز پیاده‌سازی می‌شود.

## قرارداد Event

برای Featureهای جدید از `GameKitEventBus` و Payload مستقل استفاده شود. `GameKitEvents` برای سازگاری با APIهای قدیمی حفظ شده است.

## قرارداد گزارش

عملیات Core باید از `GameKitLogger` استفاده کند تا Category، سطح گزارش و Context در Console قابل شناسایی باشد.

## سازگاری با پروژه‌های موجود

Assembly اصلی Runtime در ریشه‌ی `GameKit/Runtime` باقی می‌ماند. پوشه‌های جدید فقط برای نظم معماری و Featureهای بعدی ایجاد شده‌اند و نیازمند جابه‌جایی فوری فایل‌های فعلی نیستند.
