using System.Collections.Generic;

namespace LanternDepths.Core.Items
{
    public enum ItemId
    {
        // Weapons
        Dagger,
        ShortSword,
        WarAxe,
        EmberBlade,

        // Armor
        LeatherCoat,
        ChainShirt,
        WardenPlate,

        // Charms
        WickCharm,
        OwlCharm,

        // Consumables
        HealingPotion,
        MightPotion,
        OilFlask,
        ThrowingKnife,
        FlareScroll,
        FirestormScroll,
        BlinkScroll,
        MappingScroll,
    }

    public enum ItemCategory
    {
        Weapon,
        Armor,
        Charm,
        Consumable,
        Thrown,
    }

    /// <summary>Immutable description of an item type.</summary>
    public sealed class ItemDef
    {
        public ItemDef(
            ItemId id, string name, ItemCategory category, string description,
            int minFloor, int weight, int attack = 0, int defense = 0, int accuracy = 0)
        {
            Id = id;
            Name = name;
            Category = category;
            Description = description;
            MinFloor = minFloor;
            Weight = weight;
            Attack = attack;
            Defense = defense;
            Accuracy = accuracy;
        }

        public ItemId Id { get; }
        public string Name { get; }
        public ItemCategory Category { get; }
        public string Description { get; }

        /// <summary>First floor where it can be found.</summary>
        public int MinFloor { get; }

        /// <summary>Relative chance in the random loot table.</summary>
        public int Weight { get; }
        public int Attack { get; }
        public int Defense { get; }
        public int Accuracy { get; }

        public bool IsEquipment =>
            Category == ItemCategory.Weapon || Category == ItemCategory.Armor || Category == ItemCategory.Charm;

        public bool Stacks => !IsEquipment;
    }

    public static class ItemCatalog
    {
        private static readonly Dictionary<ItemId, ItemDef> Definitions = new Dictionary<ItemId, ItemDef>();

        static ItemCatalog()
        {
            Add(new ItemDef(ItemId.Dagger, "Dagger", ItemCategory.Weapon,
                "+2 attack. Quick and precise.", 1, 0, attack: 2, accuracy: 5));
            Add(new ItemDef(ItemId.ShortSword, "Short Sword", ItemCategory.Weapon,
                "+4 attack. Dependable.", 1, 0, attack: 4));
            Add(new ItemDef(ItemId.WarAxe, "War Axe", ItemCategory.Weapon,
                "+8 attack, -10% accuracy.", 4, 0, attack: 8, accuracy: -10));
            Add(new ItemDef(ItemId.EmberBlade, "Ember Blade", ItemCategory.Weapon,
                "+5 attack, and up to +5 more the brighter your lantern burns.", 6, 0, attack: 5));
            Add(new ItemDef(ItemId.LeatherCoat, "Leather Coat", ItemCategory.Armor,
                "+1 defense.", 1, 0, defense: 1));
            Add(new ItemDef(ItemId.ChainShirt, "Chain Shirt", ItemCategory.Armor,
                "+3 defense.", 3, 0, defense: 3));
            Add(new ItemDef(ItemId.WardenPlate, "Warden Plate", ItemCategory.Armor,
                "+5 defense.", 6, 0, defense: 5));
            Add(new ItemDef(ItemId.WickCharm, "Wick Charm", ItemCategory.Charm,
                "Oil burns 25% slower.", 2, 0));
            Add(new ItemDef(ItemId.OwlCharm, "Owl Charm", ItemCategory.Charm,
                "+2 light radius.", 2, 0));
            Add(new ItemDef(ItemId.HealingPotion, "Healing Potion", ItemCategory.Consumable,
                "Restores 8 HP plus 40% of your maximum.", 1, 12));
            Add(new ItemDef(ItemId.MightPotion, "Potion of Might", ItemCategory.Consumable,
                "+4 attack for 25 turns.", 1, 12));
            Add(new ItemDef(ItemId.OilFlask, "Oil Flask", ItemCategory.Consumable,
                "Refills a third of the lantern.", 1, 22));
            Add(new ItemDef(ItemId.ThrowingKnife, "Throwing Knife", ItemCategory.Thrown,
                "Ranged attack. Often lands where you can pick it up again.", 1, 18));
            Add(new ItemDef(ItemId.FlareScroll, "Scroll of Flare", ItemCategory.Consumable,
                "Blinding light: stuns everything in sight for 4 turns and burns shades.", 1, 12));
            Add(new ItemDef(ItemId.FirestormScroll, "Scroll of Firestorm", ItemCategory.Consumable,
                "Burns every visible enemy.", 2, 10));
            Add(new ItemDef(ItemId.BlinkScroll, "Scroll of Blink", ItemCategory.Consumable,
                "Teleports you far away from here.", 1, 10));
            Add(new ItemDef(ItemId.MappingScroll, "Scroll of Mapping", ItemCategory.Consumable,
                "Reveals the layout of the floor.", 1, 8));
        }

        public static IEnumerable<ItemDef> All => Definitions.Values;

        public static ItemDef Get(ItemId id) => Definitions[id];

        private static void Add(ItemDef def) => Definitions.Add(def.Id, def);
    }
}
