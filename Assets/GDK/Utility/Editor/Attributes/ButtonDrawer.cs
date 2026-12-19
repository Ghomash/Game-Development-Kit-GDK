using Ghomash.Utility;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(MonoBehaviour), true)]
public class ButtonDrawer : Editor
{
    // دیکشنری برای ذخیره مقادیر ورودی پارامترهای هر تابع
    // کلید: ترکیبی از ID شیء + نام تابع
    private Dictionary<string, object[]> _paramValues;

    private void OnEnable()
    {
        _paramValues = new Dictionary<string, object[]>();
    }

    public override void OnInspectorGUI()
    {
        // اول، متغیرهای معمولی را رسم کن
        base.OnInspectorGUI();

        // اگر هدف وجود نداشت، خارج شو
        if (target == null)
            return;

        // دریافت تمام متدها (شامل متدهای کلاس پایه و استاتیک)
        var methods = target.GetType()
            .GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic |
                        BindingFlags.Static | BindingFlags.FlattenHierarchy);

        bool hasButton = false;

        foreach (var method in methods)
        {
            // بررسی وجود Attribute روی متد
            var attr = method.GetCustomAttribute<ButtonAttribute>();
            if (attr == null)
                continue;

            hasButton = true;

            // ---------- اعمال Spacing قبل از دکمه ----------
            if (attr.SpaceBefore > 0)
                GUILayout.Space(attr.SpaceBefore);

            // ---------- بررسی حالت اجرایی (Mode) ----------
            bool isPlayMode = Application.isPlaying;
            bool isEnabled = true;
            if (attr.Mode == ButtonMode.PlayModeOnly && !isPlayMode)
                isEnabled = false;
            else if (attr.Mode == ButtonMode.EditModeOnly && isPlayMode)
                isEnabled = false;

            // ---------- دریافت پارامترهای تابع ----------
            var parameters = method.GetParameters();
            string methodKey = $"{target.GetEntityId()}_{method.Name}";

            // اگر تابع پارامتر داشت، مقادیر را از دیکشنری بازیابی کن
            object[] paramValues = null;
            if (parameters.Length > 0)
            {
                if (!_paramValues.ContainsKey(methodKey))
                {
                    // مقداردهی اولیه با مقادیر پیش‌فرض
                    paramValues = new object[parameters.Length];
                    for (int i = 0; i < parameters.Length; i++)
                    {
                        paramValues[i] = GetDefaultValue(parameters[i].ParameterType);
                    }
                    _paramValues[methodKey] = paramValues;
                }
                else
                {
                    paramValues = _paramValues[methodKey];
                }
            }

            // ---------- رسم دکمه و پارامترها (در یک باکس) ----------
            EditorGUILayout.BeginVertical("box");

            // اگر پارامتر داشت، ابتدا فیلدهای ورودی را رسم کن
            if (parameters.Length > 0)
            {
                for (int i = 0; i < parameters.Length; i++)
                {
                    var paramType = parameters[i].ParameterType;
                    var paramName = parameters[i].Name;

                    // رسم فیلد ورودی بر اساس نوع پارامتر
                    paramValues[i] = DrawParameterField(paramName, paramType, paramValues[i]);
                }
                // ذخیره مجدد مقادیر در دیکشنری (در صورت تغییر)
                _paramValues[methodKey] = paramValues;
            }

            // ---------- تنظیم رنگ دکمه ----------
            if (!string.IsNullOrEmpty(attr.ColorHex))
            {
                if (ColorUtility.TryParseHtmlString(attr.ColorHex, out Color color))
                {
                    GUI.backgroundColor = color;
                }
            }

            // ---------- غیرفعال کردن دکمه در صورت لزوم ----------
            EditorGUI.BeginDisabledGroup(!isEnabled);

            // تعیین نام دکمه
            string buttonLabel = string.IsNullOrEmpty(attr.Label) ? method.Name : attr.Label;

            // رسم خود دکمه با ارتفاع بیشتر
            if (GUILayout.Button(buttonLabel, GUILayout.Height(30)))
            {
                // اجرای تابع در صورت کلیک
                ExecuteMethod(method, paramValues);
            }

            EditorGUI.EndDisabledGroup();

            // ریست رنگ به حالت عادی
            GUI.backgroundColor = Color.white;

            // اگر غیرفعال بود، پیام راهنما نشان بده
            if (!isEnabled)
            {
                string modeText = isPlayMode ? "Edit Mode" : "Play Mode";
                EditorGUILayout.HelpBox($"این دکمه فقط در حالت {modeText} فعال است.", MessageType.Info);
            }

            EditorGUILayout.EndVertical();

            // ---------- اعمال Spacing بعد از دکمه ----------
            if (attr.SpaceAfter > 0)
                GUILayout.Space(attr.SpaceAfter);
        }

