using UnityEngine;

namespace SparkAge.Framework
{
    /// <summary>
    /// 玩家设置：音量与开关。唯一负责持久化的地方，实际生效由 AudioMgr 读取后应用。
    /// </summary>
    public static class GameSettings
    {
        private const string MusicVolumeKey = "SparkAge.MusicVolume";
        private const string SoundVolumeKey = "SparkAge.SoundVolume";
        private const string MusicOnKey = "SparkAge.MusicOn";
        private const string SoundOnKey = "SparkAge.SoundOn";

        public static float MusicVolume { get; private set; } = 0.5f;
        public static float SoundVolume { get; private set; } = 0.5f;
        public static bool MusicOn { get; private set; } = true;
        public static bool SoundOn { get; private set; } = true;

        static GameSettings()
        {
            Load();
        }

        public static void Load()
        {
            MusicVolume = PlayerPrefs.GetFloat(MusicVolumeKey, 0.5f);
            SoundVolume = PlayerPrefs.GetFloat(SoundVolumeKey, 0.5f);
            MusicOn = PlayerPrefs.GetInt(MusicOnKey, 1) == 1;
            SoundOn = PlayerPrefs.GetInt(SoundOnKey, 1) == 1;
        }

        public static void SetMusicVolume(float value)
        {
            MusicVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(MusicVolumeKey, MusicVolume);
            PlayerPrefs.Save();
        }

        public static void SetSoundVolume(float value)
        {
            SoundVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(SoundVolumeKey, SoundVolume);
            PlayerPrefs.Save();
        }

        public static void SetMusicOn(bool on)
        {
            MusicOn = on;
            PlayerPrefs.SetInt(MusicOnKey, on ? 1 : 0);
            PlayerPrefs.Save();
        }

        public static void SetSoundOn(bool on)
        {
            SoundOn = on;
            PlayerPrefs.SetInt(SoundOnKey, on ? 1 : 0);
            PlayerPrefs.Save();
        }
    }
}
