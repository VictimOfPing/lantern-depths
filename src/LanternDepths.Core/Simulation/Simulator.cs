using System.Collections.Generic;
using System.Linq;
using System.Text;
using LanternDepths.Core.Session;

namespace LanternDepths.Core.Simulation
{
    /// <summary>Outcome of one automated run.</summary>
    public sealed class RunResult
    {
        public RunResult(GameSession session, int steps)
        {
            Seed = session.SeedText;
            Status = session.Status;
            Floor = session.FloorNumber;
            Level = session.Player.Level;
            Turns = session.Turn;
            Steps = steps;
            KilledBy = session.KilledBy;
        }

        public string Seed { get; }
        public GameStatus Status { get; }
        public int Floor { get; }
        public int Level { get; }
        public int Turns { get; }
        public int Steps { get; }
        public string? KilledBy { get; }
        public bool Finished => Status == GameStatus.Dead || Status == GameStatus.Won;
    }

    /// <summary>Plays whole runs without a window and summarises them, to tune the difficulty.</summary>
    public static class Simulator
    {
        /// <summary>Far above any real run; hitting it means the bot or the game is stuck.</summary>
        public const int StepLimit = 20000;

        public static RunResult Play(string seed)
        {
            GameSession session = GameSession.NewGame(seed);
            var bot = new AutoPlayer(session);
            int steps = 0;
            while ((session.Status == GameStatus.Playing || session.Status == GameStatus.ChoosingPerk)
                && steps < StepLimit)
            {
                bot.Step();
                session.TakeEvents();
                steps++;
            }

            return new RunResult(session, steps);
        }

        /// <summary>Sessions share no mutable state, so runs can be played in parallel.</summary>
        public static List<RunResult> PlayMany(int count) =>
            ParallelEnumerable.Range(1, count).AsOrdered().Select(i => Play("SIM" + i)).ToList();

        public static string Summarize(IReadOnlyList<RunResult> runs)
        {
            var text = new StringBuilder();
            int wins = runs.Count(r => r.Status == GameStatus.Won);
            text.AppendLine($"runs {runs.Count}, wins {wins} ({100.0 * wins / runs.Count:0.0}%), "
                + $"unfinished {runs.Count(r => !r.Finished)}");
            text.AppendLine($"average turns {runs.Average(r => r.Turns):0}, average level {runs.Average(r => r.Level):0.0}");
            for (int floor = 1; floor <= GameSession.FinalFloor; floor++)
            {
                int reached = runs.Count(r => r.Floor >= floor);
                int died = runs.Count(r => r.Floor == floor && r.Status == GameStatus.Dead);
                text.AppendLine($"floor {floor}: reached {reached}, died {died}");
            }

            foreach (IGrouping<string?, RunResult> killer in runs
                .Where(r => r.KilledBy != null).GroupBy(r => r.KilledBy).OrderByDescending(g => g.Count()))
            {
                text.AppendLine($"killed by {killer.Key}: {killer.Count()}");
            }

            return text.ToString();
        }
    }
}
