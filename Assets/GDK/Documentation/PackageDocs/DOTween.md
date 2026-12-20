# DOTween / DOTween Pro — راهنمای اجرایی AI در GDK

> مبنا: commit `8ffcdbd1`؛ Unity 6000.6.4f1 / Android. APIهای نصب‌شده و استفاده‌های GDK مبنا هستند. نمونه‌ها در Unity اجرا نشده‌اند.

## ۱. انتخاب پکیج

DOTween برای تغییر نرم و زمان‌بندی‌شده مقدار است: حرکت کارت، Popup، Scale/Punch دکمه، Fade، پیشرفت نوار، شمارنده، لرزش و انیمیشن Material. Sequence برای ترکیب چند Tween؛ Feel برای بازخوردهای متنوع و قابل تنظیم در Inspector. DOTween نباید منبع اصلی داده، جایگزین Physics کنترل‌شده یا تضمین اجرای تراکنش اقتصادی باشد.

## ۲. ساختار و وابستگی

ریشه `Assets/GDK/Plugins/DOTween/`:
- `DOTween/DOTween.dll`: Core؛ namespace `DG.Tweening`، Tween/Tweener/Sequence، DOTween.To، Transform shortcuts.
- `DOTween/Modules/DOTweenModuleUI.cs`، Audio، Sprite، Physics، Physics2D، UnityVersion و Utils: Extensionهای ماژولار.
- `DOTweenPro/DOTweenAnimation.cs`، DOTweenProShortcuts.cs، DOTweenTextMeshPro.cs و DOTweenPro.dll: قابلیت‌های Pro/Inspector و TMP؛ فعال بودن ماژول را کنترل کن.
- `DemiLib/`: وابستگی Pro/Editor؛ readme هر دو نسخه راه‌اندازی Utility Panel را توضیح می‌دهند.

پس از Import/Upgrade، Tools > Demigiant > DOTween Utility Panel > Setup DOTween و انتخاب Modules؛ برای پروژه موجود Setup را بدون نیاز تکرار نکن. نسخه دقیق DLL را در Utility Panel تأیید کن. `Assets/GDK/GameKit/Runtime/Ghomash.GameKit.asmdef` سه DLL DOTween، DOTweenPro و DemiLib را precompiledReferences می‌کند. Moduleهای C# در این پوشه asmdef مستقل ندارند؛ بنابراین shortcutهای UI/Audio/Sprite/TMP ممکن است از داخل اسمبلی GameKit قابل مشاهده نباشند، حتی اگر در Assembly-CSharp قابل استفاده باشند. الگوی موجود GameKit برای این موارد DOTween.To با getter/setter و SetTarget است. برای رفع خطای CS1061 نخست assembly visibility را بررسی کن، نه نصب مجدد پکیج.

## ۳. کاتالوگ API و موارد استفاده

| هدف | API | نکته |
|---|---|---|
| Transform | DOMove, DOLocalMove, DOScale, DORotate | World و Local را اشتباه نگیر |
| تأکید | DOPunchScale, DOPunchPosition, DOShakePosition | مقدار اولیه، تکرار سریع، Reduced Motion |
| UI RectTransform | DOAnchorPos, DOAnchorPosX/Y | ماژول UI؛ LayoutGroup ممکن است مقدار را کنترل کند |
| UI opacity | CanvasGroup.DOFade، Graphic.DOFade | Raycast جدا کنترل شود |
| نوار/رنگ | Image.DOFillAmount, DOColor, Slider.DOValue | Image.type=Filled، مقدار نرمال |
| صوت | AudioSource.DOFade, DOPitch | ماژول Audio؛ سیستم AudioManager ترجیح دارد |
| Sprite | DOColor, DOFade | ماژول Sprite |
| Physics | Rigidbody/Rigidbody2D DOMove و DORotate | ماژول Physics، Fixed Update، برخورد |
| عدد دلخواه/Shader | DOTween.To(getter,setter,end,duration) | داده Gameplay مستقل؛ property معتبر |
| ترتیب | DOTween.Sequence(), Append, Join, Insert, AppendInterval | Sequence مالک Tweenهای فرزند است |
| رفتار | SetEase, SetDelay, SetLoops, SetUpdate, OnComplete, OnKill | callback لغوشده نباید تراکنش انجام دهد |
| کنترل | Pause, Play, Restart, Kill, DOTween.Kill(id) | فقط Tween متعلق به Feature |

SetUpdate(true) زمان مستقل از Time.timeScale؛ برای UI مکث مناسب، برای Gameplay معمولاً scaled. SetLoops(-1, LoopType.Yoyo) فقط با مالک و Stop مشخص. Safe Mode جای Lifecycle را نمی‌گیرد.

## ۴. نمونه کامل Popup بدون وابستگی به ماژول UI

این الگو با Core و CanvasGroup در اسمبلی GameKit نیز قابل استفاده است. روی ریشه Popup فعال بماند؛ برای مخفی شدن از CanvasGroup استفاده می‌کند. CanvasGroup و Panel در Inspector تعیین شوند.

