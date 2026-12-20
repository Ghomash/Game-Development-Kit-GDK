# GUI Kit Casual Game — راهنمای اجرایی AI در GDK

> مبنا: commit `8ffcdbd1`، Unity 6000.6.4f1 / Android. موجودی مسیرها بررسی شده؛ تناسب بصری و رفتار Runtime باید با Preview و Play Mode تأیید شوند.

## ۱. انتخاب پکیج

کیت بصری UGUI برای بازی کژوال: دکمه، HUD، Shop، Mission، Reward، Stage، Lobby، Slot، Popup، Slider و Particle UI. این پکیج اقتصاد، Navigation محصول، Inventory، قفل Stage یا منطق خرید ندارد. از GameKit برای سرویس‌ها، DOTween/Feel برای Motion و RTLTMPro برای متن فارسی استفاده کن.

## ۲. موجودی و مسیر

ریشه `Assets/GDK/Assets/GUI Kit Casual Game/`؛ 177 Prefab، 932 PNG، 38 Material و یک فایل Scene مشاهده شده است. `Scenes/DemoScene.unity` نمونه ترکیب عناصر، نه بازی کامل.
- `Prefabs/UI_Buttons/` دکمه‌ها.
- `Prefabs/UI_CommonUI/` عناصر مشترک و Stats.
- `Prefabs/UI_Play/` HUD، جان، Skill، Pause و Score.
- `Prefabs/UI_Other/` Slot، Lock، Item، Stage، Mission و Pass.
- `Prefabs/UI_Slider/` Progress، EXP، Loading و Token.
- `Prefabs/Fx_Paticle/` (املای واقعی) ذرات UI.
- `ResourcesData/` Sprite، فونت، بافت و مواد؛ `Extensions/UIParticle/UIParticleSystem.cs`.
- `+Document README+/` اسناد محلی Vendor.

## ۳. کاتالوگ کاربردی (مسیرهای واقعی نسبت به ریشه)

| نیاز | Prefab نامزد |
|---|---|
| دکمه تأیید/خرید | `Prefabs/UI_Buttons/Button_Color_Green.prefab` |
| خروج/بستن | `Prefabs/UI_Buttons/Button_Close.prefab` |
| تنظیمات | `Prefabs/UI_Buttons/Button_Hexagon_Setting.prefab` |
| ارز طلا / جواهر | `Prefabs/UI_CommonUI/Stats_Gold.prefab` / `Prefabs/UI_CommonUI/Stats_Gem.prefab` |
| انرژی | `Prefabs/UI_CommonUI/Stats_Energe.prefab` |
| بازگشت | `Prefabs/UI_CommonUI/Button_Arrow_Back.prefab` |
| کارت عادی / Slot رون | `Prefabs/UI_Other/Item_Normal.prefab` / `Prefabs/UI_Other/Slot_Rune_Empty.prefab` (Slot، نه خود Item) |
| Stage قفل/فعال | `Prefabs/UI_Other/Icon_Lock_Gold.prefab` / `Prefabs/UI_Other/Stage_Active.prefab` |
| جایزه مأموریت | `Prefabs/UI_Other/Mission_Reward_Item_0.prefab` |
| جان / مانا | `Prefabs/UI_Play/Slider_HealthBar_Attack.prefab` / `Prefabs/UI_Play/Slider_ManaBar.prefab` |
| مکث / امتیاز | `Prefabs/UI_Play/Button_Pause.prefab` / `Prefabs/UI_Play/Time_Score.prefab` |
| Loading و XP | `Prefabs/UI_Slider/Slider_LoadingBar.prefab` / `Prefabs/UI_Slider/Slider_Character_Exp.prefab` |
| جشن Level | `Prefabs/Fx_Paticle/Fx_LevelUp.prefab` |
| جرقه UI | `Prefabs/Fx_Paticle/Fx_Star_Yellow_Small.prefab` |

