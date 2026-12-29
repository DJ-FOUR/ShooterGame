using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class StartUIManager : MonoBehaviour
{

    private void Start()
    {
        var canvas = GameObject.Find("Canvas")?.GetComponent<Canvas>();
        if (canvas == null) return;
        var badge = Instantiate(Resources.Load<GameObject>("Panel/WardrobeBadge"), canvas.transform).GetComponent<Button>();
        badge.onClick.AddListener(() =>
        {
            if (!switching && !GameRoot.IsAnyPanelOpen)
                GameRoot.Panels.Push(new WardrobePanel(canvas));
        });

        var talent = Instantiate(Resources.Load<GameObject>("Panel/TalentBadge"), canvas.transform).GetComponent<Button>();
        talent.onClick.AddListener(() =>
        {
            if (!switching && !GameRoot.IsAnyPanelOpen)
                GameRoot.Panels.Push(new MenuPanel(canvas, "Panel/Talent"));
        });

        if (!GameRoot.ShowDisconnectNotice) return;
        GameRoot.ClearDisconnectNotice();

        // 使用主菜单已有的中文字体，提示不拦截按钮点击。
        var template = canvas.GetComponentInChildren<Text>(true);
        var banner = new GameObject("DisconnectNotice", typeof(RectTransform), typeof(Image));
        var rect = (RectTransform)banner.transform;
        rect.SetParent(canvas.transform, false);
        rect.anchorMin = new Vector2(0.15f, 0.85f);
        rect.anchorMax = new Vector2(0.85f, 0.95f);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        var background = banner.GetComponent<Image>();
        background.color = new Color(0.05f, 0.07f, 0.14f, 0.94f);
        background.raycastTarget = false;

        var label = new GameObject("Message", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        label.transform.SetParent(rect, false);
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
        label.font = template.font;
        label.alignment = TextAnchor.MiddleCenter;
        label.resizeTextForBestFit = true;
        label.resizeTextMaxSize = 36;
        label.raycastTarget = false;
        label.text = "与房主的连接已断开，已返回主菜单";
        Destroy(banner, 5f);
    }

    //是否发生场景切换
    private bool switching;

    // 单人跳过大厅，由加载场景异步进入地图。
    public void OnSinglePlayerButtonClick()
    {
        LoadOnce(MatchLoading.SceneName);
    }

    // 多人：先进入开房间/加入房间的大厅
    public void OnMultiplayerButtonClick()
    {
        LoadOnce("LobbyScene");
    }

    private void LoadOnce(string sceneName)
    {
        if (switching || GameRoot.IsLeaving) return;
        switching = true;
        SceneManager.LoadSceneAsync(sceneName);
    }

    public void QuitGame()
    {
        Application.Quit();
    }

    // setting 按钮的中转：面板由 GameRoot 的面板管理器统一创建
    public void OpenSettings()
    {
        GameRoot.Panels.Push(new SettingsPanel());
    }


}
