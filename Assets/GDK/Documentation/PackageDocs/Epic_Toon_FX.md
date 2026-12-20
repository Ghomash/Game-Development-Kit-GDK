# Epic Toon FX — راهنمای اجرایی AI در GDK

> مبنا: commit `8ffcdbd1`، Unity 6000.6.4f1 / Android. موجودی فایل‌ها بررسی ایستا شده؛ کیفیت بصری، سازگاری و مدت واقعی Prefabها باید در Unity تأیید شوند.

## ۱. چه زمانی از این پکیج استفاده کنیم؟

کتابخانه VFX آماده برای محیط، برخورد، انفجار کارتونی، Healing، Portal، ذرات جایزه و تعامل. برای تصویر ثابت UI از GUI Kit، برای تغییر رنگ Sprite از AllIn1، برای ترکیب صدا/Shake/ذرات از Feel یا FeedbackManager استفاده کن. Epic Toon FX منطق ضربه، حرکت Projectile، دریافت جایزه یا Pool عمومی ندارد. حتی وجود Collider یا Particle Collision در Prefab به معنای پیاده‌سازی Gameplay نیست.

## ۲. مکان و کاتالوگ

ریشه: `Assets/GDK/Assets/Epic Toon FX/`. در commit مبنا 695 فایل prefab، 165 فایل mat، 170 فایل png و 3 فایل cs وجود دارد.

| مسیر نسبی | کاربرد |
|---|---|
| Prefabs/Combat | افکت ضربه، انفجار، جادو، Projectile و Combat |
| Prefabs/Environment | آب، آتش، مه، گردوغبار، هوا، ستاره و Confetti |
| Prefabs/Interactive | Healing، Portal و افکت تعاملی |
| Prefabs 2D | نسخه‌های طراحی‌شده برای محیط 2D؛ فاصله در مسیر واقعی است |
| Materials, Textures, Models, Sound | وابستگی‌های بصری و صوتی |
| Scripts | ETFXLightFade، ETFXPitchRandomizer، ETFXRotation |

### نمونه‌های دقیق موجود (نسبت به ریشه)

| نقش پیشنهادی | Prefab |
|---|---|
| جشن پیروزی یا دریافت Reward | `Prefabs/Environment/Confetti/Blast/ConfettiBlastRainbow.prefab` |
| جشن ملایم مستمر | `Prefabs/Environment/Confetti/Shower/ConfettiShowerBlue.prefab` |
| درمان کوتاه | `Prefabs/Interactive/Healing/HealOnce.prefab` |
| درمان محیطی | `Prefabs/Interactive/Healing/HealField.prefab` |
| ورود Portal | `Prefabs/Interactive/Portals/SpinPortal/SpinPortalPurple.prefab` |
| فرود در آب | `Prefabs/Environment/Water/Other/WaterSurfaceSplashSmall.prefab` |
| گردوغبار حرکت | `Prefabs/Environment/Dust/DustDirtyPoofSoft.prefab` |
| برخورد 2D | `Prefabs 2D/Explosions/MetalHit2D.prefab` |
| دریافت آیتم 2D، نامزد بصری | `Prefabs 2D/Explosions/StarBurst2D.prefab` |
| جرقه 2D | `Prefabs 2D/Explosions/SparkExplosion2D.prefab` |
| باران 2D | `Prefabs 2D/Weather/Rain2D.prefab` |

نام فقط نشانه کاربرد است. پیش از استفاده Preview را ببین و Inspect Prefab را انجام بده. در Asset Manifest/Inventory، با نقش (pickup / star / sparkle / reward)، type=Prefab و ریشه بالا جست‌وجو کن؛ GUID، مسیر و دلیل انتخاب را در گزارش ثبت کن. برای 695 فایل، کاتالوگ CSV همراه را به‌عنوان فهرست جست‌وجوی اولیه بخوان؛ سپس Manifest و Preview را بررسی کن.

## ۳. روش نصب و تنظیم

