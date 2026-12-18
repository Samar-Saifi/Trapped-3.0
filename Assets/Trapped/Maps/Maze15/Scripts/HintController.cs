using UnityEngine;

namespace Trapped.Gameplay
{
    public class HintController : MonoBehaviour
    {
        public float tier1Seconds = 75f;
        public float tier2Seconds = 150f;
        public int tier2FailThreshold = 3;
        public float tier3Seconds = 240f;

        float stagnationTimer;
        int currentTier;
        int failCount;

        public void ResetProgress(PhotoAnchorStation[] stations)
        {
            stagnationTimer = 0f;
            currentTier = 0;
            failCount = 0;
            ClearVisuals(stations);
        }

        public void RegisterFailure(PhotoAnchorStation target, PhotoInventory inventory)
        {
            failCount++;
            if (failCount >= tier2FailThreshold && currentTier < 2)
                ApplyTier(2, target, inventory);
        }

        public void Tick(float dt, PhotoAnchorStation nextRequired, PhotoInventory inventory)
        {
            if (nextRequired == null || nextRequired.IsSolved) return;
            stagnationTimer += dt;
            int desired = currentTier;
            if (stagnationTimer >= tier3Seconds) desired = Mathf.Max(desired, 3);
            else if (stagnationTimer >= tier2Seconds || failCount >= tier2FailThreshold) desired = Mathf.Max(desired, 2);
            else if (stagnationTimer >= tier1Seconds) desired = Mathf.Max(desired, 1);

            if (desired > currentTier)
                ApplyTier(desired, nextRequired, inventory);
        }

        public string RequestHint(PhotoAnchorStation nextRequired, PhotoInventory inventory)
        {
            int nextTier = Mathf.Clamp(currentTier + 1, 1, 3);
            ApplyTier(nextTier, nextRequired, inventory);
            if (nextRequired == null) return "Head north to the tower exit.";
            bool hasPrint = inventory != null && inventory.HasDiscovered(nextRequired.validPrintId);
            if (!hasPrint)
            {
                return nextTier switch
                {
                    1 => $"Find the photograph for {nextRequired.stageTitle}.",
                    2 => $"Compare the branch landmarks to locate the genuine {nextRequired.stageTitle} print.",
                    _ => $"Follow the main corridor branch toward {nextRequired.stageTitle}."
                };
            }
            return nextTier switch
            {
                1 => $"Equip your matching print (Tab) at {nextRequired.stageTitle}.",
                2 => $"Align the highlighted landmarks at {nextRequired.stageTitle} using step and rotation (Q/F).",
                _ => $"Stand in the lit viewing area in front of {nextRequired.stageTitle}."
            };
        }

        void ApplyTier(int tier, PhotoAnchorStation station, PhotoInventory inventory)
        {
            currentTier = tier;
            if (station == null) return;
            bool hasPrint = inventory != null && inventory.HasDiscovered(station.validPrintId);
            station.SetClueHighlight(tier >= 1);
            station.SetRegionHintVisible(tier >= 3 && hasPrint);
        }

        static void ClearVisuals(PhotoAnchorStation[] stations)
        {
            if (stations == null) return;
            for (int i = 0; i < stations.Length; i++)
            {
                if (stations[i] == null) continue;
                stations[i].SetClueHighlight(false);
                stations[i].SetRegionHintVisible(false);
            }
        }
    }
}
