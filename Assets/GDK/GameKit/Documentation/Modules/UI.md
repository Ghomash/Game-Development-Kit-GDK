# GameKit Runtime — UI (Stage 11: UI Flow & Screen Management)

## نقش ماژول

این سند قرارداد UI Flow، پیش‌نمایش صفحه‌ها، Modal/Input Blocking، Focus، Back، Input System و ابزارهای Authoring مرحله ۱۱ را برای فایل‌های `GameKit/Runtime/UI` توضیح می‌دهد. منطق Gameplay نباید داخل `UIScreen` یا `UIFlowManager` نوشته شود؛ صفحه‌ها فقط نمایش می‌دهند و رویدادها را به سرویس‌های دامنه می‌سپارند.

## فایل‌های کلیدی

| فایل | نقش |
|---|---|
| `Runtime/UI/Flow/UIScreen.cs` | چرخه‌ی حیات صفحه، `IsOpen`/`IsInputEnabled`، `IUIScreenLifecycle`، انیمیشن DOTween با fallback فوری در Edit Mode یا مدت نامعتبر، پاک‌سازی `OnDestroy` |
| `Runtime/UI/Flow/UIFlowManager.cs` | Stack ناوبری با `UIScreenRegistry`، اولویت لایه/`sortingOrder`، Modal/Popup input blocking، Focus capture/restore، Singleton reuse، `Replace`، `Back`، رویدادهای exception-safe و تشخیص خطا |
| `Runtime/UI/Flow/UIInputNavigator.cs` | فقط New Input System؛ ساخت Action برای `Escape`/`Backspace`/Gamepad `buttonEast` یا `InputActionReference`، بدون `FindObjectOfType`، آزادسازی Action در `OnDisable` |
| `Runtime/UI/UIFactory.cs` | ساخت صفحه از Prefab، بررسی `requiredServices`، اعتبارسنجی Definitionها (`duplicate_screen_id`، `missing_prefab`، `invalid_animation`، `modal_without_block`، `conflicting_modal_flag`، `invalid_sorting_order` و ...) |
| `Runtime/UI/Flow/Stage11UIFlowDemoController.cs` | کنترلر دموی جدا برای مسیر boot/menu/popup/modal/loading |
| `Editor/Stage11/Stage11AuthoringTools.cs` | Window/منو برای مرور و اعتبارسنجی `UIScreenRegistry`/`SceneRegistry`، نوشتن گزارش اعتبارسنجی و Sync کردن Sceneهای Registry با Build Settings |
| `Editor/Stage11/Stage11DemoBuilder.cs` | ساخت صحنه‌ی ایزوله‌ی `Assets/GameKit/Scenes/Stage11UIFlowDemo.unity` بدون تغییر صحنه‌های موجود |

## قوانین UIFlowManager

- تعریف صفحه از `UIScreenRegistry` یا `UIFlowManager.registry` خوانده می‌شود؛ IDهای ناشناخته یا Prefab/Service ناموجود با `ShowFailed` و `LastDiagnostic` گزارش می‌شوند و `null` برمی‌گردانند.
- انواع صفحه: `Hud`، `Overlay`، `FullScreen`، `Popup`، `Modal`، `Toast`. ترتیب نمایش بر اساس رتبه‌ی نوع، سپس `sortingOrder` و سپس ترتیب درخواست است.
- `Modal` و `Popup` ورودی زیرین را مسدود می‌کنند (`blocksRaycasts`/`interactable`)، اولین `Selectable` معتبر را Focus می‌کنند و هنگام بسته‌شدن Focus قبلی را برمی‌گردانند.
- صفحه‌ی `singleton` فقط یک نمونه دارد و دوباره‌نمایش آن همان نمونه را به جلو می‌آورد. صفحه‌های غیر Singleton با هر نمایش نمونه‌ی جدید می‌سازند و هنگام بستن Dispose می‌شوند.
- `Show`/`Close`/`CloseTop`/`CloseCurrent`/`Replace`/`Back`/`Hide` API عمومی هستند. `Replace` صفحه‌ی FullScreen فعلی را بدون افزایش History عوض می‌کند. `Back` ابتدا Toast/Popup/Modal/Overlay قابل‌بستن را می‌بندد و برای FullScreen فقط وقتی History موجود باشد عمل می‌کند؛ HUD و Overlay غیرقابل‌بستن Back را رد می‌کنند.
- رویدادهای `ScreenChanged`، `ScreenOpened`، `ScreenClosed`، `ShowFailed` در برابر Exception محافظت می‌شوند. اگر Listener در میانه‌ی `Show` صفحه را ببندد، `Show` مقدار `null` برمی‌گرداند و وضعیت Stack/Current سازگار می‌ماند.
- `OnDestroy` هیستوری، لیست باز، Focus و Listenerها را پاک می‌کند.

