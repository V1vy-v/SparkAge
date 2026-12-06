using NUnit.Framework;
using SparkAge.Core;
using SparkAge.Core.Cities;
using SparkAge.Core.Commands;
using SparkAge.Core.Hex;
using SparkAge.Core.Players;
using SparkAge.Core.StaticInfos;
using SparkAge.Core.Units;
using SparkAge.Server;
using System.Collections.Generic;

/// <summary>
/// 调试指令：一键让 AI 出局，用于验证结算。这里只测服务端裁决，不涉及 UI。
/// </summary>
public class DebugCommandTests
{
    private static GameState MakeGame()
    {
        var staticInfo = new StaticInfo();
        staticInfo.UnitInfos[UnitType.Settler] = new UnitInfo(UnitType.Settler, "Settler", 0, 0, 10, 2, 3);
        staticInfo.UnitInfos[UnitType.Warrior] = new UnitInfo(UnitType.Warrior, "Warrior", 4, 1, 10, 2, 5);
        staticInfo.CharacterInfos[1] = new CharacterInfo(1, "Test", "", new List<string> { "A" }, 0, 0, 0, 0, 0, 0);
        staticInfo.CityInfos[ConfigIds.DefaultCity] = new CityInfo(ConfigIds.DefaultCity, 100, 5, 2, 10);
        staticInfo.MapInfos[0] = new MapInfo(0, 12, 12);

        var info = new GameInfo { MapInfo = staticInfo.MapInfos[0] };
        info.PlayerInfos.Add(new PlayerInfo { Id = 1, Name = "Host", CharacterInfo = staticInfo.CharacterInfos[1], IsAi = false });
        info.PlayerInfos.Add(new PlayerInfo { Id = 2, Name = "AI", CharacterInfo = staticInfo.CharacterInfos[1], IsAi = true });
        info.RebuildIndex();

        var state = new GameState(info, staticInfo);
        state.Init(4321);

        state.AddPlayer(new PlayerState(1, "Host", staticInfo.CharacterInfos[1], isAi: false));
        state.AddPlayer(new PlayerState(2, "AI", staticInfo.CharacterInfos[1], isAi: true));

        state.AddCity(new City(1, 2, "AI City", new HexCoord(3, 3), staticInfo.CityInfos[ConfigIds.DefaultCity]));
        state.AddUnit(new Unit(1, 2, new HexCoord(4, 4), staticInfo.UnitInfos[UnitType.Warrior]));

        return state;
    }

    [Test]
    public void DebugEliminateAi_TransfersCityAndEndsGame()
    {
        GameState state = MakeGame();
        var executor = new CommandExecutor(state);

        var result = executor.Execute(new DebugEliminateAiCommand(1));

        Assert.AreEqual(GameState.ExecuteResultType.GameUpdate, result.Type, "应返回一次世界更新");

        Assert.IsFalse(state.IsPlayerAlive(2), "AI 应已出局");
        Assert.IsTrue(state.IsPlayerAlive(1), "主机应仍存活");

        foreach (var city in state.AllCities)
            Assert.AreEqual(1, city.Owner, "AI 的城市应移交给主机");

        Assert.IsTrue(state.IsGameOver, "只剩一名玩家时应判定游戏结束");
        Assert.AreEqual(1, state.WinnerId, "胜者应是主机");
    }

    [Test]
    public void DebugEliminateAi_WithoutAiPlayers_ReturnsFail()
    {
        GameState state = MakeGame();

        foreach (var player in state.AllPlayers)
        {
            if (player.IsAi)
                player.IsAlive = false;
        }

        var result = new CommandExecutor(state).Execute(new DebugEliminateAiCommand(1));

        Assert.AreEqual(GameState.ExecuteResultType.Tip, result.Type);
    }
}
