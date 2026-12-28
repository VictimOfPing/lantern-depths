using LanternDepths.Core.Actors;
using LanternDepths.Core.Common;
using LanternDepths.Core.Items;
using LanternDepths.Core.Session;
using LanternDepths.Core.World;

namespace LanternDepths.Tests;

public class CombatTests
{
    private static readonly GridPos Right = new(1, 0);

    [Fact]
    public void Damage_stays_in_the_documented_range()
    {
        Rng rng = Rng.FromSeed(1);
        for (int i = 0; i < 5000; i++)
        {
            AttackResult result = Combat.Resolve(attack: 10, accuracy: 90, defense: 3, evasion: 0, rng);
            if (!result.Hit) Assert.Equal(0, result.Damage);
            else if (result.Critical) Assert.InRange(result.Damage, 13, 21);
            else Assert.InRange(result.Damage, 5, 9);
        }
    }

    [Fact]
    public void A_hit_always_hurts_even_through_heavy_armor()
    {
        Rng rng = Rng.FromSeed(2);
        for (int i = 0; i < 500; i++)
        {
            AttackResult result = Combat.Resolve(attack: 2, accuracy: 100, defense: 50, evasion: 0, rng);
            if (result.Hit) Assert.Equal(1, result.Damage);
        }
    }

    [Fact]
    public void Hit_rate_follows_accuracy_minus_evasion()
    {
        Rng rng = Rng.FromSeed(3);
        int hits = Enumerable.Range(0, 10000).Count(_ => Combat.Resolve(5, 85, 0, 25, rng).Hit);
        Assert.InRange(hits, 5700, 6300);
    }

    [Fact]
    public void Attacking_a_sleeping_monster_is_a_guaranteed_critical()
    {
        GameSession session = TestMaps.Session("######", "#@...#", "######");
        Monster brute = TestMaps.AddMonster(session, MonsterKind.Brute, 2, 1, MonsterState.Asleep);
        session.Perform(PlayerAction.Move(Right));
        GameEvent damage = session.TakeEvents().First(e => e.Type == GameEventType.Damaged && e.ActorId == brute.Id);
        Assert.True(damage.Critical);
        Assert.Equal(MonsterState.Hunting, brute.State);
    }

    [Fact]
    public void Killing_a_monster_removes_it_and_gives_experience()
    {
        GameSession session = TestMaps.Session("######", "#@...#", "######");
        Monster rat = TestMaps.AddMonster(session, MonsterKind.Rat, 2, 1, MonsterState.Asleep);
        rat.Hp = 1;
        session.Perform(PlayerAction.Move(Right));
        Assert.Empty(session.Floor.Monsters);
        Assert.Equal(1, session.Kills);
        Assert.Equal(rat.Def.Xp, session.Player.Xp);
    }

    [Fact]
    public void Summoned_monsters_give_no_experience()
    {
        GameSession session = TestMaps.Session("######", "#@...#", "######");
        Monster rat = session.Spawn(MonsterKind.Rat, new GridPos(2, 1), summoned: true);
        rat.Hp = 1;
        rat.State = MonsterState.Asleep;
        session.Perform(PlayerAction.Move(Right));
        Assert.Equal(1, session.Kills);
        Assert.Equal(0, session.Player.Xp);
    }

    [Fact]
    public void Thrown_knives_hit_at_range_and_leave_the_pack()
    {
        GameSession session = TestMaps.Session("########", "#@.....#", "########");
        Monster brute = TestMaps.AddMonster(session, MonsterKind.Brute, 5, 1, MonsterState.Asleep);
        int knives = session.Player.Inventory.CountOf(ItemId.ThrowingKnife);
        Assert.True(session.Perform(PlayerAction.Throw(brute.Position)));
        Assert.True(brute.Hp < brute.MaxHp);
        Assert.Equal(knives - 1, session.Player.Inventory.CountOf(ItemId.ThrowingKnife));
    }

    [Fact]
    public void Throwing_at_nothing_does_not_cost_a_turn()
    {
        GameSession session = TestMaps.Session("########", "#@.....#", "########");
        Assert.False(session.Perform(PlayerAction.Throw(new GridPos(4, 1))));
        Assert.Equal(0, session.Turn);
    }

    [Fact]
    public void Leveling_up_pauses_the_game_until_a_perk_is_chosen()
    {
        GameSession session = TestMaps.Session("######", "#@...#", "######");
        session.Player.Xp = session.Player.XpToNextLevel - 1;
        TestMaps.AddMonster(session, MonsterKind.Rat, 2, 1, MonsterState.Asleep).Hp = 1;
        session.Perform(PlayerAction.Move(Right));

        Assert.Equal(GameStatus.ChoosingPerk, session.Status);
        Assert.Equal(GameSession.PerkChoices, session.PerkOffer.Distinct().Count());
        Assert.False(session.Perform(PlayerAction.Wait()));

        PerkId chosen = session.PerkOffer[1];
        session.ChoosePerk(1);
        Assert.Equal(GameStatus.Playing, session.Status);
        Assert.Equal([chosen], session.Player.Perks);
        Assert.Equal(2, session.Player.Level);
    }

    [Fact]
    public void Second_wind_saves_the_player_only_once()
    {
        GameSession session = TestMaps.Session("######", "#@...#", "######");
        session.Player.AddPerk(PerkId.SecondWind);
        Monster brute = TestMaps.AddMonster(session, MonsterKind.Brute, 2, 1);

        session.Player.Hp = 1;
        brute.WindUp = session.Player.Position;
        session.Perform(PlayerAction.Wait());
        Assert.Equal(GameStatus.Playing, session.Status);
        Assert.Equal(session.Player.MaxHp / 2, session.Player.Hp);

        session.Player.Hp = 1;
        brute.WindUp = session.Player.Position;
        session.Perform(PlayerAction.Wait());
        Assert.Equal(GameStatus.Dead, session.Status);
        Assert.Equal("the stone brute", session.KilledBy);
    }

    [Fact]
    public void Each_lit_brazier_softens_the_boss_and_killing_it_wins()
    {
        GameSession session = GameSession.NewGame("BOSS");
        session.EnterFloor(GameSession.FinalFloor);
        Monster boss = session.Boss!;
        Assert.Equal(8, boss.Defense);

        GridPos brazier = session.Floor.FindTiles(Tile.BrazierUnlit).First();
        session.Player.Position = brazier - Right;
        session.RefreshVision();
        boss.StunTurns = 10;
        session.Perform(PlayerAction.Move(Right));
        Assert.Equal(6, boss.Defense);

        boss.Hp = 1;
        session.Player.Position = boss.Position - Right;
        session.RefreshVision();
        while (session.Status == GameStatus.Playing)
        {
            boss.StunTurns = 10;
            session.Perform(PlayerAction.Move(Right));
        }

        Assert.Equal(GameStatus.Won, session.Status);
    }
}
