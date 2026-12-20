# AllIn1 Sprite Shader — راهنمای اجرایی AI در GDK

> مبنای بررسی: commit `8ffcdbd1`؛ Unity 6000.6.4f1، هدف Android. مسیرها نسبت به ریشه پروژه‌اند مگر خلاف آن ذکر شود. API و فایل‌ها از مخزن بررسی شده‌اند؛ سازگاری رندر و عملکرد روی دستگاه نیازمند تست Unity است.

## ۱. انتخاب پکیج (Capability routing)

برای تغییر ظاهر **یک Sprite، Image یا Renderer** بدون ساخت Shader اختصاصی: انتخاب آیتم، Outline، Hit Flash، Dissolve، درخشش، Ghost، تغییر رنگ و اعوجاج UV. برای انیمیشن مکان/مقیاس DOTween، برای چند بازخورد هماهنگ Feel، برای ذرات Epic Toon FX و برای فیلتر کل دوربین Camera Filter Pack (با محدودیت Pipeline) را بررسی کن. این پکیج منطق برخورد، آسیب یا حذف آیتم را پیاده نمی‌کند.

## ۲. مکان و وضعیت نصب

ریشه: `Assets/GDK/Plugins/AllIn1SpriteShader/`؛ اسمبلی `AllIn1SpriteShaderAssembly`. فایل‌های مهم نسبت به این ریشه:

| مسیر | کاربرد |
|---|---|
| `Scripts/AllIn1Shader.cs` | آماده‌سازی Material و عملیات ساخت/کپی، ذخیره، پاک‌کردن Keyword و اعمال به Hierarchy |
| `Scripts/Editor/AllIn1ShaderScriptEditor.cs` | ابزار Inspector کامپوننت |
| `Scripts/Editor/AllIn1SpriteShaderMaterialInspector.cs` | فعال‌سازی گروه‌های Effect و تنظیم Material |
| `Scripts/Editor/RenderPipelineChecker.cs` و `AllIn1ShaderImporter.cs` | تشخیص و Import نسخه رندر |
| `Scripts/All1CreateUnifiedOutline.cs` | Outline مشترک در Hierarchy |
| `Scripts/SetAtlasUvs.cs` | UV مربوط به Sprite Atlas |
| `Scripts/SetGlobalTime.cs`، `RandomSeed.cs` | ورودی زمان عمومی و Seed |
| `Shaders/` | Shaderهای معمولی، ScaledTime، UiMask، SRPBatch، Lit و LitTransparent |
| `Shaders/LitShaders/` | منابع BetterShader برای چند نسل URP/HDRP/Standard؛ فایل txt خود Shader قابل انتخاب نیست |
| `Materials/EmptyMaterial.mat`، `Materials/UIStencil.mat`، `Materials/ScaledTIme.mat` | Materialهای پایه برای بررسی و Duplicate |

**Compatibility gate:** AGENTS.md پروژه را URP معرفی می‌کند، اما `Packages/manifest.json` در این commit وابستگی URP صریح ندارد و GraphicsSettings به `Assets/LightweightRenderPipelineAsset6.6/LightweightRenderPipelineAsset.asset` ارجاع دارد. قبل از انتخاب Lit/SRPBatch، Pipeline واقعی، Shader.isSupported و Inspector را بررسی کن. وجود فایل URP2023 به معنی پشتیبانی قطعی Unity 6 نیست. از تغییر Pipeline یا Import انبوه بدون نیاز خودداری کن.

## ۳. نقشه قابلیت‌ها و API Shader

نام Shader پایه: `AllIn1SpriteShader/AllIn1SpriteShader`. جدول از Properties و pragmaهای همین Shader استخراج شده، برای دیگر Variantها نام‌ها را دوباره بررسی کن.

