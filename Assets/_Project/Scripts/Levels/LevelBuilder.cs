using System.Collections.Generic;
using UnityEngine;

namespace SpaceAdventure
{
    /// <summary>Everything LevelBuilder produced, so LevelManager can use it.</summary>
    public class BuiltLevel
    {
        public GameObject root;
        public Vector2 spawnPoint;
        public float goalY;
        public float totalHeight;
        public Vector3 beaconPosition;
        public List<Vector2> platformCenters = new List<Vector2>();
        public List<float> platformWidths = new List<float>();
    }

    /// <summary>
    /// Builds any zone from a LevelData asset. The same reusable recipe creates all 10 zones:
    /// start pad -> climbing platforms with coin arcs -> goal pad + beacon -> hazards from LevelData.
    /// A fixed random seed per level makes every layout repeatable.
    /// </summary>
    public static class LevelBuilder
    {
        public const float PlatformHeight = 0.5f;
        public const float PlayerHalfHeight = 0.55f;
        private const float SpawnMarginX = 6.6f;
        private const float SpawnMarginY = 3.55f;

        public static BuiltLevel Build(LevelData data, GameDatabase db, Transform parent)
        {
            BuiltLevel result = new BuiltLevel();
            GameObject root = new GameObject("LevelRoot - " + data.displayName);
            if (parent != null) root.transform.SetParent(parent, false);
            result.root = root;

            System.Random rng = new System.Random(data.seed + data.levelNumber * 7919);
            float gapBonus = Mathf.Min(0.8f, 0.08f * (data.levelNumber - 1));

            // 1. Start pad.
            CreatePlatform(root, db.platformPrefab, 0f, 0f, 9f, "StartPad");
            result.platformCenters.Add(new Vector2(0f, 0f));
            result.platformWidths.Add(9f);
            float previousX = 0f;
            float previousY = 0f;

            // 2. Climbing platforms + coin arcs.
            for (int i = 1; i <= data.platformCount; i++)
            {
                float gap = Range(rng, 3.1f, 3.6f) + gapBonus;
                float x = Mathf.Clamp(previousX + Range(rng, -4.6f, 4.6f), -SpawnMarginX, SpawnMarginX);
                float y = previousY + gap;
                float width = Range(rng, 3.0f, 4.5f);

                CreatePlatform(root, db.platformPrefab, x, y, width, "Platform_" + i);
                AddCoinsAlongArc(db, previousX, previousY, x, y, 3);
                result.platformCenters.Add(new Vector2(x, y));
                result.platformWidths.Add(width);

                previousX = x;
                previousY = y;
            }

            // 3. Goal pad + beacon.
            float goalGap = Range(rng, 3.2f, 3.6f) + gapBonus;
            float goalX = Mathf.Clamp(previousX * 0.4f, -4f, 4f);
            float goalY = previousY + goalGap;
            CreatePlatform(root, db.platformPrefab, goalX, goalY, 5.5f, "GoalPad");
            AddCoinsAlongArc(db, previousX, previousY, goalX, goalY, 3);
            result.platformCenters.Add(new Vector2(goalX, goalY));
            result.platformWidths.Add(5.5f);

            Vector3 beaconPosition = new Vector3(goalX, goalY + 1.35f, 0f);
            Object.Instantiate(db.beaconPrefab, beaconPosition, Quaternion.identity, root.transform).name = "GoalBeacon";
            result.beaconPosition = beaconPosition;
            result.goalY = beaconPosition.y;
            result.totalHeight = beaconPosition.y;

            // 4. Static hazards: mines and turrets placed around random platforms (never the start pad).
            List<int> candidates = new List<int>();
            for (int i = 1; i < result.platformCenters.Count; i++) candidates.Add(i);

            for (int m = 0; m < data.mineCount && candidates.Count > 0; m++)
            {
                int pick = candidates[rng.Next(candidates.Count)];
                Vector2 center = result.platformCenters[pick];
                float width = result.platformWidths[pick];
                float side = rng.Next(0, 2) == 0 ? -1f : 1f;
                Vector3 position = new Vector3(
                    Mathf.Clamp(center.x + side * (width * 0.5f + 1.15f), -8.5f, 8.5f),
                    center.y + 1.55f, 0f);
                Object.Instantiate(db.minePrefab, position, Quaternion.identity, root.transform).name = "SpaceMine_" + (m + 1);
            }

            List<int> turretCandidates = new List<int>();
            for (int i = 1; i < result.platformCenters.Count - 1; i++) turretCandidates.Add(i);
            for (int t = 0; t < data.turretCount && turretCandidates.Count > 0; t++)
            {
                int pickIndex = rng.Next(turretCandidates.Count);
                int pick = turretCandidates[pickIndex];
                turretCandidates.RemoveAt(pickIndex);
                Vector2 center = result.platformCenters[pick];
                float width = result.platformWidths[pick];
                float side = rng.Next(0, 2) == 0 ? -1f : 1f;
                Vector3 position = new Vector3(center.x + side * (width * 0.5f - 0.5f), center.y + 0.75f, 0f);
                Object.Instantiate(db.turretPrefab, position, Quaternion.identity, root.transform).name = "SentryTurret_" + (t + 1);
            }

            // 5. Patrol drones spread vertically across the climb.
            for (int d = 0; d < data.droneCount; d++)
            {
                float fraction = data.droneCount == 1 ? 0.55f : Mathf.Lerp(0.34f, 0.86f, (float)d / (data.droneCount - 1));
                float y = Mathf.Lerp(0f, result.totalHeight, fraction);
                Vector2 home = new Vector2(Range(rng, -2.5f, 2.5f), y);
                GameObject droneObject = Object.Instantiate(db.dronePrefab, home, Quaternion.identity, root.transform);
                droneObject.name = "PatrolDrone_" + (d + 1);
                PatrolDrone drone = droneObject.GetComponent<PatrolDrone>();
                if (drone != null) drone.Init(home, -6.5f, 6.5f);
            }

            // 6. Decorative stars (plain sprites, no physics).
            for (int s = 0; s < 40; s++)
            {
                GameObject star = new GameObject("Star_" + s);
                star.transform.SetParent(root.transform, false);
                star.transform.position = new Vector3(Range(rng, -10.5f, 10.5f), Range(rng, -2f, result.totalHeight + 8f), 0f);
                float scale = Range(rng, 0.7f, 1.9f);
                star.transform.localScale = new Vector3(scale, scale, 1f);
                SpriteRenderer sr = star.AddComponent<SpriteRenderer>();
                sr.sprite = db.starSprite;
                sr.sortingOrder = -5;
                float tint = Range(rng, 0f, 1f);
                sr.color = tint < 0.5f ? new Color(1f, 1f, 1f, 0.75f) : (tint < 0.8f ? new Color(0.6f, 0.85f, 1f, 0.8f) : new Color(1f, 0.75f, 0.9f, 0.8f));
            }

            result.spawnPoint = new Vector2(0f, PlatformHeight * 0.5f + PlayerHalfHeight + 0.05f);
            return result;
        }

