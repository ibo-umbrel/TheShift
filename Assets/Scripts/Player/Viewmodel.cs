using Dawnreach.Environment;
using Dawnreach.World;
using UnityEngine;

namespace Dawnreach.Player
{
    /// <summary>The pickaxe in hand: sways with movement, swings while mining, jabs when placing.</summary>
    public class Viewmodel : MonoBehaviour
    {
        private static readonly int BrightnessId = Shader.PropertyToID("_Brightness");

        private Transform pivot;
        private PlayerController controller;
        private VoxelWorld world;
        private Material material;
        private float swingPhase;
        private float punch;
        private Vector3 swayOffset;
        private float lastYaw;
        private float lastPitch;

        public bool Swinging { get; set; }

        public void Initialise(PlayerController playerController, VoxelWorld voxelWorld, Material baseMaterial, Transform cameraTransform)
        {
            controller = playerController;
            world = voxelWorld;
            material = new Material(baseMaterial) { name = "Viewmodel" };
            transform.SetParent(cameraTransform, false);
            transform.localPosition = Vector3.zero;
            pivot = new GameObject("Pickaxe pivot").transform;
            pivot.SetParent(transform, false);
            var model = BuildPickaxe();
            var go = VoxelModel.CreateObject("Pickaxe", model.BuildMesh(new Vector3(6f, 1f, 1f), 0.017f, "Pickaxe"), material, pivot, false);
            go.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
            go.transform.localPosition = new Vector3(0f, 0f, 0f);
            go.GetComponent<MeshRenderer>().receiveShadows = false;
        }

        private static VoxelModel BuildPickaxe()
        {
            var m = new VoxelModel(13, 20, 3);
            var wood = new Color32(150, 104, 62, 255);
            var woodDark = new Color32(110, 74, 44, 255);
            var wrap = new Color32(180, 150, 100, 255);
            var brass = new Color32(214, 166, 84, 255);
            var steel = new Color32(170, 176, 182, 255);
            var steelDark = new Color32(116, 122, 132, 255);
            // Handle.
            for (int y = 0; y < 16; y++)
            {
                m.Set(6, y, 1, y % 4 == 0 ? woodDark : wood);
                if (y >= 2 && y <= 4) m.Set(6, y, 1, wrap);
            }
            // Brass collar and the curved steel head.
            for (int x = 4; x <= 8; x++) m.Set(x, 15, 1, brass);
            for (int x = 0; x <= 12; x++)
            {
                int y = 16 + (int)(2.6f * (1f - Mathf.Pow((x - 6f) / 6f, 2f)));
                m.Set(x, y, 1, x == 0 || x == 12 ? steel : steelDark);
                m.Set(x, y - 1, 1, steel);
                if (x > 2 && x < 10) m.Set(x, y, 0, steelDark);
            }
            return m;
        }

        private void LateUpdate()
        {
            if (controller == null) return;
            float dt = Time.deltaTime;

            // Match the light where the player stands so the pickaxe darkens in caves.
            Vector2 light = world.SampleLight(controller.Head.position);
            float brightness = Mathf.Lerp(0.25f, 1f, Mathf.Max(light.x * light.x, light.y * 0.8f));
            material.SetFloat(BrightnessId, Mathf.Lerp(material.GetFloat(BrightnessId), brightness, dt * 4f));

            // Lag behind the camera a little when turning.
            float yawDelta = Mathf.DeltaAngle(lastYaw, controller.Yaw);
            float pitchDelta = controller.Pitch - lastPitch;
            lastYaw = controller.Yaw;
            lastPitch = controller.Pitch;
            Vector3 targetSway = new Vector3(-yawDelta * 0.004f, -pitchDelta * 0.004f, 0f);
            swayOffset = Vector3.Lerp(swayOffset, Vector3.ClampMagnitude(targetSway, 0.06f), dt * 10f);

            Vector3 v = controller.Velocity;
            float speed = new Vector2(v.x, v.z).magnitude;
            float bob = controller.Grounded ? Mathf.Sin(Time.time * speed * 1.4f) * 0.012f * Mathf.Clamp01(speed / 4f) : 0f;

            if (Swinging) swingPhase += dt * 4.2f;
            else swingPhase = Mathf.MoveTowards(swingPhase, Mathf.Ceil(swingPhase), dt * 4.2f);
            float swing = Mathf.Sin(swingPhase * Mathf.PI * 2f);
            // Wind-up, strike, recover.
            float strike = Swinging ? Mathf.Max(0f, swing) : 0f;
            punch = Mathf.MoveTowards(punch, 0f, dt * 6f);

            transform.localPosition = new Vector3(0.3f, -0.3f + bob, 0.52f) + swayOffset + new Vector3(0f, 0f, punch * 0.12f);
            pivot.localRotation = Quaternion.Euler(-18f + strike * -55f + (1f - strike) * (Swinging ? 12f : 0f) - punch * 25f, -12f, 8f);
            pivot.localPosition = new Vector3(0f, strike * 0.05f, strike * 0.08f);
        }

        public void Punch()
        {
            punch = 1f;
        }
    }
}
