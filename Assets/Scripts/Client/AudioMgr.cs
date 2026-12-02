using SparkAge.Framework;
using UnityEngine;

/// <summary>
/// 音频总控：只在这里把 GameSettings 的数值应用到 AudioSource / AudioListener。
/// 由 Main 找到并注入给 UIManager，面板通过 UI.Audio 使用，不再是全局单例。
/// </summary>
public class AudioMgr : MonoBehaviour
{
    [SerializeField] AudioSource bgmSource;

    private void Awake()
    {
        // 场景里只允许存在一个音频管理器
        if (FindObjectsOfType<AudioMgr>().Length > 1)
        {
            Destroy(gameObject);
            return;
        }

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
