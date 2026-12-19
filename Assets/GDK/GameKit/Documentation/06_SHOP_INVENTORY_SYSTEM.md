# Shop و Inventory

## Inventory

`InventorySystem` اکنون علاوه بر `Add` و `Remove` از این APIها پشتیبانی می‌کند.

- `FindDefinition`
- `CanAdd`
- `TryAdd`
- `GetItemIds`

`ItemDefinition` شامل Display Name، Description، Category، Icon، Rarity و Maximum Stack است. `TryAdd` ظرفیت Stack را بررسی می‌کند.

## Shop

`ShopOffer` اکنون محدودیت خرید، Icon و Maximum Purchases را پشتیبانی می‌کند. `ShopSystem` این APIها را ارائه می‌دهد.

- `CanBuy`
- `TryBuy`
- `GetPurchaseCount`
- `Buy` برای سازگاری با کد قبلی

نتیجه‌ی خرید با `ShopTransactionResult` اعلام می‌شود. علت شکست می‌تواند Invalid Offer، Already Purchased، Purchase Limit، Missing Currency یا Inventory Full باشد.

## رویدادهای UI

`ShopItemView` وضعیت Button را با Currency، محدودیت خرید و ظرفیت Inventory هماهنگ می‌کند. عنوان Item و Offer در صورت وجود Localization Manager از کلید ترجمه خوانده می‌شود.

## Save

Purchase Countهای Shop به Save State اضافه شده‌اند و Stateهای قدیمی که فقط `purchasedOneTimeOffers` داشتند همچنان قابل خواندن هستند.
