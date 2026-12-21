# سیستم AI Skill و Unity MCP

## اجزای پیاده‌سازی‌شده

- `GameKitAiOperation` با modeهای Plan، DryRun و Execute
- سطح ریسک Low، Medium و High
- `GameKitAiWorkflow` برای ثبت عملیات و Audit Record
- Exporter زمینه پروژه در `GDK_AI_PROJECT_CONTEXT.json`
- Skillهای AI برای خروجی Context، Quality Gate و Vertical Slice

## ابزارهای Editor

```text
Ghomash/GDK/AI & Automation/Export Project Context
Ghomash/GameKit/Validate Quality Gate
Ghomash/GDK/QA & Validation/Project/Export Quality Gate Report
```

فایل Context شامل نسخه Package، شناسه پروژه، Asset IDها، Template IDها، Skillهای موجود، خطاها و Warningهای Validation است. این فایل قرارداد ورودی برای AI یا Unity MCP است.

## قرارداد عملیات

هر عملیات باید شناسه، Action، Target، Mode و Risk داشته باشد. AI ابتدا Plan، سپس DryRun و در پایان Execute را انجام می‌دهد. عملیات High Risk فقط در Build Debug قابل اجراست و باید در Audit ثبت شود.
