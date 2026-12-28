using LanternDepths.Core.Session;
using LanternDepths.Core.Simulation;
using Xunit.Abstractions;

namespace LanternDepths.Tests;

/// <summary>
/// Plays whole runs with the bot. The limits are wide on purpose: they catch crashes, endless loops and
/// balance changes that make the game trivial or hopeless, not small variations.
/// </summary>
public class SimulationTests(ITestOutputHelper output)
{
    [Fact]
    public void Bot_finishes_many_runs_and_the_difficulty_is_sane()
    {
        List<RunResult> runs = Simulator.PlayMany(300);
        output.WriteLine(Simulator.Summarize(runs));

        Assert.All(runs, r => Assert.True(r.Finished, $"seed {r.Seed} never ended (floor {r.Floor}, turn {r.Turns})"));

        double winRate = runs.Count(r => r.Status == GameStatus.Won) / (double)runs.Count;
        double pastFirstFloor = runs.Count(r => r.Floor > 1) / (double)runs.Count;
        Assert.InRange(winRate, 0.05, 0.60);
        Assert.InRange(pastFirstFloor, 0.90, 1.00);
    }
}