| نیاز بازی | Keyword | Propertyهای کلیدی |
|---|---|---|
| انتخاب/Highlight | `OUTBASE_ON` | `_OutlineColor`, `_OutlineWidth` (0–0.2), `_OutlineAlpha`, `_OutlinePixelWidth` |
| آسیب/Flash | `HITEFFECT_ON` | `_HitEffectColor`, `_HitEffectBlend` (0–1), `_HitEffectGlow` |
| ظاهر/ناپدید شدن | `FADE_ON` | `_FadeTex`, `_FadeAmount` (-0.1–1), `_FadeBurnColor`, `_FadeBurnWidth` |
| درخشش | `GLOW_ON` | `_GlowColor`, `_Glow`, `_GlowGlobal` |
| تنوع رنگ | `HSV_ON` / `COLORSWAP_ON` | `_HsvShift`, `_HsvSaturation`, `_HsvBright` / `_ColorSwapTex`, `_ColorSwapRed`, `_ColorSwapGreen`, `_ColorSwapBlue` |
| آیتم غیرفعال | `GREYSCALE_ON` | `_GreyscaleLuminosity`, `_GreyscaleTintColor` |
| ظاهر پیکسلی | `PIXELATE_ON` | `_PixelateSize` (4–512) |
| حرکت محیط | `WIND_ON`, `WAVEUV_ON` | `_GrassSpeed`, `_GrassWind`, `_WaveSpeed`, `_WaveStrength` |
| استایل خاص | `HOLOGRAM_ON`, `GLITCH_ON`, `SHADOW_ON` | `_HologramStripesAmount`, `_GlitchAmount`, `_ShadowAlpha` |

گروه‌های دیگر شامل Gradient، Color Ramp، Posterize، Inner/Alpha Outline، Blur، Motion Blur، Shine، Overlay، Clipping/Radial Clipping، Distortion، Warp، Twist و اسکرول UV هستند. برای نام دقیق Property/Keyword جست‌وجو در Shader و Inspector الزامی است؛ نام نمایش Inspector را به‌عنوان نام API حدس نزن. Glow بدون Bloom معتبر ممکن است فقط روشن‌تر دیده شود.

## ۴. راه‌اندازی Editor

1. SpriteRenderer یا Image هدف و Material فعلی را بازرسی کن؛ در UI دارای Mask ابتدا UiMask و سازگاری Stencil را تست کن.
2. Material پایه را Duplicate و در پوشه Feature پروژه مقصد ذخیره کن؛ Shader مناسب را انتخاب کن. به جای تغییر فایل مشترک Vendor، Prefab Variant بساز.
3. از Inspector فقط گروه اثر لازم را فعال کن و Propertyها را تنظیم کن. در Material نسخه اختصاصی Keyword را پیش از Build فعال کن تا Variant قابل تشخیص باشد.
4. Sprite Atlas، Padding و UV را کنترل کن؛ Outline ممکن است در Mesh Type Tight یا Atlas بدون حاشیه قطع یا آلوده به Sprite همسایه شود. SetAtlasUvs را فقط پس از بررسی نیاز استفاده کن.
5. نمای پیش‌فرض Material را ثبت کن؛ در حالت غیرفعال یا Pool بازگردان.

## ۵. نمونه اجرایی: Hit Flash مستقل برای هر Sprite

کامپوننت زیر روی SpriteRenderer قرار می‌گیرد؛ Material از قبل با HITEFFECT_ON تنظیم شده است. MaterialPropertyBlock فقط مقدار را تغییر می‌دهد، نه Keyword. این مثال برای اسمبلی‌ای که DOTween.dll را می‌بیند مناسب است.

