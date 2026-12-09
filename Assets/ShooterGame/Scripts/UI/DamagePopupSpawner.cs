using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 伤害跳字生成器（UI 层）。
/// 订阅 GameEvents.DamageDealt，把世界坐标换算成画布坐标，从对象池取一条跳字显示。
/// 挂在 MainScene 的 Canvas/DamagePopups 上。
/// </summary>
public class DamagePopupSpawner : MonoBehaviour
{
    [SerializeField] private DamagePopup prefab;   // 跳字预制体
    [SerializeField] private Canvas canvas;        // 跳字所在的画布
    [SerializeField] private float randomX = 45f;  // 横向随机偏移，避免数字叠在一起

    private readonly Stack<DamagePopup> pool = new Stack<DamagePopup>();
    private RectTransform canvasRect;

    private void Awake()
    {
        if (canvas == null) canvas = GetComponentInParent<Canvas>();
        if (canvas != null) canvasRect = canvas.GetComponent<RectTransform>();
    }

    private void OnEnable()  => GameEvents.DamageDealt += OnDamageDealt;
    private void OnDisable() => GameEvents.DamageDealt -= OnDamageDealt;

    private void OnDamageDealt(Vector3 worldPos, int amount, bool isCrit)
    {
        Camera cam = Camera.main;
        if (cam == null || canvasRect == null) return;

        Vector3 screen = cam.WorldToScreenPoint(worldPos);
        if (screen.z < 0f) return;                 // 在相机背后，不显示

        // 屏幕坐标 → 画布本地坐标（CanvasScaler 的缩放由这个方法负责）
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                canvasRect, screen, null, out Vector2 local))
            return;

        local += new Vector2(Random.Range(-randomX, randomX), 0f);

        DamagePopup popup = Get();
        popup.Play(local, amount, isCrit);
    }

    /// <summary>从池里取一个；池空了就新建</summary>
    private DamagePopup Get()
    {
        if (pool.Count > 0) return pool.Pop();

        DamagePopup created = Instantiate(prefab, transform);   // 挂在 DamagePopups 下，层级整洁
        created.Finished += ReturnToPool;
        created.gameObject.SetActive(false);
        return created;
    }

    private void ReturnToPool(DamagePopup popup)
    {
        if (popup != null) pool.Push(popup);
    }
}
