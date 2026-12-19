# Validation و Quality Gate

## بررسی‌های اصلی

- وجود و یکتایی GameKitProjectDefinition
- اتصال Localization، UI Theme، Audio، Feedback و Feature Flags
- وجود AssetCatalog و TemplateLibrary
- IDهای تکراری یا خالی در Asset، Template، Audio و Feedback
- Referenceهای مفقود در AssetCatalog
- Level ID و Scene Name
- وجود GameKitRoot Prefab
- خالی‌بودن Catalogها به‌عنوان Warning

## خروجی

`GameKitValidationReport` شامل زمان، تعداد Error، تعداد Warning، Code، Message و Path است. با منوی `Export Quality Gate Report` در مسیر زیر ذخیره می‌شود.

```text
Assets/GameKit/AI/ValidationReport.json
```

Error تحویل Feature را متوقف می‌کند. Warning باید در گزارش Feature ثبت یا رفع شود.
