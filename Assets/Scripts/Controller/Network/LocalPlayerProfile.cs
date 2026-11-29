using UnityEngine;

namespace SparkAge.Controller.Network
{
    public static class LocalPlayerProfile
    {
        private const string LegacyNickNameKey = "SparkAge.NickName";

        public static string NickName { get; private set; } = "";

        public static void Reset()
        {
            NickName = "";
        }

        public static void DeleteLegacySave()
        {
            if (!PlayerPrefs.HasKey(LegacyNickNameKey))
                return;

            PlayerPrefs.DeleteKey(LegacyNickNameKey);
            PlayerPrefs.Save();
        }

        public static void Save(string name)
        {
            string finalName = name == null ? "" : name.Trim();

            if (string.IsNullOrEmpty(finalName))
            {
                finalName = "玩家" + Random.Range(1000, 9999);
            }

            NickName = finalName;
        }
    }
}