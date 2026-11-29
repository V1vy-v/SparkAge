using UnityEngine;

namespace SparkAge.Controller.Network
{
    /// <summary>
    /// 本机玩家资料。昵称记在本地，下次启动自动带出来，不用每次重输。
    /// </summary>
    public static class LocalPlayerProfile
    {
        private const string NickNameKey = "SparkAge.NickName";

        public static string NickName { get; private set; } = "";

        static LocalPlayerProfile()
        {
            NickName = PlayerPrefs.GetString(NickNameKey, "");
        }

        public static void Save(string name)
        {
            string finalName = name == null ? "" : name.Trim();

            if (string.IsNullOrEmpty(finalName))
                finalName = "玩家" + Random.Range(1000, 9999);

            NickName = finalName;
            PlayerPrefs.SetString(NickNameKey, finalName);
            PlayerPrefs.Save();
        }
    }
}
