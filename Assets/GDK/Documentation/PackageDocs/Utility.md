# Utility — مستندات پکیج

## شناسنامه

- نام Unity Package: `net.ghomash.utility`
- نسخه: `2.1.0`
- حداقل Unity اعلام‌شده: `2020.3.0b5`
- اسمبلی Runtime: `Ghomash.Utility`
- اسمبلی Editor: `Ghomash.Utility.Editor`
- Namespace فایل‌های قدیمی Runtime: `ir.ghomash.utility`

## هدف

`Utility` کتابخانه‌ای مستقل برای الگوهای تکراری Unity است. این پکیج منطق بازی، اقتصاد یا UI خاص پروژه را تعریف نمی‌کند و باید برای Pool، State Machine، Path، زمان‌بندی، ذخیره‌ی امن، رویدادهای برخورد، Safe Area و ابزارهای Inspector استفاده شود.

## بخش‌های Runtime

| مسیر | قابلیت‌ها | کلاس‌های شاخص |
|---|---|---|
| `Attributes` | Attributeهای Inspector | `ButtonAttribute`, `GreyOut` |
| `DesignPattens/Pool` | Object Pool و Poolable lifecycle | `Pool`, `Poolable`, `PoolsManager` |
| `DesignPattens` | Singleton و State Machine | `Singleton*`, `StateMachine`, `EnumStateMachine` |
| `Event Handler` | تبدیل پیام‌های Mouse، Trigger و Collision به Event | `MouseEventHandler`, `TriggerEventHandler`, `Trigger2DEventHandler`, `Collistion2DEventHandler` |
| `Path` | Bezier، Catmull-Rom و مسیر قابل ویرایش | `Bezier`, `CatmullRomSpline`, `Path`, `PathCreator` |
| `Tools` | زمان، JSON، PlayerPrefs، Validation، Vibration و Helperهای Transform | `Invoker`, `TimerScheduler`, `SafeJsonFile`, `Utility`, `Validation`, `Vibration` |
| `UI` | محاسبه‌ی Safe Area | `SafeArea` |

## APIهای مهم

### Pool

- `Pool.Create` نمونه را ایجاد یا از Pool دریافت می‌کند.
- `Pool.Get` نمونه‌ی آماده را می‌دهد.
- `Pool.Add` نمونه را به Pool اضافه می‌کند.
- `Pool.Relese` نمونه را آزاد می‌کند. نام متد در سورس عمداً `Relese` است.
- `Poolable` محل Hook برای Reset یا lifecycle آبجکت است.

### State Machine

`StateMachine`، `IState` و `EnumStateMachine` برای انتقال صریح وضعیت و Hookهای `OnEnter` و `OnExit` طراحی شده‌اند. منطق هر State باید از Stateهای دیگر جدا باشد و Transitionها از یک نقطه کنترل شوند.

### Path

- `Bezier.EvaluateQuadratic/Cubic` نقطه‌ی منحنی را محاسبه می‌کند.
- `Path` Segmentها، نقاط کنترل، Split/Delete/Move و نقاط با فاصله‌ی یکنواخت را مدیریت می‌کند.
- `PathCreator` کامپوننت Inspector برای ساخت و ویرایش مسیر است.

### زمان‌بندی و Invocation

- `Invoker` اجرای Coroutine، Delay، End of Frame، Update، Async و Actionهای قابل توقف را فراهم می‌کند.
- `TimerScheduler.Schedule/Cancel/Run` زمان‌سنج‌های دارای Handle را مدیریت می‌کند.
- `Action_Duration` و `InvokerGameobject` برای اجرای Actionهای زمان‌دار یا مبتنی بر GameObject استفاده می‌شوند.

### Persistence و Validation

- `SafeJsonFile` برای نوشتن/خواندن JSON با الگوی امن استفاده می‌شود.
- `PlayerPrefsUtility` Wrapperهای `Pint`, `Pstring`, `Pbool`, `Pfloat` دارد.
- `Validation` با `IValidatable` و `ValidationIssue` خطاها را جمع و Log می‌کند.
- `DontdestroyOnLoadAccessor.GetAllRootsOfDontDestroyOnLoad` برای دسترسی به Rootهای Scene ویژه است.

### UI و ابزارهای فیزیکی

- `SafeArea` RectTransform را با بریدگی و Safe Area دستگاه هماهنگ می‌کند.
- `SpriteAspectRatioFitter` نسبت تصویر Sprite را نگه می‌دارد.
- `BoarderScaler` اندازه و موقعیت Border را بر اساس ابعاد هدف تنظیم می‌کند.
- `Vibration` Wrapper ساده‌ی لرزش دستگاه است و روی پلتفرم‌های فاقد پشتیبانی باید به‌درستی نادیده گرفته شود.

## بخش Editor

- `ButtonDrawer` متدهای دارای `ButtonAttribute` را در Inspector قابل اجرا می‌کند.
- `EditorUtility.SetAnchors` ابزار تنظیم Anchor است.
- `EditorUtility.ToRTL` برای آماده‌سازی متن راست‌به‌چپ در Editor استفاده می‌شود.
- `PathEditor` رسم و ویرایش Path را در Scene View فراهم می‌کند.

## قرارداد استفاده

- از Singleton فقط برای سرویس واقعاً یکتا استفاده کنید. برای هر Pool یا Service، lifecycle صریح را ترجیح دهید.
- اشیای Pool شده باید قبل از بازگشت به Pool Reset شوند تا وضعیت بازی قبلی نشت نکند.
- `SafeJsonFile` را برای داده‌های بازیکن با نسخه و Migration مناسب ترکیب کنید.
- کد Editor را فقط از اسمبلی `Ghomash.Utility.Editor` فراخوانی کنید.
- چون بخشی از کلاس‌ها در namespace قدیمی `ir.ghomash.utility` هستند، هنگام توسعه‌ی جدید Namespace موجود را حفظ کنید تا Referenceهای پروژه نشکنند.
