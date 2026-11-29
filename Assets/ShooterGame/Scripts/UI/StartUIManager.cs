using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class StartUIManager : MonoBehaviour
{

    public void OnButtonClick()
    {
        SceneManager.LoadScene("MainScene");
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
