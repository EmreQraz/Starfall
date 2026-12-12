using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using static Starfall.EditorTools.SceneBuildUtils;
using static Starfall.EditorTools.StationBuildUtils;

namespace Starfall.EditorTools
{
    public enum Side
    {
        West,
        East,
        South,
        North
    }

    /// <summary>
    /// A rectangular room on the kit's 6 m grid: inner floor area from (x0, z0), cellsX by cellsZ cells.
    /// Walls stand outside this area (the kit walls are 2 m thick and grow outwards from their inner face).
    /// </summary>
    public readonly struct RoomRect
    {
        public readonly float x0, z0;
        public readonly int cellsX, cellsZ;

        public RoomRect(float x0, float z0, int cellsX, int cellsZ)
        {
            this.x0 = x0;
            this.z0 = z0;
            this.cellsX = cellsX;
            this.cellsZ = cellsZ;
        }

        public float X1 => x0 + cellsX * StationBuildUtils.SEGMENT;
        public float Z1 => z0 + cellsZ * StationBuildUtils.SEGMENT;
        public Vector3 Center(float y = 0f) => new Vector3((x0 + X1) / 2f, y, (z0 + Z1) / 2f);
        public int Cells(Side side) => side == Side.West || side == Side.East ? cellsZ : cellsX;

        public float InnerFace(Side side)
        {
            switch (side)
            {
                case Side.West: return x0;
                case Side.East: return X1;
                case Side.South: return z0;
                default: return Z1;
            }
        }

        /// <summary>Start and end coordinate of a wall cell along its wall (z for west/east, x for south/north).</summary>
        public (float start, float end) CellSpan(Side side, int cell)
        {
            float origin = side == Side.West || side == Side.East ? z0 : x0;
            float start = origin + cell * StationBuildUtils.SEGMENT;
            return (start, start + StationBuildUtils.SEGMENT);
        }

        /// <summary>World point in the middle of a wall cell on the inner face, at height y.</summary>
        public Vector3 CellCenter(Side side, int cell, float y)
        {
            var (a, b) = CellSpan(side, cell);
            float mid = (a + b) / 2f;
            float face = InnerFace(side);
            return side == Side.West || side == Side.East ? new Vector3(face, y, mid) : new Vector3(mid, y, face);
        }

        /// <summary>Unit vector from the wall into the room.</summary>
        public static Vector3 Inward(Side side)
        {
            switch (side)
            {
                case Side.West: return Vector3.right;
                case Side.East: return Vector3.left;
                case Side.South: return Vector3.forward;
                default: return Vector3.back;
            }
        }
    }

    /// <summary>
    /// Builds rooms from the sci-fi kit's 6 m floor, wall and roof modules, plus glowing door signs.
    /// Used by the Level 2 builder; the older builders place whole kit rooms instead.
    /// </summary>
    public static class RoomBuildUtils
    {
        public const float TIER_HEIGHT = 4f;          // kit wall height
        public const string FLOOR = "Floor_Squared_01_6x6";
        public const string ROOF = "Roof_Squared_01_6x6";
        public const string FLOOR_STRIP = "Floor_Third_01_Strip_2x6";
        public const string CORNER = "Wall_Simple_01_InvertCoin";
        private const float SIGN_PIXELS_PER_METER = 200f;

        /// <summary>
        /// Floor (optional), wall tiers from floorY up (one prefab per 4 m tier, bottom first) and roof.
        /// Cells in 'openings' are left out of the bottom tier (doorways) and get a floor strip under the wall.
        /// </summary>
        public static Transform BuildRoom(string name, Transform parent, RoomRect rect, float floorY, string[] tiers,
            IEnumerable<(Side side, int cell)> openings = null, bool floor = true, string roof = ROOF,
            HashSet<(int x, int z)> glassRoofCells = null)
        {
            var root = Group(name, parent);
            var open = new HashSet<(Side, int)>(openings ?? Enumerable.Empty<(Side, int)>());
            if (floor) BuildFloor(root, rect, floorY);
            for (int tier = 0; tier < tiers.Length; tier++)
            {
                BuildWalls(root, rect, floorY + tier * TIER_HEIGHT, tiers[tier], tier == 0 ? open : null);
            }
            if (roof != null) BuildRoof(root, rect, floorY + tiers.Length * TIER_HEIGHT, roof, glassRoofCells);
            foreach (var (side, cell) in open) PlaceFloorStrip(root, rect, side, cell, floorY);
            TameLights(root.gameObject);
            return root;
        }

        public static void BuildFloor(Transform parent, RoomRect rect, float y, string prefab = FLOOR,
            System.Func<int, int, bool> skip = null)
        {
            for (int ix = 0; ix < rect.cellsX; ix++)
            for (int iz = 0; iz < rect.cellsZ; iz++)
            {
                if (skip != null && skip(ix, iz)) continue;
                // Floor tiles span x -6..0, z 0..6 around their pivot.
                Place(prefab, parent, new Vector3(rect.x0 + (ix + 1) * SEGMENT, y, rect.z0 + iz * SEGMENT), 0f);
            }
        }

        public static void BuildRoof(Transform parent, RoomRect rect, float y, string prefab = ROOF,
            HashSet<(int x, int z)> glassCells = null)
        {
            for (int ix = 0; ix < rect.cellsX; ix++)
            for (int iz = 0; iz < rect.cellsZ; iz++)
            {
                string tile = glassCells != null && glassCells.Contains((ix, iz)) ? "Roof_Glass_01_6x6" : prefab;
                Place(tile, parent, new Vector3(rect.x0 + (ix + 1) * SEGMENT, y, rect.z0 + iz * SEGMENT), 0f);
            }
        }

