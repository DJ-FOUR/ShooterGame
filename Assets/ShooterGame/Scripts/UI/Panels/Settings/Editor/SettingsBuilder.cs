using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.Events;

/// <summary>
/// 设置面板生成器。
/// 菜单：Tools → UI → 构建设置面板
/// 生成：Assets/Resources/Panel/Settings.prefab
/// 只使用 Unity 内置的默认贴图，不需要任何美术资源。
/// </summary>
public static class SettingsBuilder
{
    private const string PrefabPath = "Assets/Resources/Panel/Settings.prefab";
    private const string ConfirmPrefabPath = "Assets/Resources/Panel/Confirm.prefab";
    private const string PrefabFolder = "Assets/Resources/Panel";

    private static DefaultControls.Resources _res;
    private static Font _font;

    private static readonly Color PanelColor = new Color(0.13f, 0.14f, 0.16f, 0.98f);
    private static readonly Color DarkColor = new Color(0.20f, 0.18f, 0.16f, 1f);
    private static readonly Color TextColor = Color.white;
    private static readonly Color GoldColor = new Color(0.85f, 0.68f, 0.35f, 1f);

    [MenuItem("Tools/UI/构建设置面板")]
    public static void Build()
    {
        PrepareResources();

        GameObject root = new GameObject("Settings", typeof(RectTransform));
        RectTransform rootRt = root.GetComponent<RectTransform>();
        Stretch(rootRt);

        SettingsView view = root.AddComponent<SettingsView>();

        // 全屏压暗层（同时挡住背后的点击）
        Image dim = AddImage(root.transform, "Dim", new Color(0f, 0f, 0f, 0.55f));
        Stretch(dim.rectTransform);

        // 面板底板
        Image frame = AddImage(root.transform, "Frame", PanelColor);
        PlaceCenter(frame.rectTransform, new Vector2(1040f, 640f), Vector2.zero);

        // 标题
        Text title = AddText(frame.transform, "设置", 44, TextAnchor.MiddleCenter);
        PlaceCenter(title.rectTransform, new Vector2(900f, 64f), new Vector2(0f, 262f));

        // 左侧导航
        GameObject nav = CreateUI("LeftNav", frame.transform);
        PlaceCenter(Rect(nav), new Vector2(240f, 480f), new Vector2(-370f, -20f));
        VerticalLayoutGroup navLayout = nav.AddComponent<VerticalLayoutGroup>();
        navLayout.spacing = 12f;
        navLayout.padding = new RectOffset(12, 12, 12, 12);
        navLayout.childControlWidth = true;
        navLayout.childControlHeight = true;
        navLayout.childForceExpandWidth = true;
        navLayout.childForceExpandHeight = false;

        string[] tabNames = { "GRAPHICS", "AUDIO", "CONTROLS", "GAMEPLAY" };
        // tabLabels 是界面显示文字，tabNames 只用于对象命名（保持英文稳定）
        string[] tabLabels = { "显示", "音频", "操控", "玩法" };
        Image[] tabImages = new Image[tabNames.Length];
        for (int i = 0; i < tabNames.Length; i++)
        {
            GameObject btn = DefaultControls.CreateButton(_res);
            btn.name = "Tab_" + tabNames[i];
            btn.transform.SetParent(nav.transform, false);

            LayoutElement le = btn.AddComponent<LayoutElement>();
            le.preferredHeight = 66f;
            le.preferredWidth = 210f;

            Button button = btn.GetComponent<Button>();
            button.transition = Selectable.Transition.None;   // 自己控制高亮色

            Text label = btn.GetComponentInChildren<Text>();
            if (label != null)
            {
                label.text = tabLabels[i];
                label.fontSize = 22;
                label.color = TextColor;
                label.alignment = TextAnchor.MiddleCenter;
            }

            tabImages[i] = btn.GetComponent<Image>();
            tabImages[i].color = DarkColor;
        }

        // 右侧内容区
        GameObject content = CreateUI("Content", frame.transform);
        PlaceCenter(Rect(content), new Vector2(680f, 490f), new Vector2(120f, -20f));

        Text pageTitle = AddText(content.transform, "显示设置", 30, TextAnchor.MiddleCenter);
        PlaceCenter(pageTitle.rectTransform, new Vector2(640f, 50f), new Vector2(0f, 200f));

        GameObject[] pages = new GameObject[tabNames.Length];
        for (int i = 0; i < pages.Length; i++)
        {
            pages[i] = CreateUI("Page_" + tabNames[i], content.transform);
            RectTransform prt = Rect(pages[i]);
            prt.anchorMin = new Vector2(0f, 0f);
            prt.anchorMax = new Vector2(1f, 1f);
            prt.offsetMin = new Vector2(0f, 0f);
            prt.offsetMax = new Vector2(0f, -70f);
        }

        // ---------- GRAPHICS（视角设置，顺序必须和 ViewSettings 一致） ----------
        Slider[] viewSliders = new Slider[ViewSettings.Count];
        Text[] viewLabels = new Text[ViewSettings.Count];
        string[] viewRowLabels = { "第一人称视野", "俯视视野大小", "视角切换时长", "鼠标灵敏度" };
        for (int i = 0; i < ViewSettings.Count; i++)
        {
            MakeViewSliderRow(pages[0], i, viewRowLabels[i],
                ViewSettings.Min[i], ViewSettings.Max[i], ViewSettings.Defaults[i],
                ViewSettings.Formats[i], out viewSliders[i], out viewLabels[i]);
        }

        // ---------- AUDIO ----------
        // 顺序必须和 AudioChannel 枚举一致：Master / Music / Sfx
        string[] audioNames = { "主音量", "音乐", "音效" };
        float[] audioValues = { 0.70f, 0.60f, 0.80f };
        Slider[] audioSliders = new Slider[audioNames.Length];
        Text[] audioLabels = new Text[audioNames.Length];
        for (int i = 0; i < audioNames.Length; i++)
        {
            MakeSliderRow(pages[1], i, audioNames[i], audioValues[i], out audioSliders[i], out audioLabels[i]);
        }
        MakeToggleRow(pages[1], 3, "后台静音", false);

        // ---------- CONTROLS ----------
        string[] keyActions = { "前进", "后退", "左移", "右移", "射击", "冲刺", "暂停" };
        string[] keyLabels = { "W", "S", "A", "D", "鼠标左键", "SHIFT", "ESC" };
        for (int i = 0; i < keyActions.Length; i++)
        {
            MakeKeyRow(pages[2], i, keyActions[i], keyLabels[i]);
        }
        MakeToggleRow(pages[2], keyActions.Length, "反转 Y 轴", false);

        // ---------- GAMEPLAY ----------
        MakeToggleRow(pages[3], 0, "显示伤害数字", true);
        MakeToggleRow(pages[3], 1, "自动装弹", false);
        Transform difficulty = MakeRow(pages[3], 2, "难度");
        view.difficultyLabel = difficulty.parent.GetComponentInChildren<Text>();
        view.difficultyButtons = MakeDifficultyButtons(difficulty, view.difficultyLabel.font);
        view.SetDifficulty(0);

        // ---------- 底部按钮 ----------
        // 音量是实时生效、关面板自动存档，所以不需要“应用”按钮
        GameObject bottomBar = CreateUI("BottomBar", frame.transform);
        PlaceCenter(Rect(bottomBar), new Vector2(920f, 64f), new Vector2(0f, -260f));

        Button resetBtn = MakeBottomButton(bottomBar.transform, "ResetDefaults", "恢复默认", new Vector2(-330f, 0f));
        Button menuBtn = MakeBottomButton(bottomBar.transform, "MainMenu", "主菜单", new Vector2(0f, 0f));
        Button backBtn = MakeBottomButton(bottomBar.transform, "Back", "返回", new Vector2(330f, 0f));

        // ---------- 绑定按钮 ----------
        UnityEventTools.AddPersistentListener(tabImages[0].GetComponent<Button>().onClick, new UnityEngine.Events.UnityAction(view.ShowGraphics));
        UnityEventTools.AddPersistentListener(tabImages[1].GetComponent<Button>().onClick, new UnityEngine.Events.UnityAction(view.ShowAudio));
        UnityEventTools.AddPersistentListener(tabImages[2].GetComponent<Button>().onClick, new UnityEngine.Events.UnityAction(view.ShowControls));
        UnityEventTools.AddPersistentListener(tabImages[3].GetComponent<Button>().onClick, new UnityEngine.Events.UnityAction(view.ShowGameplay));

        UnityEventTools.AddPersistentListener(resetBtn.onClick, new UnityEngine.Events.UnityAction(view.ResetDefaults));
        UnityEventTools.AddPersistentListener(menuBtn.onClick, new UnityEngine.Events.UnityAction(view.MainMenu));
        UnityEventTools.AddPersistentListener(backBtn.onClick, new UnityEngine.Events.UnityAction(view.Back));

        // ---------- 填充视图引用 ----------
        view.pages = pages;
        view.tabImages = tabImages;
        view.pageTitle = pageTitle;
        view.pageTitles = new[] { pageTitle.text, "音频设置", "操控设置", "玩法设置" };
        view.audioSliders = audioSliders;
        view.audioLabels = audioLabels;
        view.viewSliders = viewSliders;
        view.viewLabels = viewLabels;
        view.viewFormats = ViewSettings.Formats;
        view.mainMenuButton = menuBtn.gameObject;

        // ---------- 初始状态 ----------
        // 预制体本身只保留显示页可见、页签高亮第 0 个。
        // 否则编辑模式下（Start 不会执行）四个页会叠在一起显示。
        for (int i = 0; i < pages.Length; i++)
        {
            pages[i].SetActive(i == 0);
            tabImages[i].color = (i == 0) ? GoldColor : DarkColor;
        }

        // ---------- 文字统一纯白 ----------
        Text[] allTexts = root.GetComponentsInChildren<Text>(true);
        for (int i = 0; i < allTexts.Length; i++) allTexts[i].color = Color.white;

        // ---------- 保存 ----------
        EnsureFolder(PrefabFolder);
        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);