1. در Project Browser Prefab را پیدا کن و در صحنه آزمایشی Instantiate کن؛ Prefab Variant اختصاصی Feature بساز.
2. همه ParticleSystemهای فرزند، Renderer، Material، Trail، Light، AudioSource و وجود Loop/Play On Awake/Stop Action را بررسی کن.
3. Orientation بر اساس جهت Emission: ابتدا محور محلی افکت را در Preview تشخیص بده. برای سطحی که محور محلی up دارد، Quaternion.FromToRotation(Vector3.up, normal) قابل استفاده است.
4. Scaling Mode (Hierarchy/Local/Shape)، Start Size، سرعت، Length Scale در Stretched Billboard، Trail و Light range را بعد از Scale بررسی کن.
5. برای 2D، Sorting Layer و Order، Camera orthographic، plane و Z را تنظیم کن؛ نسخه 2D خودکار به UI Overlay تبدیل نمی‌شود.
6. Lifetime واقعی: طول emission + start lifetime + sub-emitter/trail را در Play Mode اندازه بگیر؛ برای افکت Loop، پایان را با مالک رویداد تعیین کن.

Pipeline gate: در Manifest فعلی GDK وابستگی URP صریح نیست و GraphicsSettings به LightweightRenderPipelineAsset قدیمی اشاره دارد؛ Material متعلق به Built-in ممکن است در SRP صورتی یا نامرئی شود. Shader هر Material را بررسی و در صورت نیاز فقط Variant مقصد را با Particle Shader سازگار جایگزین کن. همه Materials را بدون بررسی تبدیل نکن.

## ۴. ادغام استاندارد GameKit

### الگوی FeedbackCue (جایزه، خرید موفق، برخورد)

در Create > Ghomash > GameKit > Feedback Cue یک Asset بساز. فیلدهای id، effectPrefab، effectLifetime، useVfxService، sound، cameraShake، haptic، animateTarget و feelPreset را مطابق نیاز تنظیم کن. Prefab پیشنهادی را اختصاص بده؛ از AudioSource داخلی و AudioCue همزمان بدون قصد استفاده نکن.

Cue را در FeedbackLibrary موجود پروژه ثبت کن یا مستقیماً مرجع Cue را به Adapter بده. فقط بعد از موفقیت واقعی عملیات GamePlay:

```csharp
using Ghomash.GameKit;
using UnityEngine;

public sealed class RewardEffectView : MonoBehaviour
{
    [SerializeField] FeedbackCue rewardCue;
    public void ShowCommittedReward()
    {
        var feedback = GameKitRuntime.Service<FeedbackManager>();
        if (feedback != null && rewardCue != null)
            feedback.Play(rewardCue, transform.position, transform);
    }
}
```

این متد تنها نمایش Reward ثبت‌شده است؛ جایزه را اعطا نمی‌کند. اگر رویداد مقصد قبلاً FeedbackManager را صدا می‌زند، فراخوانی دوم اضافه نکن.

### الگوی VfxService (افکت مستقل و کوتاه)

Create > Ghomash > GameKit > VFX Definition: id، prefab، category، lifetime، usePool و tags. از API واقعی زیر استفاده کن:

```csharp
var vfx = GameKitRuntime.Service<VfxService>();
if (vfx != null)
    vfx.Play(definition, worldPosition, Quaternion.identity);
```

`VfxService.Play(GameObject prefab, float lifetime, bool usePool, Vector3 position, Quaternion rotation, Transform parent = null)` نیز موجود است. lifetime با WaitForSecondsRealtime اندازه‌گیری می‌شود؛ سرویس از GetSpawnVersion و ReleaseIfCurrent برای Pool استفاده می‌کند. افکت کندشده با TimeScale ممکن است با lifetime واقعی زود قطع شود. برای Loop دائمی از این API زمان‌دار بدون برنامه Stop استفاده نکن.

### الگوی Loop محیطی / Pool

Loop محیطی را در Scene یا Prefab والد مالک قرار بده، با ورود/خروج ناحیه فعال/خاموش کن؛ برای Pool دستی مطمئن شو Stop Action=Destroy نباشد و در Release، Particles/Trails/Audio/Light پاک و در Get از نو فعال شوند. Helperهای ETFXLightFade (کاهش نور)، ETFXPitchRandomizer (Pitch متنوع) و ETFXRotation (چرخش) را با رفتار در Enable مجدد بررسی کن. وجود Helper دلیل reset کامل خودکار نیست.

