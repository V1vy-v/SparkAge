using SparkAge.Config;
using SparkAge.Controller.Network;
using SparkAge.Framework.Hex;
using SparkAge.Core;
using SparkAge.Core.Hex;
using System.Collections.Generic;
using UnityEngine;

namespace SparkAge.View
{
    /// <summary>
    /// 地图的表现层
    /// </summary>
    public class MapView : MonoBehaviour
    {
        [SerializeField] Transform mapRoot;

        //外部提供字段
        GameState state;
        float hexSize;

        //独占字段
        int seed => NetworkMgr.Instance.MapSeed;
        List<GameObject> grassTiles;
        List<GameObject> mountainTiles;
        List<GameObject> forestTiles;
        List<GameObject> waterTiles;

        public void Init(GameState state, float hexSize)
        {
            this.state = state;
            this.hexSize = hexSize;

            LoadAllTiles();

            // 场景里可能没有（或未激活）MapRoot：兜底自建一个，避免这里 NRE 导致整张地图不生成
            Transform root = GameObject.Find("MapRoot")?.transform;
            if (root == null)
            {
                root = new GameObject("MapRoot").transform;
                Debug.LogWarning("MapView: 场景里找不到 MapRoot，已自动创建");
            }

            mapRoot = root;

            //创建地图和高亮资源，范围对象
            BuildTiles();
        }

        private void LoadAllTiles()
        {
            grassTiles = new(Resources.LoadAll<GameObject>("Prefabs/Tiles/Grass"));
            mountainTiles = new(Resources.LoadAll<GameObject>("Prefabs/Tiles/Mountain"));
            forestTiles = new(Resources.LoadAll<GameObject>("Prefabs/Tiles/Forest"));
            waterTiles = new(Resources.LoadAll<GameObject>("Prefabs/Tiles/Water"));
        }
        public void BuildTiles()
        {
            foreach(var tile in state.Map.Tiles.Values)
            {
                GameObject prefab = GetPrefab(tile.Coord, tile.Type);
                if (prefab == null)
                    continue;

                GameObject obj = Instantiate(prefab);

                obj.transform.SetParent(mapRoot, false);
                obj.transform.position = HexLayout.HexToPixel(tile.Coord, hexSize, 0);
            }
        }
        public GameObject GetPrefab(HexCoord coord, TerrainType type)
        {
            List<GameObject> tiles;
            switch (type)
            {
                case TerrainType.Plain:
                    tiles = grassTiles;
                    break;
                case TerrainType.Mountain:
                    tiles = mountainTiles;
                    break;
                case TerrainType.Forest:
                    tiles = forestTiles;
                    break;
                case TerrainType.Water:
                    tiles = waterTiles;
                    break;
                default:
                    tiles = grassTiles;
                    break;
            }
            if (tiles == null || tiles.Count == 0)
            {
                Debug.LogError($"MapView: 地形 {type} 没有可用 Prefab（Resources/Prefabs/Tiles）");
                return null;
            }

            int hash = coord.Q * 73856093 ^ coord.R * 19349663 ^ seed * 83492791;
            int index = Mathf.Abs(hash) % tiles.Count;
            return tiles[index];
        }
    }

}
