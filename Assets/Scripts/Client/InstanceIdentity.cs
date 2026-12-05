using System;
using System.IO;
using UnityEngine;

namespace SparkAge.Client
{
    /// <summary>
    /// 实例身份：区分"同一台机器上的不同游戏实例"（主实例 / ParrelSync 克隆 / 不同构建）。
    /// 昵称、音量、会话令牌、存档目录都挂在它下面，避免双开端互相覆盖。
    ///
    /// 后缀来源：应用数据路径的哈希（主实例与克隆的工程路径不同 → 后缀不同）。
    /// 同一个可执行文件双击两次仍会共享，需要区分时用命令行 `-instance B` 覆盖。
    /// </summary>
    public static class InstanceIdentity
    {
        public const string OverrideArgument = "-instance";

        private static string suffix;

        /// <summary>当前实例的后缀，如 p1a2b3c4d</summary>
        public static string Suffix => suffix ??= MakeSuffix(Application.dataPath, ReadArgument(OverrideArgument));

        /// <summary>给 PlayerPrefs 键加实例后缀</summary>
        public static string Key(string key) => key + "." + Suffix;

        /// <summary>该实例的存档目录；首次访问时把旧版本放在 Saves 根目录的存档搬进来</summary>
        public static string SaveDirectory
        {
            get
            {
                string directory = Path.Combine(Application.persistentDataPath, "Saves", Suffix);
                EnsureSaveDirectory(directory);
                return directory;
            }
        }

        private static bool saveDirectoryReady;

        private static void EnsureSaveDirectory(string directory)
        {
            if (saveDirectoryReady)
                return;

            saveDirectoryReady = true;

            try
            {
                Directory.CreateDirectory(directory);

                // 旧版本（无实例后缀）的存档在 Saves 根目录，搬到当前实例避免丢失
                string legacy = Path.Combine(Application.persistentDataPath, "Saves");

                foreach (string file in Directory.GetFiles(legacy, "*.json"))
                {
                    string target = Path.Combine(directory, Path.GetFileName(file));

                    if (!File.Exists(target))
                        File.Move(file, target);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("InstanceIdentity: 存档目录迁移失败 " + e.Message);
            }
        }

        /// <summary>可测试的纯函数：根据来源路径与命令行覆盖值算后缀</summary>
        public static string MakeSuffix(string sourcePath, string overrideValue)
        {
            if (!string.IsNullOrWhiteSpace(overrideValue))
                return Sanitize(overrideValue);

            if (string.IsNullOrEmpty(sourcePath))
                return "p00000000";

            // FNV-1a：路径小写后取哈希，Windows 路径大小写不敏感
            uint hash = 2166136261;
            foreach (char c in sourcePath.ToLowerInvariant())
            {
                hash ^= c;
                hash *= 16777619;
            }

            return "p" + hash.ToString("x8");
        }

        private static string Sanitize(string value)
        {
            char[] invalid = Path.GetInvalidFileNameChars();
            string result = value.Trim();

            foreach (char c in invalid)
                result = result.Replace(c, '_');

            return result.Length == 0 ? "p00000000" : result;
        }

        /// <summary>从命令行读取参数值，如 -instance B</summary>
        private static string ReadArgument(string name)
        {
            string[] args = Environment.GetCommandLineArgs();

            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                    return args[i + 1];
            }

            return null;
        }
    }
}
