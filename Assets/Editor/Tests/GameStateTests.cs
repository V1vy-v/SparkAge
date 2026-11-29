using NUnit.Framework;
using SparkAge.Core;
using SparkAge.Core.Hex;
using SparkAge.Core.Map;
using SparkAge.Core.StaticInfos;
using SparkAge.Core.Units;

public class GameStateTests
{
    static Unit UnitAt(HexCoord pos) 
        => new(0, 0, pos, new UnitInfo(UnitType.Warrior, "Warrior", 4, 1, 10, 2, 5));

    static GameState MakeMap(params (HexCoord c, TerrainType t)[] tiles)
    {
        var map = new MapData(5, 5);
        foreach (var (c, t) in tiles) map.Tiles[c].Type = t;

        var state = new GameState(new GameInfo(), new StaticInfo());
        state.LoadMap(map);
        return state;
    }

    [Test]
    public void Plains_Movement2_ReachesAllWithinDistance2()
    {
        var state = MakeMap();
        HexCoord start = new HexCoord(2, 2);
        var res = state.GetReachableTiles(UnitAt(start));
        Assert.AreEqual(18, res.Item1.Count);
    }

    [Test]
    public void Mountain_BlocksReach()
    {
        var state = MakeMap((new HexCoord(3, 2), TerrainType.Mountain));
        var res = state.GetReachableTiles(UnitAt(new HexCoord(2, 2)));
        Assert.IsFalse(res.Item1.Contains(new HexCoord(3, 2)));   // 山本身不可达
        Assert.IsFalse(res.Item1.Contains(new HexCoord(4, 2)));   // 山后面也不可达
    }

    [Test]
    public void SpawnNear_BlockedMapCorner_DoesNotThrow()
    {
        // 角落不可通行时，只应在地图内的邻居里找，不能越界访问 Tiles
        var state = MakeMap((new HexCoord(0, 0), TerrainType.Water));
        var res = state.FindunitspawnNear(new HexCoord(0, 0));
        Assert.IsNotNull(res);
    }
}