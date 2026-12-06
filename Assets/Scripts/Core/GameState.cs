using SparkAge.Core.Cities;
using SparkAge.Core.Hex;
using SparkAge.Core.Map;
using SparkAge.Core.Players;
using SparkAge.Core.StaticInfos;
using SparkAge.Core.Units;
using System;
using System.Collections.Generic;
using System.Linq;

namespace SparkAge.Core
{
    /// <summary>
    /// 游戏世界状态
    /// </summary>
    public partial class GameState
    {
        StaticInfo staticInfo;
        UnitInfo GetUnitInfo(UnitType type) => staticInfo.UnitInfos.TryGetValue(type, out UnitInfo info) ? info : null;//单位配置访问器
        CityInfo GetCityInfo(int i) => staticInfo.CityInfos[i];//城市配置访问器

        /// <summary>该单位类型是否有配置（网络数据进来先校验，避免脏数据抛异常）</summary>
        public bool HasUnitInfo(UnitType type) => staticInfo != null && staticInfo.UnitInfos.ContainsKey(type);

        GameInfo gameInfo;//本局设置
        MapData map;//地图数据
        public MapData Map => map;
        List<PlayerState> Players;//所有玩家数据
        public List<PlayerState> AllPlayers => Players;
        List<Unit> units;//所有单位数据
        public List<Unit> AllUnits => units;
        List<City> cities;//所有城市数据
        public List<City> AllCities => cities;

        // 按 id 的索引：查询是热路径（血条每帧要查），不能再线性扫 List
        readonly Dictionary<int, PlayerState> playerById = new Dictionary<int, PlayerState>();
        readonly Dictionary<int, Unit> unitById = new Dictionary<int, Unit>();
        readonly Dictionary<int, City> cityById = new Dictionary<int, City>();

        int nxtUnitID = 0;//维护单位ID分配
        int nxtCityID = 0;//维护城市ID分配
        int turnNumber;//当前回合数
        public int TurnNumber => turnNumber;
        /// <summary>本局地图种子（生成地图用，存档要记）</summary>
        public int MapSeed { get; private set; }
        int currentPlayer;//当前可操作的玩家
        public int CurrentPlayer => currentPlayer;

        public bool IsGameOver { get; private set; }
        public int WinnerId { get; private set; }

        public GameState(GameInfo gameInfo, StaticInfo staticInfo)
        {
            //全局配置
            this.staticInfo = staticInfo;
            //本局配置数据
            this.gameInfo = gameInfo;
        }

        /// <summary>
        /// 载入一张已有地图（读档、测试用）。
        /// 只负责设置地图并初始化实体表，不生成地形。
        /// </summary>
        public void LoadMap(MapData map)
        {
            this.map = map;
            Players ??= new List<PlayerState>();
            units ??= new List<Unit>(200);
            cities ??= new List<City>(100);

            RebuildIndex();
        }

        /// <summary>重建 id 索引（读档 / 外部直接改过列表后调用）</summary>
        public void RebuildIndex()
        {
            playerById.Clear();
            unitById.Clear();
            cityById.Clear();

            foreach (var p in Players) playerById[p.ID] = p;
            foreach (var u in units) unitById[u.ID] = u;
            foreach (var c in cities) cityById[c.ID] = c;
        }

        public void Init(int seed)
        {
            //地图、玩家数据、单位数据、城市数据
            map = MapGenerator.Generate(gameInfo.MapInfo.MapWidth, gameInfo.MapInfo.MapHeight, seed);
            Players = new List<PlayerState>();
            units = new List<Unit>(200);
            cities = new List<City>(100);
            playerById.Clear();
            unitById.Clear();
            cityById.Clear();
            //当前回合数、当前玩家、当前单位分配ID、当前城市分配ID
            turnNumber = 1;
            currentPlayer = 1;
            nxtUnitID = 0;
            nxtCityID = 0;
            MapSeed = seed;
            IsGameOver = false;
            WinnerId = 0;
            //初始化玩家信息
            for (int i = 0; i < gameInfo.PlayerInfos.Count; i++)
            {
                var playerInfo = gameInfo.PlayerInfos[i];
                AddPlayer(new PlayerState(playerInfo.Id, playerInfo.Name, playerInfo.CharacterInfo, playerInfo.IsAi));
            }
        }
        public void CreateInitialUnits()
        {
            List<HexCoord> points = Map.FindSpawnPointsFirst();

            // 出生点表固定 4 个，玩家数超过时不再分配（槽位上限也是 4）
            int playerCount = Math.Min(gameInfo.PlayerInfos.Count, points.Count);

            for (int i = 0; i < playerCount; i++)
            {
                HexCoord? spawnPoint = FindSpawnPoint(points[i]);
                if (spawnPoint == null)
                    continue;

                Unit newUnit = new Unit(nxtUnitID++, gameInfo.PlayerInfos[i].Id, spawnPoint.Value, GetUnitInfo(UnitType.Settler));
                ApplyUnitCharacterBonus(newUnit);
                AddUnit(newUnit);
            }
        }

