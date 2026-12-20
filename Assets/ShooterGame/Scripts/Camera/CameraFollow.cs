using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    public float Smoothing = 5f;

    // 由 GameManager 在绑定本地玩家时传入，不再在 Awake 里按 Tag 随机找
    private Transform player;
    private Vector3 offset;

    public Transform Target => player;
    public Vector3 Offset => offset;

    // 保留场景设计好的俯视构图，随机出生不会改变角色在屏幕中的位置。
    private bool hasOffset;
    public void SetTarget(Transform newTarget, Vector3 referencePosition)
    {
        if (!hasOffset)
        {
            offset = transform.position - referencePosition;
            hasOffset = true;
        }
        player = newTarget;
        transform.position = player.position + offset;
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