using AetherBlade.Combat;
using NUnit.Framework;

namespace AetherBlade.Tests
{
    public sealed class CombatComboSolverTests
    {
        private CombatComboSolver _solver;
        private CombatMoveSpec[] _chain;

        [SetUp]
        public void SetUp()
        {
            _chain = new[]
            {
                new CombatMoveSpec(1.00f, 0.22f, 0.56f, 0.72f, 0.30f, 0.58f, 0.75f, 0.22f, 0.52f, 0.38f, true, 0.28f, 0.60f),
                new CombatMoveSpec(1.00f, 0.20f, 0.52f, 0.68f, 0.26f, 0.54f, 0.90f, 0.18f, 0.46f, 0.33f, true, 0.24f, 0.58f),
                new CombatMoveSpec(1.20f, 0.50f, 0.82f, 0.74f, 0.22f, 0.56f, 1.25f, 0.15f, 0.50f, 0.36f, true, 0.18f, 0.58f),
            };
            _solver = new CombatComboSolver();
            _solver.SetComboChain(_chain);
        }

        [Test]
        public void BufferedInput_BranchesThroughFullThreeHitCombo_AndEndsCleanly()
        {
            // Hit 1 start
            CombatStepOutput o = _solver.Step(new CombatStepInput { AttackPressed = true }, 0.016f);
            Assert.That(o.IsAttacking, Is.True);
            Assert.That(o.ActiveMoveIndex, Is.EqualTo(0));
            Assert.That(o.StartedMoveThisStep, Is.True);

            // Advance into ComboBufferStart (t=0.35), press Attack to buffer Hit 2
            AdvanceSteps(21, new CombatStepInput(), 0.016f);
            o = _solver.Step(new CombatStepInput { AttackPressed = true }, 0.016f);
            Assert.That(o.ActiveMoveIndex, Is.EqualTo(0));
            Assert.That(o.HasBufferedNextAttack, Is.True);

            // Advance past ComboBranchTime (0.56) -> must auto-branch to Hit 2
            bool branchedToHit2 = false;
            for (int i = 0; i < 25; i++)
            {
                o = _solver.Step(new CombatStepInput(), 0.016f);
                if (o.StartedMoveThisStep && o.ActiveMoveIndex == 1)
                {
                    branchedToHit2 = true;
                    break;
                }
            }
            Assert.That(branchedToHit2, Is.True);

            // Buffer Hit 3 inside Hit 2 buffer window
            AdvanceSteps(18, new CombatStepInput(), 0.016f);
            _solver.Step(new CombatStepInput { AttackPressed = true }, 0.016f);

            bool branchedToHit3 = false;
            for (int i = 0; i < 25; i++)
            {
                o = _solver.Step(new CombatStepInput(), 0.016f);
                if (o.StartedMoveThisStep && o.ActiveMoveIndex == 2)
                {
                    branchedToHit3 = true;
                    break;
                }
            }
            Assert.That(branchedToHit3, Is.True);

            // Let Finisher complete naturally
            bool ended = false;
            for (int i = 0; i < 100; i++)
            {
                o = _solver.Step(new CombatStepInput(), 0.016f);
                if (o.EndedAttackThisStep)
                {
                    ended = true;
                    break;
                }
            }
            Assert.That(ended, Is.True);
            Assert.That(_solver.IsAttacking, Is.False);
        }

        [Test]
        public void MovementInput_CancelsRecoveryOnlyAfterMoveCancelTime()
        {
            _solver.Step(new CombatStepInput { AttackPressed = true }, 0.016f);

            // Hold move input during active/early window (0..0.60s) -> must NOT cancel
            for (int i = 0; i < 35; i++)
            {
                CombatStepOutput o = _solver.Step(new CombatStepInput { HasMoveInput = true }, 0.016f);
                Assert.That(o.CancelledToMoveThisStep, Is.False);
                Assert.That(o.IsAttacking, Is.True);
            }

            // Continue past MoveCancelTime (0.72) -> must cancel cleanly
            bool cancelled = false;
            for (int i = 0; i < 20; i++)
            {
                CombatStepOutput o = _solver.Step(new CombatStepInput { HasMoveInput = true }, 0.016f);
                if (o.CancelledToMoveThisStep)
                {
                    cancelled = true;
                    break;
                }
            }
            Assert.That(cancelled, Is.True);
            Assert.That(_solver.IsAttacking, Is.False);
        }

        [Test]
        public void SlashVfxTrigger_FiresExactlyOncePerSwing_AndLungeIntegratesAccurately()
        {
            _solver.Step(new CombatStepInput { AttackPressed = true }, 0.01f);

            int vfxCount = 0;
            float totalLunge = 0.0f;
            const float dt = 0.005f;
            for (int i = 0; i < 220; i++)
            {
                CombatStepOutput o = _solver.Step(new CombatStepInput(), dt);
                if (o.TriggerSlashVfxThisStep) vfxCount++;
                totalLunge += o.ForwardLungeSpeed * dt;
                if (o.EndedAttackThisStep) break;
            }

            Assert.That(vfxCount, Is.EqualTo(1));
            Assert.That(totalLunge, Is.EqualTo(0.75f).Within(0.03f));
        }

        [Test]
        public void ClampedLungeSpeed_StopsAtIdealStrikeDistance_AndNeverOvershoots()
        {
            // Already at or closer than ideal strike distance (1.25m) -> 0 speed (anti-overshoot!)
            Assert.That(AeronCombatController.ComputeClampedLungeSpeed(4.0f, 1.25f, 1.25f, 0.016f), Is.EqualTo(0.0f));
            Assert.That(AeronCombatController.ComputeClampedLungeSpeed(4.0f, 0.85f, 1.25f, 0.016f), Is.EqualTo(0.0f));

            // Farther than ideal strike distance -> gap-close cleanly without overshooting in one step
            float closeSpeed = AeronCombatController.ComputeClampedLungeSpeed(6.0f, 1.30f, 1.25f, 0.016f);
            Assert.That(closeSpeed * 0.016f, Is.EqualTo(0.05f).Within(1e-4f));

            // Plenty of gap -> preserves full raw lunge speed
            float fullSpeed = AeronCombatController.ComputeClampedLungeSpeed(4.0f, 3.00f, 1.25f, 0.016f);
            Assert.That(fullSpeed, Is.EqualTo(4.0f).Within(1e-4f));
        }

        private void AdvanceSteps(int count, CombatStepInput input, float dt)
        {
            for (int i = 0; i < count; i++)
            {
                _solver.Step(in input, dt);
            }
        }
    }
}