        /// <summary>加入一个玩家并登记索引</summary>
        public void AddPlayer(PlayerState player)
        {
            Players.Add(player);
            playerById[player.ID] = player;
        }

        /// <summary>加入一个单位并登记索引</summary>
        public void AddUnit(Unit unit)
        {
            units.Add(unit);
            unitById[unit.ID] = unit;
        }

        /// <summary>加入一座城市并登记索引</summary>
        public void AddCity(City city)
        {
            cities.Add(city);
            cityById[city.ID] = city;
        }

        #region 一、查询类方法，随时可调用
        /// <summary>根据 id 取玩家</summary>
        public PlayerState TryGetPlayer(int id)
            => playerById.TryGetValue(id, out PlayerState player) ? player : null;

        /// <summary>根据 id 取单位</summary>
        public Unit TryGetUnit(int id)
            => unitById.TryGetValue(id, out Unit unit) ? unit : null;

        /// <summary>根据 id 取城市</summary>
        public City TryGetCity(int id)
            => cityById.TryGetValue(id, out City city) ? city : null;

        /// <summary>查询存活玩家数量</summary>
        public int AlivePlayerCount =>
            Players.Count(p => p.IsAlive);
        /// <summary>
        /// 查询某个玩家是否存活
        /// </summary>
        /// <param name="playerId"></param>
        /// <returns></returns>
        public bool IsPlayerAlive(int playerId)
        {
            PlayerState player = TryGetPlayer(playerId);
            return player != null && player.IsAlive;
        }

        /// <summary>
        /// 查询某个玩家的城市数量
        /// </summary>
        /// <param name="owner"></param>
        /// <returns></returns>
        public int CityCount(int owner)
            => cities.Count(c => c.Owner == owner);

        /// <summary>
        /// 查询某个格子有没有单位
        /// </summary>
        /// <param name="hexCoord"></param>
        /// <returns></returns>
        public Unit GetUnitAt(HexCoord hexCoord)
        {
            foreach (var unit in units)
            {
                if (unit.Position.Equals(hexCoord))
                    return unit;
            }
            return null;
        }
        /// <summary>
        /// 查询某个格子是否是城市
        /// </summary>
        /// <param name="hexCoord"></param>
        /// <returns></returns>
        public City GetCityAt(HexCoord hexCoord)
        {
            foreach (var city in cities)
            {
                if (city.Position.Equals(hexCoord))
                    return city;
            }
            return null;
        }
        /// <summary>
        /// 查询某个格子是否处于城市
        /// </summary>
        /// <param name="hexCoord"></param>
        /// <returns></returns>
        public City GetCityIn(HexCoord hexCoord)
        {
            foreach (var city in cities)
            {
                if (city.Position.DistanceTo(hexCoord) <= city.Radius)
                    return city;
            }
            return null;
        }

        /// <summary>判断某个格子是否能经过（实现在 BoardRules）</summary>
        public bool CanPass(HexCoord hex, Unit mover) => Rules.BoardRules.CanPass(this, hex, mover);

        /// <summary>判断某个格子是否能驻留（实现在 BoardRules）</summary>
        public bool CanStand(HexCoord hex, Unit mover) => Rules.BoardRules.CanStand(this, hex, mover);

        /// <summary>该格是否远离所有城市、可以建城（实现在 BoardRules）</summary>
        public bool CanFoundCity(HexCoord pos) => Rules.BoardRules.CanFoundCity(this, pos);

        /// <summary>
        /// 查询地图关键位置
        /// </summary>
        /// <returns></returns>
        public (HexCoord, HexCoord, HexCoord) GetMapKeyPos()
        {
            HexCoord center = new HexCoord(Map.Width / 2, Map.Height / 2);
            HexCoord bound1 = new HexCoord(Map.Width - 1, Map.Height - 1);
            HexCoord bound2 = new HexCoord(0, 0);
            return (center, bound1, bound2);
        }
        /// <summary>
        /// 根据id查询角色属性
        /// </summary>
        /// <param name="owner"></param>
        /// <returns></returns>
        private CharacterInfo GetCharacterInfo(int owner)
        {
            return gameInfo.GetPlayerInfo(owner).CharacterInfo;
        }

