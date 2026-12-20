# Feel v5 — راهنمای اجرایی AI در GDK

> مبنا: commit `8ffcdbd1`؛ Unity 6000.6.4f1 / Android. API و نوع Feedbackها در سورس محلی مشاهده شده‌اند؛ اجرای دستگاه و وابستگی‌های اختیاری باید تست شوند.

## ۱. نقش و انتخاب

Feel (More Mountains) برای هماهنگ کردن بازخوردهای Gameplay: حرکت، صدا، ذرات، Shake، Flash، Freeze Frame، UI، Shader، Haptic و چند اثر همزمان. وقتی فقط Fade یا Scale ساده لازم است DOTween یا FeedbackManager کافی است. وقتی چند واکنش هنری با Timing و شدت مستقل می‌خواهی، MMF_Player مناسب است. Feel نباید خرید، Health، Save، Reward یا Progression را کنترل کند.

## ۲. ساختار نصب‌شده

ریشه `Assets/GDK/Plugins/Feel v5/`:
- `MMFeedbacks/`: MMF_Player، MMF_Feedback و Feedbackهای قابل تنظیم، نمونه‌ها و اتصال به Third Party.
- `MMTools/`: ابزارهای کمکی، Event، Shaker، Inspector و Runtime؛ اسمبلی MoreMountains.Tools.
- `NiceVibrations/`: Haptic با اسمبلی Lofelt.NiceVibrations و APIهای Platform.
- `MMFeedbacks/MMFeedbacksForThirdParty/`: Feedbackهای وابسته به NiceVibrations و سایر بسته‌ها.

namespace اصلی `MoreMountains.Feedbacks`. نسخه نسل v5 از نام پوشه معلوم است؛ شماره دقیق Patch تأیید نشده است. در این مخزن برای MMFeedbacks asmdef مستقل مشاهده نشد؛ بنابراین Ghomash.GameKit (اسمبلی نام‌دار) نباید مستقیم به کلاس‌های اسمبلی پیش‌فرض Unity وابسته شود. در Feature Assembly-CSharp یا Adapter مناسب از API مستقیم استفاده کن. GDK برای اتصال عمومی از MonoBehaviour.SendMessage استفاده می‌کند.

## ۳. نقشه قابلیت‌ها؛ کلاس‌های مشاهده‌شده

| نیاز | نوع Feedback | پیش‌شرط / نکته |
|---|---|---|
| تأکید دکمه، آیتم | MMF_Scale، MMF_ScaleShake، MMF_Position، MMF_Rotation، MMF_PositionSpring | Transform هدف، Restore |
| UI Popup / HUD | MMF_CanvasGroup، MMF_ImageAlpha، MMF_ImageFill، MMF_RectTransformSizeDelta، MMF_Graphic | Target و Raycast جدا |
| صدا | MMF_Sound، MMF_AudioSource، MMF_AudioSourcePitch، MMF_AudioSourceVolume | AudioSource یا سیستم صوتی مناسب؛ عدم پخش دوباره |
| ذرات | MMF_Particles، MMF_ParticlesInstantiation | ParticleSystem یا Prefab و Lifetime |
| Camera | MMF_CameraShake، MMF_CameraZoom، MMF_CameraFieldOfView، MMF_CameraOrthographicSize | گیرنده Shake/Zoom، Channel، Projection درست |
| نور و Flash | MMF_Light، MMF_Flash، MMF_Blink | Light/گیرنده Flash، محدودیت روشنایی |
| Material | MMF_Material، MMF_MaterialSetProperty، MMF_ShaderController | Shader/Property واقعی |
| زمان | MMF_Pause، MMF_HoldingPause، MMF_FreezeFrame، MMF_Looper | اثر بر Pause و مدیریت زمان؛ برای اقتصاد استفاده نشود |
| Events | MMF_Events، MMF_Broadcast، MMF_MMGameEvent، MMF_PlayerControl | عدم چرخه و duplicate event |
| Haptic | MMF_NVClip، MMF_NVPreset، MMF_NVContinuous، MMF_NVEmphasis، MMF_NVControl | NiceVibrations و پشتیبانی دستگاه |
| Cinemachine | MMF_CinemachineImpulse، MMF_CinemachineTransition | Cinemachine و تعریف Compile مناسب |
| URP/HDRP | MMF_Bloom_URP، MMF_ChromaticAberration_URP، MMF_ColorAdjustments_HDRP | پکیج و Volume/Override مربوط |

