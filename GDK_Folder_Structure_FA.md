# پوشه‌بندی پروژهٔ Unity GDK

مبنا آرشیو v2.0.0 و پچ تجمعی آزمون Batch است. فهرست زیر زیرپوشه‌های مستقیم هر شاخه را نشان می‌دهد.

| مسیر | زیرپوشه‌ها |
|---|---|
| `Assets/GDK` | `Assets`, `Documentation`, `GameKit`, `Plugins`, `Skills`, `TaskManager`, `ThirdParty`, `Utility` |
| `Assets/GDK/Assets` | `Epic Toon FX`, `GUI Kit Casual Game` |
| `Assets/GDK/Plugins` | `Adivery ADS`, `AllIn1SpriteShader`, `Camera Filter Pack`, `DOTween`, `Feel v5`, `RTLTMPro` |
| `Assets/GDK/ThirdParty` | `Packages` |
| `Assets/GDK/GameKit` | `AI`, `Documentation`, `Editor`, `Runtime`, `Samples~` |
| `Assets/GDK/GameKit/Runtime` | `AI`, `Analytics`, `Audio`, `Content`, `Core`, `Debug`, `Dialog`, `Economy`, `Feedback`, `Game`, `Graphics`, `Input`, `Inventory`, `Levels`, `LiveOps`, `Localization`, `Monetization`, `Onboarding`, `Platform`, `Pooling`, `Production`, `Profile`, `Progression`, `Project`, `Rewards`, `Save`, `Score`, `Services`, `Settings`, `Shop`, `UI` |
| `Assets/GDK/GameKit/Documentation` | `AssetInventory3`, `Modules` |
| `Assets/Plugins` | `Sirenix` |

## فایل‌های اصلی توسعه و خروجی‌ها

| مسیر | محتوا |
|---|---|
| `Assets/GDK/GameKit/Editor/` | اسکنر، Gateway، عملیات Batch و ذخیرهٔ بازبینی دارایی‌ها |
| `Assets/GDK/GameKit/Runtime/Content/AssetIntelligence.cs` | نوع و مدل دادهٔ کاتالوگ |
| `Assets/GDK/GameKit/Runtime/Core/PickupDemo.cs` | رفتار نمونهٔ جمع‌آوری |
| `Assets/GDK/GameKit/AI/` | نمونه‌گزارش‌های آفلاین داخل آرشیو پایه |
| `Assets/GameKit/AI/` | خروجی تولیدی پروژهٔ میزبان. کاتالوگ، گزارش اسکن، بازبینی‌ها، پاسخ Gateway، پیش‌نمایش‌ها و صحنه‌های تولیدشده |
| `Tools/` | لانچر و آزمون Batch بیرون از Assets. درخواست‌های JSON و نمونه‌های بازبینی |
| `ProjectSettings/` و `Packages/` | متعلق به پروژهٔ Unity میزبان. آرشیو پایه فقط شاخهٔ Assets را حمل می‌کند |
