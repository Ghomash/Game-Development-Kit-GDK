# Camera Filter Pack — مستندات

## نقش

این پوشه مجموعه‌ای از Componentهای `MonoBehaviour` و Shaderهای Post-Processing برای تغییر خروجی Camera است. در نسخه‌ی ارسالی 197 فایل C# و 196 Shader وجود دارد و نام Componentها با الگوی `CameraFilterPack_<Category>_<Effect>` است.

## دسته‌های قابل تشخیص

- `AAA`: SuperComputer، SuperHexagon، WaterDrop و افکت‌های ویژه.
- `Alien_Vision` و Vision: دید حرارتی/بیگانه و نمایش‌های غیرواقعی.
- `Antialiasing`: مانند FXAA.
- `Atmosphere`: Snow و افکت محیط.
- `Blend2Camera`: Blend، BlueScreen، Color، Multiply، Overlay، Screen و حالت‌های Photoshop.
- `Blur`: Bloom، Gaussian، Radial، Focus، Noise و Blurهای مختلف.
- `Color/Colors`: Brightness، Contrast، RGB، HSV، Sepia، Threshold و Posterize.
- `Distortion`: FishEye، Lens، ShockWave، Heat، Noise، Dream و BlackHole.
- `Drawing`, `Edge`, `Glitch`, `Light`, `Retro`, `TV` و دسته‌های هم‌نام موجود در پوشه‌ی Scripts.

## روش استفاده

1. Component افکت را به Camera اضافه کنید.
2. Shader/Material و پارامترهای public Component را در Inspector تنظیم کنید.
3. برای فعال/غیرفعال کردن افکت از `enabled` یا مرجع Component استفاده کنید.
4. چند Filter را با توجه به هزینه‌ی GPU زنجیره کنید.

## نکات عملکرد

هر Filter معمولاً یک Blit/Pass تصویری اضافه می‌کند. تعداد زیاد Filter، رزولوشن بالا و افکت‌های Distortion/Blur روی موبایل هزینه‌بر هستند. افکت‌های دائمی را در همه‌ی Sceneها فعال نکنید و در صورت نیاز با Volume/Quality Level کنترل کنید.

## محدودیت ادغام

این بسته یک API دامنه‌ای برای GameKit ندارد و باید به‌عنوان Presentation Layer استفاده شود. زمان‌بندی، State، Pool و Analytics باید بیرون از Filter Componentها مدیریت شود.
