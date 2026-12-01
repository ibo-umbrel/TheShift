using UnityEngine;

namespace TheShift
{
    /// <summary>
    /// Collects every lit torch each frame (the local player's and LAN guests') and hands them to the shaders, which
    /// add the warm light themselves. Torches submit during Update; the array is written once in LateUpdate.
    /// </summary>
    public sealed class TorchLights : MonoBehaviour
    {
        // Matches SHIFT_MAX_TORCHES in ShiftCommon.hlsl: one torch per player.
        public const int MaxTorches = GameConfig.LanMaxPlayers;

        private static readonly Vector4[] Slots = new Vector4[MaxTorches];
        private static int _count;

        private static readonly int TorchesId = Shader.PropertyToID("_ShiftTorches");
        private static readonly int TorchColorId = Shader.PropertyToID("_ShiftTorchColor");

        public static void Submit(Vector3 position, float strength)
        {
            if (_count >= Slots.Length || strength <= 0.001f)
            {
                return;
            }
            Slots[_count++] = new Vector4(position.x, position.y, position.z, strength);
        }

        private void Awake()
        {
            _count = 0;
            Flush();
        }

        private void LateUpdate()
        {
            Flush();
        }

        private static void Flush()
        {
            for (int i = _count; i < Slots.Length; i++)
            {
                Slots[i] = Vector4.zero;
            }
            Shader.SetGlobalVectorArray(TorchesId, Slots);
            Color c = GameConfig.TorchColor.linear;
            Shader.SetGlobalVector(TorchColorId, new Vector4(c.r, c.g, c.b, GameConfig.TorchRange));
            _count = 0;
        }
    }
}
