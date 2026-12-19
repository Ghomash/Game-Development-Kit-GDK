# Rune Cascade — گزارش مینی‌گیم جدید GDK

تاریخ: ۱۸ دسامبر ۲۰۲۶ — نسخه Unity: **6000.6.4f1**

## ۱. خلاصه

«Rune Cascade» یک مینی‌گیم پازل تطبیق و آبشاری (match / connected-pop) است و با GemRush (واکنش سریع) و MemoryMatch (جفت کارت) تفاوت دارد. بازیکن گروه‌های **۲ رونی یا بیشتر** از یک نوع را با یک ضربه می‌ترکاند، خانه‌های خالی جمع می‌شوند، رونی‌های جدید از بالا می‌ریزند و اگر بعد از ریزش گروهی **۴ رونی یا بیشتر** تشکیل شود، خودکار می‌ترکد و کمبو می‌سازد. هدف رسیدن به امتیاز هدف قبل از تمام‌شدن حرکت‌هاست.

- صحنه: `Assets/GameKit/Scenes/RuneCascade.unity`
- ذخیره پیش‌فرض دمو: اسلات **12** (اسلات اصلی 0 هرگز دست‌کاری نشد)
- ارز: `rune.coins` — پاداش برد: ۴۰ سکه
- مأموریت: `rune_cascade.clear_runes` — پاک‌کردن ۳۰ رونی، پاداش ۵۰ سکه
- دستاورد: `rune_cascade.first_win` — اولین برد، پاداش ۲۰ سکه
- شناسه تراکنش پاداش برد: `rune_cascade:win:<wins>`

## ۲. قوانین و امتیازدهی

| مورد | مقدار |
| --- | --- |
| ابعاد صفحه | ۷×۷ |
| تعداد نوع رونی | ۵ |
| حرکت شروع | ۱۵ |
| امتیاز هدف | ۳۰۰ |
| شرط برد | پس از پایان حرکت‌ها، امتیاز ≥ هدف |
| شرط باخت | پایان حرکت‌ها با امتیاز کمتر از هدف |

- ضربه روی یک رونی، گروه متصل (۴-جهته) هم‌نوع آن را پاک می‌کند و **۱ حرکت** مصرف می‌شود.
- ضربه روی رونی تک، حرکت مصرف نمی‌کند و بازخورد «Need 2 or more connected runes» می‌دهد.
- امتیاز هر ترکیدن: `تعداد رونی × ۱۰ × کمبو`
- کمبو: ترکیدن دستی با x1 شروع می‌شود؛ هر موج آبشاری خودکار، کمبو را یکی بالا می‌برد (x2، x3، …).
- پس از هر ترکیدن: ریزش به پایین + پر شدن از بالا؛ سپس بررسی گروه ۴+ برای موج بعدی.
- اگر صفحه هیچ گروه ۲+ نداشته باشد، به‌صورت خودکار **reshuffle** می‌شود.
- صفحه در حال حل‌شدن (busy) ورودی نمی‌پذیرد؛ کلیک تکراری و سریع بی‌اثر است.

## ۳. کنترل

- کلیک/لمس روی خانه رونی = ترکاندن گروه متصل.
- دکمه **Play Again** در پنل نتیجه = شروع دور جدید.
- دکمه **Claim +50** در پنل نتیجه = دریافت پاداش مأموریت (وقتی ۳۰/۳۰ آماده است).

## ۴. اتصال به سرویس‌های GDK

| سرویس | استفاده |
| --- | --- |
| `CurrencySystem` | خواندن/نمایش `rune.coins` و پاداش‌ها |
| `SaveSystem` | ذخیره `RuneCascadeState` با کلید `rune_cascade` + اسلات دمو ۱۲ |
| `RewardGrantService` | پرداخت پاداش برد با کلید تراکنش یکتا (جلوگیری از پرداخت تکراری) |
| `MissionSystem` | گزارش پاک‌شدن رونی‌ها و Claim پاداش مأموریت |
| `AchievementSystem` | باز کردن `rune_cascade.first_win` در اولین برد |
| `AnalyticsService` | رویدادهای `rune_cascade_started`، `rune_cascade_won`، `rune_cascade_lost`، `rune_cascade_mission_claimed` |
| `AudioManager` + `AudioCue` | صداهای pop / cascade / miss / win |
| `FeedbackManager` + `FeedbackCue` + `FeelService` | بازخورد لمسی/لرزشی موج آبشاری |
| DOTween | انیمیشن spawn، ریزش، ترکیدن و UI |

> نکته پیاده‌سازی: ماژول `DOAnchorPos` در اسمبلی Runtime در دسترس نبود؛ برای جابه‌جایی `anchoredPosition` از `DOTween.To(getter, setter, …)` استفاده شده است.