        /// <summary>One ring of wall modules at height y. Cells in 'skip' are left open.</summary>
        public static void BuildWalls(Transform parent, RoomRect rect, float y, string prefab,
            HashSet<(Side, int)> skip = null, bool corners = true)
        {
            foreach (Side side in System.Enum.GetValues(typeof(Side)))
            {
                for (int cell = 0; cell < rect.Cells(side); cell++)
                {
                    if (skip != null && skip.Contains((side, cell))) continue;
                    PlaceWall(prefab, parent, rect, side, cell, y);
                }
            }
            if (corners) PlaceCorners(parent, rect, y);
        }

        /// <summary>
        /// The kit walls end in a bevel, which leaves a vertical slit at each inner corner; the kit's corner
        /// module fills it (placed like the corners of Simple_Room_01).
        /// </summary>
        public static void PlaceCorners(Transform parent, RoomRect rect, float y)
        {
            Place(CORNER, parent, new Vector3(rect.x0, y, rect.z0 - 2f), 0f);
            Place(CORNER, parent, new Vector3(rect.x0 - 2f, y, rect.Z1), 90f);
            Place(CORNER, parent, new Vector3(rect.X1, y, rect.Z1 + 2f), 180f);
            Place(CORNER, parent, new Vector3(rect.X1 + 2f, y, rect.z0), 270f);
        }

        /// <summary>A wall module filling one wall cell, inner face on the room side.</summary>
        public static GameObject PlaceWall(string prefab, Transform parent, RoomRect rect, Side side, int cell, float y,
            string name = null)
        {
            var (start, _) = rect.CellSpan(side, cell);
            float face = rect.InnerFace(side);
            // Kit walls at yaw 0 span z 0..6 from the pivot with their inner face at the pivot's x (a west wall).
            switch (side)
            {
                case Side.West: return Place(prefab, parent, new Vector3(face, y, start), 0f, name: name);
                case Side.East: return Place(prefab, parent, new Vector3(face, y, start + SEGMENT), 180f, name: name);
                case Side.South: return Place(prefab, parent, new Vector3(start + SEGMENT, y, face), 270f, name: name);
                default: return Place(prefab, parent, new Vector3(start, y, face), 90f, name: name);
            }
        }

        private static void PlaceFloorStrip(Transform parent, RoomRect rect, Side side, int cell, float y)
        {
            // The strip spans x -2..0, z 0..6 around its pivot at yaw 0; it fills the floor under a doorway.
            var (start, _) = rect.CellSpan(side, cell);
            float face = rect.InnerFace(side);
            switch (side)
            {
                case Side.West: Place(FLOOR_STRIP, parent, new Vector3(face, y, start), 0f); break;
                case Side.East: Place(FLOOR_STRIP, parent, new Vector3(face + 2f, y, start), 0f); break;
                // At yaw 90 the strip spans x 0..6, z 0..2 from its pivot.
                case Side.South: Place(FLOOR_STRIP, parent, new Vector3(start, y, face - 2f), 90f); break;
                default: Place(FLOOR_STRIP, parent, new Vector3(start, y, face), 90f); break;
            }
        }

        /// <summary>
        /// The kit modules carry many small point lights with soft shadows; dozens of shadowed lights blow
        /// URP's shadow budget. Keep their glow, drop the shadows and the tiny orange accent lights.
        /// </summary>
        public static void TameLights(GameObject root)
        {
            foreach (var light in root.GetComponentsInChildren<Light>(true))
            {
                light.shadows = LightShadows.None;
                if (light.name.StartsWith("Point light_Up") || light.name.StartsWith("Point light_Down"))
                {
                    light.gameObject.SetActive(false);
                }
            }
        }

        /// <summary>
        /// A large glowing sign (world-space text on a dark plate with a coloured border and a soft light)
        /// mounted flat on a wall. 'position' is the sign centre, 'facing' the direction it faces.
        /// </summary>
        public static GameObject BuildSign(string name, Transform parent, string text, Vector3 position, Vector3 facing,
            Color color, float width = 3.4f, float height = 0.9f, float fontSize = 120f)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(position, Quaternion.LookRotation(-facing));
            go.transform.localScale = Vector3.one / SIGN_PIXELS_PER_METER;
            go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(width, height) * SIGN_PIXELS_PER_METER;

            var border = UiBuildUtils.CreateImage("Border", go.transform, color);
            UiBuildUtils.Stretch(border.rectTransform);
            var plate = UiBuildUtils.CreateImage("Plate", go.transform, new Color(0.02f, 0.03f, 0.05f, 1f));
            UiBuildUtils.Stretch(plate.rectTransform, 6f);
            var label = UiBuildUtils.CreateText("Text", go.transform, text, fontSize, Color.Lerp(color, Color.white, 0.35f),
                TextAlignmentOptions.Center);
            label.fontStyle = FontStyles.Bold;
            label.characterSpacing = 8f;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            UiBuildUtils.Stretch(label.rectTransform, 14f);
            label.enableAutoSizing = true;                 // shrink long labels so they stay inside the plate
            label.fontSizeMax = fontSize;
            label.fontSizeMin = fontSize * 0.4f;

            var glow = CreatePointLight("SignGlow", go.transform, position + facing * 0.6f, color, 1.6f, 4.5f);
            glow.shadows = LightShadows.None;
            return go;
        }
    }
}
