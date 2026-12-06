using System;
using System.IO;
using UnityEngine;

namespace SparkAge.Client
{
    /// <summary>
    /// 实例身份：区分"同一台机器上的不同游戏实例"（主实例 / ParrelSync 克隆 / 同一 exe 双开）。
    /// 昵称、音量、会话令牌、存档目录都挂在它下面，避免多开互相覆盖。
    ///
    /// 后缀来源：应用数据路径的哈希（不同工程 / 不同安装目录 → 后缀不同）。
    /// 同一个 exe 双开时路径相同，靠"启动时抢占实例锁"自动加序号（-2、-3），
    /// 于是两个进程各自有一套昵称、令牌与存档；需要固定身份时用 `-instance B` 显式指定。
    /// </summary>
    public static class InstanceIdentity
    {
        public const string OverrideArgument = "-instance";

        private static string suffix;

        /// <summary>持有实例锁，进程存活期间不释放（OS 在进程退出时自动释放）</summary>
        private static FileStream instanceLock;

        /// <summary>当前实例的后缀，如 p1a2b3c4d 或 p1a2b3c4d-2</summary>
        public static string Suffix => suffix ??= AcquireSuffix();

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

        /// <summary>
        /// 取一个未被占用的实例后缀：先试基础后缀，被占用就依次试 -2、-3。
        /// 用独占文件锁实现，进程崩溃时锁由系统回收，不会留下"永远被占用"的假状态。
        /// </summary>
        private static string AcquireSuffix()
        {
            string overridden = ReadArgument(OverrideArgument);
            string baseSuffix = MakeSuffix(Application.dataPath, overridden);

            // 显式指定 -instance 时不做自动加序号：调用方要的就是固定身份
            if (!string.IsNullOrWhiteSpace(overridden))
                return baseSuffix;

            for (int i = 1; i <= MaxInstanceSlots; i++)
            {
                string candidate = i == 1 ? baseSuffix : baseSuffix + "-" + i;

                if (TryLock(candidate))
                    return candidate;
            }

            // 极端情况：同机开超过上限，退化成随机后缀（本次会话仍可用，只是不跨重启）
            string fallback = baseSuffix + "-" + Guid.NewGuid().ToString("N").Substring(0, 4);
            TryLock(fallback);
            return fallback;
        }

        private const int MaxInstanceSlots = 4;

        private static bool TryLock(string candidate)
        {
            try
            {
                string path = Path.Combine(Path.GetTempPath(), "SparkAge_instance_" + candidate + ".lock");

                instanceLock = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                RegisterReleaseHooks();
                return true;
            }
            catch (IOException)
            {
                return false;   // 已被别的进程占用
            }
            catch (Exception e)
            {
                Debug.LogWarning("InstanceIdentity: 实例锁创建失败 " + e.Message);
                return true;    // 锁不可用时退回"共享身份"，至少能启动
            }
        }

        private static bool releaseHooksRegistered;

        /// <summary>
        /// 退出时释放锁。必须做：编辑器里退出 Play 后再进，旧句柄若还占着，
        /// 本次就会误判成"第二个实例"，把玩家分到 -2 后缀、看不到自己的存档。
        /// </summary>
        private static void RegisterReleaseHooks()
        {
            if (releaseHooksRegistered)
                return;

            releaseHooksRegistered = true;

            AppDomain.CurrentDomain.DomainUnload += (_, __) => ReleaseLock();
            Application.quitting += ReleaseLock;
        }

        private static void ReleaseLock()
        {
            try
            {
                instanceLock?.Dispose();
            }
            catch (Exception)
            {
                // 忽略：进程退出阶段
            }

            instanceLock = null;
        }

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