```csharp
using UnityEngine;
using DG.Tweening;

[RequireComponent(typeof(SpriteRenderer))]
public sealed class SpriteHitFlash : MonoBehaviour
{
    static readonly int Blend = Shader.PropertyToID("_HitEffectBlend");
    SpriteRenderer sprite;
    MaterialPropertyBlock block;
    Tween animation;
    float amount;
    void Awake()
    {
        sprite = GetComponent<SpriteRenderer>();
        block = new MaterialPropertyBlock();
    }
    void SetBlend(float value)
    {
        amount = value;
        sprite.GetPropertyBlock(block);
        block.SetFloat(Blend, value);
        sprite.SetPropertyBlock(block);
    }
    public void Flash()
    {
        if (!isActiveAndEnabled || sprite.sharedMaterial == null ||
            !sprite.sharedMaterial.HasProperty(Blend) ||
            !sprite.sharedMaterial.IsKeywordEnabled("HITEFFECT_ON")) return;
        animation?.Kill();
        SetBlend(1f);
        animation = DOTween.To(() => amount, SetBlend, 0f, 0.15f);
    }
    void OnDisable()
    {
        animation?.Kill();
        animation = null;
        if (sprite != null && block != null) SetBlend(0f);
    }
}
```

برای Dissolve، FADE_ON و Texture مناسب را تنظیم کن، مقدار _FadeAmount را از -0.1 به 1 برسان و فقط بعد از پایان نمایش، شیء را طبق مالک Gameplay آزاد کن. در Pool هم مقدار اولیه را بازگردان. UI Image از MaterialPropertyBlock Renderer استفاده نمی‌کند؛ Material اختصاصی مدیریت‌شده به همراه Mask test لازم دارد.

## ۶. اتصال GDK

در `Assets/GDK/GameKit/Runtime/Graphics/GraphicsSystem.cs`، `ShaderMaterialProfile`، `ShaderMaterialController` وجود دارند. Profile را از Create > Ghomash > GameKit > Shader Material Profile ایجاد کن و برای AllIn1 صراحتاً این مقادیر را تنظیم کن:

- baseColorProperty = `_Color`
- dissolveProperty = `_FadeAmount` (پیش‌فرض GDK یعنی _DissolveAmount با این Shader منطبق نیست)
- hitFlashProperty = `_HitEffectBlend` (پیش‌فرض _HitFlash نامعتبر است)
- glowProperty = `_Glow`
- dissolve = -0.1، hitFlash = 0، glow متناسب با طراحی.

Material و Keyword را روی Renderer تخصیص بده؛ فیلد shader در Profile فعلاً به تنهایی Shader را اعمال نمی‌کند. متدهای `ApplyProfile()`، `SetFloat(...)`، `SetColor(...)`، `AnimateDissolve(value,duration)`، `AnimateHitFlash(value,duration)` و `ResetProfile()` موجودند. کنترلر فعلی مقدار آغازین Tween را از Profile می‌خواند، نه وضعیت لحظه‌ای و Tweenهای همزمان را خودکار حذف نمی‌کند؛ برای اجرای مکرر ابتدا ResetProfile یا مالک Tween اختصاصی داشته باش. در OnDisable/Pool صریحاً ResetProfile فراخوانی شود. از چند کنترلر موازی روی یک Renderer اجتناب کن.

## ۷. آزمون و خطایابی

- [ ] Shader بدون رنگ صورتی و Console error در Pipeline واقعی.
- [ ] Flash/Dissolve فقط یک آیتم را تغییر دهد، نه Material همه آیتم‌ها.
- [ ] Outline با Atlas، UI Mask و Sorting درست دیده شود.
- [ ] کلیک/ضربه سریع و Disable/Enable باعث انباشته شدن Tween نشود.
- [ ] در Android Build، Keywordها حذف نشده باشند؛ با Frame Debugger و Profiler تعداد Draw Call، Overdraw و GPU time را بسنج.
- [ ] Reduced Motion: Flash سریع/چشمک شدید و اعوجاج را محدود یا حذف کن.

منابع محلی: فایل‌های Shader/Inspector بالا، Scripts/AllIn1Shader.cs (متدهای MakeCopy، TryCreateNew، ClearAllKeywords، SaveMaterial، ToggleSetAtlasUvs، ApplyMaterialToHierarchy، RenderToImage، CreateAndAssignNormalMap)، GraphicsSystem.cs. نسخه دقیق تجاری در این راهنما تأیید نشده است. نمونه C# بررسی ایستا شده، در Unity اجرا نشده.

