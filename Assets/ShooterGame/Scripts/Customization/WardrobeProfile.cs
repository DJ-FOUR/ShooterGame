using UnityEngine;

public static class WardrobeProfile
{
    private const string IdKey = "Wardrobe.DisplayId";
    private const string ColorKey = "Wardrobe.Outfit";

    public static string DisplayId => PlayerPrefs.GetString(IdKey, "小玩家");
    public static string Outfit => PlayerPrefs.GetString(ColorKey, "");
    public static event System.Action OutfitSaved; // 只在确认保存后通知本地玩家

    public static Color32 SavedColor =>
        ColorUtility.TryParseHtmlString("#" + Outfit, out Color color) ? (Color32)color : default;

    public static void Save(string displayId, Color color)
    {
        PlayerPrefs.SetString(IdKey, displayId.Trim());
        PlayerPrefs.SetString(ColorKey, ColorUtility.ToHtmlStringRGB(color));
        PlayerPrefs.Save();
        OutfitSaved?.Invoke();
    }

    // 每个玩家单独着色。未保存装扮时保留玩家预制体原有材质。
    public static void ApplyOutfit(GameObject player, Color32 color)
    {
        if (color.a == 0) return;
        var body = player.transform.Find("Player");
        if (!body || !body.TryGetComponent(out SkinnedMeshRenderer renderer)) return;
        var material = Resources.Load<Material>("Panel/Pajamas");
        if (!material) return;
        renderer.sharedMaterial = material;
        Tint(renderer, color);
    }

    public static void Tint(Renderer renderer, Color color)
    {
        var block = new MaterialPropertyBlock();
        renderer.GetPropertyBlock(block);
        block.SetColor("_Cloth", color);
        renderer.SetPropertyBlock(block);
    }
}
