using System.Collections.Generic;
using UnityEngine;

namespace StealthAI.AI
{

    public class Blackboard
    {
        private Dictionary<string, object> data = new Dictionary<string, object>();

        public void Set<T>(string key, T value) => data[key] = value;

        public T Get<T>(string key, T defaultValue = default)
        {
            if (data.TryGetValue(key, out object val) && val is T typed)
                return typed;
            return defaultValue;
        }

        public bool Has(string key) => data.ContainsKey(key);
        public void Remove(string key) => data.Remove(key);
        public void Clear() => data.Clear();
    }


    public static class BBKey
    {
        // Patrol
        public const string PatrolPoints = "patrol_points";
        public const string PatrolIndex = "patrol_index";
        public const string PatrolWaitTime = "patrol_wait_time";
        public const string PatrolWaitTimer = "patrol_wait_timer";

        // Detection
        public const string PlayerTransform = "player_transform";
        public const string LastKnownPosition = "last_known_position";
        public const string PlayerDetected = "player_detected";
        public const string AlertReceived = "alert_received";
        public const string AlertPosition = "alert_position";
        public const string SuspicionLevel = "suspicion_level";

        // Navigation
        public const string CurrentPath = "current_path";
        public const string PathIndex = "path_index";
        public const string MoveTarget = "move_target";

        // State
        public const string CurrentState = "current_state";
        public const string AttackCooldown = "attack_cooldown";
        public const string SearchTimer = "search_timer";
        public const string GuardId = "guard_id";
    }
}