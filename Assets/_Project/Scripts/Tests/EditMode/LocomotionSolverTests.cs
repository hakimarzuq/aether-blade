using AetherBlade.Movement;
using NUnit.Framework;
using UnityEngine;

namespace AetherBlade.Tests
{
    public sealed class LocomotionSolverTests
    {
        private LocomotionSolver _solver;

        [SetUp]
        public void SetUp()
        {
            _solver = new LocomotionSolver
            {
                WalkSpeed = 1.75f,
                HoverCruiseSpeed = 3.80f,
                SprintMaxSpeed = 7.40f,
                HoverMaxTier = 3.0f,
                Acceleration = 40.0f,
                SprintAcceleration = 25.0f,
                Deceleration = 20.0f,
                BrakeDeceleration = 30.0f,
                BrakeTriggerSpeedTier = 2.65f,
                BrakeTriggerMinSpeedRatio = 0.55f,
                BrakeCooldown = 0.65f,
            };
            _solver.Reset();
        }

        [Test]
        public void DiagonalInput_InDefaultWalkMode_ClampsToWalkSpeed_AndPreferRestIdle()
        {
            var input = new LocomotionStepInput
            {
                MoveInput = new Vector2(1.0f, 1.0f),
                CameraForwardXZ = Vector3.forward,
                CameraRightXZ = Vector3.right,
                CurrentFacingXZ = Vector3.forward,
                SprintHeld = false,
                UseHoverGlideMode = false,
            };

            LocomotionStepOutput last = default;
            for (int i = 0; i < 60; i++)
            {
                last = _solver.Step(in input, 1.0f / 60.0f);
            }

            Assert.That(last.HorizontalVelocity.y, Is.EqualTo(0.0f).Within(1e-5f));
            Assert.That(last.CurrentSpeed, Is.EqualTo(_solver.WalkSpeed).Within(0.05f));
            Assert.That(last.IsGroundedWalk, Is.True);
            Assert.That(last.IsSprinting, Is.False);
            Assert.That(last.PreferHoverIdle, Is.False);
        }

        [Test]
        public void ReleasingWalkInput_StaysGroundedRestIdle_WithoutTriggeringSprintBrake()
        {
            var walkInput = new LocomotionStepInput
            {
                MoveInput = new Vector2(0.0f, 1.0f),
                CameraForwardXZ = Vector3.forward,
                CameraRightXZ = Vector3.right,
                CurrentFacingXZ = Vector3.forward,
                SprintHeld = false,
                UseHoverGlideMode = false,
            };

            for (int i = 0; i < 60; i++)
            {
                _solver.Step(in walkInput, 1.0f / 60.0f);
            }

            var stopInput = new LocomotionStepInput
            {
                MoveInput = Vector2.zero,
                CameraForwardXZ = Vector3.forward,
                CameraRightXZ = Vector3.right,
                CurrentFacingXZ = Vector3.forward,
                SprintHeld = false,
                UseHoverGlideMode = false,
            };

            LocomotionStepOutput stopOut = default;
            for (int i = 0; i < 60; i++)
            {
                stopOut = _solver.Step(in stopInput, 1.0f / 60.0f);
                Assert.That(stopOut.TriggerBrake, Is.False);
            }

            Assert.That(stopOut.IsMoving, Is.False);
            Assert.That(stopOut.PreferHoverIdle, Is.False);
        }

        [Test]
        public void SprintHeld_TransitionsFromWalkIntoHoverFlightTierFour()
        {
            var input = new LocomotionStepInput
            {
                MoveInput = new Vector2(0.0f, 1.0f),
                CameraForwardXZ = Vector3.forward,
                CameraRightXZ = Vector3.right,
                CurrentFacingXZ = Vector3.forward,
                SprintHeld = true,
                UseHoverGlideMode = false,
            };

            LocomotionStepOutput last = default;
            for (int i = 0; i < 90; i++)
            {
                last = _solver.Step(in input, 1.0f / 60.0f);
            }

            Assert.That(last.HorizontalVelocity.y, Is.EqualTo(0.0f).Within(1e-5f));
            Assert.That(last.CurrentSpeed, Is.EqualTo(_solver.SprintMaxSpeed).Within(0.05f));
            Assert.That(last.SpeedTier, Is.GreaterThan(3.8f));
            Assert.That(last.IsSprinting, Is.True);
            Assert.That(last.IsGroundedWalk, Is.False);
        }

        [Test]
        public void ReleasingShiftWhileMoving_GlidesDownBeforeLandingInWalk()
        {
            var sprintInput = new LocomotionStepInput
            {
                MoveInput = new Vector2(0.0f, 1.0f),
                CameraForwardXZ = Vector3.forward,
                CameraRightXZ = Vector3.right,
                CurrentFacingXZ = Vector3.forward,
                SprintHeld = true,
                UseHoverGlideMode = false,
            };

            for (int i = 0; i < 90; i++)
            {
                _solver.Step(in sprintInput, 1.0f / 60.0f);
            }

            var walkInput = new LocomotionStepInput
            {
                MoveInput = new Vector2(0.0f, 1.0f),
                CameraForwardXZ = Vector3.forward,
                CameraRightXZ = Vector3.right,
                CurrentFacingXZ = Vector3.forward,
                SprintHeld = false,
                UseHoverGlideMode = false,
            };

            LocomotionStepOutput immediate = _solver.Step(in walkInput, 1.0f / 60.0f);
            Assert.That(immediate.IsGroundedWalk, Is.False);

            LocomotionStepOutput settled = default;
            for (int i = 0; i < 60; i++)
            {
                settled = _solver.Step(in walkInput, 1.0f / 60.0f);
            }

            Assert.That(settled.CurrentSpeed, Is.EqualTo(_solver.WalkSpeed).Within(0.05f));
            Assert.That(settled.IsGroundedWalk, Is.True);
        }

