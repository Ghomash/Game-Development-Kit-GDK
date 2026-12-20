# Camera Filter Pack — راهنمای اجرایی AI در GDK

> مبنا: commit `8ffcdbd1`؛ Unity 6000.6.4f1، Android. این راهنما از کد محلی نوشته شده؛ سازگاری و عملکرد GPU هنوز در Unity تأیید نشده است.

## ۱. انتخاب پکیج

Camera Filter Pack برای تغییر **کل تصویر یک Camera** است، نه یک Sprite یا UI تکی. کاربرد: حالت دید ویژه، VHS، Blur مکث، رنگ‌پردازی، شوک تصویری، Pixelation و تغییر فضای بازی. برای Hit Flash یک کاراکتر از AllIn1 Sprite Shader؛ برای حرکت دوربین از Feel/DOTween؛ برای Post Processing واقعی URP ابتدا ابزار بومی همان Pipeline را بررسی کن.

## ۲. شرط حیاتی سازگاری

ریشه: `Assets/GDK/Plugins/Camera Filter Pack/`. 197 فایل C# در Scripts از `OnRenderImage(RenderTexture source, RenderTexture destination)` استفاده می‌کنند. این Callback الگوی Built-in Render Pipeline است و در URP/HDRP به صورت مستقیم اجرا نمی‌شود. AddComponent موفق یا نبودن خطای Compile به معنی نمایش Filter نیست.

در GDK، AGENTS.md هدف URP را اعلام کرده ولی Manifest فعلی URP ندارد و GraphicsSettings به Pipeline Asset قدیمی LightweightRenderPipelineAsset6.6 ارجاع می‌دهد. ابتدا وضعیت واقعی را با `GraphicsSettings.currentRenderPipeline`، Package Manager و Game View مشخص کن:

| Pipeline | تصمیم |
|---|---|
| Built-in (Pipeline asset فعال null) | نمونه Component روی Camera واقعی تست شود |
| URP / HDRP / SRP سفارشی | Componentهای موجود مستقیماً راه حل نیستند؛ از Volume یا Renderer Feature سازگار استفاده کن |
| نامشخص/Asset مفقود | توقف این انتخاب؛ Pipeline را بی‌اجازه عوض نکن |

برای پورت یک Filter به URP، Shader compatibility، URP version، RenderGraph/Blit، Camera stacking و Render target باید جداگانه طراحی و تست شوند؛ این پکیج در GDK یک Renderer Feature تأییدشده برای همه فیلترها ندارد.

## ۳. ساختار و انتخاب افکت

- `Scripts/CameraFilterPack_*.cs`: کلاس‌های MonoBehaviour، اغلب فیلد Shader، پارامتر Inspector و ساخت Material موقت.
- `Resources/`: Shader و Textureهای موردنیاز Filterها. ارجاع واقعی از Shader.Find/Resources.Load در هر Component را دنبال کن.
- `Doc/`: اسناد Vendor در صورت دسترس بودن فایل‌ها.

| خانواده در نام فایل | کاربرد |
|---|---|
| AAA، FX، Special، EXTRA | جلوه‌های خاص و سبک‌های ترکیبی |
| Blur (13)، Antialiasing | محوشدگی، Focus، Bloom، FXAA |
| Color (9)، Colors (9)، Gradients (10) | Contrast، درجات رنگ و سبک رنگ |
| Distortion (15)، Oculus (5) | ShockWave، تغییر شکل، Lens |
| Drawing (15)، Edge (6)، Pixel/Pixelisation | نقاشی، خطوط، سبک پیکسلی |
| TV (29)، VHS، Film، OldFilm | تصویر CRT/VHS و فیلم قدیمی |
| Alien، EyesVision، Vision، NightVision | تغییر رژیم دید |
| Atmosphere، Light | افکت محیط روشنایی/برف |
| Blend2Camera (30) | ترکیب تصویر دو منبع؛ وابستگی Camera/Texture جدا را بررسی کن |

نمونه‌های دقیق از فایل‌های موجود، مقادیر شروع فقط برای تست:

| Component | پارامتر | Shader name |
|---|---|---|
| `CameraFilterPack_Blur_GaussianBlur` | Size (1–16، پیش‌فرض 10) | `CameraFilterPack/Blur_GaussianBlur` |
| `CameraFilterPack_Color_Contrast` | Contrast (0–10، پیش‌فرض 4.5) | `CameraFilterPack/Color_Contrast` |
| `CameraFilterPack_Distortion_ShockWave` | PosX, PosY, Speed | `CameraFilterPack/Distortion_ShockWave` |
| `CameraFilterPack_TV_VHS` | Cryptage, Parasite, Calibrage, WhiteParasite | `CameraFilterPack/TV_VHS` |