## ۵. هزینه و کنترل کیفیت

- تعداد Particle، Max Particles، Render Mode، Soft Particles، Transparent Overdraw، کیفیت Texture، Light، Trail و Collision را با Profiler بسنج.
- Android: روی صفحه پر از دشمن یا آیتم سقف همزمانی افکت تعیین کن؛ برای دفعات زیاد Pool، برای افکت محیطی Loop کم‌هزینه.
- در HUD Overlay از GUI Kit UI particles یا Canvas مناسب بهره ببر؛ ParticleRenderer world-space مستقیم جای Image/Graphic را نمی‌گیرد.
- از ویرایش مشترک Material، حذف وابستگی و Prefab اصل جلوگیری کن.
- تغییرات بین Scene و Variant را با GUID و مرجع Inspector ذخیره کن.

## ۶. پذیرش و عیب‌یابی

- [ ] Preview مطابق نقش و خوانایی؛ نه فقط نام فایل.
- [ ] افکت در Scene 2D/3D و Android بدون Shader missing یا pink.
- [ ] موقعیت، زاویه، Scale، Sorting، lifetime و فرزندها درست.
- [ ] پس از 20 اجرا، Pool reuse و Scene unload صدای ناخواسته یا Trail کهنه باقی نماند.
- [ ] افکت جایزه فقط بعد از موفقیت، شکست رفتار مستقل داشته باشد؛ بدون تکرار تراکنش.
- [ ] Profiler و Frame Debugger در بدترین حالت؛ گزارش هزینه واقعی و Reduced Motion.

منابع محلی: Prefabs/، Prefabs 2D/، Scripts/، Materials/؛ `Assets/GDK/GameKit/Runtime/Graphics/GraphicsSystem.cs` (VfxService/VfxDefinition)، Feedback/FeedbackCue.cs، FeedbackManager.cs و Pooling/ObjectPoolService.cs. نسخه Vendor قطعی تأیید نشده است.

## ۷. Visual atlas — شناخت سبک، شکل، حرکت و کاربرد

**هویت هنری:** ذرات Toon/Casual عمدتاً بر سیلوئت‌های ساده (ستاره، دایره، ابر چندلوبی، هلال، مثلث، جرقه، علامت)، رنگ‌های اشباع، لبه‌های واضح و لایه‌های Glow نرم تکیه دارند. این نتیجه مشاهده Textureهای محلی است؛ ترکیب، رنگ و حرکت Prefab نهایی از Material و ParticleSystem حاصل می‌شود. برای بازی واقع‌گرایانه یا Pixel Art استفاده مستقیم ممکن است ناسازگار باشد. اولویت انتخاب: تناسب سیلوئت و معنی رویداد > خوانایی در مقیاس بازی > رنگ > تعداد ذرات.

### جست‌وجوی خانواده‌های بصری (نام و پوشه واقعی، ظاهر نهایی نیازمند Preview)

در جدول، نام زیرخانواده عبارت جست‌وجو در کاتالوگ است. برای تعداد و مسیر دقیق هر نمونه از CSV استفاده کن.

