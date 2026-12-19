# DOTween — مستندات وابستگی

## نقش

`DOTween` موتور Tween برای تغییر تدریجی مقدارها، Transform، Audio، UI، Physics، Sprite و TextMeshPro است. GameKit از آن برای Fade صدا، Scene Transition و برخی Feedbackها استفاده می‌کند و در `Ghomash.GameKit.asmdef` به `DOTween.dll` ارجاع مستقیم دارد.

## ساختار موجود

- `DOTween/`: هسته‌ی Runtime و Moduleهای Audio، Physics، Physics2D، Sprite، UI و Unity Version.
- `DOTweenPro/`: `DOTweenAnimation`، Shortcutها و Inspector/Preview Editor.
- DLLهای `DOTween`, `DOTweenPro`, `DemiLib` و XML/MDB در بسته وجود دارند.

## الگوی استفاده در پروژه

```csharp
transform.DOMove(target, 0.25f);
canvasGroup.DOFade(1f, 0.2f);
DOTween.To(() => source.volume, v => source.volume = v, 0f, 0.25f);
```

Tweenهای دائمی باید با `DOKill` یا lifecycle مالک کنترل شوند تا بعد از Destroy شدن GameObject Callback باقی نماند. برای زمان واقعی بازی و Pause، `SetUpdate(true)` یا تنظیمات Timescale را آگاهانه انتخاب کنید.

## قرارداد با GameKit

Gameplay نباید برای هر تغییر ساده Tween جدید و بدون مدیریت بسازد. Feedback و Transition موجود GameKit را استفاده کنید. اگر Tween اختصاصی لازم است، Target و Kill behavior را در همان Feature نگه دارید.