        // اگر حداقل یک دکمه وجود داشت، یک خط جداکننده برای زیبایی رسم کن
        if (hasButton)
        {
            EditorGUILayout.Separator();
        }
    }

    // --------------------------------------
    // توابع کمکی
    // --------------------------------------

    /// <summary>
    /// دریافت مقدار پیش‌فرض برای هر نوع داده
    /// </summary>
    private object GetDefaultValue(System.Type type)
    {
        if (type.IsValueType)
            return System.Activator.CreateInstance(type);
        return null; // برای reference types مانند string
    }

    /// <summary>
    /// رسم فیلد ورودی بر اساس نوع پارامتر
    /// </summary>
    private object DrawParameterField(string name, System.Type type, object currentValue)
    {
        if (type == typeof(int))
            return EditorGUILayout.IntField(name, (int)currentValue);
        if (type == typeof(float))
            return EditorGUILayout.FloatField(name, (float)currentValue);
        if (type == typeof(string))
            return EditorGUILayout.TextField(name, (string)currentValue);
        if (type == typeof(bool))
            return EditorGUILayout.Toggle(name, (bool)currentValue);
        if (type == typeof(Vector2))
            return EditorGUILayout.Vector2Field(name, (Vector2)currentValue);
        if (type == typeof(Vector3))
            return EditorGUILayout.Vector3Field(name, (Vector3)currentValue);
        if (type.IsEnum)
            return EditorGUILayout.EnumPopup(name, (System.Enum)currentValue);

        // اگر نوع پشتیبانی نشد، یک TextBox فقط برای نمایش بده
        EditorGUILayout.LabelField(name, $"نوع '{type.Name}' پشتیبانی نمی‌شود.");
        return currentValue;
    }

    /// <summary>
    /// اجرای متد با مدیریت Coroutine و خطاها
    /// </summary>
    private void ExecuteMethod(MethodInfo method, object[] parameters)
    {
        try
        {
            // تشخیص استاتیک بودن
            object targetObject = method.IsStatic ? null : target;

            // اگر خروجی از نوع Coroutine (IEnumerator) بود
            if (method.ReturnType == typeof(IEnumerator))
            {
                if (!Application.isPlaying)
                {
                    EditorUtility.DisplayDialog("خطا", "اجرای Coroutine فقط در حالت Play Mode امکان‌پذیر است.", "باشه");
                    return;
                }

                if (target is MonoBehaviour mb)
                {
                    // متد را صدا بزن تا IEnumerator را دریافت کند
                    IEnumerator coroutine = (IEnumerator)method.Invoke(targetObject, parameters);
                    if (coroutine != null)
                    {
                        mb.StartCoroutine(coroutine);
                        Debug.Log($"Coroutine '{method.Name}' با موفقیت شروع شد.");
                    }
                }
                else
                {
                    Debug.LogError("هدف برای اجرای Coroutine باید از نوع MonoBehaviour باشد.");
                }
            }
            else
            {
                // اجرای تابع معمولی
                var result = method.Invoke(targetObject, parameters);

                // اگر خروجی داشت، آن را در کنسول لاگ کن (اختیاری)
                if (method.ReturnType != typeof(void))
                {
                    Debug.Log($"نتیجه اجرای '{method.Name}': {result}");
                }
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError($"خطا در اجرای متد '{method.Name}': {e.InnerException?.Message ?? e.Message}");
            EditorUtility.DisplayDialog("خطا", $"اجرای متد با شکست مواجه شد!\n{e.InnerException?.Message ?? e.Message}", "باشه");
        }
    }
}