به هر Filter فیلد intensity مشترک نسبت نده؛ نام فیلدها متفاوت‌اند. فیلدهای static ChangeValue/ChangeSize در چند کلاس وجود دارند و برای حالت مستقل چند Camera مناسب نیستند. فیلدهای instance را ترجیح بده.

## ۴. نصب در Scene (Built-in، پس از Gate)

1. Camera اصلی Gameplay را مشخص کن؛ Camera UI یا Camera دوم را اشتباهی انتخاب نکن.
2. فقط یک Component را اضافه کن. SCShader را از Inspector بررسی کن؛ در کد Start معمولاً Shader.Find اجرا می‌شود.
3. مقدار neutral و ظاهر هدف را در Game View مقایسه کن. عدد پیش‌فرض لزوماً neutral نیست. Component را در حالت عادی disabled نگه دار اگر افکت موقتی است.
4. اگر UI باید واضح بماند، Canvas Overlay یا Camera جدا با ترتیب مناسب انتخاب کن؛ Filter تمام محتوای همان Camera را تحت تأثیر قرار می‌دهد.
5. فقط در صورت نیاز Filter دوم اضافه کن؛ ترتیب Componentها و هزینه چند Blit را تست کن.

## ۵. نمونه: Blur هنگام Pause

نمونه از نوع واقعی GaussianBlur استفاده می‌کند. در اسکریپت Feature خارج از اسمبلی Ghomash.GameKit قرار بگیرد (Camera Filter Pack asmdef مستقل ندارد؛ اسمبلی نام‌دار نمی‌تواند به Assembly-CSharp ارجاع معکوس بدهد). مرجع را Inspector تعیین کند؛ دکمه Pause صرفاً از منطق واقعی Pause نتیجه را به این Adapter می‌دهد.

```csharp
using UnityEngine;
using UnityEngine.Rendering;

public sealed class PauseBlurView : MonoBehaviour
{
    [SerializeField] CameraFilterPack_Blur_GaussianBlur blur;
    public void SetPaused(bool paused)
    {
        if (blur == null) return;
        bool builtIn = GraphicsSettings.currentRenderPipeline == null;
        if (!builtIn) { blur.enabled = false; return; }
        blur.Size = 4f;
        blur.enabled = paused;
    }
    void OnDisable()
    {
        if (blur != null) blur.enabled = false;
    }
}
```

برای ShockWave نقطه برخورد world را با Camera.WorldToViewportPoint به viewport تبدیل کن؛ PosX/PosY را پس از بررسی جهت UV و دیدن Game View تنظیم کن، Speed را از Inspector تنظیم کن؛ فعال/غیرفعال شدن مجدد را تست کن چون کلاس حالت زمان داخلی دارد. در Sceneهای چند دوربینه Camera.main را بدون کنترل مالکیت به کار نبر.

## ۶. ادغام و Lifecycle

Camera Filter Pack سرویس GameKit اختصاصی ندارد. Feature Adapter از رویدادهای موفق Gameplay/Scene/UI استفاده کند؛ تغییر فیلتر نباید بازی را Pause یا آسیب را ثبت کند. برای Reduced Motion و کیفیت پایین Android افکت‌های شدید یا سنگین را خاموش کن، جایگزین یک Overlay ثابت یا رنگ ساده داشته باش. اگر چند سیستم یک Camera را کنترل می‌کنند، مالک و اولویت واحد تعریف کن. برای Stop و Scene unload وضعیت Componentها را بازگردان. OnDisable بسیاری از کلاس‌ها Material داخلی را پاک می‌کنند؛ به همین دلیل از ساخت دستی Material موازی خودداری کن.

## ۷. تست و عیب‌یابی

- [ ] تغییر محسوس Game View با فعال/غیرفعال کردن Component؛ در SRP نبودن اثر را به عنوان incompatibility گزارش کن.
- [ ] SCShader مفقود نیست و isSupported است؛ در Build نیز Shader.Find نتیجه معتبر دارد.
- [ ] Pause/Resume، تغییر Scene، rotation صفحه، Camera دوم، Canvas و چند بار تکرار.
- [ ] هر Filter به تنهایی و در زنجیره؛ GPU frame time و RenderTexture allocation قبل/بعد، روی دستگاه Android.
- [ ] در صورت صفحه سیاه یا رنگ صورتی ابتدا Shader، Pipeline، منابع Texture و Pass را بررسی کن.
- [ ] ارزش بصری نسبت به هزینه: برای موبایل تعداد Filter تمام‌صفحه کم، افکت کوتاه و پیش‌فرض خاموش؛ هیچ عدد FPS بدون اندازه‌گیری گزارش نشود.

منابع محلی: Scripts/CameraFilterPack_Blur_GaussianBlur.cs، CameraFilterPack_Color_Contrast.cs، CameraFilterPack_Distortion_ShockWave.cs، CameraFilterPack_TV_VHS.cs؛ Packages/manifest.json و ProjectSettings/GraphicsSettings.asset. نسخه دقیق Vendor نامشخص؛ نمونه اجرا نشده.