        /// <summary>
        /// 用于Ai寻找攻击目标
        /// </summary>
        /// <param name="attacker"></param>
        /// <returns></returns>
        public List<HexCoord> AiFindTarget(Unit attacker)
        {
            List<HexCoord> res = new List<HexCoord>();
            foreach (Unit unit in units)
            {
                if (unit.Position.DistanceTo(attacker.Position) < 4.0f  && unit.Owner != attacker.Owner)
                {
                    res.Add(unit.Position);
                }
            }
            foreach (City city in cities)
            {
                if (city.Position.DistanceTo(attacker.Position) < 4.0f && city.Owner != attacker.Owner)
                {
                    res.Add(city.Position);
                }
            }
            return res;
        }


        /// <summary>城市周围找一个可出生地块（实现在 BoardRules）</summary>
        public HexCoord? FindunitspawnNear(HexCoord center) => Rules.BoardRules.FindUnitSpawnNear(this, center);

        /// <summary>根据单位位置和移动力计算可达/可攻击格（实现在 BoardRules）</summary>
        public (HashSet<HexCoord>, HashSet<HexCoord>) GetReachableTiles(Unit unit)
            => Rules.BoardRules.GetReachableTiles(this, unit);

        /// <summary>从某点开始 BFS 找最近的可行走地块（实现在 BoardRules）</summary>
        public HexCoord? FindSpawnPoint(HexCoord center) => Rules.BoardRules.FindSpawnPoint(this, center);
        #endregion

        #region 二、同步侧状态写入 API（由 Protocol 层的 WorldSync 调用）
        // 本批增量中被移除的单位，供表现层做“死亡”演出查询
        List<Unit> deadUnits = new List<Unit>();
        public Unit TryGetDeadUnit(int id) => deadUnits.Find(u => u.ID == id);

        /// <summary>开始应用一批增量：清空上一批的死亡记录</summary>
        public void BeginDelta() => deadUnits.Clear();

        /// <summary>同步回合与当前玩家（只由服务端下发的增量调用）</summary>
        public void SetTurnState(int turn, int player)
        {
            turnNumber = turn;
            currentPlayer = player;
        }

        /// <summary>按服务端下发的数据重建一个单位（客户端副本）</summary>
        public Unit CreateUnit(int id, int owner, HexCoord position, UnitType type)
        {
            UnitInfo info = GetUnitInfo(type);

            // 网络来的类型可能不合法（两端协议不一致）：返回 null 交给调用方跳过并报告
            if (info == null)
                return null;

            Unit unit = new Unit(id, owner, position, info);
            ApplyUnitCharacterBonus(unit);
            AddUnit(unit);
            return unit;
        }

        /// <summary>按服务端下发的数据重建一座城市（客户端副本）</summary>
        public City CreateCity(int id, int owner, string name, HexCoord position)
        {
            City city = new City(id, owner, name, position, GetCityInfo(ConfigIds.DefaultCity));
            RefreshCityCharacterStats(city);
            AddCity(city);
            return city;
        }

        /// <summary>把一个单位标记为死亡并从单位表移除</summary>
        public void MarkDead(Unit unit)
        {
            unit.IsDead = true;
            deadUnits.Add(unit);
            unitById.Remove(unit.ID);
            units.Remove(unit);
        }
        #endregion

        #region 三、主机端执行方法，客户端不允许调用
        Random r = new Random();
        private void ApplyUnitCharacterBonus(Unit unit)
        {
            CharacterInfo c = GetCharacterInfo(unit.Owner);

            if (unit.Type == UnitType.Warrior)
            {
                unit.Atk += c.WarriorAtkBonus;
                unit.Def += c.WarriorDefBonus;
                unit.MaxHp += c.WarriorHpBonus;
                unit.Hp = unit.MaxHp;
            }
        }
        private void RefreshCityCharacterStats(City city)
        {
            CharacterInfo c = GetCharacterInfo(city.Owner);
            CityInfo baseInfo = GetCityInfo(ConfigIds.DefaultCity);

            city.Hp = city.MaxHp = baseInfo.Hp + c.CityHpBonus;
            city.Def = baseInfo.Def + c.CityDefBonus;
            city.ProductionPerTurn = GameRules.CityProductionPerTurn + c.CityProductionBonus;
        }

