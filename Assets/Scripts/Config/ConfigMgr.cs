using SparkAge.Core.StaticInfos;
using System.Collections.Generic;
using UnityEngine;
using CharacterInfo = SparkAge.Core.StaticInfos.CharacterInfo;

namespace SparkAge.Config
{
    /// <summary>
    /// 配置管理器，所有配置获取入口。
    /// 负责把 ScriptableObject 转成 Core 层使用的纯数据快照。
    /// </summary>
    public class ConfigMgr : MonoBehaviour
    {
        private static ConfigMgr instance;
        public static ConfigMgr Instance => instance;

        public List<CharacterCfg> characterCfgs = new List<CharacterCfg>();
        public List<UnitCfg> unitCfgs = new List<UnitCfg>();
        public List<CityCfg> cityCfgs = new List<CityCfg>();
        public List<MapCfg> mapCfg = new List<MapCfg>();

        //提供给 Core 层的静态配置快照
        public StaticInfo StaticInfo = new StaticInfo();

        private void Awake()
        {
            instance = this;
            DontDestroyOnLoad(gameObject);
            BuildStaticInfo();
        }

        /// <summary>
        /// 把 Inspector 里配置的 ScriptableObject 装配成 Core 可用的纯数据
        /// </summary>
        private void BuildStaticInfo()
        {
            StaticInfo = new StaticInfo();

            foreach (var cfg in characterCfgs)
            {
                StaticInfo.CharacterInfos[cfg.Id] = new CharacterInfo(
                    cfg.Id, cfg.Name, cfg.Description, cfg.CityNames,
                    cfg.WarriorAtkBonus, cfg.WarriorDefBonus, cfg.WarriorHpBonus,
                    cfg.CityHpBonus, cfg.CityDefBonus, cfg.CityProductionBonus);
            }
            foreach (var cfg in unitCfgs)
            {
                StaticInfo.UnitInfos[cfg.Type] = new UnitInfo(cfg.Type, cfg.Name, cfg.Atk, cfg.Def, cfg.Hp, cfg.Movement, cfg.Cost);
            }
            foreach (var cfg in cityCfgs)
            {
                StaticInfo.CityInfos[cfg.Id] = new CityInfo(cfg.Id, cfg.Hp, cfg.Def, cfg.Radius, cfg.Production);
            }
            foreach (var cfg in mapCfg)
            {
                StaticInfo.MapInfos[cfg.Id] = new MapInfo(cfg.Id, cfg.MapWidth, cfg.MapHeight);
            }
        }
    }
}
