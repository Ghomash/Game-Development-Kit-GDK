---
name: gdk-unity-mcp-bridge
source: IvanMurzak/Unity-MCP
---
# پل اتصال عامل به Unity

اتصال پروژه، نسخه Unity و صحنه فعال را بررسی کن. سپس با query، ویرایش Scene/Prefab، اجرای C# محدود، تست EditMode/PlayMode و screenshot کار کن. داده‌ها را فیلتر کن، وضعیت هر عملیات را قبل از عملیات بعدی بررسی کن و برای ابزارهای سفارشی GDK قرارداد ورودی، خروجی، خطا و سطح ریسک تعریف کن.

هر عملیات باید این فیلدها را داشته باشد.

```json
{
  "id": "operation-id",
  "action": "create_prefab",
  "target": "Assets/Game/Prefabs/Player.prefab",
  "mode": "plan",
  "risk": "medium"
}
```

در حالت `plan` فقط اثر عملیات را توضیح بده. در حالت `dry-run` ورودی‌ها و وابستگی‌ها را اعتبارسنجی کن. در حالت `execute` تغییر را اعمال و نتیجه را در گزارش ثبت کن. عملیات حذف و تغییر گسترده Prefab باید ریسک بالا داشته باشد.
