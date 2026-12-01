using Dawnreach.Audio;
using Dawnreach.Core;
using Dawnreach.World;
using UnityEngine;

namespace Dawnreach.Environment
{
    /// <summary>
    /// A huge, gentle whale with a garden on its back that circles the islands.
    /// Built from voxels in code; its tail and fins move slowly; it sings now and then.
    /// </summary>
    public class SkyWhale : MonoBehaviour
    {
        private const int Length = 58;
        private const int Width = 22;
        private const int Height = 20;
        private const float Speed = 4.2f;

        private static readonly Color32 Back = new Color32(46, 60, 84, 255);
        private static readonly Color32 BackDark = new Color32(36, 46, 66, 255);
        private static readonly Color32 Flank = new Color32(84, 102, 128, 255);
        private static readonly Color32 Belly = new Color32(206, 206, 198, 255);
        private static readonly Color32 Groove = new Color32(160, 164, 162, 255);
        private static readonly Color32 Moss = new Color32(92, 124, 64, 255);
        private static readonly Color32 MossLight = new Color32(130, 156, 76, 255);
        private static readonly Color32 Barnacle = new Color32(196, 190, 176, 255);
        private static readonly Color32 Glow = new Color32(70, 140, 150, 255);
        private static readonly Color32 Eye = new Color32(18, 20, 26, 255);

        private Transform tail;
        private Transform leftFin;
        private Transform rightFin;
        private Vector2 centre;
        private float radius;
        private float altitude;
        private float angle;
        private AudioSource voice;
        private float nextSong;

        public Vector3 Position => transform.position;

        public void Initialise(VoxelWorld world, Vector2 orbitCentre, Material material)
        {
            centre = orbitCentre;
            ChooseOrbit(world);
            angle = 250f;

            var body = BuildBody(out VoxelModel tailModel);
            // The pivot sits in the middle of the body so the whale banks around its centre.
            Vector3 pivot = new Vector3(Width / 2f, Height * 0.45f, Length * 0.55f);
            const float scale = 1f;
            VoxelModel.CreateObject("Body", body.BuildMesh(pivot, scale, "Whale body"), material, transform);

            float tailJoint = Length * 0.3f;
            var tailPivot = new GameObject("Tail pivot").transform;
            tailPivot.SetParent(transform, false);
            tailPivot.localPosition = new Vector3(0f, 0f, (tailJoint - pivot.z) * scale);
            VoxelModel.CreateObject("Tail", tailModel.BuildMesh(new Vector3(pivot.x, pivot.y, tailJoint), scale, "Whale tail"), material, tailPivot);
            tail = tailPivot;

            VoxelModel fin = BuildFin();
            leftFin = MakeFin("Left fin", fin, material, pivot, scale, -1);
            rightFin = MakeFin("Right fin", fin, material, pivot, scale, 1);

            voice = AudioManager.Instance != null ? AudioManager.Instance.CreateEmitter("Whale song", transform, 40f, 420f) : null;
            nextSong = 6f;
            UpdatePose(0f);
        }

        private Transform MakeFin(string name, VoxelModel fin, Material material, Vector3 pivot, float scale, int side)
        {
            var root = new GameObject(name).transform;
            root.SetParent(transform, false);
            root.localPosition = new Vector3(side * (Width * 0.36f), (Height * 0.3f - pivot.y), (Length * 0.68f - pivot.z)) * scale;
            var go = VoxelModel.CreateObject("Fin mesh", fin.BuildMesh(new Vector3(0f, 1.5f, 3f), scale, name), material, root);
            if (side < 0) go.transform.localScale = new Vector3(-1f, 1f, 1f);
            return root;
        }

        /// <summary>Picks an orbit that stays well clear of every island.</summary>
        private void ChooseOrbit(VoxelWorld world)
        {
            float[] radii = { 100f, 92f, 108f, 86f, 116f };
            float[] altitudes = { 112f, 120f, 104f, 128f, 96f, 136f };
            foreach (float r in radii)
            {
                foreach (float a in altitudes)
                {
                    if (OrbitClear(world, r, a))
                    {
                        radius = r;
                        altitude = a;
                        return;
                    }
                }
            }
            radius = 118f;
            altitude = 190f;
        }

        private bool OrbitClear(VoxelWorld world, float r, float a)
        {
            for (int step = 0; step < 180; step++)
            {
                float theta = step * 2f;
                Vector2 p = centre + IslandLayout.Polar(theta, r);
                float y = a + Mathf.Sin(theta * Mathf.Deg2Rad * 2f) * 6f;
                for (int dy = -14; dy <= 14; dy += 4)
                for (int dz = -20; dz <= 20; dz += 4)
                for (int dx = -20; dx <= 20; dx += 4)
                {
                    if (world.IsSolid(Mathf.FloorToInt(p.x + dx), Mathf.FloorToInt(y + dy), Mathf.FloorToInt(p.y + dz))) return false;
                }
            }
            return true;
        }

