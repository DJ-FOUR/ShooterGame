using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    public float Smoothing = 5f;

    // 由 GameManager 在绑定本地玩家时传入，不再在 Awake 里按 Tag 随机找
    private Transform player;
    private Vector3 offset;

    /// <summary>
    /// 设置目标时立即重新计算相机相对玩家的偏移量。
    /// </summary>
    public void SetTarget(Transform newTarget)
    {
        player = newTarget;

        if (player == null)
        {
            offset = Vector3.zero;
            return;
        }

        // offset 表示“相机应该相对玩家保持在哪个位置”。
        offset = transform.position - player.position;
    }
    private void FixedUpdate()
    {
        // 玩家尚未绑定或对象已销毁时不访问 player，
        // 避免出现 NullReferenceException。
        if (player == null) return;

        // 平滑跟随方式
        transform.position = Vector3.Lerp(
            transform.position,
            offset + player.position,
            Smoothing * Time.deltaTime);
    }
}