این‌ها نامزدند؛ Preview، اجزای واقعی، اندازه، رنگ و تناسب را قبل از انتخاب بررسی کن. یک Sprite دکمه مانند `ResourcesData/Sprite/Pass/pass_btn_collect.png` جای کریستال world-space قابل جمع‌آوری نیست. برای همه Spriteهای Texture بریده‌شده، GUID + local file ID خود Sprite را در Asset Inventory/Manifest پیدا کن، نه صرفاً مسیر Texture. از نام فیچر (Shop/Reward) برای حدس زدن Prefab پنجره کامل استفاده نکن؛ محتوا و Hierarchy را بررسی کن.

## ۴. ساخت UI قابل استفاده

1. از DemoScene و Preview فقط برای یادگیری بصری استفاده کن؛ Canvas پروژه مقصد را مشخص کن.
2. CanvasScaler روی Scale With Screen Size با Reference Resolution و Match متناسب؛ safe area، orientation و EventSystem و Input module موجود را بررسی کن (Input System پروژه).
3. Prefab را زیر Canvas/Panel درست instantiate و Variant محصول ایجاد کن. RectTransform anchor/pivot و LayoutGroup را با رزولوشن‌های مختلف تست کن. Spriteهای sliced باید Border مناسب داشته باشند.
4. در Hierarchy، Button/Image/Slider/TMP_Text یا Text را از روی component واقعی پیدا کن؛ به نام child ثابت اعتماد نکن. آیکن و متن، حالت Normal/Pressed/Disabled، Raycast Target تزئینات و Focus/navigation را تنظیم کن.
5. داده واقعی را با Adapter یا View گیم‌کیت Bind کن. Listener نمایشی نباید داده فرضی Demo را ثبت کند؛ onClick فقط فرمان به سرویس و پس از نتیجه Update نمایش.
6. RTL: Text را برای فارسی با RTLTextMeshPro جایگزین و مرجع همه Componentها/UnityEventها را حفظ یا دوباره وصل کن. LayoutDirection و Font/Fallback را جدا تنظیم کن.

## ۵. اسکریپت‌های Vendor

- `LayerLab.Panel` (Scripts/Panel.cs): فیلد otherPanels و OnEnable/OnDisable برای ارتباط نمایش پنل‌ها؛ منطق Navigation مرکزی نیست. قبل از استفاده رفتار OnEnable روی پنل‌های دیگر را بررسی کن.
- `LayerLab.PanelControl`: panels، panelTransform، buttonPrev، buttonNext و Click_Prev()/Click_Next()؛ چرخش نمونه پنل‌های دمو. برای UI محصول UIFlowManager را ترجیح بده.
- `UIParticleSystem`: Extension برای ذرات در UGUI؛ Canvas render mode، Mask، Sorting، Play/Stop را آزمایش کن.

## ۶. GameKit integration

کدهای مرتبط زیر `Assets/GDK/GameKit/Runtime/`:
| نیاز | کلاس/مسیر |
|---|---|
| ساخت UI | UI/UIFactory.cs، UI/Templates/GameKitUIRuntimeTemplates.cs |
| مدیریت صفحات | UI/Flow/UIFlowManager.cs، UI/Flow/UIScreen.cs، UI/UIScreenRegistry.cs، UI/Flow/UIInputNavigator.cs |
| ارز | UI/CurrencyView.cs و Economy |
| Inventory/Shop | UI/InventoryItemView.cs، UI/ShopItemView.cs و سرویس‌های Inventory/Shop |
| پیشرفت و حالت | UI/ProgressView.cs، UI/UIStateView.cs |
| Theme | Content/UITheme.cs، UIThemeSystem.cs، UI/UIThemeElement.cs |
| بازخورد کلیک | UI/FeedbackButton.cs، FeedbackRelay.cs |
| متن | Localization/LocalizationSystem.cs (LocalizedText، UILayoutDirectionController) |

نام View در جدول مسیر بازرسی است، نه تضمین سازگاری با Hierarchy Prefab Vendor. contract واقعی و serialized fields را قبل از نصب بخوان؛ به ویژه اینکه View چه سرویس و label/button می‌خواهد.

### دستور ساخت Shop واقعی