## پیوست A — نمایه همه کلاس‌های Filter موجود

این نمایه از نام فایل‌ها استخراج شده، نه از آزمون runtime. برای بازیابی نام، پیشوند `CameraFilterPack_` + Category + `_` + پسوند را بساز؛ اگر بدون پسوند باشد فقط Category را به پیشوند اضافه کن. فایل و کلاس را قبل از استفاده تطبیق بده.

| Category | پسوندهای موجود |
|---|---|
| AAA | `SuperComputer`, `SuperHexagon`, `WaterDrop` |
| Alien | `Vision` |
| Antialiasing | `FXAA` |
| Atmosphere | `Snow_8bits` |
| Blend2Camera | `Blend`, `BlueScreen`, `Color`, `ColorBurn`, `ColorDodge`, `Darken`, `DarkerColor`, `Difference`, `Divide`, `Exclusion`, `GreenScreen`, `HardLight`, `HardMix`, `Hue`, `Lighten`, `LighterColor`, `LinearBurn`, `LinearDodge`, `LinearLight`, `Luminosity`, `Multiply`, `Overlay`, `PhotoshopFilters`, `PinLight`, `Saturation`, `Screen`, `SoftLight`, `SplitScreen`, `Subtract`, `VividLight` |
| Blur | `Bloom`, `BlurHole`, `Blurry`, `DitherOffset`, `Dithering2x2`, `Focus`, `GaussianBlur`, `Movie`, `Noise`, `Radial`, `Radial_Fast`, `Regular`, `Steam` |
| Color | `BrightContrastSaturation`, `Chromatic_Aberration`, `Contrast`, `GrayScale`, `Invert`, `Noise`, `RGB`, `Sepia`, `Switching` |
| Colors | `Adjust_ColorRGB`, `Adjust_FullColors`, `Adjust_PreFilters`, `Brightness`, `DarkColor`, `HSV`, `HUE_Rotate`, `NewPosterize`, `Threshold` |
| Distortion | `BigFace`, `BlackHole`, `Dissipation`, `Dream`, `Dream2`, `FishEye`, `Flag`, `Flush`, `Half_Sphere`, `Heat`, `Lens`, `Noise`, `ShockWave`, `Water_Drop`, `Wave_Horizontal` |
| Drawing | `CellShading`, `CellShading2`, `Comics`, `Crosshatch`, `EnhancedComics`, `Halftone`, `Laplacian`, `Manga`, `Manga2`, `Manga3`, `Manga4`, `Manga5`, `Manga_Color`, `NewCellShading`, `Toon` |
| EXTRA | `SHOWFPS` |
| Edge | `BlackLine`, `Edge_filter`, `Golden`, `Neon`, `Sigmoid`, `Sobel` |
| EyesVision | `1`, `2` |
| FX | `8bits`, `8bits_gb`, `Ascii`, `Dot_Circle`, `Drunk`, `Drunk2`, `EarthQuake`, `Funk`, `Glitch1`, `Glitch2`, `Glitch3`, `Grid`, `Hexagon`, `Hexagon_Black`, `Hypno`, `InverChromiLum`, `Mirror`, `Plasma`, `Psycho`, `Screens`, `Spot`, `ZebraColor`, `superDot` |
| Film | `ColorPerfection`, `Grain` |
| Gradients | `Ansi`, `Desert`, `ElectricGradient`, `FireGradient`, `Hue`, `NeonGradient`, `Rainbow`, `Stripe`, `Tech`, `Therma` |
| Light | `Rainbow`, `Rainbow2`, `Water`, `Water2` |
| NightVision | `4` |
| NightVisionFX | (بدون پسوند) |
| Oculus | `NightVision1`, `NightVision2`, `NightVision3`, `NightVision5`, `ThermaVision` |
| OldFilm | `Cutting1`, `Cutting2` |
| Pixel | `Pixelisation` |
| Pixelisation | `Dot`, `OilPaint`, `OilPaintHQ` |
| Sharpen | `Sharpen` |
| Special | `Bubble` |
| TV | `50`, `80`, `ARCADE`, `ARCADE_2`, `Artefact`, `BrokenGlass`, `Chromatical`, `Chromatical2`, `CompressionFX`, `Distorted`, `LED`, `Noise`, `Old`, `Old_Movie`, `Old_Movie_2`, `PlanetMars`, `Posterize`, `Rgb`, `Tiles`, `VHS`, `VHS_Rewind`, `Vcr`, `Video3D`, `Videoflip`, `Vintage`, `WideScreenCircle`, `WideScreenHV`, `WideScreenHorizontal`, `WideScreenVertical` |
| VHS | `Tracking` |
| Vision | `Blood`, `Crystal`, `Plasma`, `Psycho`, `Tunnel`, `Warp`, `Warp2` |
