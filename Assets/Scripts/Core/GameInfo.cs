using SparkAge.Core.StaticInfos;
using System.Collections.Generic;

namespace SparkAge.Core
{
    /// <summary>
    /// 本局配置：参与者与地图。玩家列表在开局前装配完成后不再变化。
    /// </summary>
    public class GameInfo
    {
        public List<PlayerInfo> PlayerInfos = new List<PlayerInfo>();
        public MapInfo MapInfo;

        readonly Dictionary<int, PlayerInfo> playerById = new Dictionary<int, PlayerInfo>();

        /// <summary>玩家列表装配完成后调用，建立 id 索引</summary>
        public void RebuildIndex()
        {
            playerById.Clear();
            foreach (var player in PlayerInfos)
                playerById[player.Id] = player;
        }

        public PlayerInfo GetPlayerInfo(int id)
            => playerById.TryGetValue(id, out PlayerInfo player) ? player : null;

        public string GetPlayerCharacterName(int id) => GetPlayerInfo(id)?.CharacterInfo?.Name;
    }

    public class PlayerInfo
    {
        public int Id;
        public string Name;
        public CharacterInfo CharacterInfo;
        public bool IsAi;
    }
}
