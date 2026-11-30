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
    // 面板统一挂到 GlobalCanvas 下
    private readonly Transform parent;   
    /// <summary>
    /// 输入父节点得到生成的UI所在哪个画布下
    /// </summary>
    /// <param name="parent"></param>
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
            ShowOnTop(cached);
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
        ShowOnTop(go);
        return go;
    }

    /// <summary>
    /// 显示并置顶。
    /// 缓存命中时 SetActive(true) 不会改变兄弟顺序，
    /// 必须手动移到父节点最后一个，否则可能被后打开的面板盖住。
    /// </summary>
    private void ShowOnTop(GameObject go)
    {
        go.SetActive(true);
        go.transform.SetAsLastSibling();
    }

    /// <summary>关闭面板时隐藏（不销毁，保留缓存）</summary>
    public void Hide(GameObject go)
    {
        if (go != null) go.SetActive(false);
    }

    /// <summary>
    /// 关闭面板并销毁实例，同时从缓存字典里移除。
    /// 用于场景专属面板：切场景后不再需要，没必要继续占内存。
    /// </summary>
    public void Destroy(GameObject go)
    {
        if (go == null) return;

        // 字典是按路径存实例的，这里反查一次把对应条目删掉，避免留下"已销毁"的脏缓存
        string key = null;
        foreach (KeyValuePair<string, GameObject> kv in dicUI)
        {
            if (kv.Value == go)
            {
                key = kv.Key;
                break;
            }
        }
        if (key != null) dicUI.Remove(key);

        if (Application.isPlaying) Object.Destroy(go);
        else Object.DestroyImmediate(go);
    }
}