| خانواده | معنی بصری مورد انتظار / زیرخانواده‌های شاخص | کاربرد / موارد رد |
|---|---|---|
| Combat/Explosions | انبساط ضربه مرکزی؛ Spiky تیز، Round گرد، Tall عمودی، Star ستاره‌ای، MagicSoft نرم، Frost یخی، Lightning الکتریکی، Liquid پاشش | برخورد/تخریب؛ برای دریافت دوستانه Star به‌جای انفجار بزرگ |
| Combat/Brawling | RoundHit شکل ضربه دایره‌ای؛ CartoonyPunch/SoftPunch انواع شدت و سبک؛ StunnedCirclingStars نشانه گیجی | ضربه لحظه‌ای، گیجی؛ نه برای ضربه دائمی |
| Combat/Sword | SwordSlash هلال جهت‌دار، SwordHit تماس، Critical تأکید، SwordSpin چرخش | هم‌راستا با مسیر سلاح و زمان hit؛ Legacy را فقط اگر دلیل بصری وجود دارد |
| Combat/Magic | Charge جمع‌شدن انرژی، Aura/Enchant پیرامونی، Circle/Field/Shield/Sphere محدوده یا پوشش، PillarBlast عمودی، Nova شعاعی، Buff ارتقا | از Shape برای بیان محدوده استفاده کن اما مرز واقعی Gameplay جدا باشد |
| Combat/Missiles و Muzzleflash | خانواده رنگ و عنصر مشترک (Fireball, Frost, Lightning, Shadow, Nova, MagicSoft…)؛ Missile حرکت‌نما، Muzzleflash مبدا پرتاب | سه فاز مبدا/مسیر/Impact را هماهنگ کن؛ خود ذره منطق Projectile نیست |
| Combat/Nova | موج انرژی شعاعی Standard/Fire/Lightning/Frost | Skill AoE یا موج ضربه؛ حلقه را با شعاع اثر واقعی تنظیم کن |
| Combat/Death, Blood, Text | حذف شخصیت، پاشش رنگی یا متن کارتونی | برای بازی کودک/خانوادگی جایگزین Star/Poof بدون خون انتخاب کن؛ Text با Localization هماهنگ |
| Combat/Flamethrower, BombFuse | جریان شعله یا Fuse انتظار | جریان با جهت، پایان کنترل‌شده؛ برای نشان دادن خطر قبل از ضربه |
| Environment/Fire | Cartoon/Torch/Field؛ Soft Additive یا Alpha Blend؛ Spiky؛ TallFire؛ Trails | شعله گوشه صحنه یا آتش جادویی؛ Additive روشن و نرم، Alpha Blend خواناتر روی زمینه روشن، تست واقعی |
| Environment/Smoke, Fog, Dust | ابرها، مه، گرد خاک؛ پوسته سخت یا نرم | DustDirtyPoof برای قدم/فرود، DustMotes برای جو محیط؛ Fog بزرگ در HUD مناسب نیست |
| Environment/Water, Liquid, Underwater | قطره، موج، آبشار، برخورد سطح، پاشش | WaterRipple برای سطح، WaterSurfaceSplashSmall برای سقوط جزئی؛ جهت و plane واقعی |
| Environment/Weather, Fireflies, Stars | باران/برف، نقاط نورانی، مه ستاره‌ای | Low-density در پس‌زمینه؛ مزاحم بازی یا مصرف GPU نشود |
| Environment/Lightning, Sparks | زیگزاگ الکتریکی Sharp/Soft، خطوط جرقه | برق و ضربه تیز؛ Flash شدید را کاهش بده |
| Environment/Confetti, Firework | Blast پخش انفجاری، Directional جهت‌دار، Shower ریزش؛ Firework نمایش جشن | جایزه بزرگ و پیروزی؛ از خانواده رنگ متناسب Theme |
| Environment/Bubbles | حباب گرد شفاف/براق | زیرآب، صابون، فضای دوستانه |
| Interactive/Healing | HealOnce، HealField، HealNova، HealStream | مثبت، بازیابی، جریان درمان؛ علامت + با نقش واضح |
| Interactive/Portals | SpinPortal چرخشی، SimplePortal ساده، SoftPortal نرم | Teleport یا دروازه؛ حلقه با جهت ورود و sorting |
| Interactive/Loot | ChestAppear، GlowOrb، ItemSparkle، TreasureGlowRays | ظاهر شدن صندوق، جلب توجه لوت، رده‌بندی کمیابی |
| Interactive/Powerups | PowerOrb، PowerOrbSmall، PowerOrbElemental، PowerOrbSciFi، PowerupActivate، PowerupGlow | انرژی غیرفعال/آماده، فعال‌سازی، ارتقا؛ Activate را از Orb Loop تفکیک کن |
| Interactive/Sparkle, Stars, Money | SparkleSolo/Area، StarPoof/Stream/Trail، MoneyCoin و Dollarbill Blast/Fountain/Shower | دریافت، امتیاز، Coin shower؛ برای تأیید کوچک SparkleSolo |
| Interactive/Zone | BasicZone/BasicZoneWall/MagicZone/SpinZone | مشخص کردن فضای امن، محدوده؛ Collider و radius جدا |
| Interactive/Emojis, Hearts, Feathers, Flares, Trails | بیان احساس، قلب، پر، نور و رد | واکنش، علاقه/سلامت، پرواز و سرعت؛ بیش از حد شلوغ نکن |
| Prefabs 2D | خانواده Explosions/Water/Weather/Blood چیده‌شده برای 2D | برای دوربین پهلو ابتدا این‌ها را بررسی کن؛ رفتار در Orthographic و Sorting تأیید شود |