        [Test]
        public void TurningRightAndLeftInFlight_ProducesDirectionalBankingVector()
        {
            var turnRightInput = new LocomotionStepInput
            {
                MoveInput = new Vector2(1.0f, 0.0f),
                CameraForwardXZ = Vector3.forward,
                CameraRightXZ = Vector3.right,
                CurrentFacingXZ = Vector3.forward,
                SprintHeld = true,
                UseHoverGlideMode = false,
            };

            LocomotionStepOutput rightOut = default;
            for (int i = 0; i < 20; i++)
            {
                rightOut = _solver.Step(in turnRightInput, 1.0f / 60.0f);
            }
            Assert.That(rightOut.AnimMoveLocal.x, Is.GreaterThan(0.5f));

            _solver.Reset();
            var turnLeftInput = new LocomotionStepInput
            {
                MoveInput = new Vector2(-1.0f, 0.0f),
                CameraForwardXZ = Vector3.forward,
                CameraRightXZ = Vector3.right,
                CurrentFacingXZ = Vector3.forward,
                SprintHeld = true,
                UseHoverGlideMode = false,
            };

            LocomotionStepOutput leftOut = default;
            for (int i = 0; i < 20; i++)
            {
                leftOut = _solver.Step(in turnLeftInput, 1.0f / 60.0f);
            }
            Assert.That(leftOut.AnimMoveLocal.x, Is.LessThan(-0.5f));
        }

        [Test]
        public void ReleasingInputFromFullSprint_TriggersBrakeOnce_WithHasMoveInputFalse()
        {
            var sprintInput = new LocomotionStepInput
            {
                MoveInput = new Vector2(0.0f, 1.0f),
                CameraForwardXZ = Vector3.forward,
                CameraRightXZ = Vector3.right,
                CurrentFacingXZ = Vector3.forward,
                SprintHeld = true,
                UseHoverGlideMode = false,
            };

            for (int i = 0; i < 90; i++)
            {
                _solver.Step(in sprintInput, 1.0f / 60.0f);
            }

            var stopInput = new LocomotionStepInput
            {
                MoveInput = Vector2.zero,
                CameraForwardXZ = Vector3.forward,
                CameraRightXZ = Vector3.right,
                CurrentFacingXZ = Vector3.forward,
                SprintHeld = false,
                UseHoverGlideMode = false,
            };

            LocomotionStepOutput firstStop = _solver.Step(in stopInput, 1.0f / 60.0f);
            LocomotionStepOutput secondStop = _solver.Step(in stopInput, 1.0f / 60.0f);

            Assert.That(firstStop.TriggerBrake, Is.True);
            Assert.That(firstStop.HasMoveInput, Is.False);
            Assert.That(secondStop.TriggerBrake, Is.False);
            Assert.That(secondStop.HasMoveInput, Is.False);
        }

        [Test]
        public void AltHoverGlideMode_UsesHoverCruiseSpeedAndHoverIdle()
        {
            var hoverInput = new LocomotionStepInput
            {
                MoveInput = new Vector2(0.0f, 1.0f),
                CameraForwardXZ = Vector3.forward,
                CameraRightXZ = Vector3.right,
                CurrentFacingXZ = Vector3.forward,
                SprintHeld = false,
                UseHoverGlideMode = true,
            };

            LocomotionStepOutput last = default;
            for (int i = 0; i < 90; i++)
            {
                last = _solver.Step(in hoverInput, 1.0f / 60.0f);
            }

            Assert.That(last.CurrentSpeed, Is.EqualTo(_solver.HoverCruiseSpeed).Within(0.05f));
            Assert.That(last.SpeedTier, Is.EqualTo(_solver.HoverMaxTier).Within(0.05f));
            Assert.That(last.IsGroundedWalk, Is.False);
            Assert.That(last.PreferHoverIdle, Is.True);
        }

        [Test]
        public void RapidReverseInFlight_PreservesUnitRing_WithoutOriginCollapse()
        {
            var forward = new LocomotionStepInput
            {
                MoveInput = new Vector2(0.0f, 1.0f),
                CameraForwardXZ = Vector3.forward,
                CameraRightXZ = Vector3.right,
                CurrentFacingXZ = Vector3.forward,
                SprintHeld = true,
                UseHoverGlideMode = false,
            };

            for (int i = 0; i < 20; i++)
            {
                _solver.Step(in forward, 1.0f / 60.0f);
            }

            var reverse = new LocomotionStepInput
            {
                MoveInput = new Vector2(0.0f, -1.0f),
                CameraForwardXZ = Vector3.forward,
                CameraRightXZ = Vector3.right,
                CurrentFacingXZ = Vector3.forward,
                SprintHeld = true,
                UseHoverGlideMode = false,
            };

            for (int i = 0; i < 25; i++)
            {
                LocomotionStepOutput step = _solver.Step(in reverse, 1.0f / 60.0f);
                Assert.That(step.AnimMoveLocal.magnitude, Is.GreaterThanOrEqualTo(0.65f));
            }
        }
    }
}
