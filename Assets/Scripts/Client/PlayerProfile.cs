using UnityEngine;

namespace SparkAge.Client
{
    /// <summary>
    /// 本机玩家资料。实例由 Main 创建并注入，昵称按实例隔离保存在本地，下次启动自动带出。
    /// </summary>
    public sealed class PlayerProfile
    {
        private const string NickNameKey = "SparkAge.NickName";

        public string NickName { get; private set; }

        public PlayerProfile()
        {
            string scopedKey = InstanceIdentity.Key(NickNameKey);

            NickName = PlayerPrefs.GetString(scopedKey, "");

            // 旧版本没有实例后缀：第一次运行时把旧昵称搬过来
            if (string.IsNullOrEmpty(NickName))
            {
                string legacy = PlayerPrefs.GetString(NickNameKey, "");
                if (!string.IsNullOrEmpty(legacy))
                {
                    NickName = legacy;
                    PlayerPrefs.SetString(scopedKey, legacy);
                    PlayerPrefs.Save();
                }
            }
        }

        public void Save(string name)
        {
            string finalName = name == null ? "" : name.Trim();

            if (string.IsNullOrEmpty(finalName))
                finalName = "玩家" + Random.Range(1000, 9999);

            NickName = finalName;
            PlayerPrefs.SetString(InstanceIdentity.Key(NickNameKey), finalName);
            PlayerPrefs.Save();
        }
    }
}
