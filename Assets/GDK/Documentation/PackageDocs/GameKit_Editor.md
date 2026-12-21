# GameKit Editor

## نقش

این بخش فقط در Unity Editor کامپایل می‌شود و ابزار ساخت پروژه، اعتبارسنجی، Demo Scene و Build Profile را فراهم می‌کند. اسمبلی آن `Ghomash.GameKit.Editor` است و به Runtime GameKit، TextMeshPro و Input System ارجاع دارد.

## فایل‌ها و قابلیت‌ها

| فایل | مسئولیت |
|---|---|
| `GameKitMenu.cs` | منوی ساخت Bootstrap در Scene |
| `GameKitProjectWizard.cs` | ساخت Template، پوشه‌ها، Assetها و Prefab ریشه |
| `GameKitProjectValidator.cs` | بررسی سرویس‌ها و اتصال Assetهای Audio، Feedback و Level |
| `GameKitDemoSceneWizard.cs` | ساخت Canvas، EventSystem، UI و Demo Scene |
| `BuildProfileDefinition.cs` | مدل ScriptableObject برای تنظیمات Build |
| `GameKitBuildProfileMenu.cs` | ساخت، Apply و Build با Profile انتخابی |

## منوهای قابل استفاده

- `Ghomash/GDK/Game Builder/Create Bootstrap in Scene`
- `Ghomash/GDK/Game Builder/Create Project Template`
- `Ghomash/GDK/QA & Validation/Project/Validate Project`
- `Ghomash/GDK/Samples & Demos/Create Demo Scene`
- منوهای Build Profile برای `Create Profile`، `Apply Selected Profile` و `Build Selected Profile`

## قرارداد توسعه

کد Editor نباید در Runtime Assembly یا Build Player وارد شود. اگر ابزار جدیدی لازم است، آن را در همین اسمبلی قرار دهید و برای AssetDatabase، MenuItem و EditorWindow از وابستگی‌های Editor استفاده کنید.
