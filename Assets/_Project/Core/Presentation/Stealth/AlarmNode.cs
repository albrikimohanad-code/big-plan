using UnityEngine;

namespace Core.Presentation
{
    /// <summary>
    /// Physical alarm bell/brazier node (Phase 5).
    /// Guards without a partner inside shout range run here (within AlarmSeekRadius = 35m) to ring it,
    /// broadcasting a real NoiseKind.Alarm pulse. Players can sabotage it contextually via [F].
    /// </summary>
    public sealed class AlarmNode : MonoBehaviour
    {
        public const float SabotageRange = 2.4f;
        public const float RingRange = 2.2f;
        public const float DefaultBroadcastRadius = 40.0f;
        public const float DefaultCooldownSeconds = 25.0f;

        public string AlarmLabel = "Village Bell";
        public float BroadcastRadius = DefaultBroadcastRadius;
        public bool IsSabotaged;
        public float CooldownRemaining;

        public bool IsUsable => !IsSabotaged && CooldownRemaining <= 0f;

        private void OnEnable()
        {
            StealthRegistry.RegisterAlarm(this);
        }

        private void OnDisable()
        {
            StealthRegistry.UnregisterAlarm(this);
        }

        private void Update()
        {
            if (CooldownRemaining > 0f)
            {
                CooldownRemaining -= Time.unscaledDeltaTime;
                if (CooldownRemaining < 0f) CooldownRemaining = 0f;
            }
        }

        public bool TrySabotage()
        {
            if (IsSabotaged) return false;
            IsSabotaged = true;
            CooldownRemaining = 0f;
            return true;
        }

        public void Repair()
        {
            IsSabotaged = false;
            CooldownRemaining = 0f;
        }

        public bool TryRing(SoundField soundField, int ringerCharIdx)
        {
            if (!IsUsable) return false;
            CooldownRemaining = DefaultCooldownSeconds;
            if (soundField != null)
            {
                soundField.EmitNoise(transform.position, BroadcastRadius, ringerCharIdx, NoiseKind.Alarm);
            }
            return true;
        }
    }
}
