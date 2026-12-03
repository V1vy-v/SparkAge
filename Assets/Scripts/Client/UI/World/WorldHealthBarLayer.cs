using SparkAge.Framework.EventCenter;
using SparkAge.Core;
using SparkAge.Core.Cities;
using SparkAge.View;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using static SparkAge.Framework.EventCenter.EventDefine;
using Unit = SparkAge.Core.Units.Unit;

namespace SparkAge.View.UI.World
{
    /// <summary>
    /// 世界血条层：挂在 Canvas 的 HealthBarRoot 上，统一管理所有单位/城市血条。
    /// 由 UIManager 创建，控制器拿到后调用 Init 注入数据源。
    /// </summary>
    public class WorldHealthBarLayer : MonoBehaviour
    {
        GameState state;
        UnitView unitView;
        CityView cityView;
        Camera worldCamera;
        RectTransform root;
        HealthBarView healthBarPrefab;

        readonly Dictionary<int, HealthBarView> unitBars = new();
        readonly Dictionary<int, HealthBarView> cityBars = new();

        public void Init(GameState state, UnitView unitView, CityView cityView, Camera worldCamera)
        {
            this.state = state;
            this.unitView = unitView;
            this.cityView = cityView;
            this.worldCamera = worldCamera;

            root = transform as RectTransform;

            // 新一局开始：清掉上一局残留的血条对象
            RemoveAllHealthBar();

            healthBarPrefab = Resources.Load<HealthBarView>("Prefabs/UI/HealthBar");
            if (healthBarPrefab == null)
            {
                Debug.LogError("WorldHealthBarLayer: 找不到 Resources/Prefabs/UI/HealthBar");
                return;
            }

            EventCenter.Instance.AddListener<InitialSettlers>(OnInitialSettlers);
            EventCenter.Instance.AddListener<BuildUnitEvent>(OnBuildUnit);
            EventCenter.Instance.AddListener<RemoveUnitEvent>(OnRemoveUnit);
            EventCenter.Instance.AddListener<BuildCityEvent>(OnBuildCity);
            EventCenter.Instance.AddListener<AttackUnitCompletedEvent>(OnAttackUnitCompleted);
            EventCenter.Instance.AddListener<AttackCityCompletedEvent>(OnAttackCityCompleted);
        }

        private void OnEnable()
        {
            SceneManager.sceneUnloaded += OnSceneUnloaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
        }

        /// <summary>场景卸载（对局 → 大厅）时清空血条，血条层挂在常驻 Canvas 上不会自动消失</summary>
        private void OnSceneUnloaded(Scene scene)
        {
            RemoveAllHealthBar();
            state = null;
        }

        private void OnDestroy()
        {
            RemoveAllHealthBar();
            EventCenter.Instance.RemoveListener<InitialSettlers>(OnInitialSettlers);
            EventCenter.Instance.RemoveListener<BuildUnitEvent>(OnBuildUnit);
            EventCenter.Instance.RemoveListener<RemoveUnitEvent>(OnRemoveUnit);
            EventCenter.Instance.RemoveListener<BuildCityEvent>(OnBuildCity);
            EventCenter.Instance.RemoveListener<AttackUnitCompletedEvent>(OnAttackUnitCompleted);
            EventCenter.Instance.RemoveListener<AttackCityCompletedEvent>(OnAttackCityCompleted);
        }

        private void LateUpdate()
        {
            if (state == null || root == null || unitView == null || cityView == null)
                return;

            UpdateUnitBars();
            UpdateCityBars();
        }

        //================ 事件 =================
        /// <summary>读档：世界是按快照直接重建的，没有增量事件，这里按当前状态补出全部血条</summary>
        public void Rebuild()
        {
            RemoveAllHealthBar();

            if (state == null)
                return;

            foreach (var unit in state.AllUnits)
                GetOrCreateUnitBar(unit.ID);

            foreach (var city in state.AllCities)
                GetOrCreateCityBar(city.ID);
        }

        private void OnInitialSettlers(InitialSettlers e)
        {
            foreach (var s in e.Settlers)
                GetOrCreateUnitBar(s.ID);
        }

        private void OnBuildUnit(BuildUnitEvent e)
        {
            GetOrCreateUnitBar(e.Unit.ID);
        }

        private void OnBuildCity(BuildCityEvent e)
        {
            GetOrCreateCityBar(e.City.ID);
        }

        private void OnRemoveUnit(RemoveUnitEvent e)
        {
            // 死亡单位可能已被增量处理掉，事件里的引用允许为空
            if (e?.Unit != null)
                RemoveUnitHealthBar(e.Unit.ID);
        }

        private void OnAttackUnitCompleted(AttackUnitCompletedEvent e)
        {
            if (e?.Attacker == null || e.Defender == null)
                return;

            RefreshUnitHealth(e.Attacker.ID);
            RefreshUnitHealth(e.Defender.ID);

            if (e.Attacker.IsDead)
                RemoveUnitHealthBar(e.Attacker.ID);
            if (e.Defender.IsDead)
                RemoveUnitHealthBar(e.Defender.ID);
        }

