using System.Collections.Generic;
using UnityEngine;

namespace AetherBlade.Combat
{
    /// <summary>
    /// Pure, unit-testable combat target acquisition and anti-overshoot lunge math.
    /// Separates auto-lock scoring from <see cref="AeronCombatController"/> orchestration.
    /// </summary>
    public static class CombatTargetSelector
    {
        public const float DefaultAnglePenaltyWeight = 1.35f;
        public const float MinTargetDistance = 0.05f;
        public const float MinIdealStrikeDistance = 0.25f;

        /// <summary>
        /// Returns true when the target is alive, damageable, and exposes a valid lock-on anchor.
        /// </summary>
        public static bool IsValidTarget(IDamageable target)
        {
            return target != null && target.CanTakeDamage && target.LockOnPoint != null;
        }

        /// <summary>
        /// Evaluates a single candidate position on the XZ plane. Lower scores are preferred;
        /// returns <see cref="float.MaxValue"/> if outside <paramref name="maxRange"/> or degenerate.
        /// </summary>
        public static float ComputeTargetScore(
            Vector3 originPosition,
            Vector3 referenceForwardXZ,
            Vector3 targetPosition,
            float maxRange,
            float anglePenaltyWeight = DefaultAnglePenaltyWeight)
        {
            Vector3 delta = targetPosition - originPosition;
            delta.y = 0.0f;
            float distance = delta.magnitude;
            if (distance > maxRange || distance < MinTargetDistance)
            {
                return float.MaxValue;
            }

            Vector3 fwd = referenceForwardXZ;
            fwd.y = 0.0f;
            fwd = fwd.sqrMagnitude > 1e-5f ? fwd.normalized : Vector3.forward;

            float dot = Vector3.Dot(fwd, delta / distance);
            float anglePenalty = (1.0f - dot) * Mathf.Max(0.0f, anglePenaltyWeight);
            return distance + anglePenalty;
        }

        /// <summary>
        /// Selects the best damageable target within <paramref name="maxRange"/> combining horizontal distance
        /// with a mild preference for targets aligned with <paramref name="referenceForwardXZ"/>.
        /// </summary>
        public static IDamageable SelectBestAutoLockTarget(
            IReadOnlyList<IDamageable> candidates,
            Vector3 originPosition,
            Vector3 referenceForwardXZ,
            float maxRange,
            float anglePenaltyWeight = DefaultAnglePenaltyWeight)
        {
            if (candidates == null || candidates.Count == 0 || maxRange <= MinTargetDistance)
            {
                return null;
            }

            Vector3 normalizedForward = referenceForwardXZ;
            normalizedForward.y = 0.0f;
            normalizedForward = normalizedForward.sqrMagnitude > 1e-5f ? normalizedForward.normalized : Vector3.forward;

            IDamageable best = null;
            float bestScore = float.MaxValue;

            for (int i = 0; i < candidates.Count; i++)
            {
                IDamageable candidate = candidates[i];
                if (!IsValidTarget(candidate))
                {
                    continue;
                }

                float score = ComputeTargetScore(
                    originPosition,
                    normalizedForward,
                    candidate.LockOnPoint.position,
                    maxRange,
                    anglePenaltyWeight);

                if (score < bestScore)
                {
                    bestScore = score;
                    best = candidate;
                }
            }

            return best;
        }

        /// <summary>
        /// Pure anti-overshoot lunge clamp: halts forward lunge once within <paramref name="idealStrikeDistance"/>
        /// and caps per-frame speed so Aeron closes the gap cleanly without sliding past the enemy.
        /// </summary>
        public static float ComputeClampedLungeSpeed(
            float rawLungeSpeed,
            float distanceToTarget,
            float idealStrikeDistance,
            float dt)
        {
            if (rawLungeSpeed <= 0.0f)
            {
                return 0.0f;
            }

            float remainingGap = distanceToTarget - Mathf.Max(MinIdealStrikeDistance, idealStrikeDistance);
            if (remainingGap <= 0.0f)
            {
                return 0.0f;
            }

            if (dt <= 1e-5f)
            {
                return rawLungeSpeed;
            }

            return Mathf.Min(rawLungeSpeed, remainingGap / dt);
        }
    }
}
