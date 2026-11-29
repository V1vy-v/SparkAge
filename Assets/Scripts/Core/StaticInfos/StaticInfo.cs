using SparkAge.Core.Units;
using System.Collections.Generic;

namespace SparkAge.Core.StaticInfos
{
    /// <summary>
    /// 静态配置的运行时快照（纯数据）。
    /// Core 只认识这里的纯数据，不知道 ScriptableObject 的存在；
    /// 装配由 Config 层的 ConfigMgr 在启动时完成。
    /// </summary>
    public class StaticInfo
    {
        //角色配置
        public Dictionary<int, CharacterInfo> CharacterInfos = new Dictionary<int, CharacterInfo>();
        //单位配置
        public Dictionary<UnitType, UnitInfo> UnitInfos = new Dictionary<UnitType, UnitInfo>();
        //城市配置
        public Dictionary<int, CityInfo> CityInfos = new Dictionary<int, CityInfo>();
        //地图配置
        public Dictionary<int, MapInfo> MapInfos = new Dictionary<int, MapInfo>();
    }
}
