using System.Collections.Generic;
using UnityEngine;

namespace AetherBlade.Combat
{
    public readonly struct DamageInfo
    {
        public readonly float Amount;
        public readonly Vector3 HitPoint;
        public readonly Vector3 HitNormal;
        public readonly Vector3 ImpulseDirection;
        public readonly Vector3 SlashTangent;
        public readonly float KnockbackDistance;
        public readonly float HitstopDuration;
        public readonly string MoveId;
        public readonly bool IsFinisher;

        public DamageInfo(
            float amount,
            Vector3 hitPoint,
            Vector3 hitNormal,
            Vector3 impulseDirection,
            float hitstopDuration,
            string moveId,
            bool isFinisher,
            Vector3 slashTangent = default,
            float knockbackDistance = 0.16f)
        {
            Amount = amount;
            HitPoint = hitPoint;
            HitNormal = hitNormal;
            ImpulseDirection = impulseDirection;
            SlashTangent = slashTangent.sqrMagnitude > 1e-4f ? slashTangent.normalized : impulseDirection;
            KnockbackDistance = Mathf.Max(0.0f, knockbackDistance);
            HitstopDuration = hitstopDuration;
            MoveId = moveId;
            IsFinisher = isFinisher;
        }
    }

    public interface IDamageable
    {
        bool CanTakeDamage { get; }
        Transform LockOnPoint { get; }
        string DisplayName { get; }
        void ApplyDamage(in DamageInfo info);
    }

    /// <summary>
    /// Zero-allocation registry of active lock-on / combat targets in the scene.
    /// </summary>
    public static class CombatTargetRegistry
    {
        private static readonly List<IDamageable> s_Targets = new List<IDamageable>(16);

        public static IReadOnlyList<IDamageable> ActiveTargets => s_Targets;

        public static void Register(IDamageable target)
        {
            if (target != null && !s_Targets.Contains(target))
            {
                s_Targets.Add(target);
            }
        }

        public static void Unregister(IDamageable target)
        {
            if (target != null)
            {
                s_Targets.Remove(target);
            }
        }
    }
}