- از قرارداد Shop template گیم‌کیت و سرویس Currency/Inventory/Shop شروع کن. Screen و کارت Catalog در UI، Material و Sprite مستقل.
- HUD: Stats_Gem و Stats_Gold با CurrencyView. کارت: از الگوی Slot/Item و Button_Color_Green استفاده کن؛ قیمت و عنوان از داده offer و Localization.
- onClick -> کنترلر خرید -> نتیجه سرویس -> Refresh موجودی و UI از event -> Feedback موفق یا ناکافی. در حال پردازش دکمه را Disable کن؛ کلیک سریع نباید خرید دوباره ناخواسته باشد.
- در نمایش داده بدون نمونه ثابت، Empty/Loading/Error و Disabled را طراحی کن. Popup confirmation در UIFlowManager مدیریت شود.
- برای Animation مستقل می‌توان CanvasGroup + DOTween استفاده کرد؛ alpha=0 بدون blocksRaycasts=false کافی نیست.

### مثال Adapter نمایش UI (بدون ساخت سرویس موازی)

```csharp
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class OfferPresentation : MonoBehaviour
{
    [SerializeField] TMP_Text title;
    [SerializeField] TMP_Text price;
    [SerializeField] Image icon;
    [SerializeField] Button buyButton;

    public void Render(string name, string formattedPrice,
                       Sprite itemSprite, bool canBuy)
    {
        title.text = name;
        price.text = formattedPrice;
        icon.sprite = itemSprite;
        icon.enabled = itemSprite != null;
        buyButton.interactable = canBuy;
    }
}
```

مرجع‌ها را Inspector صریح پر کن؛ Controller واقعی خرید را به onClick وصل و از رویداد سرویس این متد را فراخوانی کند. برای RTL با RTLTextMeshPro و font مناسب تست کن؛ نمونه فقط نمایش است. Assetهای جدید در مسیر Feature `Assets/GameKit/` یا پروژه بازی قرار گیرند، نه Vendor.

## ۷. پذیرش و کارایی

- [ ] Game View در نسبت تصویرهای واقعی، Safe Area و فارسی/انگلیسی؛ بدون overlap و متن بریده.
- [ ] Button، Focus، Keyboard/Gamepad (در صورت نیاز)، Scroll، Mask و Raycast؛ دکمه نامرئی مسدودکننده نباشد.
- [ ] داده واقعی بعد از خرید و reload Scene؛ شکست خرید و Empty state.
- [ ] ورود و خروج Screen چندباره Listener تکراری ندارد؛ Prefab Variant ارجاع شکسته ندارد.
- [ ] UI Atlas/Texture import، batching، Canvas rebuild و Overdraw در Profiler؛ انیمیشن و UI particles هزینه سنجیده داشته باشند.
- [ ] از UI Theme سازگار و رنگ/کنتراست خوانا استفاده شده؛ Asset دقیق و دلیل انتخاب ثبت شود.

منابع محلی: Prefabs/، ResourcesData/، Scenes/DemoScene.unity، Scripts/Panel.cs و PanelControl.cs، Extensions/UIParticle/UIParticleSystem.cs؛ GameKit Runtime/UI، Content، Localization و Shop. نسخه Vendor قطعی تأیید نشده است.

## ۸. هویت هنری و دستور زبان بصری (Visual Design System)

بر اساس مشاهده مستقیم هر 64 تصویر `ResourcesData/Preview/` نسخه نصب‌شده و کاتالوگ بازبینی GDK، این Kit ظاهر **3D-like/2D cartoon casual game UI** دارد: پس‌زمینه آبی تیره/فیروزه‌ای، کارت و پنل آبی، گوشهٔ گرد با لبه برجسته و سایه، دکمه اشباع و براق، آیکن‌های درشت رنگی با حجم کارتونی، عنوان سفید برجسته و Ribbon رنگی. نمادها و پس‌زمینه‌های فانتزی-ماجراجویی و شخصیت‌های کارتونی در نمونه‌ها دیده می‌شوند؛ وجود تصویر شخصیت در Preview دلیل وجود مدل متحرک یا منطق کاراکتر نیست.

