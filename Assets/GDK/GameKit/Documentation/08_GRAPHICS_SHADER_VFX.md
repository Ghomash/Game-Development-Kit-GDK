# Graphics، Shader و VFX

## ShaderMaterialProfile

`ShaderMaterialProfile` شناسه، Shader، رنگ پایه، Dissolve، Hit Flash، Glow و نام Propertyهای Shader را نگه می‌دارد. `ShaderMaterialController` با `MaterialPropertyBlock` تغییرات را روی Renderer اعمال می‌کند تا Material مشترک پروژه تغییر نکند.

APIهای اصلی:

- `ApplyProfile`
- `SetFloat`
- `SetColor`
- `AnimateDissolve`
- `AnimateHitFlash`

این API برای Shaderهای موجود در AllIn1 Sprite Shader، Shader Graph و Shaderهای سفارشی قابل استفاده است، به شرط آنکه نام Propertyها در Profile درست ثبت شود.

## VfxDefinition و VfxService

`VfxDefinition` Prefab، دسته، طول عمر، Pool و Tagهای VFX را ثبت می‌کند. `VfxService` اجرای VFX را با Object Pool یکپارچه می‌کند و پس از پایان عمر، نمونه را آزاد یا حذف می‌کند.

دسته‌های پیشنهادی:

- `combat`
- `environment`
- `interactive`
- `reward`
- `ui`

Feedbackهای پرتکرار باید از Pool استفاده کنند. VFXهای مستقل و کم‌تکرار می‌توانند بدون Pool اجرا شوند.
