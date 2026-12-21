# Vertical Slice

## جریان آماده‌شده

Demo Scene با منوی `Ghomash/GDK/Samples & Demos/Create Demo Scene` ساخته می‌شود و شامل این مسیر است.

```text
دریافت ارز
   ↓
دریافت آیتم
   ↓
خرید آیتم از Shop
   ↓
نمایش وضعیت Inventory و Currency
   ↓
اجرای Feedback و Audio
   ↓
ذخیره و بارگذاری وضعیت
```

## داده‌های نمونه

Project Template اکنون DemoItem، DemoShop، DemoOffer و مقدار اولیه 500 سکه را می‌سازد. Demo Scene دکمه‌های Currency، Collect Item، Buy Item، XP، Save، Load و Feedback دارد.

## سناریوهای تست

1. دریافت سکه و آیتم
2. خرید Demo Offer با ارز کافی
3. شکست خرید در کمبود ارز
4. نمایش تعداد آیتم در Inventory
5. Save و Load پس از تغییر وضعیت
6. اجرای Feedback بعد از خرید موفق یا ناموفق
7. اجرای Quality Gate و Export Context
