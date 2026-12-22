using System.Collections.Generic;
using Duckov.Buildings;
using Duckov.Quests;
using UnityEngine;

namespace DailyQuestMod.Integration
{
    public static class TrophyIntegration
    {
        private static DailyQuestGiver giver;
        private static InteractableBase host;
        private static bool previousGrouping;

        public static bool IsIntegrated() => giver != null && host != null;
        public static DailyQuestGiver GetDailyQuestGiver() => giver;

        public static void IntegrateWithTrophy()
        {
            if (IsIntegrated()) return;
            ResetIntegration();
            foreach (var building in Object.FindObjectsOfType<Building>())
            {
                if (building.ID != "DemoTrophy") continue;
                // The building has its own quest giver and collider on a child.
                // Add a secondary choice to that existing interaction group.
                var quest = building.GetComponentInChildren<QuestGiver>(true);
                if (quest == null) continue;
                host = quest;
                previousGrouping = host.interactableGroup;
                var go = new GameObject("DailyQuestChoice");
                go.transform.SetParent(host.transform, false);
                giver = go.AddComponent<DailyQuestGiver>();
                giver.interactMarkerOffset = host.interactMarkerOffset;
                giver.MarkerActive = false;
                if (host.otherInterablesInGroup == null)
                    host.otherInterablesInGroup = new List<InteractableBase>();
                host.otherInterablesInGroup.Add(giver);
                host.interactableGroup = true;
                return;
            }
        }

        public static void ResetIntegration()
        {
            if (host != null && host.otherInterablesInGroup != null)
            {
                host.otherInterablesInGroup.Remove(giver);
                if (host.otherInterablesInGroup.Count == 0) host.interactableGroup = previousGrouping;
            }
            if (giver != null) Object.Destroy(giver.gameObject);
            giver = null;
            host = null;
        }
    }
}