        // ---------- model ----------

        private static float BodyRadius(float u)
        {
            // u = 0 at the tail, 1 at the nose.
            if (u < 0.22f) return Mathf.Lerp(1.4f, 4.5f, u / 0.22f);
            if (u < 0.62f) return Mathf.Lerp(4.5f, 9.2f, Mathf.SmoothStep(0f, 1f, (u - 0.22f) / 0.4f));
            if (u < 0.86f) return Mathf.Lerp(9.2f, 7.6f, (u - 0.62f) / 0.24f);
            return Mathf.Lerp(7.6f, 3.6f, Mathf.Pow((u - 0.86f) / 0.14f, 1.6f));
        }

        private VoxelModel BuildBody(out VoxelModel tailModel)
        {
            var body = new VoxelModel(Width, Height, Length);
            tailModel = new VoxelModel(Width + 12, Height, Length);
            float cx = Width / 2f;
            float cy = Height * 0.45f;
            int tailJoint = Mathf.RoundToInt(Length * 0.3f);
            for (int z = 0; z < Length; z++)
            {
                float u = z / (float)(Length - 1);
                float r = BodyRadius(u);
                float rh = r * 0.95f;
                // The head is a little flatter on top, the belly flatter underneath.
                for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                {
                    float dx = (x + 0.5f - cx) / r;
                    float dyRaw = (y + 0.5f - cy) / rh;
                    float dy = dyRaw < 0f ? dyRaw * 1.18f : dyRaw * (u > 0.8f ? 1.15f : 1f);
                    float d = dx * dx + dy * dy;
                    if (d > 1f) continue;
                    Color32 c = ColourAt(x, y, z, u, dx, dyRaw, d);
                    float glow = 0f;
                    bool shell = d > 0.72f;
                    // Rows of soft lights along each flank, brighter at night by contrast.
                    if (shell && Mathf.Abs(dyRaw + 0.05f) < 0.1f && Mathf.Abs(dx) > 0.75f && u > 0.35f && u < 0.8f && z % 4 == 0)
                    {
                        c = Glow;
                        glow = 0.12f;
                    }
                    if (z <= tailJoint) tailModel.Set(x + 6, y, z, c, glow);
                    if (z >= tailJoint - 1) body.Set(x, y, z, c, glow);
                }
            }

            // Eyes.
            int eyeZ = Mathf.RoundToInt(Length * 0.87f);
            int eyeY = Mathf.RoundToInt(cy - 1f);
            for (int side = -1; side <= 1; side += 2)
            {
                int x = side < 0 ? FirstFilledX(body, eyeY, eyeZ) : LastFilledX(body, eyeY, eyeZ);
                body.Set(x, eyeY, eyeZ, Eye);
                body.Set(x, eyeY + 1, eyeZ, new Color32(70, 80, 96, 255));
                body.Set(x, eyeY, eyeZ - 1, new Color32(70, 80, 96, 255));
            }

            // A small dorsal hump and a moss garden with a little tree on the back.
            int topZ = Mathf.RoundToInt(Length * 0.42f);
            int topY = TopFilledY(body, Mathf.RoundToInt(cx), topZ);
            for (int k = 1; k <= 2; k++) body.Set(Mathf.RoundToInt(cx), topY + k, topZ - k + 1, BackDark);
            int gardenZ = Mathf.RoundToInt(Length * 0.6f);
            int gardenY = TopFilledY(body, Mathf.RoundToInt(cx), gardenZ);
            for (int k = 1; k <= 3; k++) body.Set(Mathf.RoundToInt(cx), gardenY + k, gardenZ, new Color32(96, 72, 50, 255));
            for (int dx = -2; dx <= 2; dx++)
            for (int dz = -2; dz <= 2; dz++)
            for (int dy = 3; dy <= 5; dy++)
            {
                if (Mathf.Abs(dx) + Mathf.Abs(dz) + Mathf.Abs(dy - 4) > 3) continue;
                if (Noise.Hash01(dx, dy, dz, 77) > 0.85f) continue;
                body.Set(Mathf.RoundToInt(cx) + dx, gardenY + dy, gardenZ + dz, Noise.Hash01(dx, dy, dz, 78) > 0.5f ? Moss : MossLight);
            }

            // Flukes on the tail model.
            for (int z = 0; z < 7; z++)
            for (int x = 0; x < tailModel.SizeX; x++)
            {
                float across = Mathf.Abs(x + 0.5f - tailModel.SizeX / 2f);
                float spanAtZ = Mathf.Lerp(4f, tailModel.SizeX / 2f - 0.5f, Mathf.Sin(z / 7f * Mathf.PI * 0.9f + 0.2f));
                float trailing = z - across * 0.32f;
                if (across > spanAtZ || trailing < -2.5f) continue;
                int y = Mathf.RoundToInt(cy);
                Color32 c = across > spanAtZ - 1.5f ? BackDark : Back;
                tailModel.Set(x, y + 1, z, c);
                tailModel.Set(x, y, z, c);
                tailModel.Set(x, y - 1, z, Belly);
            }
            return body;
        }

