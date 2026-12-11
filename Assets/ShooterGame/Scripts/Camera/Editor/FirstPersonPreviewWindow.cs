using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 编辑模式下的第一人称预览窗口。
/// 解决的问题：编辑态相机永远停在俯视位置，调 WeaponRoot 时看不到第一人称构图，
/// 只能进 Play 摸黑调、退出后数值还没了。
///
/// 用法：菜单 Tools ▸ 第一人称预览
///   - 点“进入预览”：相机切到角色眼睛位置 + 透视 + FOV，隐藏身体，显示武器；
///   - 下面直接拖数值：改的是场景里的真实对象，会自动保存；
///   - 点“退出预览”或关闭窗口：原样还原。
///
/// 安全措施：
///   - 保存场景、进入 Play 之前都会自动退出预览（否则会被运行时当成“俯视基准”记下来）；
///   - 所有改动都走 Undo，Ctrl+Z 可以撤销。
/// </summary>
public class FirstPersonPreviewWindow : EditorWindow
{
    private Camera cam;
    private Transform player;
    private Transform weaponRoot;
    private ViewModeController controller;

    private Renderer[] bodyRenderers;
    private bool[] bodyRendererStates;

    private bool previewing;
    private bool hideBody = true;

    private Vector3 savedPosition;
    private Quaternion savedRotation;
    private bool savedOrthographic;
    private float savedOrthoSize;
    private float savedFov;
    private bool savedWeaponActive;

    [MenuItem("Tools/第一人称预览")]
    private static void Open()
    {
        GetWindow<FirstPersonPreviewWindow>("第一人称预览").minSize = new Vector2(340f, 420f);
    }

    private void OnEnable()
    {
        titleContent = new GUIContent("第一人称预览");
        EditorSceneManager.sceneSaving += OnSceneSaving;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        Refresh();
    }

    private void OnDisable()
    {
        EditorSceneManager.sceneSaving -= OnSceneSaving;
        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        ExitPreview();
    }

    private void OnFocus()
    {
        if (!previewing) Refresh();
    }

    private void OnSceneSaving(UnityEngine.SceneManagement.Scene scene, string path)
    {
        // 保存前恢复，避免把“预览姿势”写进场景
        if (previewing) ExitPreview();
    }

    private void OnPlayModeChanged(PlayModeStateChange state)
    {
        // 进 Play 之前必须还原，否则 ViewModeController 会把预览位置当成俯视“家”
        if (state == PlayModeStateChange.ExitingEditMode && previewing) ExitPreview();
    }

    private void Refresh()
    {
        cam = Camera.main;
        controller = cam != null ? cam.GetComponent<ViewModeController>() : null;

        GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
        player = playerObject != null ? playerObject.transform : null;

        weaponRoot = cam != null ? cam.transform.Find("WeaponRoot") : null;
    }