لیست بالا گزیده است؛ برای کشف کامل در MMFeedbacks فایل‌های MMF_*.cs و Attributeهای معرفی Feedback، RequiredTargetText و فیلدهای public را بخوان. هیچ نوع Effect با نام حدسی Add نشود.

### Gate وابستگی

MoreMountains.Tools.asmdef با versionDefines برای وابستگی‌های اختیاری کار می‌کند. Cinemachine، URP/HDRP، Post Processing و VFX Graph را از Manifest/Package Manager و #if همان کلاس تأیید کن. در commit مبنا URP صریح در Manifest ثبت نشده، GraphicsSettings به LightweightRenderPipelineAsset قدیمی اشاره دارد؛ بر این اساس وجود MMF_Bloom_URP به معنی فعال بودن آن نیست. برای Haptic قابلیت سخت‌افزار، تنظیم کاربر و وضعیت Android واقعی لازم است؛ در Editor نتیجه قطعی نیست.

## ۴. نصب MMF_Player در Inspector

1. یک GameObject مالک Feedback (مثلاً RewardFeedback) بساز، MMF_Player را اضافه کن. Auto-play/Initialization را در Inspector بررسی و Play On Start را برای رویداد دستی خاموش کن.
2. از فهرست Feedbacks گروه‌های لازم را اضافه کن. مثال: Scale کوتاه روی آیکن، AudioSource یا Sound، Particles، سپس CameraShake ملایم در صورت نیاز.
3. Target هر Feedback را تعیین کن. برای CameraShake، این کلاس MMCameraShakeEvent منتشر می‌کند؛ گیرنده/Channel مناسب ضروری است (از automatic shaker setup یا Manual wired receiver پس از بررسی Inspector استفاده کن).
4. تنظیم Timing، Delay، Duration، Cooldown، Repeat، Intensity و جهت اجرای Player را بررسی کن. وجود Feedbackها در لیست به معنی اجرای ترتیبی نیست؛ Pause/HoldingPause یا Timing را برای همزمان/متوالی بودن آگاهانه استفاده کن.
5. Preview و Play Mode را اجرا کن؛ Restart یا Disable در میانه بازخورد را تست کن.

## ۵. API دقیق MMF_Player و مثال

APIهای موجود: `Initialization(bool forceInitIfPlaying = false)` یا Initialization(GameObject owner)، `PlayFeedbacks()`، `PlayFeedbacks(Vector3 position, float feedbacksIntensity = 1.0f, bool forceChangeDirection = false)`، StopFeedbacks()، ResetFeedbacks()، RestoreInitialValues()، PauseFeedbacks()، ResumeFeedbacks()، PlayFeedbacksInReverse()، ResetAllCooldowns()، AddFeedback(MMF_Feedback). به initialization/lifecycle خود Player احترام بگذار؛ بدون دلیل ForceInit نکن.

نمونه Adapter در اسمبلی پیش‌فرض Unity، با MMF_Player از پیش تنظیم شده:

```csharp
using UnityEngine;
using MoreMountains.Feedbacks;

public sealed class FeatureFeelView : MonoBehaviour
{
    [SerializeField] MMF_Player player;
    public void PlaySuccess()
    {
        if (player == null || !isActiveAndEnabled) return;
        player.PlayFeedbacks(transform.position, 0.8f);
    }
    void OnDisable()
    {
        if (player == null) return;
        player.StopFeedbacks();
        player.RestoreInitialValues();
    }
}
```

RestoreInitialValues تنها بر Feedbackهایی که بازگردانی پیاده کرده‌اند اثر دارد؛ برای Pool و Transform پایه cleanup را بررسی کن. سیاست اجرای مکرر (اجازه همپوشانی، Stop سپس Play یا Cooldown) را با Inspector و نیاز Feature انتخاب کن.

