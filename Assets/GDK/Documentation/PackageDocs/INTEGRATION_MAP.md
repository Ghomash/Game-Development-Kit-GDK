# نقشه‌ی ادغام وابستگی‌ها

| نیاز محصول | پکیج پیشنهادی | مسیر اتصال |
|---|---|---|
| اقتصاد، Save، Mission و Level | `GameKit` | Serviceهای `Ghomash.GameKit` |
| Tween و Fade | `DOTween` + `GameKit` | `GameSceneManager`, `AudioManager`, Feedback |
| متن فارسی/عربی | `RTLTMPro` + `GameKit` | `LocalizationManager`, `LocalizedText`, `UITheme` |
| بازخورد حس بازی | `Feel v5` + `GameKit` | `FeedbackCue`, `FeedbackRelay`, `MMF_Player` |
| افکت ذرات | `Epic Toon FX` | `FeedbackCue.effectPrefab` یا Pool |
| Shader Sprite/UI | `AllIn1SpriteShader` | Material/Inspector، بدون وابستگی Gameplay |
| فیلتر Camera | `Camera Filter Pack` | Component روی Camera، کنترل از Presentation |
| تبلیغات Android | `Adivery ADS` | Adapter برای `IAdsService` یا `RewardedAdOffer` |
| UI آماده | `GUI Kit Casual Game` | Prefab Variant و Viewهای GameKit |
| مدیریت وظایف توسعه | `TaskManager` | فقط Unity Editor و Export/Import JSON |
| ابزارهای عمومی | `Utility` | Pool، Path، Timer، SafeArea، Validation |

## الگوی لایه‌ای

```text
Gameplay اختصاصی
        ↓
GameKit Service/API
        ↓
Presentation Adapter: Feel / Epic Toon FX / GUI Kit / Camera Filters
        ↓
Unity و SDK پلتفرم: DOTween / RTLTMPro / Adivery
```

کد Gameplay نباید به مسیر داخلی Asset، Shader، DLL یا Java callback وابسته شود. برای هر وابستگی یک Adapter کوچک و قابل‌تعویض در پروژه‌ی بازی قرار دهید.
