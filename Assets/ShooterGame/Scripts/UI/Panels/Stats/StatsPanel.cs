using UnityEngine;

/// <summary>
/// 玩家数据面板的逻辑类（MVP 里的 P）。
/// 打开时把玩家身上的组件找齐，给 View 一个“取数据”的方法；
/// View 每帧调它拿一份 PlayerStats 显示。
///
/// 这是一个「非模态」面板：打开时游戏不暂停、射击和转向照常，
/// 所以它和设置面板共用一个面板栈，但不会影响操作。
/// </summary>
public class StatsPanel : BasePanel
{
    private StatsView view;

    private MyPlayerHealth health;
    private PlayerMovement movement;
    private MyPlayerShooting shooting;

    public StatsPanel() : base(new UIType("Panel/Stats"))
    {
        IsSceneScoped = true;   // 只服务 MainScene，切场景直接销毁实例
        IsModal = false;        // 不暂停、不屏蔽玩家输入
    }

    public override void OnEnter()
    {
        if (Root == null) return;

        view = Root.GetComponent<StatsView>();
        if (view == null)
        {
            Debug.LogError("[数据面板] 预制体上没有挂 StatsView");
            return;
        }

        // 清掉上一次打开面板时的旧引用，只读 GameManager 已经绑定的本地玩家
        health = null;
        movement = null;
        shooting = null;

        GameManager gameManager = UnityEngine.Object.FindObjectOfType<GameManager>();
        GameObject player = gameManager != null ? gameManager.LocalPlayer : null;

        if (player != null)
        {
            health = player.GetComponent<MyPlayerHealth>();
            movement = player.GetComponent<PlayerMovement>();
            shooting = player.GetComponentInChildren<MyPlayerShooting>(true);
        }
        else
        {
            Debug.LogWarning("[数据面板] GameManager 尚未绑定本地玩家，暂时没有数据");
        }

        view.Bind(ReadStats);
    }

    public override void OnExit()
    {
        if (view != null) view.Unbind();

        health = null;
        movement = null;
        shooting = null;
    }

    /// <summary>把各组件里的值拼成一份快照，交给 View 显示</summary>
    private PlayerStats ReadStats()
    {
        PlayerStats stats = new PlayerStats();

        if (health != null)
        {
            stats.health = health.CurrentHealth;
            stats.maxHealth = health.MaxHealth;
        }

        if (movement != null)
            stats.moveSpeed = movement.CurrentSpeed;

        if (shooting != null && shooting.Weapon != null)
        {
            WeaponConfig weapon = shooting.Weapon;
            stats.damage = weapon.damage;
            stats.critRate = weapon.critRate;
            stats.critMultiplier = weapon.critMultiplier;
            stats.fireInterval = weapon.fireInterval;
        }

        return stats;
    }
}
