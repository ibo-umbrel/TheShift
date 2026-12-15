using System.Collections.Generic;
using UnityEngine;

namespace TheShift.World
{
    /// <summary>
    /// A lift deck riding up and down its shaft on a fixed timetable: a wait at the bottom, the ride up, a wait at the
    /// top and the ride down. It is not part of the voxel grid; the player controller stands on it, lands on it and
    /// bumps into its sides through <see cref="Active"/>.
    /// </summary>
    public sealed class Lift : MonoBehaviour
    {
        /// <summary>Every lift in a loaded level.</summary>
        public static readonly List<Lift> Active = new List<Lift>();

        public LiftSpec Spec { get; private set; }
        /// <summary>The height of the deck's top surface, where feet stand.</summary>
        public float Top { get; private set; }
        /// <summary>Metres per second the deck is moving up (negative going down).</summary>
        public float VerticalSpeed { get; private set; }

        public float MinX => Spec.Corner.x;
        public float MaxX => Spec.Corner.x + Spec.SizeX;
        public float MinZ => Spec.Corner.z;
        public float MaxZ => Spec.Corner.z + Spec.SizeZ;
        public Vector3 DeckCentre => new Vector3((MinX + MaxX) * 0.5f, Top, (MinZ + MaxZ) * 0.5f);

        private float _lastTime = float.NaN;

        public void Initialise(LiftSpec spec, GameWorld world)
        {
            Spec = spec;
            name = "Lift " + spec.Name;
            BuildDeck(world);
            Step(Time.time);
        }

        private void OnEnable()
        {
            Active.Add(this);
        }

        private void OnDisable()
        {
            Active.Remove(this);
        }

        private void Update()
        {
            Step(Time.time);
        }

        private void Step(float time)
        {
            float top = TopAt(Spec, time);
            float dt = time - _lastTime;
            VerticalSpeed = dt > 1e-5f ? (top - Top) / dt : 0f;
            _lastTime = time;
            Top = top;
            transform.position = new Vector3(Spec.Corner.x, Top - 1f, Spec.Corner.z);
        }

        public static float TravelSeconds(LiftSpec spec)
        {
            return Mathf.Abs(spec.TopTop - spec.BottomTop) / GameConfig.LiftSpeed;
        }

        public static float PeriodSeconds(LiftSpec spec)
        {
            return 2f * (TravelSeconds(spec) + GameConfig.LiftWait);
        }

        /// <summary>Where the deck's top surface is at a time: the timetable every lift follows.</summary>
        public static float TopAt(LiftSpec spec, float time)
        {
            float travel = TravelSeconds(spec);
            float wait = GameConfig.LiftWait;
            float t = Mathf.Repeat(time + spec.Phase, PeriodSeconds(spec));
            if (t < wait)
            {
                return spec.BottomTop;
            }
            t -= wait;
            if (t < travel)
            {
                return Mathf.Lerp(spec.BottomTop, spec.TopTop, Mathf.SmoothStep(0f, 1f, t / travel));
            }
            t -= travel;
            if (t < wait)
            {
                return spec.TopTop;
            }
            t -= wait;
            return Mathf.Lerp(spec.TopTop, spec.BottomTop, Mathf.SmoothStep(0f, 1f, t / travel));
        }

        /// <summary>Seconds the deck will still wait at the bottom, or a negative number when it is not waiting there.</summary>
        public float WaitLeftAtBottom()
        {
            float t = Mathf.Repeat(Time.time + Spec.Phase, PeriodSeconds(Spec));
            return t < GameConfig.LiftWait ? GameConfig.LiftWait - t : -1f;
        }

        public bool AtTop => Mathf.Abs(Top - Spec.TopTop) < 0.01f;

        /// <summary>The deck: planks inside a dark iron rim, one block thick.</summary>
        private void BuildDeck(GameWorld world)
        {
            var volume = new VoxelVolume(Spec.SizeX, 1, Spec.SizeZ);
            for (int x = 0; x < Spec.SizeX; x++)
            {
                for (int z = 0; z < Spec.SizeZ; z++)
                {
                    bool rim = x == 0 || z == 0 || x == Spec.SizeX - 1 || z == Spec.SizeZ - 1;
                    volume.SetRaw(x, 0, z, rim ? BlockType.DarkIron : BlockType.Planks);
                }
            }
            volume.RebuildEmittersAndHeight();
            var mesher = new ChunkMesher();
            mesher.Build(volume, Vector3Int.zero, new Vector3Int(Spec.SizeX, 1, Spec.SizeZ));
            if (mesher.Opaque.VertexCount == 0)
            {
                return;
            }
            var mesh = new Mesh { name = name };
            mesher.Opaque.ApplyTo(mesh);
            var deck = new GameObject("Deck");
            deck.transform.SetParent(transform, false);
            deck.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = deck.AddComponent<MeshRenderer>();
            r.sharedMaterial = world.OpaqueMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }
    }
}
