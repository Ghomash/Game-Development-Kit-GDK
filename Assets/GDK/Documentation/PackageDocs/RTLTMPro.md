# RTLTMPro — راهنمای اجرایی AI در GDK

> مبنا: commit `8ffcdbd1`؛ Unity 6000.6.4f1 / Android. API از فایل‌های محلی بررسی شده است؛ کیفیت Typography، ورودی فارسی و Build باید در Unity/دستگاه تست شوند.

## ۱. نقش و انتخاب پکیج

RTLTMPro برای نمایش درست شکل حروف فارسی/عربی، ترتیب راست‌به‌چپ، متن ترکیبی، اعداد و Rich Text روی TextMeshPro است. برای متن فارسی از RTLTextMeshPro به جای صرفاً فعال کردن isRightToLeftText در TMP استفاده کن. این پکیج ترجمه، جداول Localization، انتخاب زبان، Mirror کردن Layout، ذخیره تنظیمات یا ورودی IME کامل را تضمین نمی‌کند.

## ۲. ساختار و وابستگی

ریشه `Assets/GDK/Plugins/RTLTMPro/`.
- `Scripts/Runtime/RTLTextMeshPro.cs`: namespace RTLTMPro، مشتق TextMeshProUGUI، مناسب Canvas.
- `Scripts/Runtime/RTLTextMeshPro3D.cs`: متن World Space مبتنی بر TextMeshPro.
- `Scripts/Runtime/RTLSupport.cs`، GlyphFixer، LigatureFixer، TashkeelFixer، RichTextFixer، TextUtils و FastStringBuilder: پردازش داخلی Unicode.
- `Scripts/Runtime/RTLTMPro.asmdef` وابسته به Unity.TextMeshPro؛ Editor و Tests جدا.
- `Scripts/Editor/ContextMenu.cs`: مسیرهای ساخت UI و 3D و InputField/Dropdown/Button.
- `Fonts/`: فونت‌های نمونه Segoe UI و Font Assetهای `segoeui SDF Arabic.asset` و `segoeui SDF Hebrew.asset`.
- `Scenes/`: نمونه‌های Big Rich Text Farsi/Arabic/English/All Langs، Numbers، Multi-Language، ZeroWidthNoJoiner، Emoji، InputField، Dropdown، 3DText و AutoSize.

پروژه GDK در Ghomash.GameKit.asmdef به RTLTMPro و Unity.TextMeshPro ارجاع دارد. UGUI 2.6.0 در Manifest موجود است. وجود Font در repository به معنی مجوز انتشار فونت در محصول نیست؛ مجوز و glyph coverage را بررسی کن.

## ۳. قابلیت‌ها و قرارداد API

| API RTLTextMeshPro | معنا و نکته |
|---|---|
| text | Setter متن منطقی را می‌گیرد و UpdateText می‌زند؛ Getter مقدار base.text (پردازش‌شده) را می‌دهد |
| OriginalText | متن اصلی/منطقی فقط خواندنی؛ منبع مناسب برای بازیابی متن، نه text پردازش‌شده |
| Farsi | انتخاب شیوه پردازش فارسی (true پیش‌فرض)؛ در متن عربی جداگانه تست شود |
| PreserveNumbers | سیاست حفظ ارقام در پردازش؛ با Numbers.unity و رشته مخلوط بررسی کن |
| FixTags | اصلاح ترتیب Tagهای Rich Text؛ true پیش‌فرض |
| ForceFix | پردازش حتی اگر ورودی RTL تشخیص داده نشود؛ در متن ترکیبی/URL احتیاط |
| UpdateText() | پردازش مجدد پس از تغییر تنظیمات |

کد RTLTextMeshPro در Unity 6000 property text را override می‌کند. برای نسخه‌های قدیمی ممکن است new باشد؛ به همین دلیل Tooling روی نسخه نصب‌شده بررسی شود. متن را پیشاپیش reverse یا shape نکن؛ RTLTMPro خودش RTLSupport.FixRTL و Reverse را اعمال می‌کند. از SetText یا StringBuilder مستقیم روی TMP_Text برای مسیر RTL بدون تست استفاده نکن؛ ممکن است قرارداد originalText دور زده شود. متن خام، ترجمه و داده Save را هیچ‌وقت از text نمایشی بازیابی نکن.

