# ۲۶ — بسته‌بندی و نسخه‌بندی

## شناسه‌ی بسته

`Assets/GDK/GameKit/package.json`:

- `name`: `net.ghomash.gdk`
- `version`: `1.3.0`
- `unity`: `6000.6`، `unityRelease`: `4f1`
- وابستگی‌های اعلام‌شده: `com.unity.inputsystem`، `com.unity.ugui`، `com.unity.2d.sprite`

## چه چیزی وارد بسته‌ی انتشار شود

- `Assets/GDK/GameKit/` (کد Runtime، Editor، مستندات، Skills، Integrations)
- `Assets/GDK/Plugins/` فقط اگر مجوز پخش دارند
- `Assets/GDK/Assets/` فقط منابعی که مجوزشان روشن است

## چه چیزی نباید وارد بسته شود

- `Builds/`، `Library/`، `Temp/`، `Logs/`، `.vs/`، `UserSettings/`
- `Backups/` و فایل‌های zip قدیمی
- فایل‌های `.csproj` و `.slnx` ریشه که Unity دوباره می‌سازد
- فایل‌های ذخیره‌ی محلی و گزارش‌های شخصی

## مجوزها

فقط `Assets/GDK/Skills/THIRD_PARTY_NOTICES.md` و مجوز Skills موجود است. برای پلاگین‌های `DOTween`، `Feel`، `RTLTMPro`، `AllIn1SpriteShader` و `Camera Filter Pack` باید متن مجوز و اجازه‌ی پخش بررسی و به بسته اضافه شود.

## نسخه‌بندی

نسخه‌ی بسته، `CHANGELOG.md` و مستندات باید با هم به‌روز شوند. هیچ tag یا publish بدون درخواست صریح انجام نمی‌شود.