| نقش بصری | قرارداد مناسب برای بازی جدید | موارد نامناسب |
|---|---|---|
| پس‌زمینه | سرمه‌ای/آبی عمقی، محیط کم‌جزئیات پشت متن و کنترل‌ها | پشت هر کنترل تصویر شلوغ یا نور شدید |
| سطح پنل | پنل آبی با لبه روشن، لایه تیره‌تر درون کارت/Slot؛ فاصله واضح | استفاده از Screenshot کامل به عنوان پنل |
| Primary | سبز برجسته برای تأیید/Play/Claim طبق Theme پروژه؛ برخی Previewها CTA طلایی دارند | چند دکمه هم‌اهمیت با رنگ درخشان |
| Secondary | آبی، زرد/طلایی برای اقتصاد یا پاداش؛ سفید برای فرم روشن | قرمز برای اقدام مثبت مگر نیاز مشخص |
| Danger/Cancel/Disabled | قرمز برای توقف/خطر، خاکستری یا کاهش اشباع برای غیرفعال؛ آیکن یا متن مکمل | وابستگی صرف به رنگ برای مفهوم |
| Currency | سکه طلایی، جواهر بنفش/صورتی/آبی، انرژی صاعقه زرد/سبز بسته به Asset | استفاده از یک آیکن یکسان برای دو منبع |
| Status/Rarity | نشان/ستاره/قاب و رنگِ کارت؛ Previewها چند رنگ متفاوت دارند | استنباط رتبه واقعی صرفاً از رنگ؛ جدول Rarity بازی را تعریف کن |
| Reward/Hero | مرکز توجه، هاله یا Ribbon، فضای منفی و کارت‌های جمع‌وجور | درخشش مداوم همه عناصر |
| Font | تیتر ضخیم روشن، متن کوتاه خوانا، اعداد قیمت و شمارنده متمایز | استفاده از تصویر متن ثابت Vendor برای Localization |

نمونه‌های بصری Vendor سیاست ثابت رنگ معنایی یا قواعد دسترس‌پذیری نیستند. رنگ برند، Layout و متن جدید را متناسب با بازی خودت انتخاب کن؛ ظاهر Preview را به‌عنوان الگوی ساختار مطالعه کن، نه الزام به بازتولید صفحه دقیق.

### ۹. نقشهٔ تمام پیش‌نمایش‌های سازنده — 64 فایل بررسی‌شده

همه نام‌ها در این بخش basename فایل PNG در `ResourcesData/Preview/` هستند. این فایل‌ها مرجع طراحی‌اند، نه صفحهٔ آمادهٔ کارکردی. برای طراحی از Sprite و Prefab جدا استفاده کن؛ هیچ Screenshot را Button یا HUD قابل تعامل تلقی نکن.

