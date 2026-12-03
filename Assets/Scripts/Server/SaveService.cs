using Newtonsoft.Json;
using SparkAge.Core.Save;
using System;
using System.Collections.Generic;
using System.IO;

namespace SparkAge.Server
{
    /// <summary>存档槽摘要，列表页只看它，不必打开每个存档文件</summary>
    public class SaveSlotInfo
    {
        public string Slot { get; set; } = "";
        public long SavedAtUnix { get; set; }
        public int TurnNumber { get; set; }
        public int PlayerCount { get; set; }
        public int SchemaVersion { get; set; }
        public string HostName { get; set; } = "";
    }

    /// <summary>
    /// 存档服务：只在主机侧调用。一个槽位一个 JSON 文件，外加一个索引文件。
    /// 所有失败都通过 out error 返回可读原因，不抛异常给上层。
    /// </summary>
    public sealed class SaveService
    {
        private const string Extension = ".json";
        private const string IndexFileName = "index.json";

        /// <summary>存档位上限，与 UI 的 8 个格子保持一致</summary>
        public const int MaxSlots = 8;

        public string SaveDirectory { get; }

        public SaveService(string saveDirectory)
        {
            SaveDirectory = saveDirectory;
        }

        //================ 写 =================

        public bool TrySave(string slot, GameSnapshot snapshot, out string error)
        {
            error = null;

            if (string.IsNullOrWhiteSpace(slot))
            {
                error = "存档名不能为空";
                return false;
            }

            if (snapshot == null)
            {
                error = "快照为空";
                return false;
            }

            string safeName = Sanitize(slot);
            string path = PathOf(safeName);

            // 上限按"新增"判断，覆盖同名存档不算占位
            if (!File.Exists(path) && List().Count >= MaxSlots)
            {
                error = $"存档位已满（上限 {MaxSlots} 个），请先删除旧存档";
                return false;
            }

            try
            {
                Directory.CreateDirectory(SaveDirectory);

                string temp = path + ".tmp";

                string json = JsonConvert.SerializeObject(snapshot, Formatting.Indented);
                File.WriteAllText(temp, json);

                // 先写临时文件再替换，避免写一半断电留下坏档
                if (File.Exists(path))
                    File.Delete(path);
                File.Move(temp, path);

                RefreshIndex();
                return true;
            }
            catch (Exception e)
            {
                error = "写入失败：" + e.Message;
                return false;
            }
        }

        //================ 读 =================

        public bool TryLoad(string slot, out GameSnapshot snapshot, out string error)
        {
            snapshot = null;
            error = null;

            string path = PathOf(Sanitize(slot));
            if (!File.Exists(path))
            {
                error = "存档不存在";
                return false;
            }

            try
            {
                string json = File.ReadAllText(path);
                snapshot = JsonConvert.DeserializeObject<GameSnapshot>(json);

                if (snapshot == null)
                {
                    error = "存档内容为空或格式不正确";
                    return false;
                }

                if (snapshot.SchemaVersion > GameSnapshot.CurrentSchemaVersion)
                {
                    error = $"存档版本 {snapshot.SchemaVersion} 高于当前支持的 {GameSnapshot.CurrentSchemaVersion}";
                    snapshot = null;
                    return false;
                }

                // 低版本走迁移（当前只有 v1，占位）
                Migrate(snapshot);
                return true;
            }
            catch (Exception e)
            {
                error = "读取失败：" + e.Message;
                snapshot = null;
                return false;
            }
        }

        /// <summary>旧版本存档升级到当前格式；目前只有 v1</summary>
        private static void Migrate(GameSnapshot snapshot)
        {
            // if (snapshot.SchemaVersion < 2) { ... }
            snapshot.SchemaVersion = GameSnapshot.CurrentSchemaVersion;
        }

        //================ 列表 / 删除 =================

        public List<SaveSlotInfo> List()
        {
            var result = new List<SaveSlotInfo>();

            if (!Directory.Exists(SaveDirectory))
                return result;

            foreach (string path in Directory.GetFiles(SaveDirectory, "*" + Extension))
            {
                if (Path.GetFileName(path) == IndexFileName)
                    continue;

                try
                {
                    var snapshot = JsonConvert.DeserializeObject<GameSnapshot>(File.ReadAllText(path));
                    if (snapshot == null)
                        continue;

                    result.Add(new SaveSlotInfo
                    {
                        Slot = Path.GetFileNameWithoutExtension(path),
                        SavedAtUnix = snapshot.SavedAtUnix,
                        TurnNumber = snapshot.TurnNumber,
                        PlayerCount = snapshot.Players?.Count ?? 0,
                        SchemaVersion = snapshot.SchemaVersion,
                        HostName = snapshot.HostName
                    });
                }
                catch
                {
                    // 坏档跳过，不影响其它存档
                }
            }

            result.Sort((a, b) => b.SavedAtUnix.CompareTo(a.SavedAtUnix));
            return result;
        }

        public bool TryDelete(string slot, out string error)
        {
            error = null;

            string path = PathOf(Sanitize(slot));
            if (!File.Exists(path))
            {
                error = "存档不存在";
                return false;
            }

            try
            {
                File.Delete(path);
                RefreshIndex();
                return true;
            }
            catch (Exception e)
            {
                error = "删除失败：" + e.Message;
                return false;
            }
        }

        //================ 索引 =================

        /// <summary>重建索引文件，方便外部工具或列表页快速查看</summary>
        private void RefreshIndex()
        {
            try
            {
                string json = JsonConvert.SerializeObject(List(), Formatting.Indented);
                File.WriteAllText(Path.Combine(SaveDirectory, IndexFileName), json);
            }
            catch
            {
                // 索引只是便利信息，失败不影响存档本身
            }
        }

        //================ 工具 =================

        private string PathOf(string safeSlot) => Path.Combine(SaveDirectory, safeSlot + Extension);

        /// <summary>把存档名里的非法字符换掉，避免跳出存档目录</summary>
        private static string Sanitize(string slot)
        {
            string name = slot.Trim();

            foreach (char invalid in Path.GetInvalidFileNameChars())
                name = name.Replace(invalid, '_');

            name = name.Replace("..", "_");
            return name.Length == 0 ? "save" : name;
        }
    }
}