### واژه‌نامه بصری (ترکیب نام + Asset و نه تضمین Render)

- `Soft`: مرز محو و درخشش تدریجی؛ آرام، جادویی یا پس‌زمینه؛ `Sharp/Spiky`: نوک تیز و کنتراست، ضربه سریع. `Cartoon/Cartoony`: شکل واضح و پررنگ، برای minigame و arcade.
- `Blast/Poof/Burst`: نامزد بازخورد لحظه‌ای؛ `Shower/Stream/Trail/Field`: نامزد انتشار ممتد یا در مسیر؛ `Loop/Once` نیز فقط راهنماست. **مثال واقعی:** CSV برای ConfettiBlastRainbow مقدار loopsParticles=True ثبت کرده، پس از Blast نتیجهٔ one-shot قطعی نگیر.
- `Spin/Vortex/Nova`: حرکت چرخشی/شعاعی، برای جذب، Portal و موج؛ `Directional/Tall`: راستای اثر را با دوربین بررسی کن.
- نام رنگ فقط Hint است؛ رنگ ParticleSystem، Color over Lifetime و رنگ Material می‌توانند با نام متفاوت باشند. برای recolor حفظ کنتراست و Hue هماهنگ با Theme ضروری است.
- `2x2/3x3/4x4/spritesheet`: احتمال Texture Sheet Animation؛ یک فریم را به‌عنوان شکل کل جلوه تفسیر نکن.

### Texture atlas — شواهد تصویری مستقیم

این تصاویر در `Textures/` یا زیرشاخه آن هستند. نسبت به ریشه ETFX در ستون texture_dependencies CSV مسیر واقعی مشاهده می‌شود. تصویر سفید/خاکستری می‌تواند عمداً ماسک رنگ‌پذیر باشد؛ سفید به معنای رنگ Prefab نیست.