        private static Color32 ColourAt(int x, int y, int z, float u, float dx, float dy, float d)
        {
            float h = Noise.Hash01(x, y, z, 31);
            if (dy > 0.15f)
            {
                // Back: dark with mossy patches and barnacles.
                float moss = Noise.Value3D(x * 0.3f, y * 0.3f, z * 0.2f, 5);
                if (dy > 0.55f && moss > 0.64f) return h > 0.5f ? Moss : MossLight;
                if (h > 0.97f) return Barnacle;
                return h > 0.5f ? Back : BackDark;
            }
            if (dy > -0.35f)
            {
                if (u > 0.82f && h > 0.93f) return Barnacle;
                return h > 0.6f ? Flank : Back;
            }
            // Belly: pale with throat grooves running nose to navel.
            bool groove = u > 0.5f && (x % 2 == 0);
            return groove ? Groove : Belly;
        }

        private static int FirstFilledX(VoxelModel m, int y, int z)
        {
            for (int x = 0; x < m.SizeX; x++) if (m.Filled(x, y, z)) return x;
            return 0;
        }

        private static int LastFilledX(VoxelModel m, int y, int z)
        {
            for (int x = m.SizeX - 1; x >= 0; x--) if (m.Filled(x, y, z)) return x;
            return m.SizeX - 1;
        }

        private static int TopFilledY(VoxelModel m, int x, int z)
        {
            for (int y = m.SizeY - 1; y >= 0; y--) if (m.Filled(x, y, z)) return y;
            return 0;
        }

        private static VoxelModel BuildFin()
        {
            // Long, knobbly pectoral fin, pale underneath like a humpback's.
            var fin = new VoxelModel(17, 3, 10);
            for (int x = 0; x < 17; x++)
            {
                float t = x / 16f;
                // Broad at the root, tapering to a rounded tip.
                float chord = Mathf.Lerp(9f, 3f, t * t);
                for (int z = 0; z < 7; z++)
                {
                    if (z > chord) continue;
                    bool edge = z < 1 && x % 3 == 0;
                    fin.Set(x, 1, z, edge ? Barnacle : Back);
                    fin.Set(x, 0, z, Belly);
                }
            }
            return fin;
        }

        // ---------- motion ----------

        private void Update()
        {
            UpdatePose(Time.deltaTime);
            nextSong -= Time.deltaTime;
            if (nextSong <= 0f && voice != null && AudioManager.Instance != null && AudioManager.Instance.Ready)
            {
                voice.clip = AudioManager.Instance.Clip(Sfx.Whale);
                voice.pitch = Random.Range(0.92f, 1.06f);
                voice.volume = 1f;
                voice.Play();
                nextSong = Random.Range(22f, 38f);
            }
        }

        private void UpdatePose(float dt)
        {
            float angularSpeed = Speed / radius * Mathf.Rad2Deg;
            angle += angularSpeed * dt;
            Vector3 p = PathPoint(angle);
            Vector3 ahead = PathPoint(angle + 3f);
            transform.position = p;
            Vector3 forward = (ahead - p).normalized;
            // Bank gently into the turn.
            Quaternion look = Quaternion.LookRotation(forward, Vector3.up);
            transform.rotation = look * Quaternion.Euler(0f, 0f, 6f);

            float t = Time.time;
            if (tail != null) tail.localRotation = Quaternion.Euler(Mathf.Sin(t * 0.55f) * 9f, 0f, 0f);
            if (leftFin != null) leftFin.localRotation = Quaternion.Euler(0f, 25f, 16f + Mathf.Sin(t * 0.55f + 1f) * 12f);
            if (rightFin != null) rightFin.localRotation = Quaternion.Euler(0f, -25f, -16f - Mathf.Sin(t * 0.55f + 1f) * 12f);
        }

        private Vector3 PathPoint(float degrees)
        {
            Vector2 p = centre + IslandLayout.Polar(degrees, radius);
            float y = altitude + Mathf.Sin(degrees * Mathf.Deg2Rad * 2f) * 6f;
            return new Vector3(p.x, y, p.y);
        }
    }
}
