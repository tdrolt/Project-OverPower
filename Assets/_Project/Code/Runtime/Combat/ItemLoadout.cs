namespace Overpower.Combat
{
    public enum ItemBuy { NewItem, NextLevel, SlotsFull, TopLevel, NotAnItem }

    /// <summary>
    /// The items one player carries: up to three, each at level 1 to 3, bought in order, never sold. Packs into one int for the carried-items
    /// Player Property (8 bits a slot: the item number, then the level in the low two bits), so every client reads the same carry.
    /// </summary>
    public sealed class ItemLoadout
    {
        public const int Slots = 3;
        private const int MaxId = 63; // six bits a slot

        private readonly int[] ids = new int[Slots];
        private readonly int[] levels = new int[Slots];

        public int Count { get; private set; }
        public int IdAt(int slot) => slot >= 0 && slot < Count ? ids[slot] : 0;
        public int LevelAt(int slot) => slot >= 0 && slot < Count ? levels[slot] : 0;

        public int LevelOf(int id)
        {
            for (int i = 0; i < Count; i++)
                if (ids[i] == id)
                    return levels[i];
            return 0;
        }

        public int TotalLevels
        {
            get
            {
                int total = 0;
                for (int i = 0; i < Count; i++)
                    total += levels[i];
                return total;
            }
        }

        public ItemBuy Check(int id, int maxCarried)
        {
            if (id <= 0 || id > MaxId)
                return ItemBuy.NotAnItem;
            int level = LevelOf(id);
            if (level >= ItemRules.MaxLevel)
                return ItemBuy.TopLevel;
            if (level > 0)
                return ItemBuy.NextLevel;
            int limit = maxCarried < Slots ? maxCarried : Slots;
            return Count >= limit ? ItemBuy.SlotsFull : ItemBuy.NewItem;
        }

        /// <summary>Adds the item at level 1 or raises it one level, as Check allows. True when something changed.</summary>
        public bool Buy(int id, int maxCarried)
        {
            switch (Check(id, maxCarried))
            {
                case ItemBuy.NewItem:
                    ids[Count] = id;
                    levels[Count] = 1;
                    Count++;
                    return true;
                case ItemBuy.NextLevel:
                    for (int i = 0; i < Count; i++)
                        if (ids[i] == id)
                            levels[i]++;
                    return true;
                default:
                    return false;
            }
        }

        public void Clear()
        {
            for (int i = 0; i < Slots; i++)
                ids[i] = levels[i] = 0;
            Count = 0;
        }

        public int Encode()
        {
            int code = 0;
            for (int i = 0; i < Count; i++)
                code |= ((ids[i] << 2) | levels[i]) << (8 * i);
            return code;
        }

        /// <summary>Replaces this carry with the one a property holds; a malformed slot (no item, level out of range) is skipped.</summary>
        public void Decode(int code) => DecodeKnown(code, null);

        /// <summary>Decode that also leaves out every item isKnown refuses (one taken out of the shop since the property was written), so its
        /// slot is free again. A null isKnown keeps everything.</summary>
        public void DecodeKnown(int code, System.Func<int, bool> isKnown)
        {
            Clear();
            for (int i = 0; i < Slots; i++)
            {
                int slot = (code >> (8 * i)) & 0xFF;
                int id = slot >> 2;
                int level = slot & 3;
                if (id <= 0 || level <= 0 || LevelOf(id) > 0 || (isKnown != null && !isKnown(id)))
                    continue;
                ids[Count] = id;
                levels[Count] = level;
                Count++;
            }
        }
    }
}
