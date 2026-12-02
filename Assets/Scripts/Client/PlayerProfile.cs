using UnityEngine;

namespace SparkAge.Client
{
    /// <summary>
    /// 本机玩家资料。实例由 Main 创建并注入，昵称记在本地，下次启动自动带出。
    /// </summary>
    public sealed class PlayerProfile
    {
        private const string NickNameKey = "SparkAge.NickName";

        public string NickName { get; private set; }

        public PlayerProfile()
        {
            NickName = PlayerPrefs.GetString(NickNameKey, "");
        }

        public void Save(string name)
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