## Input System و Back

- `UIInputNavigator` فقط از `UnityEngine.InputSystem` استفاده می‌کند و `Input.GetKey` یا `StandaloneInputModule` ندارد.
- `UIFlowManager` از طریق `Bind(flow)` یا `GameKitRuntime.Service<UIFlowManager>()` پیدا می‌شود؛ هیچ Global Scene Scan انجام نمی‌شود.
- در Play Mode، `OnEnable` بایندینگ را می‌سازد و `OnDisable` آن را آزاد می‌کند. در Edit Mode برای تست می‌توان `EnsureBackBinding`/`ReleaseBackBinding` داخلی را صدا زد.
- صحنه‌ها باید `EventSystem` و `InputSystemUIInputModule` داشته باشند؛ کنترلر/کیبورد Back از طریق Actionهای بالا کار می‌کند.

## Authoring و اعتبارسنجی

- منوها: `Ghomash/GDK/Visual Design/UI Flow & Scene Authoring`، `Ghomash/GDK/QA & Validation/Project/Validate UI Flow & Scene Registries`، `Ghomash/GDK/Build & Release/Register Scene Registry in Build Settings`، `Ghomash/GDK/Samples & Demos/Build UI Flow Demo Scene`.
- ابزار Authoring هرگز Asset یا Prefab موجود را بازنویسی نمی‌کند؛ ساخت نمونه‌ها با نام یکتا انجام می‌شود.
- اعتبارسنجی شامل Screenهای تکراری، Prefab گمشده، مدت انیمیشن منفی/نامعتبر، Modal بدون Input Block، تضاد پرچم Modal، بازه‌ی `sortingOrder`، Scene تکراری/مسیر نامعتبر/نبودن در Build Settings و حالت بارگذاری ناشناخته است.
- خروجی اعتبارسنجی در `Assets/GameKit/AI/Stage11_AuthoringValidationReport.json` نوشته می‌شود. Sceneهای Registry باید در Build Settings فعال باشند.

## دموی Stage 11

صحنه‌ی `Assets/GameKit/Scenes/Stage11UIFlowDemo.unity` شامل Runtime، `UIFlowManager`، `UIFactory`، `GameSceneManager`، `GameStateManager`، Canvas، Loading Overlay، EventSystem با `InputSystemUIInputModule` و کنترلر دمو است. دکمه‌های دمو Menu/Popup/Modal/Back/Load Gameplay/Cancel Load را اجرا می‌کنند. این صحنه جدا از صحنه‌های اصلی ساخته شده و اضافه‌شدن آن به Build Settings صحنه‌های قبلی را حذف نمی‌کند.

## تست و محدودیت‌ها

- بررسی‌های Edit Mode در `Assets/GDK/GameKit/Editor/GameKitStage11To14Checks.cs` شامل **۹۰ بررسی موفق و ۰ ناموفق** است (`Assets/GameKit/AI/Stage11_UIFlowSceneManagementReport.json` و آینه‌ی قدیمی `Stage11_UIFlowSceneInputReport.json`).
- پوشش: ترتیب صفحه‌ها، Modal priority/blocking/focus، Singleton/non-singleton، Replace/History/Back، ورودی تکراری/سریع، Exception در Listener/Lifecycle، تشخیص Prefab/Service گمشده، State machine بارگذاری غیرهمزمان با Backend جعلی (موفقیت/Progress/شکست/Retry/Cancel/Additive/Unscaled)، Pause/Audio، Input System، کنترلر دمو و Authoring Validation.
- **تست نشده:** اجرای واقعی `SceneManager.LoadSceneAsync` و تعویض واقعی صحنه، رندر بصری Overlay/Loading در Play Mode، ورودی واقعی کیبورد/گیم‌پد، بازخورد صوتی و Callbackهای واقعی موبایل (Pause/Focus) روی دستگاه. این موارد نیاز به Play Mode/دستگاه دارند و در گزارش به‌صراحت به‌عنوان محدودیت ثبت شده‌اند.
