using SparkAge.Framework.EventCenter;
using SparkAge.Framework.Hex;
using SparkAge.Core;
using SparkAge.Core.Cities;
using SparkAge.Core.Hex;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using static SparkAge.Framework.EventCenter.EventDefine;

namespace SparkAge.View
{
    public class CityView : MonoBehaviour
    {
        [SerializeField] Transform mapRoot;
        //外部提供字段
        GameState state;
        float hexSize;

        //独占字段
        Dictionary <int, GameObject> cityObjs = new Dictionary<int, GameObject>();// 单位->游戏对象的映射
        public Dictionary<int, GameObject> CityObjs => cityObjs;
        Dictionary<int, List<GameObject>> cityPrefabs = new Dictionary<int, List<GameObject>>();
        Dictionary<int, GameObject> cityBorderRoots = new Dictionary<int, GameObject>();
        Dictionary<int, GameObject> borderPrefabs = new Dictionary<int, GameObject>();
        // 记录每座城市当前的表现归属，用于检测易主
        readonly Dictionary<int, int> cityOwners = new Dictionary<int, int>();

        public void Init(GameState state, float hexSize)
        {
            this.state = state;
            this.hexSize = hexSize;

            LoadAllPrefabs();
            mapRoot = GameObject.Find("MapRoot").transform;

            EventCenter.Instance.AddListener<BuildCityEvent>(OnBuildCity);
            EventCenter.Instance.AddListener<UpdateCityEvent>(OnUpdateCity);
            EventCenter.Instance.AddListener<AttackCityCompletedEvent>(OnAttackCityCompleted);
        }
        private void OnDestroy()
        {
            EventCenter.Instance.RemoveListener<BuildCityEvent>(OnBuildCity);
            EventCenter.Instance.RemoveListener<UpdateCityEvent>(OnUpdateCity);
            EventCenter.Instance.RemoveListener<AttackCityCompletedEvent>(OnAttackCityCompleted);
        }

        public void OnBuildCity(BuildCityEvent e)
        {
            BuildCity(e.City);
        }

        /// <summary>读档：把状态里已存在的城市一次性补出表现</summary>
        public void SpawnAll()
        {
            foreach (var city in state.AllCities)
                BuildCity(city);
        }
        public void OnUpdateCity(UpdateCityEvent e)
        {
            UpdateCity(e.City);
        }
        public void OnRemoveCity(RemoveCityEvent e)
        {
            RemoveCity(e.City);
        }
        public void OnAttackCityCompleted(AttackCityCompletedEvent e)
        {
            if(e.CityIsCapture)
                UpdateCity(e.City);
        }


        private void LoadAllPrefabs()
        {
            cityPrefabs[1] = new List<GameObject>(Resources.LoadAll<GameObject>("Prefabs/Cities/Red"));
            cityPrefabs[2] = new List<GameObject>(Resources.LoadAll<GameObject>("Prefabs/Cities/Blue"));
            cityPrefabs[3] = new List<GameObject>(Resources.LoadAll<GameObject>("Prefabs/Cities/Green"));
            cityPrefabs[4] = new List<GameObject>(Resources.LoadAll<GameObject>("Prefabs/Cities/Yellow"));

            borderPrefabs[1] = Resources.Load<GameObject>("Prefabs/Cities/Border/Border1");
            borderPrefabs[2] = Resources.Load<GameObject>("Prefabs/Cities/Border/Border2");
            borderPrefabs[3] = Resources.Load<GameObject>("Prefabs/Cities/Border/Border3");
            borderPrefabs[4] = Resources.Load<GameObject>("Prefabs/Cities/Border/Border4");
        }
        /// <summary>
        /// 创建城市与边界
        /// </summary>
        public GameObject BuildCity(City city)
        {
            if (!cityPrefabs.TryGetValue(city.Owner, out List<GameObject> prefabs) || prefabs.Count == 0)
            {
                Debug.LogError($"CityView: 玩家 {city.Owner} 没有城市 Prefab");
                return null;
            }

            GameObject obj = Instantiate(prefabs[(state.CityCount(city.Owner) - 1) % prefabs.Count]);
            obj.transform.position = HexLayout.HexToPixel(city.Position, hexSize, 0.2f);
            cityObjs[city.ID] = obj;
            cityOwners[city.ID] = city.Owner;

            //显示名字
            TextMeshPro name = obj.GetComponentInChildren<TextMeshPro>();
            name.SetText(city.Name);
            name.color = PlayerColors.GetPlayerColor(city.Owner);
            //创建城市边界对象
            CreateCityBorder(city);
            return obj;
        }
        /// <summary>
        /// 更新城市：易主时整体重建（模型、名字、边界都要换）
        /// </summary>
        public void UpdateCity(City city)
        {
            if (!cityObjs.TryGetValue(city.ID, out GameObject obj))
                return;

            if (cityOwners.TryGetValue(city.ID, out int owner) && owner != city.Owner)
            {
                RemoveCity(city);
                BuildCity(city);
                return;
            }

            //更新城市名字颜色
            TextMeshPro name = obj.GetComponentInChildren<TextMeshPro>();
            name.color = PlayerColors.GetPlayerColor(city.Owner);
            //更新城市边界对象
            if(cityBorderRoots.TryGetValue(city.ID, out GameObject root))
            {
                Destroy(root); 
                CreateCityBorder(city);
            }
        }
        private void CreateCityBorder(City city)
        {
            GameObject obj = new GameObject("BorderRoot");
            obj.transform.SetParent(mapRoot.transform, false);
            cityBorderRoots[city.ID] = obj;
            List<HexCoord> borders = city.Position.GetRange(city.Radius);
            foreach (var hex in borders)
            {
                GameObject border = Instantiate(borderPrefabs[city.Owner], obj.transform);
                border.transform.position = HexLayout.HexToPixel(hex, hexSize, 0.25f);
            }
        }
        /// <summary>重连/读档：清空所有城市表现，等待按新状态重建</summary>
        public void ClearAll()
        {
            foreach (var pair in cityObjs)
                if (pair.Value != null)
                    Destroy(pair.Value);

            foreach (var pair in cityBorderRoots)
                if (pair.Value != null)
                    Destroy(pair.Value);

            cityObjs.Clear();
            cityBorderRoots.Clear();
            cityOwners.Clear();
        }

        public void RemoveCity(City city)
        {
            int cityId = city.ID;

            if (cityObjs.TryGetValue(cityId, out GameObject obj))
            {
                if (obj != null)
                    Destroy(obj);
                cityObjs.Remove(cityId);
            }

            if (cityBorderRoots.TryGetValue(cityId, out GameObject root))
            {
                if (root != null)
                    Destroy(root);
                cityBorderRoots.Remove(cityId);
            }

            cityOwners.Remove(cityId);
        }
    }
}