| نام Texture یا خانواده | شکل مشاهده‌شده | استفاده هنری |
|---|---|---|
| cloud, cloud_2x2_hard, cloud_2x2_hardshadow, cloud_2x2_soft, cloud_soft | چند لوب ابری؛ hard لبه تخت، hardshadow حجم لبه، soft لکه محو | پووف گرد، دود، dust |
| explosion, explosionring, explosion_spritesheet* | ستاره چندنوک، حلقه چندنوک توخالی، توالی دایره/هلال | ضربه یا موج شعاعی |
| star, star_outline, star_outlined, star_outlined_colored | ستاره پنج‌پر سفید، خط دور، ستاره با حاشیه خاکستری، طلایی با حاشیه نارنجی | امتیاز و جشن؛ لبه رنگی آماده در برابر tint سفید |
| sparkle, sparkle2, glow, glow2, glow3, glow4 | ستاره چهارپر، صلیب باریک، لکه نور نرم، پرتوهای شعاعی | accent کمیابی و درخشش پشت آیتم |
| portal_stripes, portal_stripes2/3/4/5, portal_stripes_soft, portal_glow | چهار نمونه حلقه مارپیچی فیروزه‌ای، طلایی، بنفش، قرمز، سبز، خاکستری؛ هاله مه‌آلود | چرخش Portal و مرز گذرگاه |
| magic_runecircle, magic_orb*, magic_blast, magic_line | دایره خطی با رونی، گوی نورانی، انفجار نور ستاره‌ای، خط نور | Spell/Zone/Orb |
| slash, wave, wave2, wave3, circlecurve* | هلال‌های نوک‌تیز و دنباله‌دار، حلقه چرخشی | برش/ضربه جهت‌دار، Spin |
| lightning1/2, lightning_spritesheet_3x3 | زیگزاگ سفید یا فیروزه‌ای و فریم‌های کوچک | برق و ضربه سریع |
| fire2x2, fire_ground3x3, fire_ground_soft*, fire_soft*, fire_soft_spiky | شعله‌های چندفریمی عمودی یا چسبیده به زمین، نرم/نوک‌دار، نسخه زرد-نارنجی | آتش زمینی، شعله، هاله |
| bubble_half*, bubble_round*, bubble_soap | نیم‌حباب و حباب گرد با انعکاس سفید؛ soap با لبه رنگین | مایع، سپر یا حباب |
| waterspray, drop, splat01/02/03 | نقطه‌های آب، قطره کشیده، پاشش شاخه‌دار | آب و تماس با سطح |
| confetti, confetti_blur, coins, coins_outline, moneybills* | کاغذهای رنگارنگ قوسی، نسخه محو، سکه طلایی در زوایای مختلف، اسکناس سبز | پیروزی، ارز، جایزه |
| healing, heart, heart2, heart2broken*, skull*, feather*, talkbubble* | صلیب‌های کوچک، قلب سفید/صورتی/شکسته، جمجمه کارتونی، پر، حباب گفتار | وضعیت مثبت/منفی، بیان احساس |
| Aura_punch (فایل aura_punch), aura_slam, lightray*, line_sharp* | شکل موج تند، ستون‌های نور، پرتو و خط کشیده | ضربه سنگین یا حرکت |

### نمونه تصمیم دقیق با زنجیره شواهد

| Prefab (مسیر کوتاه از CSV) | شواهدِ dependency | انتخاب پیشنهادی و شرط |
|---|---|---|
| StarBurst2D | rectangle + star | ستاره و شکل کشیده، نامزد match/pickup کوتاه؛ manifest loop=false؛ Frame 0/peak/end |
| ConfettiBlastRainbow | cloud_2x2_hard + confetti + glow | کاغذ رنگی همراه ابر و نور، جشن بزرگ؛ loop=true گزارش شده، Stop و lifetime بررسی شود |
| SpinPortalPurple | portal_stripes3 + portal_glow + glow؛ Light | مارپیچ بنفش و هاله؛ مناسب ورودی جادویی؛ Loop و Light هزینه دارند |
| HealOnce | healing + glow | صلیب و درخشش؛ بازخورد درمان کوتاه؛ رنگ نهایی از ParticleSystem |
| ItemSparkleYellow | جست‌وجو نام و texture_dependencies | علامت توجه روی لوت طلایی؛ فقط پس از دیدن Render و Loop |
| MoneyCoinFountain | جست‌وجو نام و texture_dependencies | نامزد فوران سکه، نه Animation پرواز ارز به HUD؛ آن را با DOTween/adapter بساز |

## ۸. کاتالوگ همراه و الگوریتم انتخاب AI

فایل [Epic_Toon_FX_VisualCatalog.csv](Epic_Toon_FX_VisualCatalog.csv) دارای **695 ردیف Prefab واقعی** نسخه GDK است. مسیر نسبت به ریشه پکیج، ObjectKey (GUID:LocalFileID)، خانواده و زیرخانواده، واژه‌های نام، حدس نقش/رنگ/سبک، پوشه 2D، loopsParticles، components، Materials و PNG dependency واقعی را ثبت می‌کند. ستون observed_texture_motifs برای وابستگی‌های تصویری شناخته‌شده، شکل مشاهده‌شده در Texture را به انگلیسی ثبت می‌کند؛ خالی بودن آن یعنی این نوع شاهد طبقه‌بندی نشده است، نه نبود جلوه. وابستگی‌ها از AssetManifest نسخه 2026-12-18 آمده‌اند؛ ممکن است وابستگی‌های غیرمستقیم/Runtime را کامل نشان ندهند. رندر Prefab انجام نشده؛ برچسب‌های name_inferred را حقیقت تصویری ندان.

