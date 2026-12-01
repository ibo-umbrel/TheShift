using System.Collections.Generic;
using Dawnreach.Player;
using Dawnreach.World;
using UnityEngine;
using UnityEngine.UI;

namespace Dawnreach.UI
{
    /// <summary>
    /// The in-game interface: a parchment compass with the lantern's bearing, a brass altitude gauge,
    /// the hotbar of gathered blocks, a crosshair and short contextual hints.
    /// </summary>
    public class HudView : MonoBehaviour
    {
        private const float CompassHalfWidth = 300f;
        private const float CompassSpan = 75f;

        private PlayerController player;
        private PlayerInteraction interaction;
        private Inventory inventory;
        private WorldLayout layout;
        private CanvasGroup group;

        private RectTransform compassStrip;
        private readonly List<(RectTransform rt, float bearing)> compassMarks = new List<(RectTransform, float)>();
        private RectTransform compassLantern;
        private PixelText goalLine;
        private PixelText placeName;
        private float placeNameTimer;
        private Island currentIsland;

        private RectTransform gaugeFill;
        private RectTransform gaugeMarker;
        private PixelText altitudeText;
        private float gaugeHeight;

        private readonly Image[] slotFrames = new Image[Inventory.SlotCount];
        private readonly Image[] slotIcons = new Image[Inventory.SlotCount];
        private readonly PixelText[] slotCounts = new PixelText[Inventory.SlotCount];
        private readonly RectTransform[] slotRoots = new RectTransform[Inventory.SlotCount];
        private readonly float[] slotPop = new float[Inventory.SlotCount];
        private readonly Dictionary<BlockType, Sprite> icons = new Dictionary<BlockType, Sprite>();
        private Sprite frameNormal;
        private Sprite frameSelected;

        private RectTransform hintRoot;
        private PixelText hintText;
        private CanvasGroup hintGroup;
        private float hintTimer;
        private string hintKey;

        private Image whiteout;

        public float Visibility { get; set; } = 1f;

        public void Initialise(Transform canvas, PlayerController playerController, PlayerInteraction playerInteraction, Inventory playerInventory, WorldLayout worldLayout)
        {
            player = playerController;
            interaction = playerInteraction;
            inventory = playerInventory;
            layout = worldLayout;

            RectTransform root = UIBuilder.Stretch("HUD", canvas);
            group = root.gameObject.AddComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;

            BuildCrosshair(root);
            BuildCompass(root);
            BuildGauge(root);
            BuildHotbar(root);
            BuildHint(root);

            RectTransform white = UIBuilder.Stretch("Whiteout", canvas);
            whiteout = UIBuilder.Image(white, UIArt.Solid(new Color32(255, 250, 244, 255)), false);
            whiteout.color = new Color(1f, 1f, 1f, 0f);

            inventory.Changed += RefreshHotbar;
            inventory.Gathered += OnGathered;
            RefreshHotbar();
        }

        // ---------- building ----------

        private void BuildCrosshair(RectTransform root)
        {
            UIBuilder.PixelImage("Crosshair", root, UIArt.Crosshair(), new Vector2(0.5f, 0.5f), Vector2.zero, 3f);
        }

        private void BuildCompass(RectTransform root)
        {
            RectTransform ribbon = UIBuilder.Rect("Compass", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(CompassHalfWidth * 2f + 60f, 66f));
            UIBuilder.Image(ribbon, UIArt.Parchment(3), true);
            var mask = ribbon.gameObject.AddComponent<RectMask2D>();
            mask.padding = new Vector4(24f, 0f, 24f, 0f);
            compassStrip = UIBuilder.Rect("Strip", ribbon, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(CompassHalfWidth * 2f, 66f));

            string[] cardinal = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
            for (int i = 0; i < 8; i++)
            {
                RectTransform mark = UIBuilder.Rect(cardinal[i], compassStrip, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(60f, 40f));
                UIBuilder.Text(mark, cardinal[i], i % 2 == 0 ? 3 : 2, i % 2 == 0 ? (Color)UIArt.Ink : (Color)UIArt.InkSoft, PixelText.Align.Centre, false);
                compassMarks.Add((mark, i * 45f));
            }
            for (int i = 0; i < 24; i++)
            {
                if (i % 3 == 0) continue;
                RectTransform tick = UIBuilder.Rect("Tick", compassStrip, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(3f, 9f));
                UIBuilder.Image(tick, UIArt.Solid(UIArt.InkSoft), false);
                compassMarks.Add((tick, i * 15f));
            }
            compassLantern = UIBuilder.PixelImage("Lantern", compassStrip, UIArt.LanternIcon(), new Vector2(0.5f, 0.5f), Vector2.zero, 4f).rectTransform;

            RectTransform goal = UIBuilder.Rect("Goal", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -94f), new Vector2(900f, 36f));
            goalLine = UIBuilder.Text(goal, "", 3, UIArt.Cream, PixelText.Align.Centre);
            RectTransform place = UIBuilder.Rect("Place name", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(900f, 60f));
            placeName = UIBuilder.Text(place, "", 5, UIArt.Cream, PixelText.Align.Centre);
            placeName.color = new Color(1f, 1f, 1f, 0f);
        }

