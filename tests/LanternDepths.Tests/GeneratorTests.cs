using LanternDepths.Core.Actors;
using LanternDepths.Core.Common;
using LanternDepths.Core.Items;
using LanternDepths.Core.Pathfinding;
using LanternDepths.Core.Session;
using LanternDepths.Core.World;

namespace LanternDepths.Tests;

public class GeneratorTests
{
    private static string Dump(DungeonMap map) =>
        string.Concat(Enumerable.Range(0, map.CellCount).Select(i => (int)map[map.PositionOf(i)]));

    [Fact]
    public void Every_walkable_cell_is_reachable_on_many_seeds()
    {
        for (ulong seed = 0; seed < 1000; seed++)
        {
            FloorLayout layout = DungeonGenerator.Generate(Rng.FromSeed(seed));
            DistanceMap distances = DistanceMap.FromGoal(layout.Map, layout.Start);
            for (int i = 0; i < layout.Map.CellCount; i++)
            {
                GridPos pos = layout.Map.PositionOf(i);
                if (layout.Map.IsWalkable(pos))
                {
                    Assert.True(distances[pos] < DistanceMap.Unreachable, $"seed {seed}: {pos} is cut off");
                }
            }

            Assert.Equal(Tile.StairsDown, layout.Map[layout.Goal]);
            Assert.NotEqual(layout.Start, layout.Goal);
        }
    }

    [Fact]
    public void Map_border_is_always_solid()
    {
        for (ulong seed = 0; seed < 200; seed++)
        {
            DungeonMap map = DungeonGenerator.Generate(Rng.FromSeed(seed)).Map;
            for (int x = 0; x < map.Width; x++)
            {
                Assert.Equal(Tile.Wall, map[new GridPos(x, 0)]);
                Assert.Equal(Tile.Wall, map[new GridPos(x, map.Height - 1)]);
            }

            for (int y = 0; y < map.Height; y++)
            {
                Assert.Equal(Tile.Wall, map[new GridPos(0, y)]);
                Assert.Equal(Tile.Wall, map[new GridPos(map.Width - 1, y)]);
            }
        }
    }

    [Fact]
    public void Boss_floor_connects_the_player_to_the_boss_and_has_four_braziers()
    {
        for (ulong seed = 0; seed < 100; seed++)
        {
            FloorLayout layout = DungeonGenerator.GenerateBossFloor(Rng.FromSeed(seed));
            Assert.NotNull(AStar.FindPath(layout.Map, layout.Start, layout.Goal));
            Assert.Equal(4, new FloorState(layout.Map, layout.Rooms).CountTiles(Tile.BrazierUnlit));
        }
    }

    [Fact]
    public void Same_seed_gives_the_same_map_and_different_seeds_do_not()
    {
        string first = Dump(DungeonGenerator.Generate(Rng.FromSeed(7)).Map);
        Assert.Equal(first, Dump(DungeonGenerator.Generate(Rng.FromSeed(7)).Map));
        Assert.NotEqual(first, Dump(DungeonGenerator.Generate(Rng.FromSeed(8)).Map));
    }

    [Fact]
    public void Floor_layout_does_not_depend_on_how_earlier_floors_were_played()
    {
        GameSession careful = GameSession.NewGame("LAYOUT");
        GameSession hasty = GameSession.NewGame("LAYOUT");
        for (int i = 0; i < 40; i++) careful.Perform(PlayerAction.Wait());
        careful.EnterFloor(2);
        hasty.EnterFloor(2);
        Assert.Equal(Dump(hasty.Floor.Map), Dump(careful.Floor.Map));
    }

    [Fact]
    public void Floors_hold_supplies_and_monsters_on_free_cells()
    {
        for (int i = 0; i < 60; i++)
        {
            GameSession session = GameSession.NewGame("POP" + i);
            for (int floor = 1; floor < GameSession.FinalFloor; floor++)
            {
                session.EnterFloor(floor);
                Assert.Contains(session.Floor.Items, item => item.Id == ItemId.OilFlask);
                Assert.InRange(session.Floor.Monsters.Count, 4, 36);

                var occupied = session.Floor.Monsters.Select(m => m.Position).ToList();
                Assert.Equal(occupied.Count, occupied.Distinct().Count());
                Assert.All(occupied, p => Assert.True(session.Floor.Map.IsWalkable(p)));
                Assert.DoesNotContain(session.Floor.Monsters, m => m.Def.MinFloor > floor);
                Assert.DoesNotContain(session.Player.Position, occupied);
            }

            session.EnterFloor(GameSession.FinalFloor);
            Assert.Equal(MonsterKind.Boss, Assert.Single(session.Floor.Monsters).Kind);
        }
    }
}
