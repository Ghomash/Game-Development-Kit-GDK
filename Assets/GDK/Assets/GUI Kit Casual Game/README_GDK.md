# GUI Kit Casual Game — مستندات Asset

## نقش

این پوشه یک کیت بصری برای رابط بازی کژوال است. محتوا شامل Prefabهای Button، Slider، HUD، Lobby، Shop، Mission، Character، Stage، Reward، Particle و Font/Texture است. این بخش یک سیستم اقتصاد یا Navigation مستقل نیست و باید به سرویس‌های UI و داده‌ی بازی متصل شود.

## ساختار

- `Prefabs/UI_Buttons`: دکمه‌های رنگی، Hexagon، Lobby، Close، Setting، Language، تبلیغ و Stage navigation.
- `Prefabs/UI_CommonUI`: Home، Info، Back، Toggle، Label، Ribbon، Rank، Loading، User/Profile و Stats ارز/انرژی.
- `Prefabs/UI_Play`: Health/Mana/Shield bar، Stage Info، Enemy/Player Info، Skills، Minimap، Score، Pause، Auto و Reward.
- `Prefabs/UI_Other`: Slotهای Character، Rune، Item، Mission Reward، Badge، Pass، Lock و Stage state.
- `Prefabs/UI_Slider`: Loading، EXP، Mana/Token و Progress bar.
- `Prefabs/Fx_Paticle`: Star، LevelUp، Tutorial و Particleهای رنگی.
- `Scenes`: `DemoScene.unity` و نمونه‌های Lobby/Shop/Pass/Reward Popup.
- `Scripts`: `Panel` و `PanelControl` برای فعال/غیرفعال کردن Panelها.
- `ResourcesData`: Font، Particle Texture/Material و Preview.

## Scriptهای داخلی

- `Panel`: یک Panel UI با رفتار باز/بسته شدن و مرجع‌های Inspector.
- `PanelControl`: کنترل چند Panel و نمایش پنل انتخابی.
- `UIParticleSystem`: سیستم Particle روی UI در Extension مربوط.

## روش استفاده

1. Prefab مناسب از دسته‌ی UI را به Canvas پروژه اضافه کنید.
2. Text، Image، Button، Slider و Eventهای آن را به منطق بازی وصل کنید.
3. اگر مقدار مربوط به ارز، XP، Health یا Reward است، از Viewهای GameKit به‌عنوان Adapter استفاده کنید تا UI با Event سرویس به‌روزرسانی شود.
4. برای RTL، TextMeshPro را با `RTLTextMeshPro` جایگزین و Font Asset مناسب را تنظیم کنید.
5. Prefab را در پروژه‌ی بازی Variant کنید و فایل Asset اصلی این بسته را مستقیم تغییر ندهید.

## نکات ادغام

نام Prefabها قرارداد بصری است و الزاماً به کلاس C# هم‌نام متصل نیست. مقدار واقعی، خرید، بازشدن Stage، Mission و Navigation باید در Gameplay یا GameKit پیاده شود. `DemoScene` برای مشاهده‌ی ترکیب بصری است و به‌تنهایی یک جریان کامل بازی نیست.