## ۸. راهنمای بصری برای انتخاب Effect (Visual Art Direction)

این کتابخانه تصویر یا مدل جدید تولید نمی‌کند؛ جلوه را روی **طرح، سیلوئت، بافت و Alpha موجود** می‌سازد. نتیجه وابسته به Sprite ورودی، اندازه روی صفحه، رنگ پس‌زمینه، فضای رنگ، Pipeline و Bloom است. راهنمای ذیل بر مبنای کد Shader نصب‌شده و توضیح سازنده است؛ توضیح حرکت و ظاهر، پیش‌بینی عملکرد Shader است نه نتیجه رندر ثبت‌شده. برای AI، نام انگلیسی داخل جدول عبارت جست‌وجو در Inspector/Shader است.

### رنگ، نور و بازنمایی وضعیت

| Keyword | خروجی قابل انتظار / زبان بصری | کنترل و انتخاب |
|---|---|---|
| GLOW_ON | روشنایی افزوده به رنگ، انرژی یا آیتم جادویی؛ با Bloom هاله | _GlowColor، _Glow، _GlowGlobal؛ GLOWTEX_ON برای محدودکردن به نواحی منتخب؛ روی رنگ‌های نزدیک سفید مواظب اشباع |
| HSV_ON | تغییر چرخه رنگ بدون تعویض تصویر؛ خانوادهٔ رنگی دشمن یا رونی | _HsvShift (درجه)، _HsvSaturation، _HsvBright؛ Hue روی خاکستری اثر کمی دارد |
| COLORSWAP_ON | تغییر چند بخش مستقل با ماسک کانال RGB | _ColorSwapTex، _ColorSwapRed/Green/Blue؛ ماسک اختصاصی هم‌تراز تصویر لازم |
| CHANGECOLOR_ON / CHANGECOLOR2_ON / CHANGECOLOR3_ON | جایگزینی یک تا سه رنگ هدف؛ ساخت تیم/پوسته با رنگ مشخص | _ColorChangeTarget، _ColorChangeNewCol، _ColorChangeTolerance و نسخه‌های 2/3؛ تلورانس پایین برای جلوگیری از نشت رنگ |
| GRADIENT_ON / GRADIENT2COL_ON / RADIALGRADIENT_ON | رنگ‌آمیزی تدریجی عمودی/چند گوشه یا شعاعی، مناسب سطح کارت و Magic | _GradTopLeftCol، _GradBotLeftCol، _GradTopRightCol، _GradBotRightCol، _GradBlend، _GradBoostX/Y؛ جهت روی UV وابسته به Sprite |
| COLORRAMP_ON / GRADIENTCOLORRAMP_ON | تبدیل روشنایی به پالت، Retro/Monochrome یا toon | _ColorRampTex یا _ColorRampTexGradient، _ColorRampBlend، _ColorRampLuminosity؛ Ramp گسسته برای رنگ‌های محدود |
| GREYSCALE_ON | بی‌رنگ یا تک‌رنگ، آیتم قفل‌شده یا غیرفعال | _GreyscaleBlend، _GreyscaleTintColor، _GreyscaleLuminosity؛ برای دسترس‌پذیری قفل/نوشته نیز لازم |
| NEGATIVE_ON | معکوس‌شدن رنگ، اختلال لحظه‌ای یا سبک سوررئال | _NegativeAmount؛ برای وضعیت عادی یا خوانایی متن مناسب نیست |
| POSTERIZE_ON | نوارهای رنگی محدود و تخت، Comic/Retro | _PosterizeNumColors، _PosterizeGamma؛ تعداد بسیار کم جزئیات را از بین می‌برد |
| CONTRAST_ON | تقویت/کاهش تفکیک تون، روشن/تاریک‌کردن | _Contrast، _Brightness؛ رنگ سفید و تیره را در پس‌زمینه واقعی تست کن |
| HITEFFECT_ON | رنگ فلش روی شکل، ضربهٔ واضح بدون تغییر سیلوئت | _HitEffectColor، _HitEffectBlend، _HitEffectGlow؛ مقدار عادی Blend=0 |
| SHINE_ON | عبور نوار براق از سطح طلا، جواهر، دکمهٔ Reward | _ShineLocation، _ShineWidth، _ShineRotate، _ShineMask، _ShineGlow؛ از لبه به لبه Tween، نه انیمیشن دائمی همه UI |
| OVERLAY_ON / OVERLAYMULT_ON | بافت تزئینی/لایه روی نقش، مانند نور متحرک یا بافت تیره‌تر | _OverlayTex، _OverlayColor، _OverlayBlend، _OverlayTextureScrollXSpeed/YSpeed؛ Multiply برای سایه/بافت، نه افزایش نور |

