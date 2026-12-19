# مشخصات کتابخانه‌ی Templateهای قابل تولید با AI

## هدف

Templateها باید قطعات قابل استفاده‌ی مجدد برای ساخت سریع بازی باشند. هر Template باید ظاهر، ساختار UI، اتصال داده و قرارداد ورودی مشخص داشته باشد.

## خانواده‌های Template

| خانواده | نمونه‌ها |
|---|---|
| Bootstrap | `GameKitRoot`, `Loading`, `MainMenu` |
| Navigation | `ScreenStack`, `TabMenu`, `BottomNavigation`, `Popup` |
| Economy | `CurrencyBar`, `EnergyBar`, `RewardPopup`, `DailyReward` |
| Shop | `ShopScreen`, `ShopOfferCard`, `PurchaseConfirm`, `RewardedOffer` |
| Inventory | `InventoryScreen`, `ItemGrid`, `ItemDetail`, `EquipPanel` |
| Progression | `LevelMap`, `LevelCard`, `StarResult`, `XPBar` |
| Mission | `MissionList`, `MissionCard`, `MissionReward` |
| Tutorial | `TutorialOverlay`, `PointerHint`, `StepPopup` |
| Gameplay HUD | `HealthBar`, `Timer`, `Score`, `Combo`, `Pause` |
| Feedback | `Toast`, `FloatingText`, `HitMarker`, `RewardBurst` |
| Social | `Profile`, `Leaderboard`, `Inbox`, `Notification` |
| Settings | `AudioSettings`, `LanguageSettings`, `VibrationSettings` |

## قرارداد هر Template

هر Template باید دارای این اطلاعات باشد.

- Template ID
- نسخه
- سبک بصری
- Screen یا Prefab اصلی
- Scriptهای متصل
- ورودی‌های داده
- خروجی Eventها
- GameKit Serviceهای موردنیاز
- Assetهای تصویری
- Font و RTL Support
- Feedback Cueهای استفاده‌شده
- Tweenهای استفاده‌شده
- وضعیت Responsive و Safe Area
- نمونه‌ی Demo
- محدودیت‌های استفاده

## نمونه‌ی Template Shop

```text
Template ID: ui.shop.standard.v1
Required Services: ShopSystem, CurrencySystem, InventorySystem
Inputs: ShopDefinition, CurrencyDefinition, UITheme
Outputs: PurchaseRequested, PurchaseSucceeded, PurchaseFailed
Feedback: shop_purchase, ui_button_error
Animation: popup_open, item_purchase, currency_change
Optional: RewardedAdOffer
```

## نمونه‌ی Template Inventory

```text
Template ID: ui.inventory.grid.v1
Required Services: InventorySystem
Inputs: ItemDefinition list, UITheme, LocalizationTable
Outputs: ItemSelected, ItemUsed, ItemEquipped
Feedback: item_select, item_use, item_equip
Shader Options: outline, rarity_glow
```

## قواعد تولید Template

- Template باید مستقل از محتوای یک بازی باشد.
- داده باید از ScriptableObject یا ViewModel وارد شود.
- متن مستقیم داخل Prefab قرار نگیرد.
- رنگ و Font از `UITheme` دریافت شود.
- تغییر زبان با `LocalizedText` پشتیبانی شود.
- Animation به DOTween و Feedback به Cue متصل شود.
- Template باید Demo Scene و Test Checklist داشته باشد.