## ۴. راه‌اندازی مرحله‌ای

1. GameObject > UI > Text - RTLTMP برای Canvas، یا GameObject > 3D Object > Text - RTLTMP برای متن فضایی. منوهای UI/Input Field - RTLTMP، Dropdown - RTLTMP و Button - RTLTMP نیز وجود دارند.
2. اگر Prefab GUI Kit را فارسی می‌کنی، روی child متن ابتدا نوع Component را بررسی کن؛ RTLTextMeshPro و TMPUGUI همزمان روی یک Renderer نگه نداشته شوند. مقادیر Font، RectTransform، Margin، Material، Raycast و مرجع View/UnityEvent را منتقل کن.
3. Font Asset سازگار با حروف فارسی (ی، ک، پ، چ، ژ، گ، نیم‌فاصله)، Arabic Presentation Forms و ارقام و fallback انگلیسی/نمادها انتخاب کن. پوشش را با Font Asset Creator یا چرخه Dynamic Atlas معتبر تأیید کن. نمونه Segoe را بدون بررسی مجوز وارد Build محصول نکن.
4. Initial text را به شکل منطقی فارسی وارد کن؛ Right alignment برای RTL و Left برای LTR حسب طراحی. در متن وسط‌چین (شمارنده یا دکمه) alignment آگاهانه ثابت بماند.
5. RectTransform، Auto Size، Wrap، Overflow، Line spacing و mixed language را در چند اندازه تست کن. تغییر جهت متن جای Mirror layout را نمی‌گیرد.

## ۵. نمونه قابل استفاده

```csharp
using UnityEngine;
using RTLTMPro;
using TMPro;

public sealed class RtlLabelView : MonoBehaviour
{
    [SerializeField] RTLTextMeshPro label;
    public void SetPersian(string logicalText)
    {
        if (label == null) return;
        label.Farsi = true;
        label.PreserveNumbers = true;
        label.FixTags = true;
        label.ForceFix = false;
        label.alignment = TextAlignmentOptions.Right;
        label.text = logicalText ?? string.Empty;
        label.UpdateText();
    }

    public void SetEnglish(string logicalText)
    {
        if (label == null) return;
        label.ForceFix = false;
        label.alignment = TextAlignmentOptions.Left;
        label.text = logicalText ?? string.Empty;
        label.UpdateText();
    }
}
```

برای عربی Farsi=false را در Adapter مخصوص زبان بررسی کن. برای برچسبی که LocalizedText دارد از همین Adapter مستقل همزمان استفاده نکن؛ یک مالک برای متن. TextMeshPro3D نیازمند تست جداگانه است و Adapter فعلی GDK که فقط RTLTextMeshPro را cast می‌کند، API اختصاصی 3D را فراخوانی نمی‌کند.

## ۶. مسیر استاندارد Localization در GDK

`Assets/GDK/GameKit/Runtime/Localization/LocalizationSystem.cs` و LocalizationTable.cs:
- LocalizationEntry: key، language، value. با LocalizationTable متن خام را ذخیره کن.
- LocalizationManager: SetTable، AddTable، SetDefaultLanguage، SetFallbackLanguage، SetLanguage، Get، GetFormatted، GetPlural، HasKey؛ LanguageChanged و MissingKey؛ SetFontRules و TryResolveFont.
- LocalizationFontRule: language، font و fallbacks؛ زنجیره واقعی fallback را در Font Asset یا TMP Settings هم بررسی کن. LocalizedText هنگام Refresh فقط label.font را تخصیص می‌دهد و دریافت fallbacks به معنی نصب خودکار Fallback در TMP نیست.
- LocalizedText: روی همان GameObject حاوی TMP_Text، key/fallback/direction/preserveNumbers/applyLanguageFont/diagnoseMissingGlyphs را تنظیم کن. SetKey، SetFallback، Refresh و CurrentText، ActiveLanguage و LastMissingGlyphs برای کنترل و تشخیص.
- UITextDirectionController: TextDirection.Auto/LTR/RTL و preserveNumbers؛ UILayoutDirectionController برای mirror کردن RectTransform/navigation با Configure و ApplyForLanguage، جدا از Text.
- PlayerSettingsSystem را برای زبان ذخیره‌شده بررسی کن؛ مدیریت ترجمه در پکیج Vendor نیست.

