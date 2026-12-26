using UnityEngine;
using UnityEngine.Audio;

/// <summary>只在对局场景存在。声音按本机玩家的位置定位，俯视镜头拉远不改变听距。</summary>
[RequireComponent(typeof(AudioSource))]
public sealed class ToyRoomSound : MonoBehaviour
{
    public static ToyRoomSound Current { get; private set; }

    [SerializeField] private GameManager game;
    [SerializeField] private ViewModeController view;
    [SerializeField] private AudioMixerGroup effects;
    [SerializeField] private AudioClip[] darts, slippers, blocks, bricks, tin, snarls;
    [SerializeField] private AudioClip dive, rise, ratchet, chime, windUp, pulse, won, lost;
    [SerializeField] private AudioClip hit, critical;

    // 声音使用独立随机序列，避免影响刷怪、弹道和暴击。
    private readonly System.Random random = new();
    private readonly AudioSource[] voices = new AudioSource[16];
    private AudioSource music;
    private AudioClip lastDeath;
    private float lastDeathTime;
    private float musicLevel, duckUntil, nextPulse, nextSnarl, stride;
    private int shotIndex, stepIndex, lastCount = -1;
    private MyPlayerHealth listener;
    private Vector3 previousPosition;
    private bool firstFoot;
    private bool FirstPerson => view.CurrentMode == ViewModeController.ViewMode.FirstPerson;

    private void Awake()
    {
        music = GetComponent<AudioSource>();
        musicLevel = music.volume;
        music.volume = 0f;
        for (int i = 0; i < voices.Length; i++)
        {
            var voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.outputAudioMixerGroup = effects;
            voices[i] = voice;
        }
    }

    private void OnEnable()
    {
        Current = this;
        GameEvents.WaveStarted += Wave;
    }

    private void OnDisable()
    {
        GameEvents.WaveStarted -= Wave;
        if (Current == this) Current = null;
    }

    private void Update()
    {
        if (!listener && game.LocalPlayer)
        {
            listener = game.LocalPlayer.GetComponent<MyPlayerHealth>();
            previousPosition = game.LocalPlayer.transform.position;
        }

        bool paused = Time.timeScale == 0f;
        bool danger = listener && !listener.IsPlayerDead && listener.CurrentHealth <= listener.MaxHealth * .3f;
        float level = GameOverWatcher.HasResult ? 0f :
            MatchLoading.IsLoading || paused ? .32f :
            Time.unscaledTime < duckUntil ? .46f : danger ? .7f : 1f;
        float speed = music.volume > musicLevel * level ? 12f : 3f;
        music.volume = Mathf.Lerp(music.volume, musicLevel * level, 1f - Mathf.Exp(-speed * Time.unscaledDeltaTime));

        if (!listener || listener.IsPlayerDead || GameOverWatcher.HasResult || paused || MatchLoading.IsLoading) return;
        if (danger && Time.time >= nextPulse)
        {
            // 濒危时加速，控制心跳响度，保留方向提示。
            float urgency = Mathf.InverseLerp(.3f, 0f, listener.CurrentHealth / listener.MaxHealth);
            Play(pulse, .27f + .08f * urgency, .98f + .1f * urgency);
            nextPulse = Time.time + Mathf.Lerp(1.08f, .68f, urgency);
        }

        Vector3 delta = listener.transform.position - previousPosition;
        previousPosition = listener.transform.position;
        delta.y = 0;
        float distance = delta.magnitude;
        if (distance > 2f || view.IsTransitioning) { stride = 0; return; }
        stride += distance;
        if (stride < 1.55f) return;
        stride -= 1.55f;
        firstFoot = !firstFoot;
        Play(Next(slippers, ref stepIndex), FirstPerson ? .16f : .12f, Vary(.07f), firstFoot ? .09f : -.09f);
    }

    private float Vary(float amount) => 1f + ((float)random.NextDouble() * 2f - 1f) * amount;

    private AudioClip Next(AudioClip[] clips, ref int index)
    {
        index = (index + random.Next(1, clips.Length)) % clips.Length;
        return clips[index];
    }

    // 保留短音的自然尾音。满载时优先替换低优先级的环境声。
    private void Play(AudioClip clip, float volume, float pitch = 1f, float pan = 0f,
        int priority = 100, float delay = 0f)
    {
        if (!clip) return;
        AudioSource free = null;
        foreach (var voice in voices)
        {
            if (!voice.isPlaying) { free = voice; break; }
            if (voice.priority > priority && (!free || voice.priority > free.priority)) free = voice;
        }
        if (!free) return;
        free.clip = clip;
        free.volume = volume;
        free.panStereo = pan;
        free.pitch = pitch;
        free.priority = priority;
        if (delay > 0f) free.PlayDelayed(delay);
        else free.Play();
    }