| نام Preview | ترکیب بصری مشاهده‌شده و بازاستفاده کاربردی |
|---|---|
| ADRemove | صفحه سرمه‌ای، آیکن تلویزیون خط‌خورده/هاله، دو عمل آبی و سبز؛ Modal پیشنهاد |
| Character, CharacterList, CharacterSelect, CharacterPassive | نمای بزرگ شخصیت/ویژگی‌ها، شبکه کارت‌های رنگی/ستاره، Slot خالی یا قفل، نشان مهارت طلایی-بنفش؛ کارت Hero/Selection/Unlock |
| Chat, Clan, Ranking | Sidebar/لیست آبی، حباب گفتار روشن، نشان گروه و رتبه و ردیف انتخاب؛ فهرست داده واقعی نه تصویر ثابت |
| Equipment, EquipmentAddSlot, EquipmentDetail1, EquipmentDetail2, Inventory | شخصیت کنار Slot تجهیزات، شبکه آیتم‌های رنگی کوچک، پنل جزئیات با دکمه خرید/Equip؛ Inventory و Upgrade |
| ErrorNetwork, PopupChecking, PopupUpdate | پیام خطا در نوار یا پنل آبی با پس‌زمینه dim، یک/دو CTA؛ Error/retry/maintenance |
| Inbox, Missions | ردیف‌های compact با icon سمت چپ، عدد/Progress/Reward و Claim سمت راست؛ list/scroll واکنش‌گرا |
| LevelUp, PopupRewardGet | نشان بزرگ Level با Glow فیروزه‌ای و ذرات، یا نوار reward مرکزی؛ پاداش تک‌رویداد |
| LoadingBar, TitleLoadingbar | صحنه/تصویر Title همراه Progress زرد در پایین |
| Lobby, LobbyUserInfo, LockScreen | شخصیت مرکزی/سکوی سنگی، منابع و نوار Bottom، popup پروفایل، ساعت بزرگ در قفل؛ خانه بازی |
| Offline, RewardWeek, RewardMonth | پنل جایزه تیره‌کردن زمینه، ارز/کارت روزها، روز تکمیل‌شده با مهر، روز برجسته با صندوق و confetti؛ Daily/offline |
| Pass, PopupPass, PopupSubscribe | مسیر پاداش دو ردیف طلایی و آبی، کارت premium بنفش/طلایی؛ reward track و پیشنهاد (بدون کپی داده demo) |
| PlayBattleVS | صفحه دو رنگ مورب و تایپوگرافی VS، شخصیت‌ها روبه‌رو؛ Intro دو رقیب |
| PlayContinue, PlayPause, PlayResult | dim تاریک، عنوان شکست قرمز یا Pause سفید، دکمه‌های کوچک شش‌ضلعی، Ribbon نارنجی و سه ستاره طلایی نتیجه؛ ساخت گردش بازی |
| PlayType1, PlayType2 | میدان کارتونی، HUD بالا، کنترل پایین، کارت Hero یا Skill orb، نوار XP/سلامت؛ HUD متناسب نوع بازی، نه منطق combat |
| PlayTypeText | چند نشان Combo با نوشته روشن و هاله آبی/طلایی/قرمز/بنفش؛ متن را Localize و کوتاه کن |
| PopupChangeName, PopupName, PopupLogin, PopupSignup | فرم مرکزی آبی با Input سفید و CTA؛ خطا یا disabled خاکستری؛ validation واقعی لازم |
| PopupEUALPrivacy | Modal آبی با دو عمل و متن؛ فقط ساختار پنل، متن حقوقی نمونه نیست |
| Rate | ستاره‌های درشت طلایی، دو عمل آبی/زرد؛ نمایش درجه‌بندی |
| Roulette | چرخ آبی چند بخش با آیکن‌های رنگی و مرکز سبز، نشانگر قرمز؛ فقط ساختار بصری انتخاب گردونه |
| RuneFuse | دایره انرژی فیروزه‌ای با 3 Slot رونی، شبکه رونی رنگی و CTA زرد؛ Fuse/collection |
| Setting, SettingLanguage | سطرهای گزینه، Toggle/Slider، دکمه زبان و پرچم‌ها؛ برای فارسی از label متنی و RTL استفاده کن |
| Shop0, Shop1, Shop2 | tab و ردیف کارت‌های بلند آبی/طلایی/بنفش، تصویر محتوا و قیمت پایین؛ فروشگاه ارز و آیتم |
| StageSelect1Depth, StageSelect2Depth | دروازه‌های محیطی کارتونی سطح اول، مسیر nodeهای شش‌ضلعی با Glow انتخاب و قفل؛ Stage map |
| Title | منظره سبز/آسمان روشن، لوگوی برجسته و شخصیت‌ها؛ ترکیب Title، نه Asset کامل قابل ویرایش |
| TutorialCharacter, TutorialHand | حباب سفید گفتار کنار شخصیت، فلش/دست Glow در Lobby؛ راهنمای تصویری مرحله‌ای |
| _Common_FunctionIcon_ | تابلوی متراکم آیکن سفید ساده (جهت، کنترل، قابلیت) |
| _Common_Icons | تابلوی آیکن رنگی حجیم (ارز، سلاح، ابزار، جوایز و غیره) |
| _Common_RuneIcons | ردیف رونی‌های هندسی خاکستری، آبی، سبز، زرد، قرمز و بنفش با نشان مرکزی |
| _Component_1 | دکمه‌های مستطیل، رنگ‌های مختلف، شش‌ضلعی، Skip، Stage، Battle و نوار Progress |
| _Component_2 | Input، صفحه‌های Status، نشان رتبه/گروه، Tabs و Category |
| _Component_3 | نوار Battle، ارز/Reward، Orb، Combo، کنترل Pause/Speed و Card/Minimap |
| _Component_4 | Ribbon و Title چندرنگ، Toggle، switch، آیکن هشدار، Slot و بلیت Pass |
| _Component_5 | آواتار گرد، Orb پاداش، Stage node، کارت آیتم/Rune و نمای Hero |

