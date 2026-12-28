using LanternDepths.Core.Common;
using LanternDepths.Core.Pathfinding;
using LanternDepths.Core.World;

namespace LanternDepths.Tests;

public class PathfindingTests
{
    [Fact]
    public void A_star_goes_around_walls()
    {
        DungeonMap map = TestMaps.Parse(
            "#######",
            "#..#..#",
            "#..#..#",
            "#.....#",
            "#######");
        var start = new GridPos(1, 1);
        var goal = new GridPos(5, 1);
        List<GridPos>? path = AStar.FindPath(map, start, goal);
        Assert.NotNull(path);
        Assert.Equal(goal, path[^1]);
        GridPos previous = start;
        foreach (GridPos step in path)
        {
            Assert.True(map.CanStep(previous, step));
            previous = step;
        }
    }

    [Fact]
    public void A_star_returns_null_when_there_is_no_route()
    {
        DungeonMap map = TestMaps.Parse("#####", "#.#.#", "#####");
        Assert.Null(AStar.FindPath(map, new GridPos(1, 1), new GridPos(3, 1)));
    }

    [Fact]
    public void A_star_takes_as_many_turns_as_the_distance_map_says()
    {
        for (ulong seed = 0; seed < 40; seed++)
        {
            FloorLayout layout = DungeonGenerator.Generate(Rng.FromSeed(seed));
            DistanceMap distances = DistanceMap.FromGoal(layout.Map, layout.Start);
            List<GridPos>? path = AStar.FindPath(layout.Map, layout.Goal, layout.Start);
            Assert.NotNull(path);

            // A* slightly prefers straight steps, so it may be a little longer, never shorter.
            int optimal = distances[layout.Goal] / DistanceMap.StepCost;
            Assert.InRange(path.Count, optimal, optimal + optimal / 10 + 1);
        }
    }

    [Fact]
    public void Corners_cannot_be_cut_in_either_direction()
    {
        DungeonMap map = TestMaps.Parse("####", "#.##", "#..#", "####");
        var a = new GridPos(1, 1);
        var b = new GridPos(2, 2);
        Assert.False(map.CanStep(a, b));
        Assert.False(map.CanStep(b, a));
        Assert.Equal(2, AStar.FindPath(map, a, b)!.Count);
    }

    [Fact]
    public void Rolling_downhill_always_reaches_the_goal()
    {
        FloorLayout layout = DungeonGenerator.Generate(Rng.FromSeed(3));
        DistanceMap distances = DistanceMap.FromGoal(layout.Map, layout.Start);
        GridPos pos = layout.Goal;
        for (int steps = distances[pos] / DistanceMap.StepCost; steps > 0; steps--)
        {
            pos = distances.Downhill(pos, _ => false)!.Value;
        }

        Assert.Equal(layout.Start, pos);
    }

    [Fact]
    public void Flee_map_leads_away_and_avoids_the_dead_end()
    {
        // The threat stands in the middle: left is a short dead end, right is a long way out.
        DungeonMap map = TestMaps.Parse(
            "##################",
            "#................#",
            "##################");
        var threat = new GridPos(4, 1);
        DistanceMap flee = DistanceMap.FromGoal(map, threat).ToFleeMap();
        GridPos pos = new(6, 1);
        for (int i = 0; i < 20 && flee.Downhill(pos, p => p == threat) is GridPos next; i++) pos = next;
        Assert.Equal(new GridPos(16, 1), pos);
    }

    [Fact]
    public void Heap_returns_items_by_priority_then_insertion_order()
    {
        var heap = new MinHeap<string>();
        heap.Push(5, "c");
        heap.Push(1, "a");
        heap.Push(5, "d");
        heap.Push(1, "b");
        var order = new List<string>();
        while (heap.Count > 0) order.Add(heap.Pop(out _));
        Assert.Equal(["a", "b", "c", "d"], order);
    }
}
