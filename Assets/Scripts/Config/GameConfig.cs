using System.Collections.Generic;
using UnityEngine;

namespace SparkAge.Config
{
    /// <summary>
    /// 配置索引：一个资产指向全部配置条目。
    /// 场景里只引用这一个资产，增删角色/单位/城市/地图只改这里，不动场景。
    /// </summary>
    [CreateAssetMenu(fileName = "GameConfig", menuName = "Config/GameConfig")]
    public class GameConfig : ScriptableObject
    {
        [Header("角色")]
        public List<CharacterCfg> Characters = new List<CharacterCfg>();

        [Header("单位")]
        public List<UnitCfg> Units = new List<UnitCfg>();

        [Header("城市")]
        public List<CityCfg> Cities = new List<CityCfg>();

        [Header("地图")]
        public List<MapCfg> Maps = new List<MapCfg>();

        /// <summary>
        /// 装配前校验。返回空列表表示没问题；否则每条是一句可读的错误。
        /// </summary>
        public List<string> Validate()
        {
            List<string> errors = new List<string>();

            CheckDuplicates(Characters, c => c.Id, "角色", errors);
            CheckDuplicates(Cities, c => c.Id, "城市", errors);
            CheckDuplicates(Maps, c => c.Id, "地图", errors);

            HashSet<int> unitTypes = new HashSet<int>();
            foreach (var unit in Units)
            {
                if (unit == null)
                {
                    errors.Add("单位列表里存在空引用");
                    continue;
                }

                if (!unitTypes.Add((int)unit.Type))
                    errors.Add($"单位类型重复：{unit.Type}");

                if (unit.Hp <= 0)
                    errors.Add($"单位 {unit.Name} 的血量必须大于 0");
                if (unit.Movement <= 0)
                    errors.Add($"单位 {unit.Name} 的移动力必须大于 0");
            }

            foreach (var character in Characters)
            {
                if (character == null)
                {
                    errors.Add("角色列表里存在空引用");
                    continue;
                }

                if (string.IsNullOrWhiteSpace(character.Name))
                    errors.Add($"角色 {character.Id} 缺少名字");

                if (character.CityNames == null || character.CityNames.Count == 0)
                    errors.Add($"角色 {character.Name} 没有配置城市名");
            }

            foreach (var city in Cities)
            {
                if (city == null)
                {
                    errors.Add("城市列表里存在空引用");
                    continue;
                }

                if (city.Hp <= 0)
                    errors.Add($"城市模板 {city.Id} 的血量必须大于 0");
            }

            foreach (var map in Maps)
            {
                if (map == null)
                {
                    errors.Add("地图列表里存在空引用");
                    continue;
                }

                if (map.MapWidth < 3 || map.MapHeight < 3)
                    errors.Add($"地图 {map.Id} 的尺寸至少要 3x3");
            }

            return errors;
        }

        private static void CheckDuplicates<T>(List<T> items, System.Func<T, int> getId, string label, List<string> errors)
            where T : ScriptableObject
        {
            HashSet<int> seen = new HashSet<int>();

            foreach (var item in items)
            {
                if (item == null)
                {
                    errors.Add($"{label}列表里存在空引用");
                    continue;
                }

                int id = getId(item);
                if (!seen.Add(id))
                    errors.Add($"{label} id 重复：{id}");
            }
        }
    }
}