    private float Locate(Vector3 position, out float pan)
    {
        pan = 0f;
        if (!listener) return 1f;
        Vector3 delta = position - listener.transform.position;
        delta.y = 0f;
        float meters = delta.magnitude;
        pan = .82f * Vector3.Dot(delta, view.transform.right) / Mathf.Max(2f, meters);
        return 1f / (1f + .085f * Mathf.Max(0f, meters - 3f));
    }

    public void Shoot(Vector3 muzzle, bool remote)
    {
        var clip = Next(darts, ref shotIndex);
        if (remote)
        {
            float gain = Locate(muzzle, out float pan);
            Play(clip, .26f * gain, .89f * Vary(.05f), pan, 130);
        }
        else Play(clip, FirstPerson ? .46f : .41f, Vary(.034f), 0f, 48);
    }

    public void Impact(RaycastHit contact)
    {
        var clips = contact.collider.name switch
        {
            "RobotCollider" or "FiretruckCollider" or "ClockCollider" or "TrainCollider" => tin,
            "BloxCollider" or "DollArmCollider" or "ArchesCollider" or "SpinningTop" => bricks,
            _ => contact.rigidbody ? bricks : blocks
        };
        float gain = Locate(contact.point, out float pan);
        // 让弹着声落在枪声的起音之后，远处回声稍晚。
        float delay = Mathf.Min(.085f, .04f + contact.distance / 340f);
        Play(clips[random.Next(clips.Length)], (clips == tin ? .24f : .38f) * gain, Vary(.12f), pan, 156, delay);
    }

    public bool Approach(Vector3 position)
    {
        if (!listener || listener.IsPlayerDead || GameOverWatcher.HasResult) return false;
        if ((position - listener.transform.position).sqrMagnitude > 25f) return false;
        // 同一批冲进听距的敌人共用一次提示，不把叫声排队延后。
        if (Time.time < nextSnarl) return true;
        nextSnarl = Time.time + 1.3f;
        float gain = Locate(position, out float pan);
        Play(snarls[random.Next(snarls.Length)], .21f * gain, Vary(.16f), pan, 145);
        return true;
    }

    public void EnemyVoice(AudioSource source, float volume, bool death, bool crit = false)
    {
        float gain = Locate(source.transform.position, out float pan);
        if (death)
        {
            // 连续击倒同种玩具时，让前一声叫声有空间收尾。
            if (source.clip == lastDeath && Time.time - lastDeathTime < .95f) volume *= .62f;
            lastDeath = source.clip;
            lastDeathTime = Time.time;
        }
        source.panStereo = pan;
        source.volume = volume * gain;
        source.pitch = Vary(death ? .055f : .095f);
        source.Play();
        if (death)
        {
            Play(bricks[random.Next(bricks.Length)], .29f * gain, .86f * Vary(.12f), pan, 135, .11f);
        }
        else if (!FirstPerson)
        {
            // 第一人称由 CrosshairView 在服务器确认命中后单独播放。
            Play(crit ? critical : hit, (crit ? .48f : .28f) * gain, 1f, pan, 80, .034f);
        }
    }

    public void ChangeView(bool entering, float duration)
    {
        Play(entering ? dive : rise, .32f, Mathf.Clamp(.45f / duration, .74f, 1.5f));
    }

    public void Countdown(float remaining)
    {
        int count = Mathf.Max(0, Mathf.CeilToInt(remaining));
        if (count == lastCount) return;
        lastCount = count;
        if (count > 0) Play(ratchet, .36f, 1.32f - count * .13f);
        else Play(chime, .26f, 1.22f);
    }

    private void Wave(int index, string waveName)
    {
        duckUntil = Time.unscaledTime + .78f;
        Play(windUp, .39f, Mathf.Clamp(1.06f - .055f * (index - 1), .78f, 1.06f), 0f, 55);
    }

    public void Result(bool victory)
    {
        // 胜负短乐继承 Music 通道，留出玩家倒下的声音。
        var fanfare = gameObject.AddComponent<AudioSource>();
        fanfare.playOnAwake = false;
        fanfare.outputAudioMixerGroup = music.outputAudioMixerGroup;
        fanfare.priority = 32;
        fanfare.volume = victory ? .41f : .38f;
        fanfare.clip = victory ? won : lost;
        fanfare.PlayDelayed(victory ? .18f : 1.05f);
    }
}

