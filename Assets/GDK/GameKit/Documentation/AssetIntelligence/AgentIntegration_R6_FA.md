# GDK Asset Intelligence Studio — Release 6: Agent Integration

## هدف
اتصال عامل‌های خارجی GDK به کاتالوگ تأییدشده Asset Intelligence، بدون ایجاد TCP listener و بدون اجازه تغییر مستقیم فایل‌های پروژه.

## معماری ارتباط
ارتباط از طریق صف فایل محلی در مسیر زیر انجام می‌شود:

```text
ProjectSettings/GDK/AssetIntelligence/agent_gateway/
├── inbox/       # درخواست‌های JSON عامل
├── outbox/      # پاسخ‌های JSON یونیتی
└── gateway_status.json
```

Unity Editor باید باز باشد. پس از Scan تازه، ساخت و انتشار Agent Catalog و تأیید Retrieval، تب Agent Gateway را باز کرده و Start local Agent Gateway را بزنید. سرویس در EditorApplication.update درخواست‌ها را بررسی می‌کند.

## قرارداد درخواست
هر درخواست یک فایل `req-<32 hex>.json` با حداکثر اندازه 64 KiB است:

```json
{
  "requestId": "32-character-hex-id",
  "action": "search",
  "query": "stylized fire spell",
  "limit": 20,
  "includeUnapproved": false
}
```

پاسخ با همان شناسه در `outbox/res-<id>.json` نوشته می‌شود و شامل status، پیام، زمان، امضای کاتالوگ و JSON نتیجه است.

## عملیات مجاز
- `capabilities`: فهرست عملیات و نسخه قرارداد.
- `search`: جست‌وجوی متنی/مفهومی بر کاتالوگ منتشرشده (جست‌وجوی معنایی در صورت فعال بودن embedding از طریق CLI فاز 5 در دسترس است).
- `groups`: خانواده‌ها و اعضای قابل مشاهده.
- `get_asset`: دریافت اطلاعات Asset با شناسه دقیق.
- `similar`: پیشنهاد دارایی‌های مشابه با objectKey دقیق.
- `validate_asset`: اعتبارسنجی مجدد هویت Unity و Hash منبع.

تمام عملیات فقط خواندنی هستند. هیچ عملیات import، create، delete، move، rename، edit یا اجرای اسکریپت Asset در Gateway وجود ندارد.

## سیاست اعتماد
- به‌صورت پیش‌فرض فقط Assetهای `approved` برگردانده می‌شوند.
- عامل باید صریحاً `--include-unapproved` را برای Draft و Needs Review درخواست کند.
- Assetهای `rejected` هیچ‌گاه برگردانده نمی‌شوند.
- هر درخواست در Unity با Fresh scan، امضای کاتالوگ، Scope فعال، GUID، localId، مسیر و dependency hash کنترل می‌شود.
- `get_asset` و `validate_asset` شیء دقیق را با DiscoveryScanner.Resolve باز می‌کنند؛ اگر هویت یا منبع تغییر کرده باشد، درخواست رد می‌شود.
- پاسخ کاتالوگ یک Snapshot است. عامل پیش از هر اقدام اجرایی باید `validate_asset` را دوباره فراخوانی کند.

## اجرای Client
از ریشه پروژه Unity:

```bash
python Tools/GDK/agent_gateway.py --project . capabilities
python Tools/GDK/agent_gateway.py --project . search "stylized fire spell" --limit 10
python Tools/GDK/agent_gateway.py --project . groups
python Tools/GDK/agent_gateway.py --project . similar OBJECT_KEY --limit 8
python Tools/GDK/agent_gateway.py --project . get_asset OBJECT_KEY
python Tools/GDK/agent_gateway.py --project . validate_asset OBJECT_KEY
```

برای مشاهده Draft و Needs Review:

```bash
python Tools/GDK/agent_gateway.py --project . --include-unapproved search "fire effect"
```

CLI تا 30 ثانیه منتظر Unity می‌ماند (قابل تنظیم با `--timeout`). درخواست timeout شده ممکن است بعداً در Unity پردازش شود؛ در صورت timeout، قبل از ارسال مجدد، پوشه outbox را بررسی کنید.

## اتصال به Agentها
در GDK AI Gateway/Router یک Tool Adapter با این قرارداد ثبت کنید:
- Input: action + query/objectKey + optional filters.
- Transport: نوشتن درخواست در inbox و انتظار برای پاسخ هم‌شناسه در outbox.
- Output: JSON پاسخ.
- Permissions: read-only.
- Approval: هرگونه تغییر پروژه باید از ابزارهای جداگانه و با تأیید کاربر انجام شود.

نمونه Python `agent_gateway.py` یک client مرجع است؛ هنوز اتصال خودکار به Router داخلی GDK انجام نشده، چون سورس/قرارداد AI Gateway اصلی در بسته R5 موجود نبود. فاز 6 یک پل عملیاتی و قرارداد قابل اتصال فراهم می‌کند، نه ادعای اتصال به کد داخلی‌ای که در این بسته وجود ندارد.

## تست
از ریشه پروژه:

```bash
python Tools/GDK/test_agent_gateway.py
```

در Unity نیز ابتدا Retrieval را Build & publish کنید، سپس Gateway را Start کنید و فرمان `capabilities` را از ترمینال اجرا کنید.