        private void BuildGauge(RectTransform root)
        {
            gaugeHeight = 360f;
            RectTransform frame = UIBuilder.Rect("Altitude", root, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-40f, 30f), new Vector2(48f, gaugeHeight + 24f));
            RectTransform glass = UIBuilder.Rect("Glass", frame, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30f, gaugeHeight + 6f));
            UIBuilder.Image(glass, UIArt.Glass(), true);
            gaugeFill = UIBuilder.Rect("Fill", frame, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 15f), new Vector2(18f, 0f));
            UIBuilder.Image(gaugeFill, UIArt.Solid(new Color32(230, 170, 90, 210)), false);
            UIBuilder.Image(frame, UIArt.BrassFrame(false), true);

            // A notch for every island on the route.
            float cloud = WorldGenerator.CloudLevel;
            float top = layout.BeaconPosition.y;
            foreach (Island island in layout.Route)
            {
                float f = Mathf.InverseLerp(cloud, top, island.EntryHeight);
                RectTransform notch = UIBuilder.Rect("Notch", frame, new Vector2(0.5f, 0f), new Vector2(1f, 0.5f), new Vector2(-12f, 12f + f * gaugeHeight), new Vector2(12f, 3f));
                UIBuilder.Image(notch, UIArt.Solid(UIArt.BrassDark), false);
            }
            UIBuilder.PixelImage("Summit", frame, UIArt.LanternIcon(), new Vector2(0.5f, 1f), new Vector2(0f, 26f), 3f);
            gaugeMarker = UIBuilder.PixelImage("Marker", frame, UIArt.Arrow(true), new Vector2(0f, 0f), Vector2.zero, 3f).rectTransform;

            RectTransform label = UIBuilder.Rect("Altitude text", frame, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(-14f, -10f), new Vector2(180f, 36f));
            altitudeText = UIBuilder.Text(label, "", 3, UIArt.Cream, PixelText.Align.Centre);
        }

        private void BuildHotbar(RectTransform root)
        {
            frameNormal = UIArt.BrassFrame(false);
            frameSelected = UIArt.BrassFrame(true);
            Sprite glass = UIArt.Glass();
            const float slot = 84f;
            const float gap = 6f;
            float total = Inventory.SlotCount * slot + (Inventory.SlotCount - 1) * gap;
            for (int i = 0; i < Inventory.SlotCount; i++)
            {
                float x = -total * 0.5f + slot * 0.5f + i * (slot + gap);
                RectTransform rt = UIBuilder.Rect("Slot " + (i + 1), root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(x, 24f), new Vector2(slot, slot));
                slotRoots[i] = rt;
                RectTransform g = UIBuilder.Rect("Glass", rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(slot - 12f, slot - 12f));
                UIBuilder.Image(g, glass, true);
                RectTransform icon = UIBuilder.Rect("Icon", rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(64f, 68f));
                slotIcons[i] = UIBuilder.Image(icon, null, false);
                slotIcons[i].pixelsPerUnitMultiplier = 1f;
                slotFrames[i] = UIBuilder.Image(rt, frameNormal, true);
                RectTransform number = UIBuilder.Rect("Number", rt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(10f, -6f), new Vector2(30f, 30f));
                UIBuilder.Text(number, (i + 1).ToString(), 2, new Color(1f, 0.9f, 0.7f, 0.75f), PixelText.Align.Left);
                RectTransform count = UIBuilder.Rect("Count", rt, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-8f, 6f), new Vector2(70f, 30f));
                slotCounts[i] = UIBuilder.Text(count, "", 3, UIArt.Cream, PixelText.Align.Right);
            }
        }

        private void BuildHint(RectTransform root)
        {
            hintRoot = UIBuilder.Rect("Hint", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 140f), new Vector2(700f, 60f));
            hintGroup = hintRoot.gameObject.AddComponent<CanvasGroup>();
            UIBuilder.Image(hintRoot, UIArt.Parchment(7), true);
            RectTransform text = UIBuilder.Rect("Text", hintRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(660f, 50f));
            hintText = UIBuilder.Text(text, "", 3, UIArt.Ink, PixelText.Align.Centre, false);
            hintGroup.alpha = 0f;
        }

        // ---------- behaviour ----------

        public void ShowHint(string key, string message, float seconds)
        {
            hintKey = key;
            hintText.Text = message;
            hintTimer = seconds;
            float width = PixelFont.MeasureWidth(message) * 3f + 70f;
            hintRoot.sizeDelta = new Vector2(Mathf.Max(260f, width), 60f);
        }

        public void ClearHint(string key)
        {
            if (hintKey == key) hintTimer = Mathf.Min(hintTimer, 0.01f);
        }

        public bool HintShowing(string key) => hintKey == key && hintTimer > 0f;

        public void ShowPlaceName(string name)
        {
            placeName.Text = name;
            placeNameTimer = 4f;
        }

        private Sprite IconFor(BlockType type)
        {
            if (!icons.TryGetValue(type, out Sprite s))
            {
                s = UIArt.BlockIcon(type);
                icons[type] = s;
            }
            return s;
        }

        private void RefreshHotbar()
        {
            for (int i = 0; i < Inventory.SlotCount; i++)
            {
                InventorySlot slot = inventory[i];
                bool selected = i == inventory.Selected;
                slotFrames[i].sprite = selected ? frameSelected : frameNormal;
                slotIcons[i].enabled = !slot.IsEmpty;
                if (!slot.IsEmpty) slotIcons[i].sprite = IconFor(slot.Type);
                slotCounts[i].Text = slot.IsEmpty ? "" : slot.Count.ToString();
            }
        }

        private void OnGathered(BlockType type)
        {
            for (int i = 0; i < Inventory.SlotCount; i++)
            {
                if (!inventory[i].IsEmpty && inventory[i].Type == type) slotPop[i] = 1f;
            }
        }

        private void Update()
        {
            if (player == null) return;
            float dt = Time.unscaledDeltaTime;
            group.alpha = Mathf.MoveTowards(group.alpha, Visibility, dt * 2f);
            whiteout.color = new Color(1f, 1f, 1f, player.Whiteout);

            UpdateCompass();
            UpdateGauge();
            UpdatePlaceName(dt);

            for (int i = 0; i < Inventory.SlotCount; i++)
            {
                slotPop[i] = Mathf.MoveTowards(slotPop[i], 0f, dt * 4f);
                bool selected = i == inventory.Selected;
                float lift = selected ? 8f : 0f;
                slotRoots[i].anchoredPosition = new Vector2(slotRoots[i].anchoredPosition.x, 24f + lift + slotPop[i] * 10f);
                float s = 1f + slotPop[i] * 0.12f;
                slotRoots[i].localScale = new Vector3(s, s, 1f);
            }

            hintTimer -= dt;
            float target = hintTimer > 0f ? 1f : 0f;
            hintGroup.alpha = Mathf.MoveTowards(hintGroup.alpha, target, dt * 3f);
        }

        private void UpdateCompass()
        {
            float yaw = player.Yaw;
            foreach (var (rt, bearing) in compassMarks)
            {
                float delta = Mathf.DeltaAngle(yaw, bearing);
                bool visible = Mathf.Abs(delta) < CompassSpan;
                rt.gameObject.SetActive(visible);
                if (visible) rt.anchoredPosition = new Vector2(Mathf.Round(delta / CompassSpan * CompassHalfWidth / 3f) * 3f, rt.sizeDelta.y < 20f ? -12f : 2f);
            }
            Vector3 toBeacon = layout.BeaconPosition - player.transform.position;
            float beaconBearing = Mathf.Atan2(toBeacon.x, toBeacon.z) * Mathf.Rad2Deg;
            float beaconDelta = Mathf.Clamp(Mathf.DeltaAngle(yaw, beaconBearing), -CompassSpan, CompassSpan);
            compassLantern.anchoredPosition = new Vector2(Mathf.Round(beaconDelta / CompassSpan * CompassHalfWidth / 3f) * 3f, 0f);

            float above = toBeacon.y;
            int metres = Mathf.RoundToInt(above * AltitudeScale);
            goalLine.Text = above > 3f ? $"The Dawn Lantern · {metres} m above" : "The Dawn Lantern is close";
        }

        public const float AltitudeScale = 12f;

        private void UpdateGauge()
        {
            float cloud = WorldGenerator.CloudLevel;
            float top = layout.BeaconPosition.y;
            float y = player.transform.position.y;
            float f = Mathf.Clamp01(Mathf.InverseLerp(cloud, top, y));
            gaugeFill.sizeDelta = new Vector2(18f, Mathf.Round(f * gaugeHeight / 3f) * 3f);
            gaugeMarker.anchoredPosition = new Vector2(-6f, 12f + f * gaugeHeight);
            altitudeText.Text = $"{Mathf.Max(0, Mathf.RoundToInt((y - cloud) * AltitudeScale))} m";
        }

        private void UpdatePlaceName(float dt)
        {
            // Name each route island the first time the player sets foot on it.
            if (player.Grounded)
            {
                Island here = FindIsland(player.transform.position);
                if (here != null && here != currentIsland)
                {
                    currentIsland = here;
                    ShowPlaceName(here.Name);
                }
            }
            placeNameTimer -= dt;
            float alpha = Mathf.Clamp01(Mathf.Min(placeNameTimer, 4f - placeNameTimer) * 1.5f);
            placeName.color = new Color(1f, 0.95f, 0.85f, alpha);
            placeName.ShadowColor = new Color(0.1f, 0.06f, 0.05f, alpha * 0.85f);
        }

        private Island FindIsland(Vector3 position)
        {
            foreach (Island island in layout.Route)
            {
                Vector2 p = new Vector2(position.x, position.z);
                if (Vector2.Distance(p, island.Centre) < island.Radius * 1.05f && position.y > island.MinY && position.y < island.MaxY + 40f) return island;
            }
            return null;
        }
    }
}