## ۱۰. نقشه جست‌وجوی Sprite بر اساس نقش

ریشه واقعی `ResourcesData/Sprite/`؛ پوشه فیچر قرینه است، نه تعریف قطعی نوع تصویر. برای یافتن فایل دقیق ابتدا از CSV و سپس Preview/Inspector استفاده کن.

| پوشه یا گروه واقعی | کاربرد جست‌وجو |
|---|---|
| Common | دکمه، Slot، کادر، dim، آیکن reward، HUD، Ribbon، صفحات پایه قابل tint |
| _Icons | علائم عملکردی و آیکن‌های رنگی؛ از _Common_FunctionIcon_ و _Common_Icons برای مرجع |
| Popup, AdRemove, PopupSubscribe | کادر، تزئین و assets پیشنهاد/Modal |
| Lobby, Lobby_UserInfo, LockScreen, Title, Loading | منظر لابی، پروفایل، عنوان، بارگذاری |
| Character_List_Select, Character_Passive, Equipment_Inventory | کارت شخصیت، نشان مهارت، تجهیزات و rarity |
| Play, PlayBattle_VS, Play_Continue_Pause_Result | محیط، HUD، Skill، VS، نتیجه/شکست/ستاره |
| Stage | node، انتخاب، دروازه محیط و lock؛ آیکن یا نقش Stage، نه Level کامل |
| RuneFuse | رونی، زمینه Fuse، هاله، Slot و عناصر اتصال |
| Shop, Pass, Mission, Reward, OfflineReward, Inbox | کارت‌ها، ارز، پیشرفت، مهر، پاداش روزانه و Claim |
| Chat, Clan, Ranking | avatar، badge، لیست، ردیف و رتبه |
| LevelUp و Levleup (املای واقعی هر دو) | Badge، جلوهٔ Level و نشان، بررسی جداگانه |
| Setting, SettingLanguage, Tutorial, Rate, Roulette | کنترل/Toggle، زبان، راهنما، rating، wheel |

### Spriteهای شناخته‌شده با بازبینی داخلی GDK

این مثال‌ها از `Assets/GameKit/AI/GraphicsCatalog.md` و AssetReviews موجود آمده‌اند، نه حدس نام. برچسب کاربرد ممکن است به بازی نمونهٔ قبلی مربوط باشد؛ الزام نیست. مسیرها نسبت به ResourcesData/Sprite هستند.

| مسیر | ظاهر و نقش |
|---|---|
| Common/button_green.png | دکمه سبز گرد با لبه برجسته، primary؛ تصویر 55×145 با Border چپ 28 راست 27؛ برای ساخت دکمه پهن از 9-slice نه کشیدن ساده |
| Common/button_yellow.png | زرد-نارنجی؛ Claim یا اقدام ثانویه/Reward |
| Common/common_white_box.png | کادر گرد سفید و قابل tint، خانه پازل یا کارت پایه؛ Border را چک کن |
| Common/ribbon_bg_yellow.png | روبان زرد برای تیتر؛ متن جدا با TMP |
| Common/common_dimed.png | لایه تیره نیمه‌شفاف پشت modal؛ CanvasGroup و Raycast درست |
| Common/top_status_bg_white.png | پلاک سفید ساده گرد؛ Status یا روی کارت |
| Common/reward_icon_gold.png | سکه طلایی؛ آیکن HUD یا reward row |
| Common/btn_icon_gem.png | جواهر آبی-بنفش؛ ارز یا پاداش، نه الزاماً Gem سه‌بعدی |
| Common/reward_icon_energy.png | صاعقه زرد؛ انرژی/stamina |
| Common/reward_icon_chest.png | صندوق پاداش؛ Loot icon |
| Common/time_icon.png | کرنومتر؛ timer/moves |
| Play/play_bg_forest.png | جنگل تاریک با مه و سبز؛ پس‌زمینه Board، خوانایی مهره را حفظ کن |
| Lobby/lobby_bg.png | منظره آبی سبز؛ صفحه آغاز/منو |
| Popup/popup_bg.png | پنل آبی با گوشه گرد/سایه، Modal |
| Play_Continue_Pause_Result/result_star_large.png | ستاره طلایی درشت؛ نتیجه و score |
| RuneFuse/fusion_bg_glow.png | هاله آبی-سفید گرد؛ تزئین پشت Board |
| Pass/pass_btn_collect.png | دکمه سبز Collect با لبه پایین دندانه‌دار؛ رابط دریافت، نه کریستال world-space |

