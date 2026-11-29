using SparkAge.Framework;
using UnityEngine;

/// <summary>
/// 音频总控：只在这里把 GameSettings 的数值应用到 AudioSource / AudioListener。
/// 面板只调用这里的 SetXxx，不直接改 AudioSource。
/// </summary>
public class AudioMgr : MonoBehaviour
{
    public static AudioMgr Instance { get; private set; }

    [SerializeField] AudioSource bgmSource;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void Start()
    {
        if (bgmSource == null)
            bgmSource = GetComponent<AudioSource>();

        ApplySettings();
    }

    /// <summary>把当前设置应用到实际音频源</summary>
    public void ApplySettings()
    {
        if (bgmSource != null)
        {
            bgmSource.mute = !GameSettings.MusicOn;
            bgmSource.volume = GameSettings.MusicVolume;
        }

        // 目前没有 AudioMixer，音效统一用监听器音量兜底
        AudioListener.volume = GameSettings.SoundOn ? GameSettings.SoundVolume : 0f;
    }

    public void SetMusicEnabled(bool on)
    {
        GameSettings.SetMusicOn(on);
        ApplySettings();
    }

    public void SetMusicVolume(float value)
    {
        GameSettings.SetMusicVolume(value);
        ApplySettings();
    }

    public void SetSoundEnabled(bool on)
    {
        GameSettings.SetSoundOn(on);
        ApplySettings();
    }

    public void SetSoundVolume(float value)
    {
        GameSettings.SetSoundVolume(value);
        ApplySettings();
    }

    public void SetBGM(AudioClip bgm)
    {
        if (bgmSource == null || bgm == null)
            return;

        bgmSource.clip = bgm;
        bgmSource.loop = true;
        bgmSource.Play();
    }
}
