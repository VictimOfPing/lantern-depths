using LanternDepths.Core.Actors;
using LanternDepths.Core.Common;
using LanternDepths.Core.Items;
using LanternDepths.Core.Session;

namespace LanternDepths.Tests;

public class LanternTests
{
    [Fact]
    public void Light_shrinks_step_by_step_as_oil_burns()
    {
        var lantern = new Lantern();
        int previous = lantern.RadiusWithBonus(0);
        Assert.Equal(Lantern.BaseMaxRadius, previous);
        while (!lantern.IsEmpty)
        {
            lantern.Burn(savingPercent: 0);
            int radius = lantern.RadiusWithBonus(0);
            Assert.InRange(radius, previous - 2, previous);
            previous = radius;
        }

        Assert.Equal(1, previous);
    }

    [Fact]
    public void A_full_lantern_lasts_300_turns_and_the_wick_charm_extends_it()
    {
        static int TurnsUntilEmpty(int saving)
        {
            var lantern = new Lantern();
            int turns = 0;
            while (!lantern.IsEmpty)
            {
                lantern.Burn(saving);
                turns++;
            }

            return turns;
        }

        Assert.Equal(300, TurnsUntilEmpty(0));
        Assert.Equal(400, TurnsUntilEmpty(25));
    }

    [Fact]
    public void Shutter_limits_the_light_and_saves_oil_without_taking_a_turn()
    {
        GameSession session = TestMaps.Session(TestMaps.OpenRoom(21, 9, 10, 4));
        Assert.True(session.Perform(PlayerAction.ToggleShutter()));
        Assert.Equal(0, session.Turn);
        Assert.Equal(Lantern.ShutteredRadius, session.Player.LightRadius);
        Assert.False(session.Floor.IsVisible(new GridPos(15, 4)));

        int oil = session.Player.Lantern.Oil;
        session.Perform(PlayerAction.Wait());
        Assert.Equal(oil - Lantern.UnitsPerTurn / 3, session.Player.Lantern.Oil);
    }

    [Fact]
    public void Lighting_a_brazier_tops_up_the_lantern()
    {
        GameSession session = TestMaps.Session("######", "#@o..#", "#....#", "######");
        session.Player.Lantern.Oil = 1000;
        session.Perform(PlayerAction.Move(new GridPos(1, 0)));
        Assert.Equal(1000 + 30 * Lantern.UnitsPerTurn - Lantern.UnitsPerTurn, session.Player.Lantern.Oil);
        Assert.True(session.Floor.IsLitByBrazier(session.Player.Position));
    }

    [Fact]
    public void Ember_blade_is_stronger_with_more_light()
    {
        GameSession session = TestMaps.Session("######", "#@...#", "######");
        session.Player.Inventory.SetEquipped(ItemId.EmberBlade);
        int bright = session.Player.Attack;
        session.Player.Lantern.Oil = 0;
        Assert.True(session.Player.Attack < bright);
    }
}