        private static void CreatePlatform(GameObject root, GameObject platformPrefab, float x, float y, float width, string name)
        {
            GameObject platform = Object.Instantiate(platformPrefab, new Vector3(x, y, 0f), Quaternion.identity, root.transform);
            platform.name = name;
            SpriteRenderer sr = platform.GetComponent<SpriteRenderer>();
            if (sr != null)
            {
                sr.drawMode = SpriteDrawMode.Tiled;
                sr.size = new Vector2(width, PlatformHeight);
            }
            BoxCollider2D box = platform.GetComponent<BoxCollider2D>();
            if (box != null)
            {
                box.offset = Vector2.zero;
                box.size = new Vector2(width, PlatformHeight);
            }
        }

        private static void AddCoinsAlongArc(GameDatabase db, float x0, float y0, float x1, float y1, int count)
        {
            if (PoolManager.Instance == null || db.coinPrefab == null) return;
            for (int k = 1; k <= count; k++)
            {
                float t = (float)k / (count + 1);
                float x = Mathf.Lerp(x0, x1, t);
                float y = Mathf.Lerp(y0, y1, t) + 0.95f + Mathf.Sin(t * Mathf.PI) * 0.55f;
                PoolManager.Instance.Spawn(db.coinPrefab, new Vector3(x, y, 0f), Quaternion.identity);
            }
        }

        private static float Range(System.Random rng, float min, float max)
        {
            return min + (float)rng.NextDouble() * (max - min);
        }
    }
}
