# هسته‌ی Core در GDK

## GameKitRuntime

`GameKitRuntime` چرخه‌ی عمر GDK، ثبت Serviceها، دسترسی مرکزی و Participantهای Save را مدیریت می‌کند. نمونه‌ی آن در شروع بازی ساخته می‌شود و بین Sceneها باقی می‌ماند.

## GameKitEventBus

Event Bus جدید برای Eventهای strongly typed است. هر Subscriber باید در زمان فعال‌شدن Subscribe و در زمان غیرفعال‌شدن Unsubscribe کند. Publisher فقط Payload را منتشر می‌کند و نباید به UI یا Component مشخصی وابسته باشد.

## GameKitLogger

Logger جدید Category، سطح گزارش و Context Unity را پشتیبانی می‌کند. سطح حداقلی و فعال‌بودن گزارش از `GameKitRuntimeSettings` خوانده می‌شود.

## GameKitRuntimeSettings

این ScriptableObject تنظیمات عمومی اجرای GDK را نگه می‌دارد.

- فعال‌بودن Logging
- حداقل سطح Logging
- نرخ فریم هدف
- زبان پیش‌فرض
- اجرای خودکار Initialize سرویس‌ها
- باقی‌ماندن Runtime بین Sceneها

## Service Lookup

برای دسترسی به Service موجود از `GameKitRuntime.Service<T>()` یا از `Runtime.Get<T>()` استفاده کن. برای بررسی امن وجود Service از `TryGet<T>` یا `Has<T>` استفاده کن.

## Save و Event

Save System همچنان از `IGameKitSaveParticipant` استفاده می‌کند. Event Bus جدید برای جریان‌های Runtime و Featureهای آینده است و جایگزین فرمت Save نمی‌شود.

## تست پایه

1. `GameKitRuntime.Ensure()` یک Runtime ایجاد می‌کند.
2. Service فعال با Runtime ثبت می‌شود.
3. `TryGet<T>` Service ثبت‌شده را برمی‌گرداند.
4. Subscriber پس از Unsubscribe دیگر Payload دریافت نمی‌کند.
5. Logger با Settings سطح پایین‌تر از حد مجاز را چاپ نمی‌کند.
