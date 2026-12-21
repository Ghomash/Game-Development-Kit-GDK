# سیستم UI و Templateهای قابل تولید

## قابلیت‌های پیاده‌سازی‌شده

- Tokenهای رنگ برای Primary، Secondary، Success، Error و Background
- Font و Sprite مشترک در `UITheme`
- تنظیمات spacing، corner radius، animation duration، RTL و Safe Area
- `UIThemeElement` برای اعمال Theme روی Graphic و TextMeshPro
- `UIStateView` برای حالت‌های Normal، Loading، Empty، Error و Disabled
- اتصال UI به Localization در `InventoryItemView` و `ShopItemView`
- فعال و غیرفعال‌شدن خرید بر اساس وضعیت واقعی Currency و Inventory

## روش استفاده

روی یک UI Graphic یا TMP Text، `UIThemeElement` را اضافه کن و Token رنگ را انتخاب کن. برای پنل‌هایی که چند حالت دارند، State Objectها را در `UIStateView` قرار بده. تغییر Theme از طریق `UIThemeSystem.SetTheme` به‌صورت خودکار به عناصر فعال اعلام می‌شود.

تمام Templateهای UI باید Safe Area، حالت Loading و Error، متن قابل ترجمه و Feedback قابل اتصال داشته باشند.

## Functional UI templates

Use `Ghomash/GDK/Templates/UI/Create Functional UI Templates` from the Unity Editor. The command creates four prefabs under `Assets/GameKit/UI/Templates`.

- `CurrencyHudTemplate` listens to `CurrencySystem.Changed` and updates balances immediately.
- `InventoryScreenTemplate` builds item cards, shows stack counts and displays item details on selection.
- `ShopScreenTemplate` builds buy cards, disables unavailable offers and refreshes after a purchase.
- `RewardPopupTemplate` provides a reusable animated reward confirmation screen.

Every generated button has hover, click and feedback hooks. The templates use the registered LocalizationManager when a localization key is available.
