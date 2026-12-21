---
name: gdk-ai-context-export
description: Export a structured project context for an AI agent or Unity MCP client
inputs: project definition, AssetCatalog, TemplateLibrary
outputs: GDK_AI_PROJECT_CONTEXT.json
risk: low
---
# خروجی زمینه پروژه برای AI

## مراحل

1. Project Definition را پیدا کن.
2. Asset Catalog و Template Library را به‌روزرسانی کن.
3. Quality Gate را اجرا کن.
4. منوی `Ghomash/GDK/AI & Automation/Export Project Context` را اجرا کن.
5. فایل JSON خروجی را بخوان و قبل از هر تغییر، Asset، Template و خطاهای Validation را بررسی کن.

## قواعد

- Asset یا Template ناموجود را به‌عنوان انتخاب قطعی اعلام نکن.
- خطاهای Quality Gate را قبل از تولید Scene یا Prefab حل کن.
- برای هر عملیات، mode و risk ثبت کن.
