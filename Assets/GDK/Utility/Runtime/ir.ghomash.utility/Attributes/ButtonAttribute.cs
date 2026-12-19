using System;
using UnityEngine;

namespace Ghomash.Utility
{
    /// <summary>
    /// حالت‌های اجرایی دکمه
    /// </summary>
    public enum ButtonMode
    {
        Always,         // همیشه فعال (هم در Edit و هم در Play)
        PlayModeOnly,   // فقط در حین اجرا (Play Mode)
        EditModeOnly    // فقط در حالت ویرایش (Edit Mode)
    }

    /// <summary>
    /// با قرار دادن این Attribute بالای یک تابع (متد)، یک دکمه در Inspector ساخته می‌شود.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
    public class ButtonAttribute : Attribute
    {
        // نام نمایشی دکمه (اگر null باشد، نام خود تابع نمایش داده می‌شود)
        public string Label { get; private set; }

        // حالت اجرایی
        public ButtonMode Mode { get; set; } = ButtonMode.Always;

        // فاصله (ارتفاع) خالی قبل از دکمه
        public float SpaceBefore { get; set; } = 0f;

        // فاصله (ارتفاع) خالی بعد از دکمه
        public float SpaceAfter { get; set; } = 0f;

        // رنگ دکمه به صورت هگزادسیمال (مثلاً "#FF0000" برای قرمز)
        public string ColorHex { get; set; } = null;

        // سازنده بدون پارامتر (نام دکمه = نام تابع)
        public ButtonAttribute() { }

        // سازنده با پارامتر (نام دکمه = مقدار ورودی)
        public ButtonAttribute(string label)
        {
            Label = label;
        }
    }
}