### نمونه اتصال زبان/کلید

```csharp
using Ghomash.GameKit;
using UnityEngine;

public sealed class ShopLanguageView : MonoBehaviour
{
    [SerializeField] LocalizedText heading;

    public void UsePersian()
    {
        var manager = GameKitRuntime.Service<LocalizationManager>();
        if (manager == null || heading == null) return;
        heading.SetKey("shop.title");
        heading.SetFallback("فروشگاه");
        manager.SetLanguage("fa");
    }
}
```

کلید shop.title و زبان fa باید در جدول واقعی تعریف شده باشند. تغییر زبان از تنظیمات مرکزی محصول انجام شود، نه هر Label. LocalizationValidator برای بررسی تکرار کلید، متن خالی و placeholder به کار می‌رود.

### محدودیت مشاهده‌شده در کد GDK

LocalizedText فعلی rtl.Farsi = isRtlLanguage می‌گذارد؛ بنابراین همه زبان‌های RTL را فارسی فرض می‌کند. برای خروجی عربی واقعی و ارقام غیر فارسی لازم است تنظیم دقیق را در Adapter/اصلاح جداگانه بررسی کنی؛ این مستند کد موجود را تغییر نمی‌دهد. LocalizedText در Auto جهت را در alignment اعمال می‌کند اما در شاخه Auto مقدار ForceFix را الزاماً بازنشانی نمی‌کند. تغییر از RTL اجباری به Auto/LTR را تست کن. در 3D فقط رفتاری را که در کد و Play Mode تأیید شده تضمین کن.

## ۷. ماتریس تست و عیب‌یابی

| رشته / وضعیت | هدف |
|---|---|
| سلام خوش آمدید | شکل‌دهی فارسی و ترتیب |
| می‌روم، خانه‌ها، نیم‌فاصله | ZWNJ و Wrap |
| خرید 3 جواهر در Shop | mixed BiDi و عدد |
| ۱۲۳۴۵۶۷۸۹۰ / 1234567890 | سیاست PreserveNumbers و Farsi |
| مرحبًا بكم في المتجر | عربی و اعراب |
| <b>جایزه</b> <color=#FFCC00>10</color> | Rich Text با FixTags |
| URL، ایموجی، <sprite=0> | ترتیب نشانه‌ها، Sprite Asset و Fallback |
| تغییر fa -> en -> ar -> fa | update متن و جهت، بدون subscribe تکراری |
| InputField/Dropdown فارسی | cursor، selection، حذف، درج، IME موبایل |

- حروف جدا: مؤلفه واقعی RTL، ورودی خام و پوشش Presentation Forms را بررسی کن.
- مربعی شدن Glyph: Font Atlas/Fallback، Material و LastMissingGlyphs؛ افزایش Dynamic Atlas می‌تواند حافظه را زیاد کند.
- متن دوبار معکوس: pre-shaping یا استفاده از text پردازش‌شده به‌عنوان ورودی را حذف کن.
- Layout اشتباه: UILayoutDirectionController و anchor/navigation را تست کن؛ آیکن غیرجهتی نباید Mirror شود.
- مقدار متن را فقط هنگام تغییر رویداد Update کن؛ reshaping هر فریم HUD سنگین است.
- [ ] تست‌های محلی Tests و Demo Sceneها، Android واقعی، InputField، Scroll/AutoSize، rich text و font fallback بدون Console error. داده اصلی در Save/Table منطقی باقی بماند.

منابع محلی: Scripts/Runtime/RTLTextMeshPro.cs، RTLTextMeshPro3D.cs، RTLSupport.cs، Scripts/Editor/ContextMenu.cs، Scenes و Tests؛ GameKit/Runtime/Localization/LocalizationSystem.cs، LocalizationTable.cs، Ghomash.GameKit.asmdef.
