# ۲۱ — هوش Asset نسخه ۲ (مرحله ۱۵)

کد در `Assets/GDK/GameKit/Editor/Stage15/AssetIntelligenceV2.cs` است و روی `AssetCatalog` فعلی کار می‌کند. این کد پروژه را دوباره اسکن نمی‌کند و `AssetScanReport.json` قدیمی را تغییر نمی‌دهد.

## جست‌وجوی هوشمند

```csharp
List<SmartSearchHit> hits = AssetIntelligenceV2.Search(catalog, "gem icon", new SmartQueryOptions
{
    typeFilter = "Sprite",   // خالی = بدون فیلتر
    domain = "",
    style = "",
    referencedOnly = false,
    excludeDuplicates = false,
    unusedOnly = false,
    minScore = 0f,
    limit = 20
});
```

- تمام واژه‌های جست‌وجو باید در نام، path، tag، note، recommendedUse، نوع یا domain/style پیدا شوند.
- امتیاز هر مورد جمع می‌شود و `reason` دلیل امتیاز را می‌گوید.
- نتیجه بر اساس امتیاز، سپس path مرتب می‌شود.
- فیلتر نوع دقیق است: `typeFilter = "Audio"` فقط Audio برمی‌گرداند.

## تحلیل و گزارش

```csharp
AssetIntelligenceSnapshot snapshot = AssetIntelligenceV2.Analyze(catalog);
AssetIntelligenceV2.WriteReport(snapshot); // Assets/GameKit/AI/AssetIntelligenceReport.json
```

گزارش شامل شمارش نوع‌ها، تعداد گروه‌های تکراری بر اساس `contentFingerprint`، تعداد Assetهای دارای key و هشدارهای کیفیت است. این تحلیل فقط خواندنی است؛ فهرست تکراری‌ها یا Assetهای بدون ارجاع دستور حذف نیست.