## ۶. اتصال دقیق با GameKit

مسیر `Assets/GDK/GameKit/Runtime/Feedback/FeelSystem.cs`:
- FeelPreset (Create > Ghomash > GameKit > Feel Preset): id، useUnscaledTime، callExternalFeelPlayer، steps.
- FeelStep: type، duration، delay، vector، color، vibrato، elasticity.
- FeelService.Play(preset,target)، Stop(target)، StopAll().
- فیلد serialized `externalFeelPlayer` از نوع MonoBehaviour؛ MMF_Player تنظیم‌شده را در Inspector به آن بده. وقتی callExternalFeelPlayer=true، SendMessage("PlayFeedbacks") فراخوانی می‌شود. بدون مرجع خارجی این بخش silently اجرا نمی‌شود.
- این external player در سطح Service یکی است؛ per-cue MMF_Player یا ارسال position/intensity اختصاصی از این اتصال فعلی پشتیبانی نمی‌شود. برای نیاز per-feature از Adapter بالا استفاده کن.
- مراحل FeelPreset در GDK با DOTween اجرا می‌شوند. Fade روی CanvasGroup، ColorTo روی SpriteRenderer؛ Callback و Delay در switch فعلی Callback واقعی ندارند و interval هستند.
- Stop/StopAll فقط Sequenceهای GDK و Tweenهای Target را متوقف می‌کنند؛ به طور خودکار StopFeedbacks خارجی را نمی‌فرستند. برای MMF_Player خارجی مالک cleanup مستقل داشته باش.

در FeedbackCue، feelPreset را تنظیم و Cue را به FeedbackManager متصل کن؛ `FeedbackManager.Play(cueId, position, target)`. FeelService از PlayerSettingsSystem.ReducedMotion پیروی می‌کند؛ در Adapter مستقیم نیز این تنظیم و ترجیح Haptic را بررسی کن. صدا/VFX/Shake نباید هم در Cue و هم در Player تکرار شود. FeedbackRelay فقط cueId و target را به FeedbackManager می‌فرستد، فیلد MMF_Player ندارد.

## ۷. الگوهای ترکیبی

| رویداد | پیشنهاد |
|---|---|
| Pickup | Cue + ذره Epic Toon FX + ScalePunch و صدای کوتاه؛ در صورت نیاز MMF_Player |
| خرید موفق | UI update بعد از commit، Scale/Particles، بدون تغییر اقتصاد توسط Feel |
| اعتبار ناکافی | Shake کوچک یا پیام واضح؛ عدم پخش Success و عدم Freeze شدید |
| ضربه | Hit shader روی Sprite و CameraShake محدود با گیرنده؛ Health از Gameplay |
| Level complete | Confetti، Audio، UI Fade؛ Reduced Motion و Skip |

## ۸. تست پذیرش و خطا

- [ ] هر Target/Channel و وابستگی Inspector معتبر؛ یک بار Play واقعی.
- [ ] رویداد سریع چندباره، Cooldown و منع انباشت صدای/Shake؛ Scale به مقدار پایه برگردد.
- [ ] Pause (scaled/unscaled)، Reset، Scene unload و Pool reuse؛ TimeScale به وضعیت مالک بازی برگردد.
- [ ] خاموش بودن Reduced Motion یا Haptic بر اساس تنظیمات کاربر و کنترل دستگاه.
- [ ] افکت SRP تنها با وجود پکیج و Volume مناسب؛ Missing type به معنی dependency یا symbol غیرفعال است.
- [ ] Android Build و GPU/CPU Profile؛ Feedbackهای Demo اضافی در Scene محصول قرار نگیرند.

منابع محلی: MMF_Player.cs، MMF_CameraShake.cs و MMF_*.cs زیر MMFeedbacks؛ MMTools/Core/MoreMountains.Tools.asmdef، NiceVibrations/Lofelt.NiceVibrations.asmdef؛ GameKit/Runtime/Feedback/FeelSystem.cs، FeedbackCue.cs، FeedbackManager.cs و UI/FeedbackRelay.cs.
