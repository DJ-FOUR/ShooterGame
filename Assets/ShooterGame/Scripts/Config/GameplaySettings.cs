using UnityEngine;

public static class GameplaySettings
{
    // 低、中、高分别为 0、1、2。用新键避免把旧版百分比当成档位。
    private const string LevelKey = "gameplay.difficultyLevel";

    public static int Level
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt(LevelKey, 0), 0, 2);
        set => PlayerPrefs.SetInt(LevelKey, Mathf.Clamp(value, 0, 2));
    }

    public static float SpawnScale => 1f + Level * 0.5f;
    public static float SpeedScale => 1f + Level * 0.15f;
    public static float DamageScale => 1f + Level * 0.25f;
}
