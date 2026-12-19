# جریان تولید گرافیک، Shader، UI، افکت و صوت با AI

## مرحله‌ی تحلیل

AI ابتدا درخواست بازی را به پنج خروجی تبدیل می‌کند.

1. سبک بصری
2. ساختار UI
3. زبان Feedback
4. نیازهای Audio
5. نیازهای Shader و VFX

## مرحله‌ی انتخاب Asset

```mermaid
flowchart TD
    A["Feature Request"] --> B["Style Profile"]
    B --> C["UI Template"]
    B --> D["VFX و Shader"]
    B --> E["Audio و Feedback"]
    C --> F["Integrated Prefab"]
    D --> F
    E --> F
```

## پروفایل سبک بصری

```text
Visual Style:
Color Palette:
Shape Language:
Outline:
Glow:
Shadow:
Particle Density:
Camera Treatment:
Typography:
UI Density:
```

## انتخاب Shader

AI باید بررسی کند که Sprite یا UI به کدام قابلیت نیاز دارد.

| نیاز | قابلیت مناسب |
|---|---|
| Outline | AllIn1 Unified Outline یا Material Outline |
| Glow | AllIn1 Glow یا Epic Toon Glow |
| Dissolve | AllIn1 Dissolve |
| Distortion | AllIn1 Distortion یا Camera Filter |
| Rarity Color | Material Variant یا Gradient |
| Hit Flash | Shader Color و Feel Flash |
| RTL Text | RTLTMPro و Font Fallback |

## انتخاب VFX

- رویداد مبارزه از `Epic Toon FX/Prefabs/Combat` استفاده کند.
- رویداد محیطی از `Environment` استفاده کند.
- رویداد تعامل از `Interactive` استفاده کند.
- بازی دوبعدی از `Prefabs 2D` شروع کند.
- افکت پرتکرار به Object Pool متصل شود.

## انتخاب صوت

Audio باید بر اساس نقش انتخاب شود.

| نقش | نمونه شناسه |
|---|---|
| UI | `ui_button_click`, `ui_error` |
| Economy | `currency_collect`, `purchase_success` |
| Combat | `hit_light`, `enemy_defeat`, `explosion` |
| Progression | `level_up`, `achievement_unlock` |
| Session | `level_start`, `level_complete`, `level_failed` |
| Feedback | `reward_collect`, `chest_open`, `wheel_spin` |

## خروجی یکپارچه

AI نباید فقط چند Asset معرفی کند. خروجی باید یک اتصال کامل بسازد.

```text
Event → GameKit Service → Feedback ID → Feel Sequence → DOTween → Audio Cue → VFX Prefab → Analytics Event
```

## کنترل کیفیت بصری

- همه‌ی Fontها باید RTL و Fallback مناسب داشته باشند.
- UI باید Safe Area را رعایت کند.
- Materialهای مشترک بدون Duplicate کنترل‌نشده تغییر نکنند.
- افکت‌های پرتکرار Pool شوند.
- تعداد Particle و Filter برای Mobile بررسی شود.
- Audio Clipهای تکرارشونده با Pitch Variation کنترل شوند.
- هر Template باید در رزولوشن‌های مختلف آزمایش شود.