        private void OnAttackCityCompleted(AttackCityCompletedEvent e)
        {
            if (e?.Attacker == null || e.City == null)
                return;

            RefreshUnitHealth(e.Attacker.ID);
            if (e.Attacker.IsDead)
                RemoveUnitHealthBar(e.Attacker.ID);

            // 易主时血条颜色/血量都要跟着变
            RefreshCityHealthBar(e.City.ID);

            if (e.CityIsCapture && e.DefeatedUnits != null)
            {
                foreach (var defeatedUnit in e.DefeatedUnits)
                    RemoveUnitHealthBar(defeatedUnit.ID);
            }
        }

        //================ 每帧跟随 =================
        private void UpdateUnitBars()
        {
            foreach (var pair in unitView.UnitObjs)
            {
                if (pair.Value == null)
                    continue;

                Unit unit = state.TryGetUnit(pair.Key);
                if (unit == null)
                    continue;

                UpdateBarPosition(GetOrCreateUnitBar(unit.ID), pair.Value.transform.position + Vector3.up * 1.2f);
            }
        }

        private void UpdateCityBars()
        {
            foreach (var pair in cityView.CityObjs)
            {
                if (pair.Value == null)
                    continue;

                City city = state.TryGetCity(pair.Key);
                if (city == null)
                    continue;

                UpdateBarPosition(GetOrCreateCityBar(city.ID), pair.Value.transform.position + Vector3.up * 1.7f);
            }
        }

        private void UpdateBarPosition(HealthBarView bar, Vector3 worldPosition)
        {
            if (bar == null || worldCamera == null)
                return;

            Vector3 screenPoint = worldCamera.WorldToScreenPoint(worldPosition);
            if (screenPoint.z <= 0)
            {
                bar.SetVisible(false);
                return;
            }

            bar.SetVisible(true);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screenPoint, null, out Vector2 localPoint);
            bar.Rect.anchoredPosition = localPoint;
        }

        //================ 创建 / 刷新 =================
        private HealthBarView GetOrCreateUnitBar(int unitId)
        {
            if (unitBars.TryGetValue(unitId, out HealthBarView bar))
                return bar;

            Unit unit = state.TryGetUnit(unitId);
            if (unit == null)
                return null;

            bar = Instantiate(healthBarPrefab, root);
            bar.Rect.sizeDelta = new Vector2(60, 14);
            bar.SetValue(unit.Hp, unit.MaxHp);
            bar.SetColor(PlayerColors.GetPlayerColor(unit.Owner));

            unitBars[unitId] = bar;
            return bar;
        }

        private HealthBarView GetOrCreateCityBar(int cityId)
        {
            if (cityBars.TryGetValue(cityId, out HealthBarView bar))
                return bar;

            City city = state.TryGetCity(cityId);
            if (city == null)
                return null;

            bar = Instantiate(healthBarPrefab, root);
            bar.Rect.sizeDelta = new Vector2(100, 18);
            bar.SetValue(city.Hp, city.MaxHp);
            bar.SetColor(PlayerColors.GetPlayerColor(city.Owner));

            cityBars[city.ID] = bar;
            return bar;
        }

        private void RefreshUnitHealth(int unitId)
        {
            if (!unitBars.TryGetValue(unitId, out HealthBarView bar))
                return;

            Unit unit = state.TryGetUnit(unitId);
            if (unit == null)
            {
                RemoveUnitHealthBar(unitId);
                return;
            }

            bar.SetValue(unit.Hp, unit.MaxHp);
            bar.SetColor(PlayerColors.GetPlayerColor(unit.Owner));
        }

        private void RefreshCityHealthBar(int cityId)
        {
            if (!cityBars.TryGetValue(cityId, out HealthBarView bar))
                return;

            City city = state.TryGetCity(cityId);
            if (city == null)
            {
                RemoveCityHealthBar(cityId);
                return;
            }

            bar.SetValue(city.Hp, city.MaxHp);
            bar.SetColor(PlayerColors.GetPlayerColor(city.Owner));
        }

        public void RemoveUnitHealthBar(int unitId)
        {
            if (!unitBars.TryGetValue(unitId, out HealthBarView bar))
                return;

            unitBars.Remove(unitId);
            if (bar != null)
                Destroy(bar.gameObject);
        }

        public void RemoveCityHealthBar(int cityId)
        {
            if (!cityBars.TryGetValue(cityId, out HealthBarView bar))
                return;

            cityBars.Remove(cityId);
            if (bar != null)
                Destroy(bar.gameObject);
        }

        public void RemoveAllHealthBar()
        {
            foreach (var bar in unitBars)
                if (bar.Value != null)
                    Destroy(bar.Value.gameObject);
            foreach (var bar in cityBars)
                if (bar.Value != null)
                    Destroy(bar.Value.gameObject);

            unitBars.Clear();
            cityBars.Clear();
        }
    }
}