## ۱۱. کاتالوگ بصری قابل جست‌وجو (برای عامل هوشمند)

[GUI_Kit_Casual_Game_VisualCatalog.csv](GUI_Kit_Casual_Game_VisualCatalog.csv) حاوی 1108 رکورد Manifest: 867 Sprite قابل استفاده، 64 Preview reference، 177 Prefab. از 932 PNG فیزیکی، 931 رکورد Sprite موجود است (هر Preview هم در Manifest یک Sprite دارد؛ ولی در پروژه جدید باید reference-only تلقی شود). PNG بدون رکورد Sprite را به‌عنوان Sprite مستقیم حدس نزن. CSV برای Asset retrieval است، جایگزین Manifest نیست.

**ستون‌ها:**
- relative_path از ریشهٔ Kit، kind، object_key با GUID و local file ID دقیق (رشته؛ عدد ID بلند را Float تبدیل نکن)، object_name، search_terms.
- suggested_role_name_inferred: حدس نقش از نام و پوشه؛ هرگز به تنهایی شاهد معنای تصویر نیست.
- width_px/height_px ابعاد Sprite از Rect Manifest؛ crop با مختصات پایین-چپ Unity. visible_fraction_alpha32 درصد نسبی (0–1) نمونه‌های آلفای 32 به بالا؛ normalized_visible_bbox_top_left حدود بخش قابل مشاهده از چپ/بالا، تقریب با نسخه کوچک حداکثر 128px؛ برای محاسبه دقیق Layout به Importer رجوع کن.
- approx_palette_hex: حداکثر 4 رنگ تقریبی از پیکسل‌های غیرشفاف، بر اساس فراوانی؛ رنگ Texture است نه رنگ Render با Image.color/Material؛ ممکن است چند رنگ نزدیک مشابه باشد. تصویر با نام عمومی یا دارای چند نقش را با Palette به‌تنهایی طبقه‌بندی نکن.
- texture_importer_border_xyzw: مقادیر Border چپ، پایین، راست، بالا از meta texture؛ برای Sprite زیرمجموعه ممکن است Border خاص خود را داشته باشد؛ Inspector مرجع نهایی.
- components و sprite_texture_dependencies برای Prefab: فهرست واقعی از Manifest، برای یافتن template و تصاویر سازنده آن.
- existing_review: شرح بازبینی قبلی در AssetReviews (اگر موجود)، evidence: تفکیک حدس، آمار تصویری و بازبینی دستی. اعتبار مرور را در Manifest فعلی و fingerprint بررسی کن.

### فرآیند بازیابی دقیق با مثال

1. Brief را به `role + style + color + size + state` تبدیل کن: مثلاً دکمه اصلی green, rounded, sliced, portrait, confirmation.
2. در CSV با kind=sprite یا prefab (نه preview_reference) جست‌وجو کن؛ family و اسم و description را با هم، سپس پالت و Border. برای confirmation ابتدا Common/button_green.png و Prefabs/UI_Buttons/Button_Color_Green.prefab را مقایسه کن.
3. اگر Sprite دارای Border است و قصد تغییر طول داری، Image Type=Sliced و ابعاد مناسب PPU؛ Border را در Inspector تأیید کن. برای آیکن حفظ Aspect، Padding و bounds؛ برای نوار progress fill واقعی در Slider، نه کشیدن همه Sprite.
4. برای فهم صفحه، PNG از Preview متناظر باز کن و اجزا را به prefabهای کوچک نگاشت بده. Prefab را از روی components و sprite dependencies انتخاب کن؛ Header/CTA/Layout را از داده بازی خودت بساز.
5. هر Sprite برگزیده را در Unity Preview یا با بازکردن PNG ببین؛ برای زیرAsset crop دقیق و ID درست. آیکن تغییر رنگ‌پذیر را روی تیره و روشن بررسی کن.
6. Game View در orientation و Safe Area واقعی؛ حداقل نمونه normal/pressed/disabled، خالی/پر و Localization. سپس به AssetReviews با object_key + evidence ثبت کن. بدون دیدن عکس از واژه «نامزد» استفاده کن.

