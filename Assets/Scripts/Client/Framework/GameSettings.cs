using SparkAge.Client;
using UnityEngine;

namespace SparkAge.Framework
{
    /// <summary>
    /// 玩家设置：音量与开关。唯一负责持久化的地方，实际生效由 AudioMgr 读取后应用。
    /// 键名按实例隔离，双开端各自调各自的音量。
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
            MusicVolume = GetFloat(MusicVolumeKey, 0.5f);
            SoundVolume = GetFloat(SoundVolumeKey, 0.5f);
            MusicOn = GetInt(MusicOnKey, 1) == 1;
            SoundOn = GetInt(SoundOnKey, 1) == 1;
        }

        public static void SetMusicVolume(float value)
        {
            MusicVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(InstanceIdentity.Key(MusicVolumeKey), MusicVolume);
            PlayerPrefs.Save();
        }

        public static void SetSoundVolume(float value)
        {
            SoundVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(InstanceIdentity.Key(SoundVolumeKey), SoundVolume);
            PlayerPrefs.Save();
        }

        public static void SetMusicOn(bool on)
        {
            MusicOn = on;
            PlayerPrefs.SetInt(InstanceIdentity.Key(MusicOnKey), on ? 1 : 0);
            PlayerPrefs.Save();
        }

        public static void SetSoundOn(bool on)
        {
            SoundOn = on;
            PlayerPrefs.SetInt(InstanceIdentity.Key(SoundOnKey), on ? 1 : 0);
            PlayerPrefs.Save();
        }

        //================ 读取：优先实例键，其次旧键（首次升级时迁移） =================

        private static float GetFloat(string legacyKey, float fallback)
        {
            string key = InstanceIdentity.Key(legacyKey);

            if (PlayerPrefs.HasKey(key))
                return PlayerPrefs.GetFloat(key, fallback);

            if (PlayerPrefs.HasKey(legacyKey))
            {
                float value = PlayerPrefs.GetFloat(legacyKey, fallback);
                PlayerPrefs.SetFloat(key, value);
                return value;
            }

            return fallback;
        }

        private static int GetInt(string legacyKey, int fallback)
        {
            string key = InstanceIdentity.Key(legacyKey);

            if (PlayerPrefs.HasKey(key))
                return PlayerPrefs.GetInt(key, fallback);

            if (PlayerPrefs.HasKey(legacyKey))
            {
                int value = PlayerPrefs.GetInt(legacyKey, fallback);
                PlayerPrefs.SetInt(key, value);
                return value;
            }

            return fallback;
        }
    }
}