        /// <summary>
        /// 数据层：玩家结束回合
        /// </summary>
        public void EndPhase()
        {
            if (IsGameOver)
                return;

            int guard = 0;

            while (guard++ <= Players.Count * 2)
            {
                currentPlayer++;

                if (currentPlayer > Players.Count)
                {
                    EndTurn();

                    if (IsPlayerAlive(currentPlayer))
                        return;

                    continue;
                }

                if (IsPlayerAlive(currentPlayer))
                    return;
            }
        }
        /// <summary>
        /// 数据层：回合结束
        /// </summary>
        public void EndTurn()
        {
            //结算每个城市生产力变化
            foreach (var city in cities) 
                city.Production += city.ProductionPerTurn;
            //所有单位恢复移动力
            foreach (var unit in units)
                unit.MovementLeft = unit.MaxMovement;

            //结算回合数
            turnNumber++;
            //重置当前玩家
            currentPlayer = 1;
        }
        /// <summary>
        /// 更新游戏是否结束
        /// </summary>
        private void UpdateGameOverState()
        {
            int alivePlayerCount = 0;
            int aliveHumanCount = 0;            List<PlayerState> alivePlayers = new List<PlayerState>();

            foreach (PlayerState p in Players)
            {
                if (!p.IsAlive)
                    continue;

                alivePlayerCount++;
                alivePlayers.Add(p);

                if (!p.IsAi)
                    aliveHumanCount++;
            }

            IsGameOver = alivePlayerCount <= 1 || aliveHumanCount == 0;

            if (alivePlayerCount == 1)
                WinnerId = alivePlayers[0].ID;
            else
                WinnerId = 0;
        }

        /// <summary>重新计算胜负：存档恢复、调试指令等绕过普通战斗的批量改动后调用</summary>
        public void RefreshGameOverState() => UpdateGameOverState();

        /// <summary>把城市移交给另一个玩家，并按新主的角色特性重算上限/防御</summary>
        public void TransferCityTo(City city, int newOwner)
        {
            if (city == null || city.Owner == newOwner)
                return;

            city.Owner = newOwner;
            RefreshCityCharacterStats(city);
        }

        public enum BuildUnitFailReason { Success, NoAccess, NotEnoughProduction, NoUnitSpawnNear }
        public readonly struct BuildUnitResult
        {
            public readonly bool Success;
            public readonly BuildUnitFailReason Reason;
            public readonly Unit Unit;
            public BuildUnitResult(bool success, BuildUnitFailReason reason, Unit unit)
            {
                Success = success;
                Reason = reason;
                Unit = unit;
            }
        }
        /// <summary>
        /// 数据层：在某个城市造单位
        /// </summary>
        /// <param name="city"></param>
        /// <param name="type"></param>
        /// <returns></returns>
        public BuildUnitResult BuildUnit(City city, UnitType type)
        {
            if (city.Owner != currentPlayer)
                return new BuildUnitResult(false, BuildUnitFailReason.NoAccess, null);

            int production = (type == UnitType.Warrior) ? GetUnitInfo(UnitType.Warrior).Cost : GetUnitInfo(UnitType.Settler).Cost;
            if (city.Production < production)
                return new BuildUnitResult(false, BuildUnitFailReason.NotEnoughProduction, null);

            HexCoord? spawnHex = FindunitspawnNear(city.Position);
            if (spawnHex == null)
                return new BuildUnitResult(false, BuildUnitFailReason.NoUnitSpawnNear, null);

            Unit unit = new Unit(nxtUnitID++, city.Owner, (HexCoord)spawnHex, GetUnitInfo(type));
            ApplyUnitCharacterBonus(unit);
            AddUnit(unit);
            city.Production -= production;

            return new BuildUnitResult(true, BuildUnitFailReason.Success, unit);
        }