## ۵. فایل‌های اصلی

### Runtime
- `Assets/GDK/GameKit/Runtime/MiniGame/RuneCascadeGame.cs` — منطق کامل بازی، سرویس‌ها، ذخیره، پاداش، مأموریت، تحلیل، آبشار، reshuffle و پنل نتیجه.
- `Assets/GDK/GameKit/Runtime/MiniGame/RuneCascadeRune.cs` — کامپوننت هر خانه: دریافت کلیک، رنگ کاشی، تغییر نوع، انیمیشن ظاهر/ریزش/ترکیدن.

### Editor
- `Assets/GDK/GameKit/Editor/GameKitRuneCascadeBuilder.cs` — ساخت صحنه، HUD، صفحه ۷×۷، پنل نتیجه و داده‌ها.
- `Assets/GDK/GameKit/Editor/GameKitRuneCascadeChecks.cs` — ۷۷ بررسی Play Mode و تولید گزارش JSON.
- `Assets/GDK/GameKit/Editor/GameKitRuneCascadeVisualCheck.cs` — گرفتن ۷ اسکرین‌شات ۱۰۸۰×۱۹۲۰ از Play Mode.

### داده و خروجی
- `Assets/GameKit/Templates/Data/RuneCascadeMission.asset`
- `Assets/GameKit/Templates/Data/RuneCascadeAchievement.asset`
- `Assets/GameKit/AI/RuneCascadeChecksReport.json`
- `Assets/GameKit/AI/Screenshots/RuneCascade/` — اسکرین‌شات‌ها

## ۶. گرافیک، افکت و دلیل انتخاب

| نقش | Asset |
| --- | --- |
| ۵ رونی (بنفش، قرمز، طلایی، سبز، آبی) | `GUI Kit Casual Game/.../RuneFuse/rune_sample_1.png`, `rune_sample_6.png`, `rune_sample_12.png`, `rune_sample_15.png`, `rune_sample_19.png` |
| پس‌زمینه جنگلی | `.../Play/play_bg_forest.png` |
| پنل نتیجه | `.../Popup/popup_bg.png` |
| هاله پشت صفحه | `.../RuneFuse/fusion_bg_glow.png` |
| روبان عنوان | `.../Common/ribbon_bg_yellow.png` |
| دکمه‌ها | `.../Common/button_green.png`, `button_yellow.png` |
| آیکن‌ها | `.../Common/reward_icon_gold.png`, `.../Common/time_icon.png`, `.../Play_Continue_Pause_Result/result_star_large.png` |
| فونت | `LiberationSans SDF` |

**دلیل انتخاب:** رونی‌ها از مجموعه RuneFuse هستند؛ شکل هندسی و رنگ‌بندی واضح آن‌ها در صفحه ۷×۷ خواناست و با کاشی رنگی هم‌خانواده، گروه‌های هم‌نوع را سریع قابل تشخیص می‌کند. پس‌زمینه جنگلی آرام، رونی‌های رنگی را جدا می‌کند و روبان/دکمه‌های زرد-سبز با سبک GUI Kit هماهنگ‌اند.

### افکت‌ها (Epic Toon FX)
- ترکیدن گروه: `Stars/StarPoof.prefab`
- موج آبشاری: `Sparkle/SparkleArea/SparkleAreaYellow.prefab`
- برد: `Stars/StarExplosion.prefab` + `Money/MoneyCoinFountain.prefab`
- Claim مأموریت: `Money/MoneyCoinBlast.prefab`

### صداها (Feel v5 — HapticSamples)
- pop: `Pop1.wav`
- cascade: `Coins4.wav`
- miss: `Beep3.wav`
- win: `Award1.wav`

## ۷. انیمیشن و بازخورد

- **ظاهر اولیه:** scale-in فنری + چرخش کوچک با تأخیر پله‌ای.
- **ریزش:** حرکت از بالا به خانه با `Ease.OutQuad` + scale-in.
- **ترکیدن:** بزرگ‌شدن سریع، سپس کوچک‌شدن و چرخش به بیرون.
- **آبشار:** ترکیدن هم‌زمان گروه + افکت SparkleArea + صدای cascade + بازخورد Feel.
- **برد:** StarExplosion و فواره سکه روی پنل نتیجه + صدای win.
- **Claim:** MoneyCoinBlast روی دکمه + به‌روزرسانی فوری سکه‌ها و برچسب «Claimed».
- **باخت:** پنل «Out of Moves!» با متن «No reward this time».

## ۸. نحوه ساخت و اجرا

1. صحنه را از منو بساز (یا بازسازی کن):
   `Ghomash/GameKit/Mini Game/Build Rune Cascade`
