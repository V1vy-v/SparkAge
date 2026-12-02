using SparkAge.Core.Hex;
using System.Collections.Generic;

namespace SparkAge.Core.Map
{
    /// <summary>
    /// 地图数据：坐标 → 地块，外加基础几何信息。
    /// </summary>
    public class MapData
    {
        //地图宽高
        public int Width;
        public int Height;
        //格子=>数据的映射
        public Dictionary<HexCoord, TileData> Tiles = new Dictionary<HexCoord, TileData>();
        //判断格子在不在地图内
        public bool IsInMap(HexCoord hexCoord) => Tiles.ContainsKey(hexCoord);
        //地图中心地块
        public HexCoord Center => new HexCoord(Width / 2, Height / 2);

        /// <summary>四个固定出生点（左上 / 右上 / 左下 / 右下），数量由房间上限决定</summary>
        public List<HexCoord> FindSpawnPointsFirst()
        {
            return new List<HexCoord>
            {
                new HexCoord(Width / 4, Height / 4),
                new HexCoord(Width / 4 * 3, Height / 4),
                new HexCoord(Width / 4, Height / 4 * 3),
                new HexCoord(Width / 4 * 3, Height / 4 * 3)
            };
        }

        //地图初始化
        public MapData(int width, int height)
        {
            Width = width;
            Height = height;

            HexCoord hexCoord;
            for (int i = 0; i < width; i++)
            {
                for (int j = 0; j < height; j++)
                {
                    hexCoord = new HexCoord(i, j);
                    Tiles.Add(hexCoord, new TileData { Coord = hexCoord, Type = TerrainType.Plain });
                }
            }
        }
    }
}
