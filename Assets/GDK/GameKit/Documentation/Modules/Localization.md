# GameKit Runtime — Localization

## نقش ماژول

جدول ترجمه، Fallback، Plural، عیب‌یابی کلید گم‌شده، پشتیبانی RTL/LTR و کنترل چیدمان راست‌به‌چپ در `GameKit/Runtime/Localization` قرار دارد. این تنها سیستم Localization پروژه است.

## فایل‌های این ماژول

| فایل | کلاس‌ها | نقش قابل مشاهده |
|---|---|---|
| `LocalizationSystem.cs` | `LocalizationEntry`, `LocalizationFontRule`, `MultilingualTestStrings`, `LocalizationValidator`, `LocalizationManager`, `TextDirection`, `UITextDirectionController`, `LocalizedText`, `UILayoutDirectionController` | داده، سرویس، اعتبارسنجی، اتصال متن و چیدمان RTL/LTR |
| `LocalizationTable.cs` | `LocalizationTable` | Asset جدول زبان‌ها با لیست `entries` و `GetLanguages()` |

## LocalizationManager

- زبان‌های پیش‌فرض/جایگزین با `SetDefaultLanguage`/`SetFallbackLanguage` و `SetLanguage` تنظیم می‌شوند؛ `LanguageChanged` برای به‌روزرسانی زنده‌ی UI منتشر می‌شود.
- `Get(key, fallback)` ابتدا زبان جاری، سپس زبان Fallback، سپس مقدار صریح Fallback و در نهایت خود key را برمی‌گرداند. کلید گم‌شده فقط یک‌بار در `MissingKeys` ثبت و `MissingKey` منتشر می‌شود.
- `GetPlural(key, count, ...)` پسوندهای `.zero`, `.one`, `.two`, `.other` و سپس key پایه را امتحان می‌کند؛ `GetFormatted` از `string.Format` با Culture invariant و مدیریت خطای قالب استفاده می‌کند.
- `LocalizationValidator.Validate(table, requiredKeys)` تکراری‌بودن `(language, key)`، کلید/زبان نامعتبر، ترجمه‌ی خالی، Placeholder نامعتبر و کلید/ترجمه‌ی گم‌شده را گزارش می‌کند.

## فونت، Fallback و Missing Glyph

- `LocalizationFontRule` برای هر زبان `font` اصلی و لیست `fallbacks` را نگه می‌دارد؛ `SetFontRules` آن‌ها را ثبت و `TryResolveFont` فونت اصلی/زنجیره‌ی Fallback را برمی‌گرداند.
- قاعده‌ای که فونت اصلی ندارد خطای تشخیصی در `MissingFontDiagnostics` ثبت می‌کند و کامپوننت فونت فعلی خود را حفظ می‌کند.
- `FindMissingGlyphs(language, text)` پوشش گلیف‌ها را در فونت اصلی و Fallbackهای اعلام‌شده بررسی می‌کند. کاراکترهای فاصله/کنترل نادیده گرفته می‌شوند.
- سیاست Missing Glyph: در صورت نبود گلیف، TMP گلیف جایگزین/□ را رندر می‌کند و متن از دست نمی‌رود؛ `LocalizedText.LastMissingGlyphs` پر و یک هشدار ثبت می‌شود. برای رفع نهایی باید `fallbackFontAssetTable` فونت یا Fallbackهای TMP Settings تنظیم شوند. درستی چیدمان فارسی/عربی باید با فونت دارای پوشش کامل بررسی شود.

## LocalizedText و RTL

- `LocalizedText` با `LanguageChanged` همگام می‌شود؛ در تست/ویرایش می‌توان با `BindLocalizationManager` سرویس را تزریق کرد. `SetKey`/`SetFallback`/`Refresh` متن را بازمحاسبه می‌کنند.
- در زبان‌های RTL (`fa`, `ar`, `he`, `ur`, `ps`, `yi`, `dv` و زیرکدها مثل `fa-IR`) فلگ `Farsi` روی `RTLTextMeshPro` و جهت/Alignment راست اعمال می‌شود؛ برای LTR چپ. `CurrentText` مقدار منطقی ترجمه را نگه می‌دارد و RTLTMPro شکل‌دهی/ترتیب نمایش را انجام می‌دهد.
- `UITextDirectionController` برای هر کامپوننت جهت `Auto`/`LTR`/`RTL` و حفظ اعداد (`preserveNumbers`) را تنظیم می‌کند.
- `UILayoutDirectionController` فقط روی عناصری که طراح مشخص کرده عمل می‌کند: آینه‌کردن افقی `mirroredElements` و `directionalIcons` (Scale.x منفی) و جابه‌جایی `selectOnLeft/selectOnRight` در Navigation صریح. با بازگشت به LTR همه چیز بازگردانده می‌شود. این کلاس UI را به‌صورت سراسری تغییر نمی‌دهد.
- `MultilingualTestStrings` رشته‌های نمونه‌ی فارسی، فارسی/انگلیسی مخلوط، اعداد فارسی، عربی و انگلیسی را برای تست‌ها فراهم می‌کند.

## بررسی RTL/LTR (Checklist)

- [x] تشخیص زبان RTL/LTR (Edit Mode)
- [x] شکل‌دهی RTL با `RTLSupport.FixRTL` برای فارسی/عربی/متن مخلوط/اعداد
- [x] حفظ متن اصلی در `RTLTextMeshPro.OriginalText`
- [x] اعمال Alignment/جهت، Font rule و Fallback chain
- [x] آینه‌کردن عناصر و آیکون‌های جهت‌دار و جابه‌جایی Navigation صریح
- [ ] بررسی بصری پیوستگی حروف، علائم نگارشی، شکست خط و ترتیب نمایش روی دستگاه/Play Mode (نیازمند بررسی جداگانه)

## Editor Authoring

- تب Localization در پنجره‌ی `Ghomash/GameKit/Stage 10/Tutorial, Dialogue & Localization Authoring` نمای کلی زبان‌ها/کلیدها/مقادیر و ویرایش صریح در Inspector را نشان می‌دهد.
- `Validate All` کلیدهای مورد نیاز Tutorial/Dialog را از Assetها جمع می‌کند و نبود کلید یا ترجمه را بدون تغییر یا بازنویسی خودکار ترجمه‌ها گزارش می‌کند (`Stage10_AuthoringValidationReport.json`).

## محدودیت‌ها

- رندر واقعی گلیف/شکست خط و تغییر زبان در Play Mode/دستگاه باید بصری تأیید شود؛ Edit Mode فقط داده، شکل‌دهی، اتصال رویدادها و چیدمان را تست می‌کند.
- Fallbackها نباید Asset فونت مشترک را در Runtime تغییر دهند؛ پیکربندی زنجیره‌ی Fallback روی Font Asset/TMP Settings انجام می‌شود.