### سیلوئت، لبه، محو و حالات شفافیت

| Keyword | ظاهر/کاربرد | کنترل و ریسک |
|---|---|---|
| OUTBASE_ON / ONLYOUTLINE_ON | خط بیرونی دور سیلوئت یا فقط خط؛ انتخاب، هدف قابل تعامل، outline کارتونی | _OutlineColor/Width/Alpha/PixelWidth؛ OUTBASE8DIR_ON برای نمونه‌برداری جهت‌های بیشتر و OUTBASEPIXELPERF_ON برای لبه پیکسلی؛ Padding |
| OUTTEX_ON / OUTDIST_ON | خط دور با نقش متحرک یا لبه نامنظم آتش/انرژی | _OutlineTex، _OutlineDistortTex، _OutlineDistortAmount؛ وابسته به Outline پایه |
| INNEROUTLINE_ON / ONLYINNEROUTLINE_ON | خط داخل مرز، حس rim light بدون بزرگ‌کردن ظاهری اندازه | _InnerOutlineColor، _InnerOutlineThickness، _InnerOutlineAlpha، _InnerOutlineGlow |
| ALPHAOUTLINE_ON | تأکید مرز شفافیت، مناسب شکل‌های نیمه‌شفاف | _AlphaOutlinePower، _AlphaOutlineMinAlpha، _AlphaOutlineBlend، _AlphaOutlineColor؛ با texture دارای لبه نرم مقایسه کن |
| SHADOW_ON | سایهٔ دوبعدی جابه‌جا پشت Sprite؛ جداسازی از پس‌زمینه | _ShadowX/Y، _ShadowColor، _ShadowAlpha؛ سایه جهت‌دار واقعی نور سه‌بعدی نیست |
| FADE_ON | Dissolve با مرز متلاشی، محوِ شکل با Texture آستانه‌ای؛ لبه سوخته اختیاری | _FadeTex، _FadeAmount، _FadeBurnWidth/Transition/Color/Glow؛ از -0.1 به 1، جهت واقعی و انتهای کامل روی Sprite آزمایش شود |
| GHOST_ON | شبح/رد نیمه‌شفاف، روح، Dash afterimage | _GhostTransparency، _GhostColorBoost، _GhostBlend؛ خود Shader نمونهٔ تاریخی حرکت ایجاد نمی‌کند |
| ALPHACUTOFF_ON / ALPHAROUND_ON | سخت‌تر کردن مرز آلفا یا گردکردن مقدار آلفا/آستانه | _AlphaCutoffValue، _AlphaRoundThreshold؛ لبه نرم UI ممکن است بد شود |
| BLUR_ON / MOTIONBLUR_ON | از دست رفتن جزئیات به‌صورت نرم یا در جهت حرکت | _BlurIntensity، _BlurHD، _MotionBlurAngle، _MotionBlurDist؛ Motion Blur شبیه کشیدگی است، نه ثبت فریم قبل |
| PIXELATE_ON | نمونه‌برداری بلوکی از تصویر؛ بازی دیجیتالی/Retro | _PixelateSize (کمتر معمولاً بلوک درشت‌تر)؛ اندازه روی صفحه و Point filtering را بررسی کن |

