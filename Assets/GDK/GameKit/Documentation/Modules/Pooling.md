# GameKit Runtime — Pooling (Stage 12: Audio, Feedback & Performance)

## نقش ماژول

`ObjectPoolService` تنها Pool عمومی پروژه است و مبنای `GameKitPoolService` سازگار و بازخوردهای Pooled افکت در `FeedbackManager` محسوب می‌شود. Pool مالکیت نمونه‌ها، Prewarm، سقف‌ها، Generation، پاک‌سازی Lifecycle و بازیابی Destruction خارجی را مدیریت می‌کند.

## فایل‌های کلیدی

| فایل | نقش |
|---|---|
| `Runtime/Pooling/ObjectPoolService.cs` | `IPooledObjectLifecycle`، `PooledObject`، `PoolDiagnostics` و `ObjectPoolService` |
| `Runtime/Pooling/Stage12PoolLifecycleProbe.cs` | تنها برای تست Edit Mode (`#if UNITY_EDITOR`) جهت بررسی Hookهای `OnSpawnedFromPool`/`OnReturnedToPool` |
| `Runtime/Production/GameKitProductionSystems.cs` | `GameKitPoolService` به‌عنوان Facade سازگار روی `ObjectPoolService` |

## قوانین Pool

- **پیکربندی**: `Configure(prefab, prewarm, maxPooled, maxActive)` سقف‌های هر Prefab را تعیین و در صورت نیاز Prewarm می‌کند. مقادیر پیش‌فرض `defaultMaxPooledPerPrefab = 64` و `defaultMaxActivePerPrefab = 256` است. `prewarm` با `maxPooled` محدود می‌شود.
- **Get**: `Get(prefab, position, rotation)` ابتدا Active Set را از ارجاع‌های Destroyشده پاک می‌کند؛ اگر `maxActive > 0` و سقف پر باشد `null` برمی‌گرداند و `overflowRejected` افزایش می‌یابد. نمونه‌ی Idle از انتهای لیست Pop (Hit) یا نمونه‌ی جدید ساخته می‌شود (Miss). موقعیت/چرخش، Reparent به صحنه، Scale پیش‌فرض، فعال‌سازی، افزایش `spawnVersion` و فراخوانی `OnSpawnedFromPool` روی همه‌ی `IPooledObjectLifecycle`ها (با Cache و جداسازی خطا) انجام می‌شود.
- **Release امن**: `Release(instance)` فقط نمونه‌ی متعلق به همین Pool را می‌پذیرد. آزادسازی دوگانه (`doubleReleaseIgnored`)، آزادسازی نمونه‌ی Pool دیگر (`wrongPoolReleaseIgnored`) و آزادسازی نامعتبر/Destroyشده (`invalidReleaseIgnored`) شمارش می‌شوند و وضعیت Pool را خراب نمی‌کنند.
- **Generation**: `GetSpawnVersion(instance)` نسخه‌ی Spawn فعلی را برمی‌گرداند. `ReleaseIfCurrent(instance, expectedVersion)` فقط اگر Generation برابر باشد آزاد می‌کند؛ این کار Callbackهای تأخیری قدیمی (مثل Coroutineهای Lifetime افکت) را بی‌اثر می‌کند.
- **بازگردانی وضعیت**: در Release، `DOTween.Kill(instance)`، بازنشانی Velocity مربوط به `Rigidbody`/`Rigidbody2D`، بازگردانی `localScale` پیش‌فرض، فراخوانی `OnReturnedToPool` و غیرفعال‌سازی انجام می‌شود. سپس نمونه یا در لیست Idle (تا سقف `maxPooled`) ذخیره می‌شود یا در صورت پر بودن سقف Idle نابود می‌شود (`totalDestroyed`).
- **Prewarm و Clear**: `Prewarm(prefab, count)` تا سقف `maxPooled` نمونه‌ی غیرفعال می‌سازد. `ClearPool(prefab)` همه‌ی نمونه‌های Idle را نابود و شمارنده‌ها را به‌روز می‌کند و آرایه‌ی تعداد حذف‌شده را برمی‌گرداند. `Available(prefab)` تعداد Idle را می‌دهد.
- **Destruction خارجی**: اگر نمونه‌ی Pooled خارج از Pool نابود شود، `PooledObject.OnDestroy` به `NotifyInstanceDestroyed` اطلاع می‌دهد؛ نمونه از Active Set یا لیست Idle حذف و `externalDestroyed` افزایش می‌یابد. در نبود نمونه‌ی معتبر، شمارنده‌های Active/Pooled اصلاح می‌شوند.
- **Prewarm/تخریب مالک**: در `OnDestroy` سرویس Pool (`shuttingDown = true`) همه‌ی نمونه‌های Active و Idle جمع‌آوری و نابود می‌شوند و دیکشنری‌ها/شمارنده‌ها پاک می‌شوند. این مسیر همان پاک‌سازی Pool هنگام تخریب سرویس/صحنه است.
- **تشخیص‌ها**: `GetDiagnostics()` شیء `PoolDiagnostics` را با `totalCreated`، `totalHits`، `totalMisses`، `totalReleased`، `totalDestroyed`، `doubleReleaseIgnored`، `overflowRejected`، `wrongPoolReleaseIgnored`، `invalidReleaseIgnored`، `externalDestroyed`، `active`، `pooled` و `pools` برمی‌گرداند. این شیء زنده است؛ برای Snapshot عددی، مقدار فیلدها را کپی کنید.
- **Hot Path**: ساخت بهینه‌ی Cache مربوط به Lifecycle از `GetComponentsInChildren` یک‌بار در ساخت نمونه انجام می‌شود؛ Get/Release از LINQ یا `GetComponent` مکرر استفاده نمی‌کند و دیکشنری‌ها با Reference Equality کار می‌کنند.