```csharp
using DG.Tweening;
using UnityEngine;

public sealed class PopupMotion : MonoBehaviour
{
    [SerializeField] CanvasGroup group;
    [SerializeField] RectTransform panel;
    Sequence motion;
    Vector3 baseScale;
    void Awake() { baseScale = panel.localScale; }

    public void Show(bool visible)
    {
        motion?.Kill();
        group.interactable = false;
        group.blocksRaycasts = visible;
        motion = DOTween.Sequence().SetUpdate(true);
        motion.Append(DOTween.To(() => group.alpha,
            v => group.alpha = v, visible ? 1f : 0f, 0.22f));
        motion.Join(panel.DOScale(visible ? baseScale : baseScale * 0.94f, 0.22f)
            .SetEase(Ease.OutQuad));
        motion.OnComplete(() =>
        {
            group.interactable = visible;
            group.blocksRaycasts = visible;
        });
    }

    void OnDisable()
    {
        motion?.Kill();
        motion = null;
        if (group != null) {
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;
        }
        if (panel != null) panel.localScale = baseScale;
    }
}
```

برای شمارنده ارز، مقدار نمایش‌داده‌شده را از مقدار واقعی Service جدا نگه دار: ابتدا تراکنش را سرویس ثبت کند، سپس Tween نمایش از مقدار فعلی UI به مقدار جدید. لغو Tween نباید خرید را لغو کند. نمونه `DOTween.To(() => displayed, v => { displayed = v; label.text = v.ToString(); }, actual, 0.35f)`؛ برای long بزرگ یا فرمت Locale، مقدار نمایش و گرد کردن را آگاهانه طراحی کن.

## ۵. DOTween Pro

DOTweenAnimation را به GameObject هدف اضافه کن، Animation Type، Target، End Value، Duration، Ease، AutoPlay و AutoKill را با نیاز Feature تنظیم کن. برای Preview Editor استفاده کن؛ Preview اثبات Play Mode نیست. برای Tweenهایی که از رویداد خارجی صدا زده می‌شوند AutoPlay را خاموش کن و کنترل Play/Restart را در Inspector یا پس از بررسی public API کلاس DOTweenAnimation انجام بده. از همزمان Tween کد و DOTweenAnimation روی یک Property جلوگیری کن.

## ۶. ادغام GDK

- `Runtime/Feedback/FeedbackManager.cs`: مالک انیمیشن هدف و Shake، cleanup روی Scene unload و Disable؛ `Play(cueId, worldPosition, target)`.
- `Runtime/Feedback/FeelSystem.cs`: FeelPreset و FeelService.Play(preset,target)، Sequence برای مراحل ScalePunch، PositionPunch، RotationPunch، ScaleTo، MoveTo، RotateTo، Fade و ColorTo؛ Delay و Callback فعلاً به interval می‌رسند، نه Callback سفارشی. Stop/StopAll ممکن است target.DOKill کند، بنابراین Tween همزمان روی همان Transform را تفکیک کن.
- `Runtime/Graphics/GraphicsSystem.cs`: ShaderMaterialController برای Tween خواص Shader؛ ResetProfile برای cleanup.
- AudioManager و سیستم UI Flow موجود را قبل از ایجاد Fade و Transition جدید بررسی کن؛ در `Assets/GDK/GameKit/Runtime/` با DG.Tweening جست‌وجو کن.
- اگر UI یا Feedback موجود کافی است Adapter جدید نساز؛ برای Tween اختصاصی نگهداری Reference یا ID اختصاصی الزامی.

## ۷. خطاها، کارایی، تست

- CS1061: using DG.Tweening، نوع Target، Module setup و asmdef visibility.
- Tween روی شیء Destroyشده: Kill روی Disable/Destroy و Release به Pool؛ SetLink فقط پس از بررسی API نصب‌شده.
- پرش Scale پس از کلیک سریع: Kill، بازگرداندن baseScale و شروع از مقدار فعلی یا پایه حسب طراحی.
- Pause: UI unscaled، Gameplay scaled؛ هر دو با timeScale=0 تست شوند.
- Callback OnComplete در Kill معمولی اجرا نمی‌شود؛ Kill(true) می‌تواند completion را اجرا کند، آگاهانه انتخاب شود.
- اجرای انبوه: در هر Update Tween جدید نساز، ظرفیت و تعداد Tweenهای فعال و GC را Profiler بررسی کن؛ Sequence را پس از شروع آزادانه بازسازی نکن.
- [ ] نمایش صحیح، 20 بار اجرای سریع، Disable/Enable، Scene unload، Pool reuse، Reduced Motion، Pause، Build Android؛ هیچ MissingReference یا Tween باقی‌مانده نباشد.

منابع محلی: DOTween/readme.txt، DOTweenPro/readme.txt، Modules/*.cs، DOTweenPro/DOTweenAnimation.cs، Runtime/Feedback/FeelSystem.cs و FeedbackManager.cs، GraphicsSystem.cs، Ghomash.GameKit.asmdef.
