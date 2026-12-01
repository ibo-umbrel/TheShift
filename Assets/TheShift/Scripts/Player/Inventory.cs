using System;
using TheShift.World;

namespace TheShift.Player
{
    public struct ItemStack
    {
        public BlockType Type;
        public int Count;

        public bool IsEmpty => Count <= 0 || Type == BlockType.Air;
    }

    /// <summary>The hotbar: nine stacks of gathered blocks.</summary>
    public sealed class Inventory
    {
        public readonly ItemStack[] Slots = new ItemStack[GameConfig.HotbarSlots];
        public int Selected { get; private set; }
        public int TotalGathered { get; private set; }
        public int TotalPlaced { get; private set; }

        public event Action<int> SlotChanged;
        public event Action<int> SelectionChanged;

        public ItemStack SelectedStack => Slots[Selected];

        public bool Add(BlockType type, int amount = 1)
        {
            int target = -1;
            for (int i = 0; i < Slots.Length; i++)
            {
                if (!Slots[i].IsEmpty && Slots[i].Type == type && Slots[i].Count < GameConfig.MaxStack)
                {
                    target = i;
                    break;
                }
            }
            if (target < 0)
            {
                for (int i = 0; i < Slots.Length; i++)
                {
                    if (Slots[i].IsEmpty)
                    {
                        target = i;
                        break;
                    }
                }
            }
            if (target < 0)
            {
                return false;
            }
            bool wasEmpty = Slots[target].IsEmpty;
            Slots[target].Type = type;
            Slots[target].Count = Math.Min(GameConfig.MaxStack, Slots[target].Count + amount);
            TotalGathered += amount;
            SlotChanged?.Invoke(target);
            // The first block ever gathered becomes the selected one, so placing works straight away.
            if (wasEmpty && Slots[Selected].IsEmpty)
            {
                Select(target);
            }
            return true;
        }

        public bool ConsumeSelected()
        {
            if (Slots[Selected].IsEmpty)
            {
                return false;
            }
            Slots[Selected].Count--;
            TotalPlaced++;
            if (Slots[Selected].Count <= 0)
            {
                Slots[Selected] = default;
            }
            SlotChanged?.Invoke(Selected);
            return true;
        }

        public void Select(int index)
        {
            if (index < 0 || index >= Slots.Length)
            {
                return;
            }
            Selected = index;
            SelectionChanged?.Invoke(index);
        }

        public void Cycle(int direction)
        {
            Select((Selected + direction + Slots.Length) % Slots.Length);
        }

        /// <summary>When the selected stack runs out, move to the next stack that still has blocks.</summary>
        public void SelectNextFilled()
        {
            if (!Slots[Selected].IsEmpty)
            {
                return;
            }
            for (int i = 1; i < Slots.Length; i++)
            {
                int k = (Selected + i) % Slots.Length;
                if (!Slots[k].IsEmpty)
                {
                    Select(k);
                    return;
                }
            }
        }

        public int CountAll()
        {
            int total = 0;
            foreach (var s in Slots)
            {
                total += s.IsEmpty ? 0 : s.Count;
            }
            return total;
        }
    }
}
