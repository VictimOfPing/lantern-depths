using LanternDepths.Core.Simulation;
using LanternDepths.Desktop;

LaunchOptions options;
try
{
    options = LaunchOptions.Parse(args);
}
catch (ArgumentException error)
{
    Console.Error.WriteLine(error.Message);
    Console.Error.WriteLine(LaunchOptions.Usage);
    return 1;
}

if (options.Simulate > 0)
{
    Console.WriteLine(Simulator.Summarize(Simulator.PlayMany(options.Simulate)));
    return 0;
}

using var game = new LanternGame(options);
game.Run();
return 0;
