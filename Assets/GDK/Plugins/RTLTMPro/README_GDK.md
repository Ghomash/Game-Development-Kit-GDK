# RTLTMPro — مستندات وابستگی

## نقش

`RTLTMPro` جایگزین و Extension برای TextMeshPro است تا متن فارسی، عربی و زبان‌های راست‌به‌چپ با شکل‌دهی حروف، اتصال حروف، ترتیب راست‌به‌چپ، اعداد و Rich Text درست نمایش داده شود.

## اسمبلی‌ها

- Runtime: `RTLTMPro` با Reference به `Unity.TextMeshPro`.
- Editor: `RTLTMPro-Editor` با Inspector و Default Controls.
- Tests: `RTLTMPro-Tests` برای تست‌های Editor.

## کلاس‌های اصلی

- `RTLTextMeshPro`: Component دوبعدی برای UI.
- `RTLTextMeshPro3D`: Component سه‌بعدی.
- `RTLSupport`: آماده‌سازی متن و ترتیب‌دهی RTL.
- `GlyphFixer`, `LigatureFixer`, `TashkeelFixer`: اصلاح Glyph، حروف پیوسته و اعراب.
- `RichTextFixer`: حفظ و پردازش Tagهای TMP.
- `TextUtils`, `Char32Utils`, `FastStringBuilder`: ابزارهای کمکی پردازش متن.
- `Types/*`: جدول حروف عربی، فارسی، اعداد و کاراکترهای خاص.

## روش استفاده

1. Font Asset مناسب TMP و Fallback را وارد کنید.
2. روی عنصر UI به‌جای `TMP_Text` از `RTLTextMeshPro` استفاده کنید.
3. متن یا کلید Localization را تنظیم کنید.
4. بعد از تغییر متن، Component باید متن را Refresh کند.
5. برای متن‌های دارای `<b>`, `<color>`, `<sprite>` و Tagهای مشابه، رفتار Rich Text را با Test Scene بررسی کنید.

## اتصال با GameKit

`LocalizedText` در GameKit می‌تواند مقدار را به Component متن بدهد. Language باید از `LocalizationManager` یا `PlayerSettingsSystem` تغییر کند. Font و Fallback را در `UITheme` یا Prefab UI مرکزی قرار دهید تا همه‌ی Sceneها از تنظیم واحد استفاده کنند.

## نکات آزمون

متن فارسی، عربی، انگلیسی، اعداد فارسی/لاتین، URL، ایموجی، اعراب و Rich Text را در رزولوشن‌های مختلف بررسی کنید. این بسته فقط نمایش متن را حل می‌کند و ترجمه، جدول محتوا یا ذخیره‌ی زبان را انجام نمی‌دهد.
