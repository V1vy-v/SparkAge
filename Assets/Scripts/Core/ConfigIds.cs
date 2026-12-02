namespace SparkAge.Core
{
    /// <summary>
    /// 配置里的固定 id 与硬性上限，避免在规则代码里出现魔法数字。
    /// </summary>
    public static class ConfigIds
    {
        /// <summary>默认城市模板 id（目前只有一套城市数值）</summary>
        public const int DefaultCity = 0;

        /// <summary>默认地图 id</summary>
        public const int DefaultMap = 0;

        /// <summary>房间槽位上限，也就是单局最大玩家数</summary>
        public const int MaxPlayers = 4;
    }
}