## ۱۲. دستورهای ساخت سبک‌های متناسب بازی

- **Puzzle (portrait):** Forest یا زمینه کم‌جزئیات، Board از common_white_box با tint محدود، رونی/آیکن‌های دارای شکل متفاوت نه فقط رنگ، Ribbon در بالا، HUD کم‌ارتفاع، Popup نتیجه از popup_bg و dim، ستاره و Claim سبز یا طلایی. نمونه‌های Vendor عمدتاً landscape هستند؛ پنل‌ها را برای portrait از نو Layout کن.
- **Casual RPG (landscape):** Lobby و status bars، شبکه کارت Hero/Equipment با قاب rarity، انتخاب‌شده با outline نه فقط رنگ، Previewهای Character/Equipment/Stage مرجع ساختار؛ Skill و Combat HUD نباید بخش مهم مبارزه را بپوشاند.
- **Runner/Arcade:** حداقل HUD امتیاز، Pause و timer؛ نتیجه از ستاره و Ribbon، از Inventory و Shop پیچیده در صفحه بازی خودداری.
- **Shop/Reward:** کارت‌های آبی معمولی، طلایی برای Coin و بنفش برای Premium (در صورت هماهنگی Theme)؛ قیمت و عنوان متن واقعی، Badge/Glow محدود، Button اصلی واحد در هر کارت. SVG/PNG تصویر جایگزین Text/Price واقعی نیست.
- **Accessibility/RTL:** دکمه و متن خوانا در ابعاد واقعی، فاصله لمس مناسب، شکل به همراه رنگ، وضعیت قفل/خطا با label. در فارسی ترتیب ردیف‌ها و فلش‌های جهت‌دار را کنترل کن؛ پرچم/آیکن، کاراکتر، عدد و ارز را کورکورانه Mirror نکن. Bitmap فونت‌های Supplier را کش نده یا overwrite نکن؛ طبق PDF محلی سایزهای 32/40/50/54/64/72/120/210 وجود دارند و فونت فارسی/RTL جایگزین جدا لازم است. کاهش motion برای FX جشن/Glow در Canvas.

### منابع سازنده و شواهد
- [LayerLab — Casual Game GUI Kit](https://layerlab.io/products/casual-game-gui-kit): معرفی محصول و ترکیب عناصر؛ نسخه‌های سایت ممکن است با نسخه موجود تفاوت داشته باشند.
- `+Document README+/CasualGame Manual.pdf` (16 صفحه، نسخه داخل GDK): راهنمای استفاده، فونت‌ها و نکات تغییر دارایی.
- `ResourcesData/Preview/`: 64 PNG مشاهده‌شده؛ `ResourcesData/Sprite/` و metaهای Texture برای اندازه/رنگ/Border؛ `Assets/GameKit/AI/AssetManifest.json` و `GraphicsCatalog.md` / `AssetReviews.json` مرجع شناسه‌ها و شرح بازبینی قبلی.
- رابط‌های نهایی در Unity و موبایل اجرا نشده‌اند؛ شواهد این بخش مستقیماً از تصاویر ثابت، metadata و شرح موجود، همراه با استنباط‌های مشخص است.


## Visual Intelligence V3 (Phase 1–2)

برای کاتالوگ ساختاریافته، سطح شواهد، انتخاب بصری و استخراج Preview واقعی از [راهنمای V3](VisualIntelligence/README.md) شروع کن. شناسه‌های قبلی حفظ شده‌اند؛ خروجی Unity در Library پروژه است و به معنای تست Play Mode یا عملکرد Android نیست.
