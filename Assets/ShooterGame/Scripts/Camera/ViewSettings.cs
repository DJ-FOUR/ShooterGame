using UnityEngine;

/// <summary>
/// 视角设置的数据层：只管四个数值的存读和"改了立刻生效"。
/// 不认识 UI（Slider），也不认识相机 —— 真正写进相机的活交给 ViewModeController。
///
/// 四个下标的含义固定，UI 的滑块顺序必须和这里一致：
///   0 = 第一人称视野 FOV
///   1 = 俯视视野大小（正交 size）
///   2 = 视角切换时长
///   3 = 鼠标灵敏度
/// </summary>
public static class ViewSettings
{
    public const int Fov = 0;
    public const int OrthoSize = 1;
    public const int Transition = 2;
    public const int Sensitivity = 3;

    public const int Count = 4;

    public static readonly string[] Keys =
    {
        "view.fov",
        "view.orthosize",
        "view.transition",
        "view.sensitivity"
    };

    public static readonly float[] Defaults = { 70f, 4.5f, 0.5f, 2f };

    public static readonly float[] Min = { 55f, 3f, 0.2f, 0.5f };

    public static readonly float[] Max = { 100f, 7f, 1.2f, 6f };

    /// <summary>UI 显示格式，和上面的下标一一对应</summary>
    public static readonly string[] Formats = { "{0:F0}°", "{0:F1}", "{0:F2}s", "{0:F1}" };

    public static float Get(int index)
    {
        if (index < 0 || index >= Count) return 0f;
        return Mathf.Clamp(PlayerPrefs.GetFloat(Keys[index], Defaults[index]), Min[index], Max[index]);
    }

    public static float[] GetAll()
    {
        float[] values = new float[Count];
        for (int i = 0; i < Count; i++) values[i] = Get(i);
        return values;
    }

    /// <summary>改值：先落盘，再尝试立刻应用到场景里的相机</summary>
    public static void Set(int index, float value)
    {
        if (index < 0 || index >= Count) return;

        float clamped = Mathf.Clamp(value, Min[index], Max[index]);
        PlayerPrefs.SetFloat(Keys[index], clamped);

        ViewModeController controller = Object.FindObjectOfType<ViewModeController>();
        if (controller != null) ApplyTo(controller, index, clamped);
    }

    public static void Save()
    {
        PlayerPrefs.Save();
    }

    public static void ResetAll()
    {
        for (int i = 0; i < Count; i++) Set(i, Defaults[i]);
    }

    /// <summary>相机启动时调用：没有存档就用 Inspector 里的值当默认，然后读回来</summary>
    public static void EnsureDefaults(float fov, float orthoSize, float transition, float sensitivity)
    {
        float[] fallback = { fov, orthoSize, transition, sensitivity };
        for (int i = 0; i < Count; i++)
        {
            if (!PlayerPrefs.HasKey(Keys[i]))
                PlayerPrefs.SetFloat(Keys[i], Mathf.Clamp(fallback[i], Min[i], Max[i]));
        }
    }

    public static void ApplyTo(ViewModeController controller)
    {
        if (controller == null) return;

        for (int i = 0; i < Count; i++)
            ApplyTo(controller, i, Get(i));
    }

    private static void ApplyTo(ViewModeController controller, int index, float value)
    {
        switch (index)
        {
            case Fov: controller.SetFieldOfView(value); break;
            case OrthoSize: controller.SetOrthoSize(value); break;
            case Transition: controller.SetTransitionDuration(value); break;
            case Sensitivity: controller.SetSensitivity(value); break;
        }
    }
}
