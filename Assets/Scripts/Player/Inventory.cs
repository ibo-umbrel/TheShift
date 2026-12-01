using Dawnreach.World;

namespace Dawnreach.Player
{
    public struct InventorySlot
    {
        public BlockType Type;
        public int Count;
        public bool IsEmpty => Count <= 0;
    }

    /// <summary>Nine hotbar slots. A gathered block joins its stack or takes the first free slot.</summary>
    public class Inventory
    {
        public const int SlotCount = 9;
        public const int MaxStack = 999;

        private readonly InventorySlot[] slots = new InventorySlot[SlotCount];

        public event System.Action Changed;
        public event System.Action<BlockType> Gathered;

        public int Selected { get; private set; }
        public int TotalBlocks { get; private set; }

        public InventorySlot this[int index] => slots[index];
        public InventorySlot SelectedSlot => slots[Selected];

        public bool Add(BlockType type, int amount = 1)
        {
            int target = -1;
            for (int i = 0; i < SlotCount; i++)
            {
                if (!slots[i].IsEmpty && slots[i].Type == type && slots[i].Count < MaxStack)
                {
                    target = i;
                    break;
                }
            }
            if (target < 0)
            {
                for (int i = 0; i < SlotCount; i++)
                {
                    if (slots[i].IsEmpty)
                    {
                        target = i;
                        break;
                    }
                }
            }
            if (target < 0) return false;
            bool wasEmpty = slots[target].IsEmpty;
            slots[target].Type = type;
            slots[target].Count = System.Math.Min(MaxStack, slots[target].Count + amount);
            // Picking up the first block of anything selects it, so placing just works.
            if (wasEmpty && SelectedSlot.IsEmpty) Selected = target;
            Recount();
            Gathered?.Invoke(type);
            Changed?.Invoke();
            return true;
        }

        public bool TakeSelected(out BlockType type)
        {
            type = slots[Selected].Type;
            if (slots[Selected].IsEmpty) return false;
            slots[Selected].Count--;
            if (slots[Selected].Count <= 0)
            {
                slots[Selected].Count = 0;
                // Fall back to another stack so bridging isn't interrupted.
                for (int i = 1; i < SlotCount; i++)
                {
                    int candidate = (Selected + i) % SlotCount;
                    if (!slots[candidate].IsEmpty)
                    {
                        Selected = candidate;
                        break;
                    }
                }
            }
            Recount();
            Changed?.Invoke();
            return true;
        }

        public void Select(int index)
        {
            if (index < 0 || index >= SlotCount || index == Selected) return;
            Selected = index;
            Changed?.Invoke();
        }

        public void Cycle(int direction)
        {
            Select(((Selected + direction) % SlotCount + SlotCount) % SlotCount);
        }

        private void Recount()
        {
            int total = 0;
            for (int i = 0; i < SlotCount; i++) total += slots[i].Count;
            TotalBlocks = total;
        }
    }
}