## APIهای عمومی کلیدی

- `Configure(GameObject prefab, int prewarm, int maxPooled, int maxActive)`
- `Prewarm(GameObject prefab, int count)` / `Get(GameObject prefab, Vector3 position, Quaternion rotation)`
- `Release(GameObject instance)` / `ReleaseIfCurrent(GameObject instance, int expectedVersion)` / `GetSpawnVersion(GameObject instance)`
- `Available(GameObject prefab)` / `ClearPool(GameObject prefab)` / `GetDiagnostics()`
- `PooledObject.Release()` برای آزادسازی راحت از روی نمونه

## تست و محدودیت‌ها

- بررسی‌های Edit Mode (`RunStage12`) شامل **۶۲ بررسی موفق و ۰ ناموفق** در کل مجموعه‌ی Stage 12 است؛ گزارش اصلی `Assets/GameKit/AI/Stage12_AudioFeedbackPerformanceReport.json` و آینه‌ی `Stage12_AudioFeedbackPoolingReport.json`.
- پوشش Pool: Prewarm محدود، سقف Active و Overflow، Hit/Miss، Hookهای Spawn/Return، بازنشانی Scale و Rigidbody، Reuse با افزایش Generation، رد Generation کهنه، Release دوگانه، Release در Pool اشتباه، Destruction خارجی نمونه‌ی Active و Idle، سقف Idle و نابودی مازاد، `ClearPool`، تخریب مالک/سرویس، Smoke تست ۱۰۰۰ چرخه با بازاستفاده‌ی یک نمونه (بدون Assert زمان واقعی) و وجود Facade `GameKitPoolService`.
- **تست نشده / محدودیت‌ها:** Unload واقعی صحنه در Play Mode و رخداد واقعی `SceneManager.sceneUnloaded` برای Pool اجرا نشده و مسیر تخریب سرویس/مالک در Edit Mode شبیه‌سازی شده است. `Rigidbody2D` و اشیای فیزیک واقعی در شبیه‌سازی فیزیک Unity تست نشده‌اند. هیچ Pool موازی جدیدی ساخته نشده و رفتار Pool با صحنه‌های واقعی بازی فقط در حد Regressionهای قبلی بررسی شده است.