        BuildConfirmPrefab();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Selection.activeObject = saved;
        EditorGUIUtility.PingObject(saved);

        Debug.Log("已生成设置面板：" + PrefabPath);
    }

    /// <summary>生成确认框（与设置面板同一套配色）</summary>
    private static void BuildConfirmPrefab()
    {
        GameObject root = new GameObject("Confirm", typeof(RectTransform));
        Stretch(root.GetComponent<RectTransform>());

        ConfirmView view = root.AddComponent<ConfirmView>();

        Image dim = AddImage(root.transform, "Dim", new Color(0f, 0f, 0f, 0.55f));
        Stretch(dim.rectTransform);

        Image box = AddImage(root.transform, "Box", PanelColor);
        PlaceCenter(box.rectTransform, new Vector2(560f, 300f), Vector2.zero);

        Text title = AddText(box.transform, "返回主菜单将丢失当前进度", 28, TextAnchor.MiddleCenter);
        PlaceCenter(title.rectTransform, new Vector2(500f, 60f), new Vector2(0f, 70f));

        Text sub = AddText(box.transform, "确定要返回吗？", 22, TextAnchor.MiddleCenter);
        PlaceCenter(sub.rectTransform, new Vector2(500f, 40f), new Vector2(0f, 15f));

        Button yes = MakeBottomButton(box.transform, "Yes", "是", new Vector2(-120f, -85f));
        Button no = MakeBottomButton(box.transform, "No", "否", new Vector2(120f, -85f));

        UnityEventTools.AddPersistentListener(yes.onClick, new UnityEngine.Events.UnityAction(view.Confirm));
        UnityEventTools.AddPersistentListener(no.onClick, new UnityEngine.Events.UnityAction(view.Cancel));

        PrefabUtility.SaveAsPrefabAsset(root, ConfirmPrefabPath);
        Object.DestroyImmediate(root);

        Debug.Log("已生成确认框：" + ConfirmPrefabPath);
    }

    // ---------------- 资源 ----------------

    private static void PrepareResources()
    {
        _res = new DefaultControls.Resources();
        _res.standard = LoadSprite("UI/Skin/UISprite.psd");
        _res.background = LoadSprite("UI/Skin/Background.psd");
        _res.inputField = LoadSprite("UI/Skin/InputFieldBackground.psd");
        _res.knob = LoadSprite("UI/Skin/Knob.psd");
        _res.checkmark = LoadSprite("UI/Skin/Checkmark.psd");
        _res.dropdown = LoadSprite("UI/Skin/DropdownArrow.psd");
        _res.mask = LoadSprite("UI/Skin/UIMask.psd");
        _font = LoadFont();
    }

    private static Sprite LoadSprite(string path)
    {
        Sprite sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>(path);
        return sprite;
    }

    private static Font LoadFont()
    {
        Font f = AssetDatabase.LoadAssetAtPath<Font>("Assets/ShooterGame/Fonts/LuckiestGuy/LuckiestGuy.ttf");
        if (f != null) return f;
        try { f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { }
        if (f == null)
        {
            try { f = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch { }
        }
        if (f == null) f = Font.CreateDynamicFontFromOSFont("Arial", 16);
        return f;
    }

    // ---------------- 行构建 ----------------

    private static Transform MakeRow(GameObject page, int index, string labelText)
    {
        GameObject row = CreateUI("Row_" + index, page.transform);
        RectTransform rt = Rect(row);
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -index * 46f);
        rt.sizeDelta = new Vector2(0f, 42f);

        Text label = AddText(row.transform, labelText, 22, TextAnchor.MiddleLeft);
        RectTransform lrt = label.rectTransform;
        lrt.anchorMin = new Vector2(0f, 0f);
        lrt.anchorMax = new Vector2(0.55f, 1f);
        lrt.offsetMin = new Vector2(12f, 0f);
        lrt.offsetMax = new Vector2(0f, 0f);

        GameObject slot = CreateUI("Control", row.transform);
        RectTransform srt = Rect(slot);
        srt.anchorMin = new Vector2(0.55f, 0f);
        srt.anchorMax = new Vector2(1f, 1f);
        srt.offsetMin = new Vector2(0f, 4f);
        srt.offsetMax = new Vector2(-12f, -4f);

        return slot.transform;
    }

    private static void MakeDropdownRow(GameObject page, int index, string label, string[] options)
    {
        Transform slot = MakeRow(page, index, label);

        GameObject dd = DefaultControls.CreateDropdown(_res);
        dd.name = "Dropdown_" + index;
        dd.transform.SetParent(slot, false);
        RectTransform rt = dd.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.offsetMin = new Vector2(0f, 2f);
        rt.offsetMax = new Vector2(0f, -2f);

        Dropdown dropdown = dd.GetComponent<Dropdown>();
        dropdown.ClearOptions();
        dropdown.AddOptions(new List<string>(options));

        // 下拉框默认是浅底深字，这里改成深底白字，和面板整体风格一致
        Image ddBg = dd.GetComponent<Image>();
        if (ddBg != null) ddBg.color = DarkColor;

        Transform arrow = dd.transform.Find("Arrow");
        if (arrow != null)
        {
            Image arrowImg = arrow.GetComponent<Image>();
            if (arrowImg != null) arrowImg.color = Color.white;
        }

        Transform template = dd.transform.Find("Template");
        if (template != null)
        {
            Image tplImg = template.GetComponent<Image>();
            if (tplImg != null) tplImg.color = PanelColor;

            Transform item = template.Find("Viewport/Content/Item");
            if (item != null)
            {
                Transform itemBg = item.Find("Item Background");
                if (itemBg != null)
                {
                    Image itemBgImg = itemBg.GetComponent<Image>();
                    if (itemBgImg != null) itemBgImg.color = DarkColor;
                }

                Transform check = item.Find("Item Checkmark");
                if (check != null)
                {
                    Image checkImg = check.GetComponent<Image>();
                    if (checkImg != null) checkImg.color = Color.white;
                }
            }
        }

        // 下拉框内的文字（当前值 + 列表项）也是纯白
        Text[] ddTexts = dd.GetComponentsInChildren<Text>(true);
        for (int i = 0; i < ddTexts.Length; i++) ddTexts[i].color = Color.white;
    }

    private static void MakeToggleRow(GameObject page, int index, string label, bool value)
    {
        Transform slot = MakeRow(page, index, label);

        GameObject tg = DefaultControls.CreateToggle(_res);
        tg.name = "Toggle_" + index;
        tg.transform.SetParent(slot, false);

        RectTransform rt = tg.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 0.5f);
        rt.anchorMax = new Vector2(0f, 0.5f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = new Vector2(0f, 0f);
        rt.sizeDelta = new Vector2(70f, 34f);

        // 去掉 DefaultControls 自带的 "Toggle" 文字标签
        Transform toggleLabel = tg.transform.Find("Label");
        if (toggleLabel != null) Object.DestroyImmediate(toggleLabel.gameObject);

        Toggle toggle = tg.GetComponent<Toggle>();
        toggle.isOn = value;
    }

    private static void MakeSliderRow(GameObject page, int index, string label, float value,
        out Slider slider, out Text valueLabel)
    {
        Transform slot = MakeRow(page, index, label);

        GameObject sl = DefaultControls.CreateSlider(_res);
        sl.name = "Slider_" + index;
        sl.transform.SetParent(slot, false);

        RectTransform rt = sl.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.offsetMin = new Vector2(0f, 8f);
        rt.offsetMax = new Vector2(-80f, -8f);

        slider = sl.GetComponent<Slider>();
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.value = value;

        valueLabel = AddText(slot, Mathf.RoundToInt(value * 100f) + "%", 20, TextAnchor.MiddleRight);
        RectTransform vrt = valueLabel.rectTransform;
        vrt.anchorMin = new Vector2(1f, 0f);
        vrt.anchorMax = new Vector2(1f, 1f);
        vrt.pivot = new Vector2(1f, 0.5f);
        vrt.anchoredPosition = new Vector2(-6f, 0f);
        vrt.sizeDelta = new Vector2(70f, 30f);
    }

    /// <summary>视角滑块：真实区间 + 数值文字（和 MakeSliderRow 的区别是不用 0~1 百分比）</summary>
    private static void MakeViewSliderRow(GameObject page, int index, string label,
        float min, float max, float value, string format,
        out Slider slider, out Text valueLabel)
    {
        Transform slot = MakeRow(page, index, label);

        GameObject sl = DefaultControls.CreateSlider(_res);
        sl.name = "Slider_View" + index;
        sl.transform.SetParent(slot, false);

        RectTransform rt = sl.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.offsetMin = new Vector2(0f, 8f);
        rt.offsetMax = new Vector2(-110f, -8f);

        slider = sl.GetComponent<Slider>();
        slider.minValue = min;
        slider.maxValue = max;
        slider.value = value;

        valueLabel = AddText(slot, string.Format(format, value), 20, TextAnchor.MiddleRight);
        RectTransform vrt = valueLabel.rectTransform;
        vrt.anchorMin = new Vector2(1f, 0f);
        vrt.anchorMax = new Vector2(1f, 1f);
        vrt.pivot = new Vector2(1f, 0.5f);
        vrt.anchoredPosition = new Vector2(-6f, 0f);
        vrt.sizeDelta = new Vector2(100f, 30f);
    }

    private static void MakeKeyRow(GameObject page, int index, string label, string key)
    {
        Transform slot = MakeRow(page, index, label);

        GameObject btn = DefaultControls.CreateButton(_res);
        btn.name = "Key_" + index;
        btn.transform.SetParent(slot, false);

        RectTransform rt = btn.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 0.5f);
        rt.anchorMax = new Vector2(0f, 0.5f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = new Vector2(0f, 0f);
        rt.sizeDelta = new Vector2(160f, 38f);

        Image img = btn.GetComponent<Image>();
        if (img != null) img.color = DarkColor;

        Text txt = btn.GetComponentInChildren<Text>();
        if (txt != null)
        {
            txt.text = key;
            txt.fontSize = 18;
            txt.color = TextColor;
        }
    }

    private static Button[] MakeDifficultyButtons(Transform slot, Font font)
    {
        const string audio = "Assets/ShooterGame/Audio/";
        var focus = AssetDatabase.LoadAssetAtPath<AudioClip>(audio + "UI/Focus.wav");
        var press = AssetDatabase.LoadAssetAtPath<AudioClip>(audio + "UI/Press.wav");
        var mixer = AssetDatabase.LoadAssetAtPath<UnityEngine.Audio.AudioMixer>(audio + "Mixers/MasterMixer.mixer");
        var output = System.Array.Find(mixer.FindMatchingGroups("Soundeffects"), group => group.name == "Soundeffects");
        string[] labels = { "低", "中", "高" };
        var buttons = new Button[labels.Length];
        for (int i = 0; i < labels.Length; i++)
        {
            Button button = MakeBottomButton(slot, "Difficulty_" + i, labels[i], Vector2.zero);
            var rt = (RectTransform)button.transform;
            rt.anchorMin = new Vector2(i / 3f, 0f);
            rt.anchorMax = new Vector2((i + 1) / 3f, 1f);
            rt.sizeDelta = new Vector2(-8f, 6f);
            button.GetComponentInChildren<Text>(true).font = font;

            var feedback = button.gameObject.AddComponent<ButtonHoverScale>();
            feedback.hoverScale = 1.06f;
            feedback.smoothSpeed = 30f;
            var serialized = new SerializedObject(feedback);
            serialized.FindProperty("pressScale").floatValue = 0.94f;
            serialized.FindProperty("focusSound").objectReferenceValue = focus;
            serialized.FindProperty("pressSound").objectReferenceValue = press;
            serialized.FindProperty("output").objectReferenceValue = output;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            buttons[i] = button;
        }
        return buttons;
    }

    private static Button MakeBottomButton(Transform parent, string objectName, string label, Vector2 position)
    {
        GameObject btn = DefaultControls.CreateButton(_res);
        btn.name = "Btn_" + objectName;
        btn.transform.SetParent(parent, false);

        RectTransform rt = btn.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = position;
        rt.sizeDelta = new Vector2(200f, 52f);

        Image img = btn.GetComponent<Image>();
        if (img != null) img.color = DarkColor;

        Text txt = btn.GetComponentInChildren<Text>();
        if (txt != null)
        {
            txt.text = label;
            txt.fontSize = 20;
            txt.color = TextColor;
        }

        return btn.GetComponent<Button>();
    }

    // ---------------- 基础工具 ----------------

    private static GameObject CreateUI(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    private static Image AddImage(Transform parent, string name, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        Image img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = true;
        return img;
    }

    private static Text AddText(Transform parent, string content, int size, TextAnchor anchor)
    {
        GameObject go = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        go.transform.SetParent(parent, false);
        Text txt = go.GetComponent<Text>();
        txt.font = _font;
        txt.fontSize = size;
        txt.text = content;
        txt.alignment = anchor;
        txt.color = TextColor;
        txt.raycastTarget = false;
        return txt;
    }

    private static RectTransform Rect(GameObject go)
    {
        return go.GetComponent<RectTransform>();
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        rt.localScale = Vector3.one;
    }

    private static void PlaceCenter(RectTransform rt, Vector2 size, Vector2 position)
    {
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = position;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;

        string[] parts = path.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
                AssetDatabase.CreateFolder(current, parts[i]);
            current = next;
        }
    }
}
