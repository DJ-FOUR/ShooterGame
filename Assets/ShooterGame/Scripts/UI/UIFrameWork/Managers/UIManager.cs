using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 负责面板实例的创建、缓存与隐藏。
/// 只认 UIType 和 GameObject，不关心具体是哪个面板。
/// </summary>
public class UIManager
{
    // 用路径字符串当键：UIType 是普通类，直接当键会因为"每次 new 都是不同对象"而失效
    private readonly Dictionary<string, GameObject> dicUI =
        new Dictionary<string, GameObject>();

    private readonly Transform parent;   // 面板统一挂到 GlobalCanvas 下
    // 输入父节点得到生成的UI所在哪个画布下
    public UIManager(Transform parent)
    {
        this.parent = parent;
    }

    /// <summary>取或建：缓存命中就复用，否则加载并实例化</summary>
    public GameObject GetSingleUI(UIType type)
    {
        if (parent == null)
        {
            Debug.LogError("UIManager 的父节点为空，请检查 GameRoot 的 canvasRoot");
            return null;
        }

        if (dicUI.TryGetValue(type.Path, out GameObject cached) && cached != null)
        {
            cached.SetActive(true);
            return cached;
        }

        GameObject prefab = Resources.Load<GameObject>(type.Path);
        if (prefab == null)
        {
            Debug.LogError("找不到 UI 预制体：" + type.Path);
            return null;
        }

        GameObject go = Object.Instantiate(prefab, parent);
        go.name = type.Name;

        dicUI[type.Path] = go;   // 写入缓存，下次直接复用
        return go;
    }

    /// <summary>关闭面板时隐藏（不销毁，保留缓存）</summary>
    public void Hide(GameObject go)
    {
        if (go != null) go.SetActive(false);
    }
}
