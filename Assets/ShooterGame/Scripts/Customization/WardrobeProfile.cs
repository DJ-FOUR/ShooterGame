using UnityEngine;

public static class WardrobeProfile
{
    private const string IdKey = "Wardrobe.DisplayId";
    private const string ColorKey = "Wardrobe.Outfit";

    public static string DisplayId => PlayerPrefs.GetString(IdKey, "小玩家");
    public static string Outfit => PlayerPrefs.GetString(ColorKey, "");

    public static void Save(string displayId, Color color)
    {
        PlayerPrefs.SetString(IdKey, displayId.Trim());
        PlayerPrefs.SetString(ColorKey, ColorUtility.ToHtmlStringRGB(color));
        PlayerPrefs.Save();
    }

    public static void ApplyLocal(GameObject player)
    {
        if (!ColorUtility.TryParseHtmlString("#" + Outfit, out Color color)) return;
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