        public enum MoveFailReason { Success, NoAccess, InvaildPos, Unreachable, NoPath }
        public readonly struct MoveResult
        {
            public readonly bool Success;
            public readonly MoveFailReason Reason;
            public readonly List<HexCoord> Path;
            public MoveResult(bool success, MoveFailReason reason, List<HexCoord> path)
            {
                Success = success;
                Reason = reason;
                Path = path;
            }
        }
        /// <summary>
        /// 数据层：单位移动
        /// </summary>
        /// <param name="unit"></param>
        /// <param name="tarHex"></param>
        /// <returns></returns>
        public MoveResult MoveUnit(Unit unit, HexCoord tarHex)
        {
            if (unit.Owner != currentPlayer)
                return new MoveResult(false, MoveFailReason.NoAccess, null);
            if (!CanStand(tarHex, unit))
                return new MoveResult(false, MoveFailReason.InvaildPos, null);
            PathResult pathRes = Pathfinding.FindPath(unit.Position, tarHex,
                hex => CanPass(hex, unit) ? Map.Tiles[hex].MoveCost : -1);
            if (!pathRes.Found)
                return new MoveResult(false, MoveFailReason.NoPath, null);
            if (pathRes.Cost > unit.MovementLeft)
                return new MoveResult(false, MoveFailReason.Unreachable, null);

            unit.MovementLeft -= pathRes.Cost;
            unit.Position = tarHex;
            return new MoveResult(true, MoveFailReason.Success, pathRes.Path);
        }

        public enum FoundCityFailReason { Success, NoAccess, NotSettler, Unbuildable, OccupiedByUnit, OccupiedByCity}
        public readonly struct FoundCityResult
        {
            public readonly bool Success;
            public readonly FoundCityFailReason Reason;
            public readonly City City;
            public FoundCityResult(bool success, FoundCityFailReason reason, City city)
            {
                Success = success;
                Reason = reason;
                City = city;
            }
        }
        /// <summary>
        /// 数据层：移民建城
        /// </summary>
        /// <param name="settler"></param>
        /// <returns></returns>
        public FoundCityResult FoundCity(Unit settler)
        {
            if (settler.Owner != currentPlayer)
                return new FoundCityResult(false, FoundCityFailReason.NoAccess, null);

            if (settler.Type != UnitType.Settler)
                return new FoundCityResult(false, FoundCityFailReason.NotSettler, null);

            if (!Map.Tiles[settler.Position].Walkable)
                return new FoundCityResult(false, FoundCityFailReason.Unbuildable, null);

            foreach (var u in units)
                if (u != settler && u.Position.Equals(settler.Position))
                    return new FoundCityResult(false, FoundCityFailReason.OccupiedByUnit, null);

            if (!CanFoundCity(settler.Position))
                return new FoundCityResult(false, FoundCityFailReason.OccupiedByCity, null);

            //单位注销
            MarkDead(settler);

            //新建城市
            List<string> cityNames = gameInfo.GetPlayerInfo(settler.Owner).CharacterInfo.CityNames;
            string cityName = cityNames[r.Next(cityNames.Count)];
            City city = new City(nxtCityID++, settler.Owner, cityName, settler.Position, GetCityInfo(ConfigIds.DefaultCity));
            RefreshCityCharacterStats(city);
            AddCity(city);

            return new FoundCityResult(true, FoundCityFailReason.Success, city);
        }


        public enum AttackUnitFailReason { Success, NoAccess, IsSameOwner, IsSettler, Unreachable }
        public readonly struct AttackUnitResult
        {
            public readonly bool Success;
            public readonly AttackUnitFailReason Reason;
            public readonly bool CanEnter;
            public readonly List<HexCoord> Path;
            public AttackUnitResult(bool success, AttackUnitFailReason reason, bool canEnter, List<HexCoord> path)
            {
                Success = success;
                Reason = reason;
                CanEnter = canEnter;
                Path = path;
            }
        }
        /// <summary>
        /// 数据层：攻击单位
        /// </summary>
        /// <param name="attacker"></param>
        /// <param name="defender"></param>
        /// <returns></returns>
        public AttackUnitResult AttackUnit(Unit attacker, Unit defender)
        {
            HexCoord target = defender.Position;
            if (attacker.Owner != currentPlayer)
                return new AttackUnitResult(false, AttackUnitFailReason.NoAccess, false, null);

            if (defender.Owner == attacker.Owner)
                return new AttackUnitResult(false, AttackUnitFailReason.IsSameOwner, false, null);

            if (attacker.Type == UnitType.Settler)
                return new AttackUnitResult(false, AttackUnitFailReason.IsSettler, false, null);

            PathResult pathRes = Pathfinding.FindPath(attacker.Position, target,
                hex => ((hex.DistanceTo(target) > 1 && CanPass(hex, attacker)) ||
                        (hex.DistanceTo(target) == 1 && CanStand(hex, attacker)) ||
                        hex.Equals(target)) ? Map.Tiles[hex].MoveCost : -1);
            if (!pathRes.Found || pathRes.Cost > attacker.MovementLeft)
                return new AttackUnitResult(false, AttackUnitFailReason.Unreachable, false, null);

            defender.Hp -= Math.Max(1, attacker.Atk - defender.Def);
            if (defender.Type != UnitType.Settler)
                attacker.Hp -= defender.Def;
            bool attackerIsDead = attacker.Hp <= 0;
            bool defenderIsDead = defender.Hp <= 0;
            bool canEnter = false;
            if (defenderIsDead)
            {
                MarkDead(defender);
                if (GetCityAt(target) == null)
                {
                    attacker.Position = target;
                    canEnter = true;
                }
                else if (pathRes.Path.Count >= 2)
                {
                    attacker.Position = pathRes.Path[pathRes.Path.Count - 2];
                }
            }
            else if (pathRes.Path.Count >= 2)
            {
                attacker.Position = pathRes.Path[pathRes.Path.Count - 2];
            }
            if (attackerIsDead)
            {
                MarkDead(attacker);
            }
            attacker.MovementLeft = 0;

            return new AttackUnitResult(true, AttackUnitFailReason.Success, canEnter, pathRes.Path);
        }


