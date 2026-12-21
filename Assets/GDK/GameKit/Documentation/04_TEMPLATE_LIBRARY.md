# کتابخانه‌ی Template

## Templateهای اولیه

از منوی `Ghomash/GDK/Templates/Create Standard Template Library` این Templateها ایجاد می‌شوند.

- Main Menu
- HUD
- Shop
- Inventory Grid
- Item Detail
- Dialog و Confirmation
- Loading، Empty و Error State
- Reward Feedback

هر Template شامل شناسه، نسخه، نوع، توضیح، Tag، Serviceهای موردنیاز، پشتیبانی RTL و Safe Area است. Prefab واقعی بعد از انتخاب Asset و ساخت UI در Reference مربوط قرار می‌گیرد.

## قواعد انتخاب

AI ابتدا نوع Feature را تعیین می‌کند، سپس با `TemplateLibrary.Search` گزینه‌های سازگار را پیدا می‌کند و در خروجی خود Template ID، وابستگی‌ها و Assetهای موردنیاز را گزارش می‌دهد.
