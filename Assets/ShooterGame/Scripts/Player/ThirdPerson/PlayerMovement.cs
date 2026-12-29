using UnityEngine;

public class PlayerMovement : MonoBehaviour
{
    private const float DefaultSpeed = 6f;   // 没配数据表时的兜底值

    private Rigidbody rb;
    private Animator anim;
    private float h;
    private float v;
    private float speed;        // 运行时移速：优先来自 PlayerConfig

    /// <summary>当前移速，供数据面板读取</summary>
    public float CurrentSpeed => speed;

    public void ApplyMoveSpeed(float value) => speed = value;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();     //通过rigidbody组件实现移动和旋转
        anim = GetComponent<Animator>();

        // 从同物体上的 MyPlayerHealth 取玩家配置（中心提供者模式）
        MyPlayerHealth health = GetComponent<MyPlayerHealth>();
        PlayerConfig config = health != null ? health.Config : null;
        speed = (config != null) ? config.moveSpeed : DefaultSpeed;
    }

    private void Update()
    {
        if (GameRoot.IsModalPanelOpen)
        {
            h = v = 0f;
            Animating(h, v);
            return;
        }

        h = Input.GetAxisRaw("Horizontal");
        v = Input.GetAxisRaw("Vertical");
        //鼠标控制旋转
        Turning();
        //切换动画
        Animating(h, v);
    }
    private void FixedUpdate()
    {
        // 物理帧也要检查，避免继续使用打开面板前缓存的方向。
        if (GameRoot.IsModalPanelOpen)
        {
            h = v = 0f;
            return;
        }
        Move(h, v);
    }
    private void Move(float h,float v)
    {
        Vector3 movementV3 = new Vector3(h, 0, v);
        movementV3 = movementV3.normalized * speed * Time.deltaTime;

        rb.MovePosition(transform.position + movementV3);
    }
    private void Turning()
    {
        //创建相机射线（鼠标位置）
        Ray cameraRay = Camera.main.ScreenPointToRay(Input.mousePosition);
        //用数学平面求交代替地板碰撞体，避免碰撞体阻挡其他Rigidbody
        Plane aimPlane = new Plane(Vector3.up, new Vector3(0f, 0.31f, 0f));
        if (aimPlane.Raycast(cameraRay, out float hitDistance))
        {
            Vector3 v3 = cameraRay.GetPoint(hitDistance) - transform.position;
            v3.y = 0;
            Quaternion quaternion = Quaternion.LookRotation(v3);
            rb.MoveRotation(quaternion);
        }
    }
    void Animating(float h,float v)
    {
        bool isWalking = h!=0 || v!=0;
        anim.SetBool("IsWalking", isWalking);
    }
}
