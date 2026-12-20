using System.Collections.Generic;
using AetherBlade.Combat;
using NUnit.Framework;
using UnityEngine;

namespace AetherBlade.Tests
{
    public sealed class CombatTargetSelectorTests
    {
        private readonly List<GameObject> _createdObjects = new List<GameObject>();

        private sealed class FakeDamageable : IDamageable
        {
            public string DisplayName { get; set; } = "FakeTarget";
            public Transform LockOnPoint { get; set; }
            public bool CanTakeDamage { get; set; } = true;
            public void ApplyDamage(in DamageInfo info) { }
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _createdObjects.Count; i++)
            {
                if (_createdObjects[i] != null)
                {
                    Object.DestroyImmediate(_createdObjects[i]);
                }
            }
            _createdObjects.Clear();
        }

        [Test]
        public void ComputeTargetScore_PrefersForwardAlignedTarget_AtEqualDistance()
        {
            Vector3 origin = Vector3.zero;
            Vector3 forward = Vector3.forward;

            float frontScore = CombatTargetSelector.ComputeTargetScore(origin, forward, new Vector3(0.0f, 0.0f, 4.0f), 6.5f);
            float sideScore = CombatTargetSelector.ComputeTargetScore(origin, forward, new Vector3(4.0f, 0.0f, 0.0f), 6.5f);
            float behindScore = CombatTargetSelector.ComputeTargetScore(origin, forward, new Vector3(0.0f, 0.0f, -4.0f), 6.5f);

            Assert.That(frontScore, Is.LessThan(sideScore));
            Assert.That(sideScore, Is.LessThan(behindScore));
        }

        [Test]
        public void ComputeTargetScore_RejectsOutOfRangeOrOverlappingTargets()
        {
            float outOfRange = CombatTargetSelector.ComputeTargetScore(Vector3.zero, Vector3.forward, new Vector3(0.0f, 0.0f, 7.2f), 6.5f);
            float overlapping = CombatTargetSelector.ComputeTargetScore(Vector3.zero, Vector3.forward, new Vector3(0.0f, 0.0f, 0.01f), 6.5f);

            Assert.That(outOfRange, Is.EqualTo(float.MaxValue));
            Assert.That(overlapping, Is.EqualTo(float.MaxValue));
        }

        [Test]
        public void SelectBestAutoLockTarget_SkipsDeadAndOutOfRangeTargets_AndPicksBestValid()
        {
            FakeDamageable deadFront = CreateFakeTarget("DeadFront", new Vector3(0.0f, 0.0f, 2.0f), canTakeDamage: false);
            FakeDamageable farFront = CreateFakeTarget("FarFront", new Vector3(0.0f, 0.0f, 9.0f), canTakeDamage: true);
            FakeDamageable aliveSide = CreateFakeTarget("AliveSide", new Vector3(3.5f, 0.0f, 0.0f), canTakeDamage: true);
            FakeDamageable aliveFront = CreateFakeTarget("AliveFront", new Vector3(0.0f, 0.0f, 3.8f), canTakeDamage: true);

            var list = new List<IDamageable> { null, deadFront, farFront, aliveSide, aliveFront };

            IDamageable selected = CombatTargetSelector.SelectBestAutoLockTarget(list, Vector3.zero, Vector3.forward, 6.5f);

            Assert.That(selected, Is.SameAs(aliveFront));
        }

        [Test]
        public void SelectBestAutoLockTarget_ReturnsNullWhenNoValidCandidates()
        {
            var empty = new List<IDamageable>();
            Assert.That(CombatTargetSelector.SelectBestAutoLockTarget(empty, Vector3.zero, Vector3.forward, 6.5f), Is.Null);
            Assert.That(CombatTargetSelector.SelectBestAutoLockTarget(null, Vector3.zero, Vector3.forward, 6.5f), Is.Null);
        }

        [Test]
        public void ComputeClampedLungeSpeed_HandlesZeroAndNegativeInputsSafely()
        {
            Assert.That(CombatTargetSelector.ComputeClampedLungeSpeed(0.0f, 3.0f, 1.25f, 0.016f), Is.EqualTo(0.0f));
            Assert.That(CombatTargetSelector.ComputeClampedLungeSpeed(-2.0f, 3.0f, 1.25f, 0.016f), Is.EqualTo(0.0f));
            Assert.That(CombatTargetSelector.ComputeClampedLungeSpeed(5.0f, 1.20f, 1.25f, 0.016f), Is.EqualTo(0.0f));

            float clamped = CombatTargetSelector.ComputeClampedLungeSpeed(8.0f, 1.35f, 1.25f, 0.02f);
            Assert.That(clamped * 0.02f, Is.EqualTo(0.10f).Within(1e-4f));
        }

        private FakeDamageable CreateFakeTarget(string name, Vector3 pos, bool canTakeDamage)
        {
            var go = new GameObject(name);
            go.transform.position = pos;
            _createdObjects.Add(go);
            return new FakeDamageable
            {
                DisplayName = name,
                LockOnPoint = go.transform,
                CanTakeDamage = canTakeDamage,
            };
        }
    }
}
