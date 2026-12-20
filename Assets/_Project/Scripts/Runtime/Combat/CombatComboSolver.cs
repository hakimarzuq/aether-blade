using System;
using UnityEngine;

namespace AetherBlade.Combat
{
    public enum CombatPhase
    {
        Idle = 0,
        Windup = 1,
        Active = 2,
        ComboWindow = 3,
        Recovery = 4,
    }

    public struct CombatStepInput
    {
        public bool AttackPressed;
        public bool HasMoveInput;
        public bool SprintHeld;
    }

    public struct CombatStepOutput
    {
        public bool IsAttacking;
        public int ActiveMoveIndex;
        public float NormalizedTime;
        public CombatPhase Phase;
        public bool StartedMoveThisStep;
        public bool EndedAttackThisStep;
        public bool CancelledToMoveThisStep;
        public bool TriggerSlashVfxThisStep;
        public bool IsHitboxActive;
        public bool IsTrailActive;
        public bool HasBufferedNextAttack;
        public float ForwardLungeSpeed;
    }

    /// <summary>
    /// Pure C# combat combo state machine with input buffering, exact normalized timing windows,
    /// bell-curved forward lunge speed, recovery move-cancel, and one-shot VFX trigger emission.
    /// Zero allocations per step.
    /// </summary>
    public sealed class CombatComboSolver
    {
        private CombatMoveSpec[] _moves = Array.Empty<CombatMoveSpec>();
        private int _activeIndex = -1;
        private float _elapsed;
        private bool _nextAttackBuffered;
        private bool _vfxFiredForCurrentMove;

        public bool IsAttacking => _activeIndex >= 0;
        public int ActiveMoveIndex => _activeIndex;

        public void SetComboChain(CombatMoveSpec[] moves)
        {
            _moves = moves ?? Array.Empty<CombatMoveSpec>();
            Reset();
        }

        public void Reset()
        {
            _activeIndex = -1;
            _elapsed = 0.0f;
            _nextAttackBuffered = false;
            _vfxFiredForCurrentMove = false;
        }

        public CombatStepOutput Step(in CombatStepInput input, float dt)
        {
            dt = Mathf.Max(0.0f, dt);
            var output = new CombatStepOutput { ActiveMoveIndex = -1 };

            if (_moves.Length == 0)
            {
                return output;
            }

            // Start combo from Idle
            if (_activeIndex < 0)
            {
                if (input.AttackPressed)
                {
                    StartMove(0, ref output);
                }
                return output;
            }

            CombatMoveSpec cur = _moves[_activeIndex];
            _elapsed += dt;
            float normT = Mathf.Clamp01(_elapsed / cur.EffectiveDuration);

            // Buffer next combo hit once inside buffer window
            bool hasNextInChain = _activeIndex + 1 < _moves.Length;
            if (input.AttackPressed && hasNextInChain && normT >= cur.ComboBufferStart)
            {
                _nextAttackBuffered = true;
            }

            // Branch immediately to next combo hit at ComboBranchTime
            if (_nextAttackBuffered && hasNextInChain && normT >= cur.ComboBranchTime)
            {
                StartMove(_activeIndex + 1, ref output);
                return output;
            }

            // Allow responsive recovery cancel into Always-Hover WASD after MoveCancelTime
            if ((input.HasMoveInput || input.SprintHeld) && normT >= cur.MoveCancelTime)
            {
                Reset();
                output.EndedAttackThisStep = true;
                output.CancelledToMoveThisStep = true;
                return output;
            }

            // Natural completion of animation
            if (_elapsed >= cur.EffectiveDuration)
            {
                Reset();
                output.EndedAttackThisStep = true;
                return output;
            }

            FillActiveOutput(cur, normT, ref output);
            return output;
        }

        private void StartMove(int index, ref CombatStepOutput output)
        {
            _activeIndex = index;
            _elapsed = 0.0f;
            _nextAttackBuffered = false;
            _vfxFiredForCurrentMove = false;
            output.StartedMoveThisStep = true;

            FillActiveOutput(_moves[_activeIndex], 0.0f, ref output);
        }

        private void FillActiveOutput(in CombatMoveSpec spec, float normT, ref CombatStepOutput output)
        {
            output.IsAttacking = true;
            output.ActiveMoveIndex = _activeIndex;
            output.NormalizedTime = normT;
            output.HasBufferedNextAttack = _nextAttackBuffered;
            output.IsHitboxActive = normT >= spec.HitboxStart && normT <= spec.HitboxEnd;
            output.IsTrailActive = spec.UseBladeTrail && normT >= spec.TrailStart && normT <= spec.TrailEnd;

            if (!_vfxFiredForCurrentMove && normT >= spec.VfxTriggerTime)
            {
                _vfxFiredForCurrentMove = true;
                output.TriggerSlashVfxThisStep = true;
            }

            // Smooth sinusoidal bell curve whose integral over [LungeStart..LungeEnd] equals ForwardLungeDistance
            if (spec.ForwardLungeDistance > 1e-4f && normT >= spec.LungeStart && normT <= spec.LungeEnd)
            {
                float spanT = Mathf.Max(0.01f, spec.LungeEnd - spec.LungeStart);
                float spanSec = spanT * spec.EffectiveDuration;
                float u = Mathf.Clamp01((normT - spec.LungeStart) / spanT);
                float bell = Mathf.Sin(Mathf.PI * u);
                // integral_0^1 sin(pi*u) du = 2/pi => peakSpeed = (pi/2) * distance / spanSec
                output.ForwardLungeSpeed = (Mathf.PI * 0.5f) * (spec.ForwardLungeDistance / spanSec) * bell;
            }

            if (normT < spec.HitboxStart)
            {
                output.Phase = CombatPhase.Windup;
            }
            else if (normT <= spec.HitboxEnd)
            {
                output.Phase = CombatPhase.Active;
            }
            else if (normT < spec.MoveCancelTime)
            {
                output.Phase = CombatPhase.ComboWindow;
            }
            else
            {
                output.Phase = CombatPhase.Recovery;
            }
        }
    }
}
