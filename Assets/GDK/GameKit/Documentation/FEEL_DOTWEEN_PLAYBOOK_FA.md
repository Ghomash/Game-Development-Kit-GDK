# راهنمای استفاده‌ی هوش مصنوعی از Feel و DOTween

## نقش Feel

`Feel v5` برای تعریف زنجیره‌ی Feedback استفاده می‌شود. هر رویداد مهم بازی باید بتواند یک بازخورد بصری، صوتی، حرکتی یا لمسی داشته باشد.

نمونه Eventها.

- کلیک Button
- خرید موفق
- خرید ناموفق
- گرفتن سکه
- ضربه به دشمن
- مرگ دشمن
- برد مرحله
- شکست مرحله
- باز شدن Chest
- چرخش Wheel
- ارتقای Level
- باز شدن قابلیت جدید

## نقش DOTween

`DOTween` برای حرکت و تغییر تدریجی استفاده می‌شود.

| نیاز | Tween پیشنهادی |
|---|---|
| باز شدن Popup | `DOScale` و `DOFade` |
| کلیک Button | `DOPunchScale` |
| ضربه | `DOShakePosition` یا `DOShakeRotation` |
| تغییر صفحه | `DOAnchorPos` و `DOFade` |
| نمایش Reward | `Sequence` با Delay و Callback |
| تغییر مقدار ارز | `DOTween.To` |
| تغییر Music | `DOTween.To` روی Volume |
| ورود HUD | `DOAnchorPos` و Ease مناسب |

## قرارداد Feedback Cue

هر Feedback باید یک شناسه‌ی پایدار داشته باشد.

```text
ui_button_click
ui_button_error
currency_collect
reward_collect
enemy_hit
enemy_defeat
level_complete
level_failed
shop_purchase
chest_open
wheel_spin
```

## الگوی ترکیب

```mermaid
flowchart LR
    A["Gameplay Event"] --> B["Feedback Cue"]
    B --> C["Feel Sequence"]
    B --> D["DOTween Animation"]
    B --> E["Audio و VFX"]
    B --> F["Haptic"]
```

## قواعد تولید AI

- برای هر Event ابتدا Feedback Cue موجود را جست‌وجو کن.
- اگر Cue مناسب وجود ندارد، Asset و شناسه‌ی جدید پیشنهاد بده.
- Tweenها باید مالک مشخص داشته باشند و هنگام Destroy شدن Kill شوند.
- Feedbackهای پرتکرار مانند Hit و Coin باید قابلیت Pool داشته باشند.
- شدت Shake، Haptic و صدا باید قابل تنظیم باشد.
- Feedback نباید منطق Reward یا اقتصاد را خودش اجرا کند.
- اجرای چندباره‌ی Feedback نباید چند پاداش ایجاد کند.
- برای Pause و Time Scale، حالت Update مناسب تعیین شود.

## قالب خروجی Feedback

```text
Feedback ID:
Trigger Event:
Feel Components:
DOTween Sequence:
Audio Cue:
VFX Prefab:
Camera Shake:
Haptic:
Target Animation:
Duration:
Pool Required:
Pause Behavior:
Test Steps:
```
