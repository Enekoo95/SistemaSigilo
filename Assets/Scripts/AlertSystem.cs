using System.Collections.Generic;
using UnityEngine;

namespace StealthAI.AI
{
    /// <summary>
    /// Multi-agent communication system.
    /// When one guard detects the player, it broadcasts to all other guards.
    /// </summary>
    public class AlertSystem : MonoBehaviour
    {
        public static AlertSystem Instance { get; private set; }

        [Header("Alert Settings")]
        public float alertRadius = 50f; // Unlimited for this demo
        public bool globalAlert = true;  // True = all guards alerted regardless of distance

        private List<GuardController> registeredGuards = new List<GuardController>();

        public event System.Action<GuardController, Vector3> OnAlertBroadcast;

        void Awake()
        {
            if (Instance == null) Instance = this;
            else Destroy(gameObject);
        }

        public void RegisterGuard(GuardController guard)
        {
            if (!registeredGuards.Contains(guard))
            {
                registeredGuards.Add(guard);
            }
        }

        public void UnregisterGuard(GuardController guard)
        {
            registeredGuards.Remove(guard);
        }

        public void BroadcastAlert(GuardController sender, Vector3 playerPosition)
        {
            Debug.Log($"[AlertSystem]  ALERT broadcast by '{sender.name}' at position {playerPosition}");
            OnAlertBroadcast?.Invoke(sender, playerPosition);

            foreach (var guard in registeredGuards)
            {
                if (guard == sender) continue;

                float dist = Vector3.Distance(sender.transform.position, guard.transform.position);
                if (globalAlert || dist <= alertRadius)
                {
                    guard.ReceiveAlert(playerPosition);
                }
            }
        }

        public int AlertedGuardCount()
        {
            int count = 0;
            foreach (var g in registeredGuards)
                if (g.IsAlerted) count++;
            return count;
        }

        public List<GuardController> GetAllGuards() => registeredGuards;
    }
}