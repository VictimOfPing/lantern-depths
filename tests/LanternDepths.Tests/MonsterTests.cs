using LanternDepths.Core.Actors;
using LanternDepths.Core.Ai;
using LanternDepths.Core.Common;
using LanternDepths.Core.Session;

namespace LanternDepths.Tests;

public class MonsterTests
{
    private static GameSession Hall() => TestMaps.Session(TestMaps.OpenRoom(21, 9, 10, 4));

    [Fact]
    public void Hunting_monster_loses_the_trail_then_gives_up()
    {
        GameSession session = TestMaps.Session(
            "###########",
            "#@..#.....#",
            "#...+.....#",
            "###########");
        Monster rat = TestMaps.AddMonster(session, MonsterKind.Rat, 9, 1);
        rat.Target = new GridPos(8, 1); // remembers a place on its own side of the door
        session.Perform(PlayerAction.Wait());
        Assert.Equal(MonsterState.Searching, rat.State);
        for (int i = 0; i < 15 && rat.State == MonsterState.Searching; i++) session.Perform(PlayerAction.Wait());
        Assert.Equal(MonsterState.Wandering, rat.State);
    }

    [Fact]
    public void Closing_the_shutter_hides_the_player_from_distant_monsters()
    {
        GameSession session = Hall();
        Monster archer = TestMaps.AddMonster(session, MonsterKind.Archer, 18, 4, MonsterState.Wandering);
        Assert.True(MonsterBrain.CanNotice(archer, session));
        session.Perform(PlayerAction.ToggleShutter());
        Assert.False(MonsterBrain.CanNotice(archer, session));
    }

    [Fact]
    public void Wounded_lone_rat_runs_away()
    {
        GameSession session = Hall();
        Monster rat = TestMaps.AddMonster(session, MonsterKind.Rat, 12, 4);
        rat.Hp = 1;
        for (int i = 0; i < 20 && rat.State != MonsterState.Fleeing; i++) session.Perform(PlayerAction.Wait());
        Assert.Equal(MonsterState.Fleeing, rat.State);
        int before = rat.Position.DistanceTo(session.Player.Position);
        for (int i = 0; i < 3; i++) session.Perform(PlayerAction.Wait());
        Assert.True(rat.Position.DistanceTo(session.Player.Position) > before);
    }

    [Fact]
    public void Moth_bites_drink_oil()
    {
        GameSession session = Hall();
        TestMaps.AddMonster(session, MonsterKind.Moth, 11, 4);
        do
        {
            session.Perform(PlayerAction.Wait());
        }
        while (session.Turn < 30 && session.TakeEvents().All(e => e.Type != GameEventType.OilDrained));

        // The bite costs ten turns of oil on top of the normal burning.
        Assert.Equal(Lantern.MaxOil - (session.Turn + 10) * Lantern.UnitsPerTurn, session.Player.Lantern.Oil);
    }

    [Fact]
    public void Archer_shoots_from_afar_and_backs_off_up_close()
    {
        GameSession session = Hall();
        session.Player.Hp = 30;
        Monster archer = TestMaps.AddMonster(session, MonsterKind.Archer, 14, 4);
        session.Perform(PlayerAction.Wait());
        Assert.Contains(session.TakeEvents(), e => e.Type == GameEventType.Shot && e.ActorId == archer.Id);

        archer.Position = new GridPos(12, 4);
        archer.Cooldown = 2;
        session.Perform(PlayerAction.Wait());
        Assert.True(archer.Position.DistanceTo(session.Player.Position) > 2);
    }

    [Fact]
    public void Shade_keeps_out_of_bright_light_but_attacks_in_the_dark()
    {
        GameSession session = Hall();
        Monster shade = TestMaps.AddMonster(session, MonsterKind.Shade, 12, 4);
        shade.Cooldown = 5;
        session.Perform(PlayerAction.Wait());
        Assert.True(shade.Position.DistanceTo(session.Player.Position) > 2);

        session.Player.Lantern.Oil = 0;
        shade.Cooldown = 5;
        shade.Position = new GridPos(13, 4);
        session.RefreshVision();
        session.Perform(PlayerAction.Wait());
        Assert.Equal(2, shade.Position.DistanceTo(session.Player.Position));
    }

    [Fact]
    public void Brute_slam_can_be_avoided_by_stepping_away()
    {
        GameSession session = Hall();
        Monster brute = TestMaps.AddMonster(session, MonsterKind.Brute, 11, 4);
        session.Perform(PlayerAction.Wait());
        Assert.Equal(session.Player.Position, brute.WindUp);
        Assert.Contains(session.Player.Position, session.ThreatenedCells());

        int hp = session.Player.Hp;
        session.Perform(PlayerAction.Move(new GridPos(-1, 0)));
        Assert.Null(brute.WindUp);
        Assert.Equal(hp, session.Player.Hp);
    }

    [Fact]
    public void Brute_slam_hurts_a_player_who_stays()
    {
        GameSession session = Hall();
        TestMaps.AddMonster(session, MonsterKind.Brute, 11, 4);
        session.Perform(PlayerAction.Wait());
        int hp = session.Player.Hp;
        session.Perform(PlayerAction.Wait());
        Assert.True(session.Player.Hp <= hp - 15);
    }

    [Fact]
    public void Acolyte_heals_wounded_allies_and_otherwise_summons()
    {
        GameSession session = Hall();
        TestMaps.AddMonster(session, MonsterKind.Acolyte, 16, 4);
        Monster brute = TestMaps.AddMonster(session, MonsterKind.Brute, 17, 6, MonsterState.Asleep);
        brute.Hp = 10;
        brute.StunTurns = 5;
        session.Perform(PlayerAction.Wait());
        Assert.Equal(20, brute.Hp);

        session = Hall();
        TestMaps.AddMonster(session, MonsterKind.Acolyte, 16, 4);
        session.Perform(PlayerAction.Wait());
        Assert.Contains(session.Floor.Monsters, m => m.Summoned && m.Kind == MonsterKind.Rat);
    }
}
