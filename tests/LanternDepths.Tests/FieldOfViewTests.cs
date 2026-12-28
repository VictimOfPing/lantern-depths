using LanternDepths.Core.Common;
using LanternDepths.Core.Vision;
using LanternDepths.Core.World;

namespace LanternDepths.Tests;

public class FieldOfViewTests
{
    private static HashSet<GridPos> See(DungeonMap map, GridPos from, int radius)
    {
        var seen = new HashSet<GridPos>();
        FieldOfView.Compute(from, radius, map.BlocksSight, p => seen.Add(p));
        return seen;
    }

    [Fact]
    public void Vision_between_open_cells_is_symmetric()
    {
        for (ulong seed = 0; seed < 12; seed++)
        {
            DungeonMap map = DungeonGenerator.Generate(Rng.FromSeed(seed)).Map;
            List<GridPos> open = Enumerable.Range(0, map.CellCount).Select(map.PositionOf)
                .Where(p => !map.BlocksSight(p)).ToList();
            Dictionary<GridPos, HashSet<GridPos>> views = open.ToDictionary(p => p, p => See(map, p, 9));
            foreach (GridPos a in open)
            {
                foreach (GridPos b in views[a].Where(p => !map.BlocksSight(p)))
                {
                    Assert.True(views[b].Contains(a), $"seed {seed}: {a} sees {b} but not the reverse");
                }
            }
        }
    }

    [Fact]
    public void Walls_hide_what_is_behind_them()
    {
        string[] rows =
        [
            "#########",
            "#...#...#",
            "#.@.#...#",
            "#...#...#",
            "#########",
        ];
        HashSet<GridPos> seen = See(TestMaps.Parse(rows), TestMaps.Find(rows, '@'), 12);
        Assert.Contains(new GridPos(4, 2), seen); // the wall itself is visible
        Assert.DoesNotContain(new GridPos(5, 2), seen);
        Assert.DoesNotContain(new GridPos(6, 1), seen);
    }

    [Fact]
    public void Closed_doors_block_sight_and_open_doors_do_not()
    {
        DungeonMap map = TestMaps.Parse("#######", "#..+..#", "#######");
        Assert.DoesNotContain(new GridPos(4, 1), See(map, new GridPos(1, 1), 8));
        map[new GridPos(3, 1)] = Tile.DoorOpen;
        Assert.Contains(new GridPos(4, 1), See(map, new GridPos(1, 1), 8));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(8)]
    public void An_empty_room_is_seen_exactly_up_to_the_radius(int radius)
    {
        DungeonMap map = TestMaps.Parse(TestMaps.OpenRoom(25, 25, 12, 12));
        var eye = new GridPos(12, 12);
        HashSet<GridPos> seen = See(map, eye, radius);
        for (int i = 0; i < map.CellCount; i++)
        {
            GridPos pos = map.PositionOf(i);
            Assert.Equal(eye.IsWithinRadius(pos, radius), seen.Contains(pos));
        }
    }

    [Fact]
    public void A_lit_brazier_shows_distant_cells_that_the_lantern_does_not_reach()
    {
        DungeonMap map = TestMaps.Parse(
            "################",
            "#.@.........O..#",
            "#..............#",
            "################");
        var floor = new FloorState(map, []);
        floor.UpdateVision(new GridPos(2, 1), lanternRadius: 2);
        Assert.True(floor.IsVisible(new GridPos(4, 1)));
        Assert.False(floor.IsVisible(new GridPos(6, 1)));
        Assert.True(floor.HasLineOfSight(new GridPos(6, 1)));
        Assert.True(floor.IsVisible(new GridPos(11, 1)));
    }
}
