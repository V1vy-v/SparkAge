using SparkAge.Core.StaticInfos;
using System.Collections.Generic;
using UnityEngine;
using CharacterInfo = SparkAge.Core.StaticInfos.CharacterInfo;

namespace SparkAge.Config
{
    /// <summary>
    /// 配置管理器：场景里只引用一个 <see cref="GameConfig"/>，由它装配出 Core 用的纯数据快照。
    /// 配置内容全在 Assets/Configs 的资产里，增删条目不需要动场景。
    /// </summary>
    public class ConfigMgr : MonoBehaviour
    {
        private static ConfigMgr instance;
        public static ConfigMgr Instance => instance;

        [SerializeField] private GameConfig config;

        //提供给 Core 层的静态配置快照
        public StaticInfo StaticInfo { get; private set; } = new StaticInfo();

        public IReadOnlyList<CharacterCfg> CharacterCfgs => config != null ? config.Characters : System.Array.Empty<CharacterCfg>();
        public IReadOnlyList<UnitCfg> UnitCfgs => config != null ? config.Units : System.Array.Empty<UnitCfg>();
        public IReadOnlyList<CityCfg> CityCfgs => config != null ? config.Cities : System.Array.Empty<CityCfg>();
        public IReadOnlyList<MapCfg> MapCfgs => config != null ? config.Maps : System.Array.Empty<MapCfg>();

        private void Awake()
        {
            // 场景重载会再出现一个：保留先创建的那个，避免 DontDestroyOnLoad 里堆多个
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }

            instance = this;
            DontDestroyOnLoad(gameObject);
            BuildStaticInfo();
        }

        /// <summary>
        /// 校验并装配：配置有问题时直接报出来，不等到运行时 KeyNotFound。
        /// </summary>
        private void BuildStaticInfo()
        {
            StaticInfo = new StaticInfo();

            if (config == null)
            {
                Debug.LogError("ConfigMgr: 没有指定 GameConfig 资产，游戏无法初始化");
                return;
            }

            foreach (string error in config.Validate())
                Debug.LogError($"ConfigMgr: {error}");

            foreach (var cfg in config.Characters)
            {
                if (cfg == null) continue;

                StaticInfo.CharacterInfos[cfg.Id] = new CharacterInfo(
                    cfg.Id, cfg.Name, cfg.Description, cfg.CityNames,
                    cfg.WarriorAtkBonus, cfg.WarriorDefBonus, cfg.WarriorHpBonus,
                    cfg.CityHpBonus, cfg.CityDefBonus, cfg.CityProductionBonus);
            }

            foreach (var cfg in config.Units)
            {
                if (cfg == null) continue;

                StaticInfo.UnitInfos[cfg.Type] = new UnitInfo(cfg.Type, cfg.Name, cfg.Atk, cfg.Def, cfg.Hp, cfg.Movement, cfg.Cost);
            }

            foreach (var cfg in config.Cities)
            {
                if (cfg == null) continue;

                StaticInfo.CityInfos[cfg.Id] = new CityInfo(cfg.Id, cfg.Hp, cfg.Def, cfg.Radius, cfg.Production);
            }

            foreach (var cfg in config.Maps)
            {
                if (cfg == null) continue;

                StaticInfo.MapInfos[cfg.Id] = new MapInfo(cfg.Id, cfg.MapWidth, cfg.MapHeight);
            }
        }
    }
}
