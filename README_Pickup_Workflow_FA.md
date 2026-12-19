# ساخت نمونهٔ برداشت آیتم از توضیح فارسی
Assets را با پروژهٔ میزبان ادغام کنید. برای انتخاب دارایی از توضیح فارسی، پوشهٔ پکیج گرافیکی را با scope مشخص کنید. scan کاتالوگ را قبل از انتخاب به‌روز می‌کند.
```
python Tools/gdk_pickup_plan.py --unity "<Unity>" --project "<Project>" --out plan-01 plan --brief "آیکن کریستال سبز" --scope Assets/MyPack --scene Assets/GameKit/AI/CrystalPickup.unity --scan
python Tools/gdk_pickup_plan.py --unity "<Unity>" --project "<Project>" --out apply-01 apply --plan plan-01/PickupPlan.json
```
PickupPlan.json نتایج انتخاب‌شده و شواهد کاتالوگ را دارد. کنار انتخاب تصویر می‌توان عبارت و دامنهٔ جست‌وجوی صدا و افکت را با گزینه‌های sound-query، sound-scope، effect-query و effect-scope تعیین کرد. apply شناسه‌های طرح را دوباره پیش‌نمایش می‌کند، صحنه را می‌سازد و ارجاع‌های آن را با طرح تطبیق می‌دهد. دامنهٔ این ابزار نمونهٔ برداشت یک آیتم با Gateway موجود است. brief عبارت جست‌وجوی ظاهر آیتم است. پیش‌نیازهای CLI در README_Batch_FA.md آمده‌اند.
