# بررسی و ادغام Asset Inventory 3

## نتیجه بررسی نسخه 3.6.0

Asset Inventory 3 امکانات ارزشمندی برای تکمیل GDK دارد:

- Index کردن Asset و Package
- جستجوی متنی و پیشرفته
- تحلیل وابستگی‌ها
- تولید و Cache کردن Preview
- پخش Preview فایل‌های صوتی
- تشخیص Metadata فایل‌های رسانه‌ای
- گزارش‌گیری از Assetها
- دریافت اطلاعات Package و Asset Store
- جستجوی AI Caption با Ollama یا مدل‌های تصویری اختیاری
- Export و Backup
- Drag and Drop از پنجره Asset Inventory
- مدیریت Previewهای Assetهای واردشده از Package

## تصمیم ادغام

فایل اصلی پکیج در مسیر زیر قرار گرفته است:

`Assets/GDK/ThirdParty/Packages/AssetInventory_3_v3.6.0.unitypackage`

محتوای پکیج به‌صورت مستقیم در پروژه فعال نشده است. دلیل این تصمیم ناسازگاری بخشی از API Drag and Drop نسخه 3.6.0 با Unity 6000.6.4f1 است. در Unity 6 برخی Callbackها از `int instanceID` به `EntityId` تغییر کرده‌اند.

ادغام پیشنهادی برای GDK بر اساس این تقسیم انجام شده است:

| قابلیت Asset Inventory 3 | استفاده در GDK |
|---|---|
| Preview Cache | تولید Thumbnail و Preview پایدار |
| Dependency Analysis | تکمیل Dependency Graph اسکنر GDK |
| Audio Preview | مستندسازی و انتخاب فایل‌های صوتی |
| Package Index | شناسایی Assetهای پکیج‌ها |
| Search Syntax | طراحی Query برای AI Gateway |
| Reports | گزارش تولید Asset و Package |
| AI Caption | برچسب‌گذاری تصویری در صورت فعال شدن سرویس AI |
| Drag and Drop | فقط پس از اصلاح Callbackهای Unity 6 |

## راهکار EntityId

کلاس `GameKitAssetInventoryBridge` به‌عنوان لایه سازگاری اضافه شده است. این کلاس وابستگی GDK به API داخلی Asset Inventory را حذف می‌کند و دو اصل را اعمال می‌کند:

1. شناسه پایدار Asset برای AI بر اساس GUID و مسیر Asset است.
2. Callbackهای Unity 6 با `EntityId` و نسخه‌های قدیمی با `int instanceID` جدا می‌شوند.

در کدهای Asset Inventory که برای Unity 6 استفاده می‌شوند، بخش‌های مشابه زیر باید اصلاح شوند:

```csharp
#if UNITY_6000_3_OR_NEWER
private DragAndDropVisualMode OnProjectWindowDrop(EntityId dragEntityId, string path, bool perform)
#else
private DragAndDropVisualMode OnProjectWindowDrop(int dragInstanceId, string path, bool perform)
#endif
```

تمام داده‌های ذخیره‌شده برای AI باید با GUID یا مسیر پروژه نگهداری شوند. `InstanceID` و `EntityId` فقط برای Callback همان جلسه Editor مناسب هستند.

## نحوه استفاده پیشنهادی

1. ابتدا `Ghomash/GDK/Assets/Index/Scan All Assets` را اجرا کنید.
2. سپس در صورت نیاز، پکیج Asset Inventory 3 را در یک Branch جداگانه Import کنید.
3. خطاهای Compile را به Callbackهای Drag and Drop و APIهای تغییرکرده محدود کنید.
4. Preview Cache و Dependency Analysis را با Asset Scanner GDK مقایسه کنید.
5. فقط قابلیت‌های تأییدشده را به GDK Gateway متصل کنید.

## محدودیت

این بررسی بدون اجرای Unity Editor انجام شده است. اصلاح کامل پکیج Asset Inventory 3 نیازمند Import واقعی پکیج در Unity 6000.6.4f1، مشاهده خطاهای Compile و اصلاح تمام Callbackهای منطبق با API نسخه جدید است.
