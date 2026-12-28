using LanternDepths.Core.Actors;
using LanternDepths.Core.Common;
using LanternDepths.Core.Items;
using LanternDepths.Core.Pathfinding;
using LanternDepths.Core.Session;
using LanternDepths.Core.World;

namespace LanternDepths.Tests;

public class InventoryTests
{
    [Fact]
    public void Consumables_stack_and_equipment_does_not()
    {
        var pack = new Inventory();
        pack.TryAdd(ItemId.HealingPotion);
        pack.TryAdd(ItemId.HealingPotion, 2);
        pack.TryAdd(ItemId.ShortSword);
        pack.TryAdd(ItemId.ShortSword);
        Assert.Equal(3, pack.Slots.Count);
        Assert.Equal(3, pack.CountOf(ItemId.HealingPotion));
    }

    [Fact]
    public void Full_pack_refuses_new_items_but_accepts_existing_stacks()
    {
        var pack = new Inventory();
        pack.TryAdd(ItemId.OilFlask);
        for (int i = 1; i < Inventory.Capacity; i++) Assert.True(pack.TryAdd(ItemId.Dagger));
        Assert.False(pack.TryAdd(ItemId.HealingPotion));
        Assert.True(pack.TryAdd(ItemId.OilFlask));
        Assert.Equal(2, pack.CountOf(ItemId.OilFlask));
    }

    [Fact]
    public void Equipping_swaps_with_the_worn_item_even_when_full()
    {
        var pack = new Inventory();
        pack.SetEquipped(ItemId.Dagger);
        for (int i = 0; i < Inventory.Capacity; i++) pack.TryAdd(ItemId.ShortSword);
        pack.Equip(4);
        Assert.Equal(ItemId.ShortSword, pack.Weapon!.Id);
        Assert.Equal(ItemId.Dagger, pack.Slots[4].Id);
        Assert.Equal(Inventory.Capacity, pack.Slots.Count);
    }

    [Fact]
    public void Removing_the_last_item_frees_the_slot()
    {
        var pack = new Inventory();
        pack.TryAdd(ItemId.OilFlask, 2);
        pack.RemoveOne(0);
        Assert.Single(pack.Slots);
        pack.RemoveOne(0);
        Assert.Empty(pack.Slots);
    }

    [Fact]
    public void Walking_over_an_item_picks_it_up()
    {
        GameSession session = TestMaps.Session("######", "#@...#", "######");
        session.Floor.Items.Add(new FloorItem(ItemId.WarAxe, 1, new GridPos(2, 1)));
        session.Perform(PlayerAction.Move(new GridPos(1, 0)));
        Assert.Empty(session.Floor.Items);
        Assert.Equal(1, session.Player.Inventory.CountOf(ItemId.WarAxe));
    }

    [Fact]
    public void Healing_potion_is_not_wasted_at_full_health()
    {
        GameSession session = TestMaps.Session("######", "#@...#", "######");
        int slot = session.Player.Inventory.IndexOf(ItemId.HealingPotion);
        Assert.False(session.Perform(PlayerAction.UseItem(slot)));
        session.Player.Hp = 5;
        Assert.True(session.Perform(PlayerAction.UseItem(slot)));
        Assert.Equal(5 + 8 + 12, session.Player.Hp);
        Assert.Equal(0, session.Player.Inventory.CountOf(ItemId.HealingPotion));
    }

    [Theory]
    [InlineData(ItemId.HealingPotion)]
    [InlineData(ItemId.MightPotion)]
    [InlineData(ItemId.OilFlask)]
    [InlineData(ItemId.FlareScroll)]
    [InlineData(ItemId.FirestormScroll)]
    [InlineData(ItemId.BlinkScroll)]
    [InlineData(ItemId.MappingScroll)]
    public void Every_consumable_can_be_used_and_is_consumed(ItemId id)
    {
        GameSession session = GameSession.NewGame("USE");
        session.Player.Hp = 10;
        session.Player.Lantern.Oil /= 2;
        session.Player.Inventory.TryAdd(id);
        int before = session.Player.Inventory.CountOf(id);
        Assert.True(session.Perform(PlayerAction.UseItem(session.Player.Inventory.IndexOf(id))));
        Assert.Equal(before - 1, session.Player.Inventory.CountOf(id));
    }

    [Fact]
    public void Flare_stuns_monsters_in_sight()
    {
        GameSession session = TestMaps.Session(TestMaps.OpenRoom(15, 7, 3, 3));
        Monster brute = TestMaps.AddMonster(session, MonsterKind.Brute, 5, 3);
        session.Player.Inventory.TryAdd(ItemId.FlareScroll);
        session.Perform(PlayerAction.UseItem(session.Player.Inventory.IndexOf(ItemId.FlareScroll)));
        for (int i = 1; i < GameSession.FlareStunTurns; i++) session.Perform(PlayerAction.Wait());
        Assert.Equal(new GridPos(5, 3), brute.Position);
    }

    [Fact]
    public void Dropped_items_can_be_found_again()
    {
        GameSession session = TestMaps.Session("######", "#@...#", "######");
        int slot = session.Player.Inventory.IndexOf(ItemId.ThrowingKnife);
        session.Perform(PlayerAction.DropItem(slot));
        FloorItem dropped = Assert.Single(session.Floor.Items);
        Assert.Equal(ItemId.ThrowingKnife, dropped.Id);
        Assert.Equal(4, dropped.Count);

        // Auto-explore must not fetch what was just thrown away, but walking over it still picks it up.
        session.Perform(PlayerAction.Move(new GridPos(1, 0)));
        Assert.Null(Navigator.NextExploreStep(session));
        session.Perform(PlayerAction.Move(new GridPos(-1, 0)));
        Assert.Equal(4, session.Player.Inventory.CountOf(ItemId.ThrowingKnife));
    }
}
