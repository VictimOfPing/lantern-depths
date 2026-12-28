using LanternDepths.Core.Common;
using LanternDepths.Core.Saving;
using LanternDepths.Core.Session;
using LanternDepths.Core.Simulation;

namespace LanternDepths.Tests;

public class SaveAndDeterminismTests
{
    private static GameSession PlayedFor(string seed, int steps)
    {
        GameSession session = GameSession.NewGame(seed);
        Continue(session, steps);
        return session;
    }

    private static void Continue(GameSession session, int steps)
    {
        var bot = new AutoPlayer(session);
        for (int i = 0; i < steps; i++) bot.Step();
    }

    [Theory]
    [InlineData("EMBER", 0)]
    [InlineData("EMBER", 150)]
    [InlineData("WICK", 600)]
    [InlineData("SOOT", 1500)]
    public void A_restored_run_continues_exactly_like_the_original(string seed, int steps)
    {
        GameSession original = PlayedFor(seed, steps);
        string json = SaveCodec.Serialize(original);
        GameSession restored = SaveCodec.Deserialize(json);
        Assert.Equal(json, SaveCodec.Serialize(restored));

        Continue(original, 300);
        Continue(restored, 300);
        Assert.Equal(SaveCodec.Serialize(original), SaveCodec.Serialize(restored));
    }

    [Fact]
    public void Perk_choice_survives_a_save()
    {
        GameSession session = GameSession.NewGame("PERK");
        session.Player.PendingPerks = 1;
        session.Perform(PlayerAction.Wait());
        Assert.Equal(GameStatus.ChoosingPerk, session.Status);
        GameSession restored = SaveCodec.Deserialize(SaveCodec.Serialize(session));
        Assert.Equal(GameStatus.ChoosingPerk, restored.Status);
        Assert.Equal(session.PerkOffer, restored.PerkOffer);
    }

    [Fact]
    public void Same_seed_and_same_actions_give_the_same_run()
    {
        Assert.Equal(SaveCodec.Serialize(PlayedFor("TWIN", 800)), SaveCodec.Serialize(PlayedFor("twin", 800)));
        Assert.NotEqual(SaveCodec.Serialize(PlayedFor("TWIN", 50)), SaveCodec.Serialize(PlayedFor("OTHER", 50)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("{\"Version\":99}")]
    [InlineData("{\"Version\":1,\"Map\":{\"Width\":5,\"Height\":5,\"Tiles\":\"##\"}}")]
    public void Damaged_saves_are_reported_with_one_exception_type(string text)
    {
        Assert.Throws<SaveFormatException>(() => SaveCodec.Deserialize(text));
    }

    [Fact]
    public void Truncated_save_is_rejected()
    {
        string json = SaveCodec.Serialize(GameSession.NewGame("CUT"));
        Assert.Throws<SaveFormatException>(() => SaveCodec.Deserialize(json[..(json.Length / 2)]));
    }

    /// <summary>If the hash changes, every seed players have shared changes with it.</summary>
    [Fact]
    public void Seed_hash_is_standard_and_generator_resumes_from_its_state()
    {
        Assert.Equal(0xAF63DC4C8601EC8CUL, RunSeed.ToNumber("a")); // published FNV-1a test vector
        Rng a = Rng.FromSeed(42);
        Rng b = Rng.FromState(a.State);
        for (int i = 0; i < 100; i++) Assert.Equal(a.NextUInt(), b.NextUInt());
    }

    [Theory]
    [InlineData("ember 42", "EMBER42")]
    [InlineData("  a-b_c!", "ABC")]
    [InlineData("averyveryverylongseed", "AVERYVERYV")]
    public void Seeds_are_normalized(string typed, string expected) =>
        Assert.Equal(expected, RunSeed.Normalize(typed));
}