### جلوه‌های دیجیتال، حرکت و UV (تغییر تصویر؛ نه Gameplay)

| Keyword | ظاهر/کاربرد | کنترل |
|---|---|---|
| HOLOGRAM_ON | نوارهای اسکن شفاف و نورانی، تصویر آینده‌نگر | _HologramStripesAmount/Speed، _HologramStripeColor، _HologramMinAlpha/MaxAlpha، _HologramBlend |
| CHROMABERR_ON | جدایی کانال‌های رنگی، حس خطای دیجیتال | _ChromAberrAmount، _ChromAberrAlpha |
| GLITCH_ON | جابه‌جایی/پارگی دیجیتال بخش‌های تصویر | _GlitchAmount، _GlitchSize |
| FLICKER_ON | قطع و وصل شفافیت، چراغ ناپایدار | _FlickerPercent، _FlickerFreq، _FlickerAlpha؛ گزینه Reduced Motion خاموش |
| DOODLE_ON | بی‌ثباتی خطوط شبیه طراحی دستی و فریم لرزان | _HandDrawnAmount، _HandDrawnSpeed؛ مناسب تزئین، نه متن کوچک |
| WIND_ON / MANUALWIND_ON | خم‌شدن بادمانند Sprite، برگ/علف/پرچم | _GrassSpeed، _GrassWind، _GrassManualAnim، _GrassRadialBend؛ نقطه ثابت و Pivot را کنترل کن |
| WAVEUV_ON / ROUNDWAVEUV_ON | موج دوره‌ای و موج شعاعی روی تصویر، آب/انرژی | _WaveAmount/Speed/Strength/X/Y، _RoundWaveStrength/Speed؛ نه فیزیک آب |
| RECTSIZE_ON / OFFSETUV_ON | تغییر مقیاس محدوده یا جابه‌جایی نمونه UV؛ تنظیم حاشیه/مکان نقش | _RectSize، _OffsetUvX/Y؛ Collider و RectTransform را به‌عنوان کنترل جدا تنظیم کن |
| CLIPPING_ON / RADIALCLIPPING_ON | بریدن تصویر از طرف‌ها یا به شکلی زاویه‌ای؛ نوار پرشدن/کول‌داون گرافیکی | _ClipUvLeft/Right/Up/Down، _RadialStartAngle، _RadialClip، _RadialClip2؛ برای نمایش دقیق عدد از داده واقعی Bind کن |
| TEXTURESCROLL_ON / ZOOMUV_ON | حرکت بافت یا بزرگنمایی داخل قاب، جریان آب/انرژی | _TextureScrollXSpeed/YSpeed، _ZoomUvAmount؛ Tile/Wrap و Atlas را بررسی کن |
| DISTORT_ON / WARP_ON | اعوجاج توسط بافت یا موج روی تصویر، گرما/آب/جادو | _DistortTex، _DistortAmount، _DistortTexXSpeed/YSpeed، _WarpStrength/Speed/Scale |
| TWISTUV_ON / ROTATEUV_ON | پیچش مرکز یا چرخش نقش در UV، Portal یا شارژ | _TwistUvAmount/PosX/PosY/Radius، _RotateUvAmount بر حسب رادیان؛ نه چرخش Transform |
| POLARUV_ON | تبدیل مختصات به شعاع/زاویه؛ الگوی حلقه یا چرخش بافت | همراه Texture مناسب؛ درز و مرکز را در Preview بررسی کن |
| FISHEYE_ON / PINCH_ON | برآمدگی/فشردگی داخلی مانند عدسی یا جذب | _FishEyeUvAmount، _PinchUvAmount؛ تغییر شکل Collider ندارد |
| SHAKEUV_ON | لرزش نقش در قاب برای انرژی/اختلال | _ShakeUvSpeed، _ShakeUvX/Y؛ برای تکان دوربین یا جسم از Feel/DOTween |