        public enum AttackCityFailReason { Success, NoAccess, IsSameOwner, IsSettler, Unreachable }
        public readonly struct AttackCityResult
        {
            public readonly bool Success;
            public readonly AttackCityFailReason Reason;
            public readonly bool CityIsCaptured;
            public readonly List<HexCoord> Path;
            public readonly List<Unit> DefenderUnits;
            public readonly bool DefenderIsDead;
            public AttackCityResult(bool success, AttackCityFailReason reason, bool cityIsCaptured, List<HexCoord> path, bool defenderIsDead, List<Unit> defenderUnits)
            {
                Success = success;
                Reason = reason;
                CityIsCaptured = cityIsCaptured;
                Path = path;
                DefenderIsDead = defenderIsDead;
                DefenderUnits = defenderUnits;
            }
        }
        public AttackCityResult AttackCity(Unit attacker, City city)
        {
            if (attacker.Owner != currentPlayer)
                return new AttackCityResult(false, AttackCityFailReason.NoAccess, false, null, false, null);

            if (city.Owner == attacker.Owner)
                return new AttackCityResult(false, AttackCityFailReason.IsSameOwner, false, null, false, null);

            if (attacker.Type == UnitType.Settler)
                return new AttackCityResult(false, AttackCityFailReason.IsSettler, false, null, false, null);

            PathResult pathRes = Pathfinding.FindPath(attacker.Position, city.Position,
                hex => (hex.DistanceTo(city.Position) > 1 && CanPass(hex, attacker) ||
                        hex.DistanceTo(city.Position) == 1 && CanStand(hex, attacker) ||
                        hex.Equals(city.Position)) ? Map.Tiles[hex].MoveCost : -1);
            if (!pathRes.Found || pathRes.Cost > attacker.MovementLeft)
                return new AttackCityResult(false, AttackCityFailReason.Unreachable, false, null, false, null);

            List<Unit> defenderUnits = new List<Unit>();
            city.Hp -= Math.Max(1, attacker.Atk - city.Def);
            bool cityIsDead = city.Hp <= 0;
            bool defenderIsDead = false;
            if (cityIsDead)
            {
                int oldOwner = city.Owner;
                //更换城市所属：血量上限、防御、产能都要按新主的角色特性重算
                city.Owner = attacker.Owner;
                RefreshCityCharacterStats(city);
                //更新攻方单位位置
                attacker.Position = city.Position;
                //更新玩家状态
                PlayerState defender = TryGetPlayer(oldOwner);
                //判断守方玩家是否失败
                if (CityCount(defender.ID) <= 0)
                {
                    defenderIsDead = true;
                    defender.IsAlive = false;

                    // 先把要消灭的单位收集起来：MarkDead 会修改 units，不能在遍历中直接删
                    List<Unit> eliminated = new List<Unit>();
                    foreach (var unit in AllUnits)
                        if (unit.Owner == defender.ID)
                            eliminated.Add(unit);

                    foreach (var unit in eliminated)
                    {
                        MarkDead(unit);
                        defenderUnits.Add(unit);
                    }

                    UpdateGameOverState();
                }
            }
            else if (pathRes.Path.Count >= 2)
            {
                attacker.Position = pathRes.Path[pathRes.Path.Count - 2];
            }
            attacker.MovementLeft = 0;

            return new AttackCityResult(true, AttackCityFailReason.Success, cityIsDead, pathRes.Path, defenderIsDead, defenderUnits);
        }
        #endregion
    }
}
