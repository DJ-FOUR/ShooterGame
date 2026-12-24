using UnityEngine;

/// <summary>
/// 结算面板的逻辑类（MVP 里的 P）。
/// 构造时决定是胜利还是失败，OnEnter 时把结果交给 View 显示。
///
/// 这是一个「模态」面板：打开时暂停游戏、屏蔽玩家输入，
/// 并且不允许用 Esc 关掉——否则关掉之后游戏会卡在一个没有敌人也打不死的状态。
/// </summary>
public class GameOverPanel : BasePanel
{
    private readonly bool victory;
    private readonly MatchScore[] results;
    private readonly int score;

    public GameOverPanel(bool victory, int score, MatchScore[] results) : base(new UIType("Panel/GameOver"))
    {
        this.victory = victory;
        this.results = results;
        this.score = score;

        IsModal = true;
        PausesGame = true;
        IsSceneScoped = true;        // 只服务 MainScene，回主菜单时直接销毁实例
        AllowEscapeClose = false;    // Esc 不能关，只能点按钮走
    }

    public override void OnEnter()
    {
        if (Root == null) return;

        GameOverView view = Root.GetComponent<GameOverView>();
        if (view == null)
        {
            Debug.LogError("[结算面板] 预制体上没有挂 GameOverView");
            return;
        }

        view.Show(victory, score);
        if (results != null) view.ShowTeam(results);
    }
}