COLORRAMPOUTLINE_ON، GREYSCALEOUTLINE_ON و POSTERIZEOUTLINE_ON تعیین می‌کنند تبدیل رنگ روی بخش‌های دیگر مانند Outline نیز اثر بگذارد. BLURISHD_ON گزینهٔ کیفیت/حالت نمونه‌برداری Blur است؛ نتیجه را با فعال/غیرفعال آزمایش کن.

BILBOARD_ON، BILBOARDY_ON (املای واقعی)، FOG_ON، ATLAS_ON و PREMULTIPLYALPHA_ON حالت‌های رندر/سازگاری‌اند، نه افکت رویداد بازی. Variantهای Lit، UiMask و SRPBatch ویژگی یکسان تضمین‌شده ندارند. اول Keyword و Property را در Shader واقعی بررسی کن.

## ۹. کتابخانه Texture همراه Shader — مشاهدهٔ مستقیم PNG

ریشه: `Assets/GDK/Plugins/AllIn1SpriteShader/Textures/`. جدول از مشاهده تصاویر واقعی تهیه شده است؛ این‌ها **ورودی Shader** هستند نه لزوماً Sprite آمادهٔ بازی.

| بافت | مشاهده بصری | کاربرد پیشنهادی |
|---|---|---|
| seamlessNoise.png | ابرهای خاکستری نرم و ریز | Dissolve تدریجی و Distortion |
| toonSeamlessNoise.png | تکه‌های نامنظم سیاه/سفید با مرز تیز | Dissolve کارتونی با تکه‌های درشت |
| flameNoise.png / flameNoise2.png | لکه‌های سیاه بیضوی روی سفید، نسخه دوم درشت‌تر و نرم‌تر | نقش شعله یا محوشدن لکه‌ای |
| gradient.png / gradient2.png | شیب روشنایی مخالف عمودی | محو خطی، ماسک یا کنترل جهت |
| fire.png / fire2.png | بافت زرد-نارنجی روشن / رگه‌های گداخته نارنجی-قرمز روی زمینه تاریک | Outline Textured یا Overlay آتشین؛ نه شعله ذره‌ای سه‌بعدی |
| rainbow.png | طیف نواری افقی رنگین‌کمان | رنگ جادویی/جایزه؛ ترجیحاً در بخش کم‌مساحت |
| GradientTextures/shadeRamp.png / toonShadeRamp.png | نوار خاکستری تدریجی / سیاه‌سفید گسسته | Ramp نرم در مقابل Toon دو سطحی |
| GradientTextures/gradientTexture_1.png / gradientTexture_2.png | نوارهای باریک چندرنگ | Color Ramp؛ برای تشخیص دقیق پالت Texture را بزرگ‌نمایی کن |
| GradientTextures/palette-*.png | نوارهای بسیار باریک پالت Retro | Color Ramp؛ نام پالت راهنماست؛ فیلتر Point و نمونه‌برداری را بررسی کن |
| NormalMaps/spaceSoldierNormalMap.png | Normal Map بنفش با جزئیات نقش سرباز فضایی | نمونه نورپردازی، مخصوص همان Sprite؛ روی Sprite نامرتبط استفاده نکن |
| UVChecker.png | شبکه شطرنجی رنگ و نشان‌ها | تشخیص Stretch/UV؛ Asset تزئینی نهایی نیست |
| black.png / white.png | نمونه رنگ تخت | ماسک/ورودی خنثی تست |

## ۱۰. دستورهای هنری قابل اجرا (Starting presets؛ مقادیر پیشنهادی نه نتیجهٔ آزمون)

