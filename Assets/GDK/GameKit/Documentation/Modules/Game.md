# GameKit Runtime — Game (Stage 11: Scene Loading, State & Pause Ownership)

## نقش ماژول

این سند مسئولیت‌های `GameSceneManager`، `GameStateManager` و `GameSessionManager` را در `GameKit/Runtime/Game` توضیح می‌دهد. UI و Flow باید از این سرویس‌ها استفاده کنند و مالک مستقیم `Time.timeScale` یا `AudioListener.pause` نباشند.

## GameSceneManager و SceneRegistry

- `SceneRegistry` شامل `SceneRegistryEntry`هایی با `id`، `scenePath` و `mode` (`Single`/`Additive`) است. `SceneRegistryValidator` شناسه‌ی تکراری، مسیر نامعتبر/تکراری، نبودن Scene در Build Settings و حالت بارگذاری ناشناخته را گزارش می‌کند.
- `GameSceneManager.RequestLoad(idOrName, completed)` بارگذاری را از Registry شروع می‌کند. Registry ناموجود/ناشناخته، مسیر نامعتبر، نبودن در Build Settings، Backend null یا Exception با `InvalidRequest`/`Failed` و پیام قابل‌فهم برمی‌گردد.
- Single-flight: اگر بارگذاری فعال باشد، درخواست دوم `false` و نتیجه‌ی `Busy` می‌گیرد و حالت بارگذاری فعلی دست‌نخورده می‌ماند.
- ماشین حالت با `TickLoad(unscaledDeltaTime)` جلو می‌رود: `FadeOut` ← `Loading` ← `FadeIn` ← `Idle`. `Update` در Play Mode از `Time.unscaledDeltaTime` استفاده می‌کند؛ بنابراین Pause/Focus از بین رفتن سرعت بارگذاری و Overlay را متوقف نمی‌کند.
- `ISceneLoadBackend`/`ISceneLoadOperation` مرز تست و جایگزینی Backend هستند. Backend پیش‌فرض همان `SceneManager.LoadSceneAsync` است (بدون Addressables). در Edit Mode می‌توان Backend جعلی تزریق کرد.
- لغو: `CancelLoad()` در FadeOut مانع شروع Backend می‌شود. در Loading، اگر `ISceneLoadOperation.TryCancel()` پشتیبانی/موفق باشد نتیجه `Cancelled` است؛ در غیر این صورت بارگذاری تا پایان ادامه می‌یابد و نتیجه‌ی نهایی `Cancelled` گزارش می‌شود (محدودیت ذاتی Cooperative Cancellation در Unity).
- رویدادها: `LoadingStarted`، `LoadingProgress` (نرمال‌شده ۰..۱)، `LoadingFinished`، `SceneLoaded`، `SceneLoadedEvent`، `LoadFailed`، `LoadCompleted` و Callback درخواست. همه در برابر Exception محافظت می‌شوند. `LastResult`/`LastProgress`/`ActiveSceneId` قابل خواندن هستند.
- `CleanupOnDestroy` (فراخوانی‌شده از `OnDestroy`) و پاک‌سازی Overlay/Operation/Tween هنگام نابودی Manager انجام می‌شود.
- استفاده‌ی API قدیمی: `Load(sceneName)` همان `RequestLoad(sceneName, null)` است.

## GameStateManager و مالکیت Pause

- `GameStateManager` مالک واحد سیاست Pause و `Time.timeScale` است. حالت‌ها: `Boot`، `MainMenu`، `Loading`، `Playing`، `Paused`، `Results`.
- `IsPaused` ترکیب Pause کاربر (`SetPaused`/`SetState(Paused)`)، Pause برنامه (`SetApplicationPaused` از `OnApplicationPause`) و فقدان Focus (`SetFocus` هنگام `pauseOnFocusLoss`) است.
- `PauseChanged` فقط هنگام تغییر واقعی وضعیت Pause منتشر می‌شود؛ درخواست تکراری Pause/Resume یا Focus تکراری رویداد اضافه تولید نمی‌کند.
- هنگام Pause، مقدار قبلی `Time.timeScale` حفظ و روی صفر تنظیم می‌شود؛ هنگام Resume همان مقدار بازگردانده می‌شود. `AudioManager.SetManagerPaused(IsPaused)` نیز همگام می‌شود تا `AudioListener.pause` با Pause Manager هم‌خوان باشد.
- `Loading`/UI و Transitionها باید با زمان Unscaled کار کنند تا Pause آن‌ها را قفل نکند. سرویس‌های دیگر نباید مستقیماً `Time.timeScale` بنویسند.

## GameSessionManager

چرخه‌ی Session (شروع Level، Pause/Resume، Complete/Fail/Retry/End و Save JSON) از طریق API عمومی و رویدادهای همین سرویس مدیریت می‌شود و منطق آن به Presentation وابسته نیست.

## تست و محدودیت‌ها

- بررسی‌های Edit Mode مرحله ۱۱ (۹۰ موفق/۰ ناموفق) شامل ماشین حالت بارگذاری با Backend جعلی، Busy، شکست/Retry، لغو قبل و بعد از شروع، حالت Additive، پیشرفت در `Time.timeScale = 0`، پاک‌سازی Overlay و همگام‌سازی Pause/Audio است.
- **تست نشده:** تبادل واقعی Scene توسط `SceneManager.LoadSceneAsync`، رندر واقعی Loading Overlay در Play Mode، `OnApplicationPause`/Focus واقعی روی دستگاه Android و بارگذاری صحنه‌ی واقعی در Build. این محدودیت‌ها در `Assets/GameKit/AI/Stage11_UIFlowSceneManagementReport.json` ثبت شده‌اند.
