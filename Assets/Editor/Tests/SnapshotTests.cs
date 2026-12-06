using NUnit.Framework;
using SparkAge.Core;
using SparkAge.Core.Save;
using SparkAge.Core.StaticInfos;
using SparkAge.Core.Units;
using SparkAge.Server;
using System;
using System.Collections.Generic;
using System.IO;

/// <summary>
/// 存档快照的往返用例：Capture → Restore 必须还原出同一局，落盘再读也要一致。
/// </summary>
public class SnapshotTests
{
    private static (GameState state, GameInfo info) MakeGame()
    {
        var staticInfo = new StaticInfo();
        staticInfo.UnitInfos[UnitType.Settler] = new UnitInfo(UnitType.Settler, "Settler", 0, 0, 10, 2, 3);
        staticInfo.UnitInfos[UnitType.Warrior] = new UnitInfo(UnitType.Warrior, "Warrior", 4, 1, 10, 2, 5);
        staticInfo.CharacterInfos[1] = new CharacterInfo(1, "Test", "", new List<string> { "A" }, 0, 0, 0, 0, 0, 0);
        staticInfo.CityInfos[ConfigIds.DefaultCity] = new CityInfo(ConfigIds.DefaultCity, 100, 5, 2, 10);
        staticInfo.MapInfos[0] = new MapInfo(0, 12, 12);

        var info = new GameInfo { MapInfo = staticInfo.MapInfos[0] };
        info.PlayerInfos.Add(new PlayerInfo
        {
            Id = 1,
            Name = "P1",
            CharacterInfo = staticInfo.CharacterInfos[1],
            IsAi = false
        });
        info.RebuildIndex();

        var state = new GameState(info, staticInfo);
        state.Init(1234);
        state.CreateInitialUnits();

        return (state, info);
    }

    [Test]
    public void CaptureRestore_KeepsWorldConsistent()
    {
        var (state, _) = MakeGame();

        GameSnapshot snapshot = state.Capture();

        Assert.AreEqual(1, snapshot.Players.Count);
        Assert.AreEqual(1, snapshot.Units.Count);
        Assert.AreEqual(12, snapshot.MapWidth);
        Assert.AreEqual(12, snapshot.MapHeight);
        Assert.AreEqual(1234, snapshot.MapSeed);

        var restored = new GameState(new GameInfo { MapInfo = state.Map == null ? null : new MapInfo(0, 12, 12) },
                                     BuildStaticInfoForRestore());
        restored.LoadMap(state.Map);

        string error = restored.Restore(snapshot);
        Assert.IsNull(error, error);

        Assert.AreEqual(state.TurnNumber, restored.TurnNumber);
        Assert.AreEqual(state.CurrentPlayer, restored.CurrentPlayer);
        Assert.AreEqual(state.AllUnits.Count, restored.AllUnits.Count);
        Assert.AreEqual(state.AllPlayers.Count, restored.AllPlayers.Count);
        Assert.AreEqual(state.MapSeed, restored.MapSeed);

        var original = state.AllUnits[0];
        var copy = restored.AllUnits[0];
        Assert.AreEqual(original.ID, copy.ID);
        Assert.AreEqual(original.Position, copy.Position);
        Assert.AreEqual(original.Hp, copy.Hp);
        Assert.AreEqual(original.MaxHp, copy.MaxHp);
        Assert.AreEqual(original.Type, copy.Type);
    }

    [Test]
    public void Restore_LegacySnapshotWithoutMaxHp_FallsBackToConfig()
    {
        var (state, _) = MakeGame();

        GameSnapshot snapshot = state.Capture();

        // 模拟 v1 存档：没有 MaxHp 字段
        foreach (var unit in snapshot.Units)
            unit.MaxHp = 0;

        var restored = new GameState(new GameInfo { MapInfo = state.Map == null ? null : new MapInfo(0, 12, 12) },
                                     BuildStaticInfoForRestore());
        restored.LoadMap(state.Map);

        string error = restored.Restore(snapshot);
        Assert.IsNull(error, error);

        Unit restoredUnit = restored.AllUnits[0];
        Unit originalUnit = state.AllUnits[0];

        Assert.AreEqual(originalUnit.Hp, restoredUnit.Hp);
        Assert.AreEqual(originalUnit.MaxHp, restoredUnit.MaxHp, "缺 MaxHp 时应回退到配置里的上限");
    }

    [Test]
    public void SaveService_RoundTripsThroughDisk()
    {
        var (state, _) = MakeGame();

        string dir = Path.Combine(Path.GetTempPath(), "SparkAgeSaveTest_" + Guid.NewGuid().ToString("N"));
        var service = new SaveService(dir);

        GameSnapshot snapshot = state.Capture();
        snapshot.SavedAtUnix = 1700000000;
        snapshot.HostName = "Host";

        Assert.IsTrue(service.TrySave("slot1", snapshot, out string saveError), saveError);

        Assert.IsTrue(service.TryLoad("slot1", out GameSnapshot loaded, out string loadError), loadError);
        Assert.AreEqual(snapshot.TurnNumber, loaded.TurnNumber);
        Assert.AreEqual(snapshot.Units.Count, loaded.Units.Count);
        Assert.AreEqual("Host", loaded.HostName);

        var slots = service.List();
        Assert.AreEqual(1, slots.Count);
        Assert.AreEqual("slot1", slots[0].Slot);

        Assert.IsTrue(service.TryDelete("slot1", out string deleteError), deleteError);
        Assert.AreEqual(0, service.List().Count);

        Directory.Delete(dir, true);
    }

    [Test]
    public void SaveService_RejectsNewerSchema()
    {
        string dir = Path.Combine(Path.GetTempPath(), "SparkAgeSaveTest_" + Guid.NewGuid().ToString("N"));
        var service = new SaveService(dir);

        var snapshot = new GameSnapshot { SchemaVersion = GameSnapshot.CurrentSchemaVersion + 1 };

        Assert.IsTrue(service.TrySave("future", snapshot, out _));
        Assert.IsFalse(service.TryLoad("future", out _, out string error));
        StringAssert.Contains("版本", error);

        Directory.Delete(dir, true);
    }

    [Test]
    public void SaveService_ReportsMissingSlot()
    {
        string dir = Path.Combine(Path.GetTempPath(), "SparkAgeSaveTest_" + Guid.NewGuid().ToString("N"));
        var service = new SaveService(dir);

        Assert.IsFalse(service.TryLoad("nope", out _, out string error));
        StringAssert.Contains("不存在", error);
    }

    private static StaticInfo BuildStaticInfoForRestore()
    {
        var staticInfo = new StaticInfo();
        staticInfo.UnitInfos[UnitType.Settler] = new UnitInfo(UnitType.Settler, "Settler", 0, 0, 10, 2, 3);
        staticInfo.UnitInfos[UnitType.Warrior] = new UnitInfo(UnitType.Warrior, "Warrior", 4, 1, 10, 2, 5);
        staticInfo.CharacterInfos[1] = new CharacterInfo(1, "Test", "", new List<string> { "A" }, 0, 0, 0, 0, 0, 0);
        staticInfo.CityInfos[ConfigIds.DefaultCity] = new CityInfo(ConfigIds.DefaultCity, 100, 5, 2, 10);
        staticInfo.MapInfos[0] = new MapInfo(0, 12, 12);
        return staticInfo;
    }
}