- **Collectible casual:** OUTBASE_ON (طلایی روشن یا رنگ مکمل، _OutlineWidth=0.005 به‌عنوان شروع)، SHINE_ON (Location از 0 به 1 طی 0.6 ثانیه، Width=0.1)، و افکت Star/Sparkle از Epic فقط هنگام دریافت. متن روی کارت را Material مستقل نگه دار.
- **Damage readable:** HITEFFECT_ON سفید یا رنگ نشانهٔ ضربه؛ Blend=1 در ضربه، 0 در 0.12–0.18 ثانیه؛ Outline پایه نباید قاطی شود. در Reduced Motion از Outline/رنگ آرام استفاده کن. Flash تمام صفحه مناسب نیست.
- **Locked reward:** GREYSCALE_ON با Blend=0.75، سایه ملایم و آیکن قفل GUI؛ نه Glitch که با خرابی سیستم اشتباه شود.
- **Cartoon vanish/pop:** FADE_ON + toonSeamlessNoise و BurnWidth=0.03، FadeAmount از -0.1 تا 1 در حدود 0.35 ثانیه. برای محوشدن نرم seamlessNoise یا Gradient؛ افکت با زمان اتفاق Gameplay همگام.
- **Portal sci-fi:** ترکیب Hologram با StripeColor فیروزه‌ای و Warp بسیار کم (0.01)، یک Portal جدا از ETFX اگر نیاز به عمق؛ شکل اصلی قابل تشخیص بماند.
- **Pixel retro:** PIXELATE_ON + Ramp گسسته و Outline پیکسلی؛ اندازه پیکسل در Spriteهای مختلف یکسان دیده شود؛ این سبک با GUI برجسته Casual الزاماً سازگار نیست.
- **Environment wind/water:** Wind برای شاخ و برگ؛ UV Scroll/Wave برای بافت آب، فقط روی لایه غیرتعاملی یا هندسه سازگار؛ جهت نور و سرعت مربوط به صحنه.

### قرارداد تصمیم‌گیری AI
ابتدا موضوع، سیلوئت، سبک (toon/retro/soft/realistic)، کادر و نقش Gameplay را تعیین کن. یک Effect اصلی و حداکثر یک Accent انتخاب کن؛ گزینه‌های Global Camera/Particles را فقط وقتی لازم است اضافه کن. پارامتر را روی Material Variant ذخیره کن. در Game View در ابعاد واقعی تصویر قبل/بعد و حالت میانی بگیر؛ برای Fade/UV/Flash حداقل سه فریم، برای Outline چند پس‌زمینه. نتیجه را با رنگ غالب، کنتراست، حفظ شکل، جهت، سرعت، وضعیت Loop و هزینه گزارش کن. بدون رندر از عبارت «نامزد/انتظار می‌رود» استفاده کن. ثبت review پایدار: GUID + LocalFileId + evidence و بازبینی در GraphicsCatalog/AssetReviews طبق سازوکار موجود GDK؛ از ساخت رکورد تصویری جعلی خودداری کن.

### منابع سازنده
- [Sprite Shader — Overview](https://docs.seasidegamestudios.com/sprite-shader/overview/)
- [Effects and Properties Breakdown](https://docs.seasidegamestudios.com/sprite-shader/effects-and-properties-breakdown/)
- [First Steps (راهنمای قدیمی ارجاع‌شده توسط نسخه محلی)](https://seasidestudios.gitbook.io/seaside-studios/sprite-shader/first-steps-must-read)
- منبع اولویت‌دار برای نام API: `Shaders/AllIn1SpriteShader.shader` و Material Inspector نسخه نصب‌شده. مستندات آنلاین ممکن است به نسخه جدید اشاره کنند؛ وجود یک اثر در سایت دلیل وجود آن در GDK نیست.


## Visual Intelligence V3 (Phase 1–2)

برای کاتالوگ ساختاریافته، سطح شواهد، انتخاب بصری و استخراج Preview واقعی از [راهنمای V3](VisualIntelligence/README.md) شروع کن. شناسه‌های قبلی حفظ شده‌اند؛ خروجی Unity در Library پروژه است و به معنای تست Play Mode یا عملکرد Android نیست.
