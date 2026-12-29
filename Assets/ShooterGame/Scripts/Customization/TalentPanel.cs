using UnityEngine;
using UnityEngine.UI;

/// <summary>单机和联机共用天赋。面板只改草稿，保存后在下一局生成玩家时读取。</summary>
public sealed class TalentPanel : MonoBehaviour
{
    private const int Budget = 10;
    private const int MaxLevel = 5;
    private static readonly string[] Keys =
    {
        "Talent.Health", "Talent.Speed", "Talent.Damage", "Talent.Interval", "Talent.Invincibility"
    };

    [System.Serializable]
    public class Row
    {
        public Text value;
        public Button minus;
        public Button plus;
        public Image[] stars;
    }

    [SerializeField] private PlayerConfig player;
    [SerializeField] private WeaponConfig weapon;
    [SerializeField] private RectTransform card;
    [SerializeField] private Transform previewRoom; // 独立相机将玩家模型渲染到左侧 RawImage
    [SerializeField] private GameObject previewPlayer;
    [SerializeField] private Row[] rows;
    [SerializeField] private Text remaining;
    [SerializeField] private Button reset;
    [SerializeField] private Button save;
    [SerializeField] private Button back;

    private int[] levels;
    private int points;
    private static readonly Color32 Gold = new Color32(255, 204, 105, 255);
    private static readonly Color32 Empty = new Color32(66, 92, 121, 255);

    // 同一套公式用于预览和战斗。每次从配置原值计算，避免反复加减产生误差。
    public readonly struct Values : Unity.Netcode.INetworkSerializeByMemcpy
    {
        public readonly float health, speed, interval, invincibility;
        public readonly int damage;

        public Values(PlayerConfig player, WeaponConfig weapon, int[] levels)
        {
            health = player.maxHealth + levels[0] * 10;
            speed = player.moveSpeed + levels[1] * 0.3f;
            damage = weapon.damage + levels[2] * 2;
            interval = Mathf.Max(0.01f, weapon.fireInterval - levels[3] * 0.01f);
            invincibility = player.invincibleTime + levels[4] * 0.05f;
        }
    }

    public static bool IsValid(int[] allocation)
    {
        if (allocation.Length != Keys.Length) return false;
        int total = 0;
        foreach (int level in allocation)
        {
            if (level < 0 || level > MaxLevel) return false;
            total += level;
        }
        return total <= Budget;
    }

    public static int[] Load(out int available)
    {
        available = Budget;
        var result = new int[Keys.Length];
        for (int i = 0; i < result.Length; i++)
        {
            result[i] = Mathf.Clamp(PlayerPrefs.GetInt(Keys[i], 0), 0, Mathf.Min(available, MaxLevel));
            available -= result[i];
        }
        return result;
    }

    // 只写入当前玩家的配置副本，不修改共享资源。
    public static void ApplySaved(PlayerConfig player, WeaponConfig weapon)
    {
        Apply(player, weapon, new Values(player, weapon, Load(out _)));
    }

    public static void Apply(PlayerConfig player, WeaponConfig weapon, Values v)
    {
        player.maxHealth = v.health;
        player.moveSpeed = v.speed;
        player.invincibleTime = v.invincibility;
        weapon.damage = v.damage;
        weapon.fireInterval = v.interval;
    }

    private void Awake()
    {
        WardrobeProfile.ApplyOutfit(previewPlayer, WardrobeProfile.SavedColor);
        levels = Load(out points);
        for (int i = 0; i < rows.Length; i++)
        {
            int index = i;
            rows[i].minus.onClick.AddListener(() => Change(index, -1));
            rows[i].plus.onClick.AddListener(() => Change(index, 1));
        }
        reset.onClick.AddListener(() =>
        {
            System.Array.Clear(levels, 0, levels.Length);
            points = Budget;
            Refresh();
        });
        save.onClick.AddListener(Save);
        back.onClick.AddListener(Close);
        OnRectTransformDimensionsChange();
        Refresh();
    }

    private void LateUpdate()
    {
        // 抵消 Canvas 的缩放，保证预览相机和模型的世界尺寸不随窗口变化。
        previewRoom.localScale = Vector3.one / Mathf.Max(transform.lossyScale.x, 0.001f);
        previewRoom.position = new Vector3(0, -3000, 0);
    }

    private void OnRectTransformDimensionsChange()
    {
        if (!card) return;
        Vector2 size = ((RectTransform)transform).rect.size;
        card.localScale = Vector3.one * Mathf.Min(1f, size.x / (card.sizeDelta.x + 80), size.y / (card.sizeDelta.y + 80));
    }

    private void Change(int index, int delta)
    {
        int next = levels[index] + delta;
        if (next < 0 || next > MaxLevel || points < delta) return;
        levels[index] = next;
        points -= delta;
        Refresh();
    }

    private void Refresh()
    {
        var v = new Values(player, weapon, levels);
        remaining.text = $"{points} / {Budget}";
        rows[0].value.text = v.health.ToString("0.##");
        rows[1].value.text = v.speed.ToString("0.0#");
        rows[2].value.text = v.damage.ToString();
        rows[3].value.text = $"{v.interval:0.00} 秒";
        rows[4].value.text = $"{v.invincibility:0.00} 秒";
        reset.interactable = points < Budget;
        for (int i = 0; i < rows.Length; i++)
        {
            Row row = rows[i];
            row.minus.interactable = levels[i] > 0;
            row.plus.interactable = levels[i] < MaxLevel && points > 0;
            for (int j = 0; j < row.stars.Length; j++)
                row.stars[j].color = j < levels[i] ? Gold : Empty;
        }
    }

    private void Save()
    {
        for (int i = 0; i < levels.Length; i++)
            PlayerPrefs.SetInt(Keys[i], levels[i]);
        PlayerPrefs.Save();
        Close();
    }

    private void Close()
    {
        if (GameRoot.Panels.Top?.Root == gameObject) GameRoot.Panels.Pop();
    }
}