2. صحنه را باز کن و Play بزن: `Assets/GameKit/Scenes/RuneCascade.unity`
3. بررسی خودکار Play Mode:
   `Ghomash/GameKit/Checks/Run Rune Cascade Checks`
   - پیش‌نیاز: صحنه‌های باز ذخیره شده باشند (بدون تغییر ذخیره‌نشده).
   - از اسلات تست **79** استفاده می‌کند، در پایان آن را پاک می‌کند و چیدمان صحنه قبلی را برمی‌گرداند.
4. گرفتن اسکرین‌شات:
   `Ghomash/GameKit/Checks/Capture Rune Cascade Screenshots`

خروجی CLI معادل:
```powershell
unity command editor invoke_menu --path "Ghomash/GameKit/Mini Game/Build Rune Cascade"
unity command editor invoke_menu --path "Ghomash/GameKit/Checks/Run Rune Cascade Checks"
unity command editor invoke_menu --path "Ghomash/GameKit/Checks/Capture Rune Cascade Screenshots"
```

## ۹. نتیجه بررسی Play Mode

گزارش: `Assets/GameKit/AI/RuneCascadeChecksReport.json`

- وضعیت: **`passed_play_mode`**
- تعداد: **۷۷ قبول، ۰ رد**
- اسلات اصلی 0: هش قبل و بعد یکسان — `8603a59509fd4c5b4634375429357a337c74dbfd`

نمونه شواهد کلیدی:

| بررسی | نتیجه |
| --- | --- |
| اتصال سرویس‌ها | Save/Currency/Reward/Mission/Achievement/Analytics/Audio همگی True |
| پیکربندی صفحه | ۷×۷، ۵ نوع، ۴۹ خانه با raycast و تصویر رونی |
| ضربه نامعتبر | حرکت مصرف نشد، ۲ بازخورد miss، پیام راهنما |
| ورودی اشاره‌گر | کلیک واقعی از طریق `EventSystem.RaycastAll` روی کاشی رونی (raycast=True) و مصرف حرکت |
| ترکیدن عادی | امتیاز + افکت + مأموریت + ریزش و پر شدن |
| آبشار | `depth=3 maxCombo=3 totalCascades=4 cleared=10 score=220` |
| برد | ۶ حرکت، امتیاز ۲۴۰ از هدف ۱۵۰، ۲۴ رونی، سکه ۶۰ (۴۰ برد + ۲۰ دستاورد) |
| مأموریت | ۳۰/۳۰ Ready → Claim → سکه ۱۱۰، Claim دوم رد شد |
| پاداش تکراری | تراکنش `rune_cascade:win:1` دوباره پرداخت نشد |
| Save/Load | wins/best/cleared/cascades/coins/mission/achievement بازیابی شد |
| باخت | پنل «Out of Moves!»، بدون پاداش، بدون رویداد برد |
| اسلات 0 | دست‌نخورده |

> در نسخه اولیه، آستانه آبشار ۳ بود و موج‌های زنجیره‌ای کنترل‌نشده (تا ۸ موج و امتیاز ۳۵۰۰) ایجاد می‌کرد؛ آستانه به **۴** تغییر کرد تا آبشارها محدود و قابل‌بازی بمانند. بررسی‌ها این رفتار را تأیید می‌کنند.

## ۱۰. اسکرین‌شات‌ها

مسیر: `Assets/GameKit/AI/Screenshots/RuneCascade/`

| فایل | صحنه |
| --- | --- |
| `01_board_start.png` | شروع دور، HUD کامل و صفحه ۷×۷ |
| `02_pop_effect.png` | ترکیدن گروه و افکت StarPoof |
| `03_cascade_combo.png` | موج آبشاری و پیام «Cascade x2!» |
| `04_result_win.png` | پنل برد + StarExplosion و فواره سکه |
| `05_mission_claimed.png` | Claim مأموریت + MoneyCoinBlast |
| `06_result_out_of_moves.png` | پنل باخت |
| `07_board_restarted.png` | صفحه تازه بعد از Play Again |

## ۱۱. نکات و محدودیت‌ها

- افکت‌های جشن برد/Claim در لحظه اوج روی متن پنل می‌افتند؛ این عمدی و موقتی است (۱.۵ تا ۲ ثانیه) و سپس محو می‌شوند.
- برد فقط در پایان حرکت‌ها ارزیابی می‌شود؛ رسیدن زودهنگام به هدف، دور را فوراً تمام نمی‌کند.
- تست‌ها از اسلات ۷۹ استفاده می‌کنند و آن را پاک می‌کنند؛ اسلات دمو ۱۲ و اسلات اصلی ۰ جدا هستند.
- کامپایل نهایی: `compilationFailed=false`، `consoleErrors=0`. هشدارهای باقی‌مانده مربوط به پکیج‌های قبلی (Camera Filter Pack / DOTween) هستند و به این مینی‌گیم مربوط نیستند.