1. Intent را به نقش کوتاه تبدیل کن (مثلاً `pickup + small + gold + 2D + one-shot`).
2. Family مناسب را فیلتر کن (Loot/Sparkle/Stars یا Explosions با Star). نام و dependency را تطبیق بده. 2D folder مقدم، اما استاندارد ممکن است با تنظیم Sorting مناسب باشد.
3. Loop و components فیلتر کن (Light/Audio/Trails برای موبایل و Popup)، حداکثر 3 نامزد. وجود Loop=false پایان تضمینی نیست.
4. Instantiate در Scene ایزوله با پس‌زمینه و دوربین مشابه. از شروع، اوج و پایان فریم بگیر، در Loop حداقل یک چرخه؛ جهت، شکل، پالت نهایی، تراکم، شفافیت و حداکثر پوشش صفحه را توصیف کن.
5. برای تغییر رنگ، همه ParticleSystemهای فرزند (startColor، Color over Lifetime، trails، Material، Light) را بررسی کن. برای Scale، مطابق README محلی Stretched Billboard Length Scale و Trail/Light/Audio را جدا تست کن. Prefab اصلی دست‌نخورده.
6. اجرای نهایی با FeedbackCue/VfxDefinition و مدیریت توقف؛ گزارش GUID، دلیل انتخاب، تصویر بازبینی و اندازه/زمان/هزینه در دستگاه. اگر ابزار Preview در دسترس نبود، انتخاب را موقت اعلام کن.

### دستور بصری بر اساس نوع بازی
- Match puzzle: StarBurst2D یا SparkleSolo، ابر کوچک برای حذف کاشی، Confetti برای تکمیل مرحله؛ Scale کوچک‌تر از خانه، تغییر چند خانه همزمان نباید کل Board را بپوشاند.
- Runner: DustDirtyPoofSoft در تماس زمین، Trail کوتاه در سرعت، Sparkle هنگام pickup؛ ذره مسیر را نپوشاند.
- Casual RPG: خانوادهٔ هم‌رنگ Muzzle/Missile/Explosion یا Slash/Hit، HealOnce مثبت، MagicZone برای محدوده؛ PowerOrb جهت نشان دادن Buff، نه مدل مستقل.
- Reward popup: Fxهای UI Kit زیر Canvas معمولاً مناسب‌ترند؛ world-space ETFX تنها با دوربین/Canvas مناسب؛ جشن بزرگ پشت اطلاعات نتیجه.
- محیط طبیعت: مه خیلی کم، Fireflies در پس‌زمینه، WaterRipple در محل تماس؛ فضای منفی و جداسازی لایه‌ها حفظ شود.

### منابع سازنده
- [Epic Toon FX — Unity Asset Store](https://assetstore.unity.com/packages/vfx/particles/epic-toon-fx-57772)؛ تعداد/قابلیت نسخه تجاری جدید ممکن است متفاوت باشد؛ نسخه GDK معیار انتخاب است.
- `ETFX Readme.txt` و READMEهای دسته‌های Combat/Environment/Interactive محلی: راهنمای جهت، Scaling، اجزای کمکی و نسخه‌های 2D.
- شواهد داخلی: تصاویر PNG زیر Textures، وابستگی‌های AssetManifest و Prefab/Materialهای دقیق. هیچ ویدیو یا رندر Runtime از این نسخه به‌عنوان مشاهده قطعی ادعا نشده است.


## Visual Intelligence V3 (Phase 1–2)

برای کاتالوگ ساختاریافته، سطح شواهد، انتخاب بصری و استخراج Preview واقعی از [راهنمای V3](VisualIntelligence/README.md) شروع کن. شناسه‌های قبلی حفظ شده‌اند؛ خروجی Unity در Library پروژه است و به معنای تست Play Mode یا عملکرد Android نیست.
