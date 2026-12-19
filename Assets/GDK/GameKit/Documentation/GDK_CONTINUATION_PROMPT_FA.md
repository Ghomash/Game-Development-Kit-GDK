# Prompt ادامه‌ی توسعه‌ی GDK

تو در حال توسعه‌ی یک Game Development Kit برای Unity هستی. ساختار فعلی شامل Runtime، Editor، Template Library، Asset Intelligence، UI Templateها، Currency، Inventory، Shop، Save، Feedback، Localization، QuestService، InputService، SceneFlow، Music و Pooling است.

هدف این پروژه ساخت یک زیرساخت قابل استفاده برای تولید بازی‌های آفلاین و Vertical Slice است. منطق بازی باید از داده‌ها جدا باشد و داده‌ها با ScriptableObject، Template Library و Odin Inspector قابل مدیریت باشند.

## وضعیت پیاده‌سازی

- UI Templateهای تعاملی برای Currency، Inventory، Shop و Reward
- Demo Scene تعاملی
- AI Template Manifest با قرارداد ورودی، خروجی، وابستگی، رویداد و خطا
- Odin Inspector و Serializer در پروژه
- Databaseهای Item، Enemy، Quest، Skill و Character
- Balance Configuration
- QuestService با وضعیت، هدف چندمرحله‌ای، پاداش و Quest Chain
- GameKitInputService
- GameKitSceneFlowService با Async Loading
- GameKitMusicService با Playlist
- GameKitPoolService با Prewarm، Max Size و Release

## کارهای اولویت‌دار باقی‌مانده

1. اتصال Quest به Event Bus و ساخت Objectiveهای Event-Driven
2. ساخت Progression کامل شامل Skill Tree، Unlock، Achievement، Perk و Reward Track
3. Save Versioning، Migration، Backup و Idempotent Rewards
4. Validation Dashboard با Odin Inspector
5. تکمیل Data Model برای Drop Table، Loot Table، Difficulty، Weapon و Armor
6. Input Rebinding، Touch، Gamepad و چند Control Scheme
7. Scene Stack، Loading Screen، Checkpoint، Unload و Addressables
8. Audio Mixer، Crossfade، Ambient Zone و Volume Profile
9. Pool Reset Interface، آمار Active و Available و Poolهای UI و VFX
10. تست‌های EditMode و PlayMode برای همه‌ی سیستم‌های اصلی

## قواعد توسعه

- از کد موجود استفاده کن و APIهای فعلی را نشکن.
- داده‌ها را در ScriptableObject نگه دار.
- وابستگی‌های Template را در TemplateDefinition ثبت کن.
- برای Odin از آن در Editor و Inspector استفاده کن و Runtime را به Odin وابسته نکن.
- هر سیستم باید رویداد، Validation، Save Contract و Failure Mode داشته باشد.
- هر قابلیت جدید باید در Demo Scene قابل آزمایش باشد.
- بعد از هر مرحله ZIP سالم، مستندات و گزارش تغییرات تولید کن.
- پیش از ادعای تکمیل، کد را از نظر ساختار، وابستگی و خطاهای کامپایل بررسی کن.
