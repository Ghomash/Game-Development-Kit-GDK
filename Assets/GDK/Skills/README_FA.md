# کتابخانه Skillهای GDK

این پوشه قراردادهای عملیاتی برای هوش مصنوعی توسعه بازی است. هر `SKILL.md` یک وظیفه قابل فراخوانی را تعریف می‌کند و باید پیش از تغییر صحنه، Prefab، شیدر، UI یا افکت خوانده شود.

## منابع

- [Unity-Technologies/skills](https://github.com/Unity-Technologies/skills) — **فایل‌های رسمی در `UnityOfficial/` کپی شده‌اند** (شاخه `main`، دسامبر ۲۰۲۶).
- [Besty0728/Unity-Skills](https://github.com/Besty0728/Unity-Skills) — فقط ایده‌ها بررسی شده؛ فایل کپی نشده.
- [IvanMurzak/Unity-MCP](https://github.com/IvanMurzak/Unity-MCP) — فقط ایده‌ها بررسی شده؛ فایل کپی نشده.

## پوشه UnityOfficial

کل ۳۷ اسکیل مخزن رسمی Unity در `UnityOfficial/<skill-name>/` هست. هر اسکیل یک `SKILL.md` دارد و در صورت نیاز `references/`، `scripts/` و `SECURITY.md`.

اسکیل‌های اصلی برای GDK:

| نیاز | Skill |
|---|---|
| اتصال به ادیتور و اجرای دستور | `unity-cli/` |
| کار با Pipeline | `unity-pipeline/` |
| ساخت UI | `create-ui/` |
| ساخت چرخه بازی | `build-live-game/` |
| بازی چندنفره | `build-multiplayer-game/` |
| صدا | `optimize-audio/`, `route-audio-to-mixer-groups/` |
| Sprite و Atlas | `sprite-editor/`, `manage-sprite-atlas/`, `sprite-segment-3x3grid/` |
| URP و Post-processing | `migrate-birp-to-urp/`, `urp-postprocessing/` |
| بسته‌ها | `unity-package-management/` |
| خرید درون‌برنامه | `implement-in-app-purchases/` |
| اعلان و تلمتری | `instrument-game-telemetry/` |

مجوز: `UnityOfficial/LICENSE_Unity_Skills.md` (Unity Companion License).

## تغییر نسبت به مخزن اصلی

فایل‌هایی که Unity آن‌ها را کامپایل یا اجرا می‌کرد، پسوند `.txt` گرفته‌اند:

- `*.cs` → `*.cs.txt`
- `*.sh` → `*.sh.txt`
- `*.hlsl` → `*.hlsl.txt`

دلیل: هر فایل `.cs` زیر `Assets/` به‌صورت خودکار کامپایل می‌شود. کدهای نمونهٔ اسکیل‌ها به پکیج‌های نصب‌نشده وابسته‌اند و پروژه را با خطا روبه‌رو می‌کردند. محتوا دست‌نخورده است؛ فقط پسوند عوض شده.

متن اسکیل‌ها انگلیسی است، همان‌طور که در مخزن اصلی بود. خلاصه‌های فارسی قبلی در `build-live-game/README_FA.md` و `create-ui/README_FA.md` نگه داشته شده‌اند.

## اسکیل‌های اختصاصی GDK

| نیاز | Skill |
|---|---|
| Feel و DOTween | `GDK/feel-feedback/SKILL.md` |
| Shop و Inventory | `GDK/ui-shop-inventory/SKILL.md` |
| Asset و Template | `GDK/asset-template-selection/SKILL.md` |
| اتصال هوش مصنوعی به Unity | `Integration/unity-mcp-bridge/SKILL.md` |
| کنترل ریسک و rollback | `Community/unityskills-governance/SKILL.md` |
| خروجی زمینه پروژه برای AI | `GDK/ai-context-export/SKILL.md` |
| Quality Gate | `GDK/quality-gate/SKILL.md` |
| Vertical Slice | `GDK/vertical-slice/SKILL.md` |
| صحنه و Prefab (خلاصه GDK) | `UnityOfficial/scene-prefab-workflow/SKILL.md` |
| شیدر و متریال (خلاصه GDK) | `UnityOfficial/shader-material-workflow/SKILL.md` |

## مسیر انتخاب Skill

1. درخواست بازی را به قابلیت تبدیل کن.
2. Assetها و نسخه Unity را از `GameKit/Documentation` بخوان.
3. اسکیل مرتبط را از جدول بالا بخوان.
4. تغییرات را در یک batch کوچک اعمال کن.
5. تست، screenshot و گزارش تغییرات تولید کن.

## توجه

این پوشه زیر `Assets/` است. Unity فایل‌های `.md` را به‌عنوان متن می‌شناسد و آن‌ها را در Build نمی‌گذارد. ولی عامل‌های AI این پوشه را به‌طور خودکار نمی‌خوانند؛ مسیر استاندارد آن‌ها `.claude/skills` یا `.agents/skills` در ریشهٔ پروژه است.