    private void OnGUI()
    {
        if (cam == null || player == null)
        {
            EditorGUILayout.HelpBox(
                "找不到 Main Camera 或 Tag=Player 的角色。\n请先打开 MainScene。", MessageType.Warning);
            if (GUILayout.Button("重新查找")) Refresh();
            return;
        }

        EditorGUILayout.HelpBox(
            previewing
                ? "预览中：Game 视图就是第一人称构图，下面的数值改完即生效（会写进场景）。"
                : "点“进入预览”，Game 视图会切到第一人称构图，方便细调相机下的武器位置。",
            previewing ? MessageType.Info : MessageType.None);

        using (new EditorGUILayout.HorizontalScope())
        {
            using (new EditorGUI.DisabledScope(previewing))
            {
                if (GUILayout.Button("进入预览", GUILayout.Height(28f))) EnterPreview();
            }

            using (new EditorGUI.DisabledScope(!previewing))
            {
                if (GUILayout.Button("退出预览", GUILayout.Height(28f))) ExitPreview();
            }
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("对象", EditorStyles.boldLabel);
        using (new EditorGUI.DisabledScope(true))
        {
            EditorGUILayout.ObjectField("相机", cam, typeof(Camera), true);
            EditorGUILayout.ObjectField("玩家", player, typeof(Transform), true);
            EditorGUILayout.ObjectField("武器根节点", weaponRoot, typeof(Transform), true);
        }

        if (weaponRoot == null)
        {
            EditorGUILayout.HelpBox("相机下没有 WeaponRoot，武器相关参数不可调。", MessageType.Warning);
            if (GUILayout.Button("重新查找")) Refresh();
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("视角参数", EditorStyles.boldLabel);
        if (controller == null)
        {
            EditorGUILayout.HelpBox("相机上没有 ViewModeController。", MessageType.Warning);
        }
        else
        {
            EditorGUI.BeginChangeCheck();
            float eyeHeight = EditorGUILayout.Slider("眼睛高度", controller.eyeHeight, 0.5f, 2.5f);
            float fov = EditorGUILayout.Slider("视野 FOV", controller.fieldOfView, 40f, 100f);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(controller, "调整第一人称参数");
                controller.eyeHeight = eyeHeight;
                controller.fieldOfView = fov;
                EditorUtility.SetDirty(controller);
                if (previewing) ApplyPreviewPose();
            }
        }

        if (weaponRoot != null)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("武器位置", EditorStyles.boldLabel);

            EditorGUI.BeginChangeCheck();
            Vector3 localPosition = EditorGUILayout.Vector3Field("Local Position", weaponRoot.localPosition);
            Vector3 localEuler = EditorGUILayout.Vector3Field("Local Rotation", weaponRoot.localEulerAngles);
            Vector3 localScale = EditorGUILayout.Vector3Field("Local Scale", weaponRoot.localScale);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(weaponRoot, "调整第一人称武器");
                weaponRoot.localPosition = localPosition;
                weaponRoot.localEulerAngles = localEuler;
                weaponRoot.localScale = localScale;
                EditorUtility.SetDirty(weaponRoot);
                RepaintAllViews();
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("场景视图对准武器")) FrameWeapon();
                if (GUILayout.Button("记录到控制台")) LogWeaponTransform();
            }
        }

        EditorGUILayout.Space();
        hideBody = EditorGUILayout.ToggleLeft("预览时隐藏角色身体", hideBody);

        EditorGUILayout.Space();
        if (GUILayout.Button("重新查找对象")) Refresh();
    }

    // ─────────────────────────── 预览 ───────────────────────────

    private void EnterPreview()
    {
        if (cam == null || player == null || previewing) return;

        savedPosition = cam.transform.position;
        savedRotation = cam.transform.rotation;
        savedOrthographic = cam.orthographic;
        savedOrthoSize = cam.orthographicSize;
        savedFov = cam.fieldOfView;
        savedWeaponActive = weaponRoot != null && weaponRoot.gameObject.activeSelf;

        CacheBodyRenderers();

        Undo.RecordObject(cam.transform, "进入第一人称预览");
        ApplyPreviewPose();

        if (weaponRoot != null)
        {
            Undo.RecordObject(weaponRoot.gameObject, "进入第一人称预览");
            weaponRoot.gameObject.SetActive(true);
        }

        if (hideBody) SetBodyVisible(false);

        previewing = true;
        RepaintAllViews();
    }

    private void ExitPreview()
    {
        if (!previewing) return;
        previewing = false;

        if (cam != null)
        {
            Undo.RecordObject(cam.transform, "退出第一人称预览");
            cam.transform.position = savedPosition;
            cam.transform.rotation = savedRotation;

            Undo.RecordObject(cam, "退出第一人称预览");
            cam.orthographic = savedOrthographic;
            cam.orthographicSize = savedOrthoSize;
            cam.fieldOfView = savedFov;
            EditorUtility.SetDirty(cam);
        }

        if (weaponRoot != null) weaponRoot.gameObject.SetActive(savedWeaponActive);

        RestoreBodyRenderers();
        RepaintAllViews();
    }

    private void ApplyPreviewPose()
    {
        if (cam == null || player == null) return;

        float eyeHeight = controller != null ? controller.eyeHeight : 1.55f;
        float fov = controller != null ? controller.fieldOfView : 70f;

        cam.transform.position = player.position + Vector3.up * eyeHeight;
        cam.transform.rotation = Quaternion.Euler(0f, player.eulerAngles.y, 0f);

        Undo.RecordObject(cam, "第一人称预览");
        cam.orthographic = false;
        cam.fieldOfView = fov;
        cam.nearClipPlane = 0.1f;
        EditorUtility.SetDirty(cam);
    }

    // ─────────────────────── 身体隐藏 ───────────────────────

    private void CacheBodyRenderers()
    {
        if (player == null) return;

        List<Renderer> list = new List<Renderer>();
        foreach (Renderer r in player.GetComponentsInChildren<Renderer>(true))
        {
            // 只处理网格类渲染器（和运行时隐藏逻辑保持一致）
            if (!(r is SkinnedMeshRenderer) && !(r is MeshRenderer)) continue;
            list.Add(r);
        }

        bodyRenderers = list.ToArray();
        bodyRendererStates = new bool[bodyRenderers.Length];
        for (int i = 0; i < bodyRenderers.Length; i++)
            bodyRendererStates[i] = bodyRenderers[i] != null && bodyRenderers[i].enabled;
    }

    private void SetBodyVisible(bool visible)
    {
        if (bodyRenderers == null) return;
        foreach (Renderer r in bodyRenderers)
        {
            if (r == null) continue;
            Undo.RecordObject(r, "预览：隐藏角色");
            r.enabled = visible;
        }
    }

    private void RestoreBodyRenderers()
    {
        if (bodyRenderers == null || bodyRendererStates == null) return;
        for (int i = 0; i < bodyRenderers.Length; i++)
        {
            if (bodyRenderers[i] == null) continue;
            Undo.RecordObject(bodyRenderers[i], "退出预览：恢复角色");
            bodyRenderers[i].enabled = bodyRendererStates[i];
        }
    }

    // ─────────────────────────── 工具 ───────────────────────────

    private static void RepaintAllViews()
    {
        UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
    }

    private void FrameWeapon()
    {
        if (weaponRoot == null || SceneView.lastActiveSceneView == null) return;
        SceneView.lastActiveSceneView.LookAt(weaponRoot.position, SceneView.lastActiveSceneView.rotation, 1.2f);
        SceneView.lastActiveSceneView.Repaint();
    }

    private void LogWeaponTransform()
    {
        if (weaponRoot == null) return;
        Debug.Log("[第一人称武器] localPosition=" + weaponRoot.localPosition +
                  " localRotation=" + weaponRoot.localEulerAngles +
                  " localScale=" + weaponRoot.localScale, weaponRoot);
    }
}
