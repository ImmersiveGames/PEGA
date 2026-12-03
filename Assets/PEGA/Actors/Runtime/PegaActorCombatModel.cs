using System;

namespace PEGA.Actors.Runtime
{
    public enum PegaActorCombatOutcome
    {
        IgnoredUnavailable = 0,
        IgnoredIncapacitated = 10,
        IgnoredProtected = 20,
        KnockbackOnly = 30,
        Incapacitated = 40
    }

    /// <summary>
    /// Framework-independent combat state and rules for one Actor occurrence.
    /// It contains no Unity objects so the threshold and recovery rules remain reusable.
    /// </summary>
    public sealed class PegaActorCombatModel
    {
        private readonly int _attackCapacity;
        private readonly int _resistance;
        private readonly double _incapacitationDurationSeconds;
        private readonly double _recoveryProtectionDurationSeconds;
        private double _incapacitatedUntilSeconds;
        private double _protectedUntilSeconds;

        public PegaActorCombatModel(
            int attackCapacity,
            int resistance,
            double incapacitationDurationSeconds,
            double recoveryProtectionDurationSeconds)
        {
            if (attackCapacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(attackCapacity));
            }

            if (resistance < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(resistance));
            }

            if (!IsPositiveFinite(incapacitationDurationSeconds))
            {
                throw new ArgumentOutOfRangeException(nameof(incapacitationDurationSeconds));
            }

            if (!IsNonNegativeFinite(recoveryProtectionDurationSeconds))
            {
                throw new ArgumentOutOfRangeException(nameof(recoveryProtectionDurationSeconds));
            }

            _attackCapacity = attackCapacity;
            _resistance = resistance;
            _incapacitationDurationSeconds = incapacitationDurationSeconds;
            _recoveryProtectionDurationSeconds = recoveryProtectionDurationSeconds;
        }

        public int AttackCapacity => _attackCapacity;
        public int Resistance => _resistance;
        public bool IsIncapacitated { get; private set; }
        public bool CanAct => !IsIncapacitated;

        public bool IsAttackProtected(double nowSeconds) =>
            IsFinite(nowSeconds) && nowSeconds < _protectedUntilSeconds;

        public PegaActorCombatOutcome ReceiveAttack(
            PegaActorCombatModel attacker,
            double nowSeconds)
        {
            if (attacker == null || !IsFinite(nowSeconds))
            {
                return PegaActorCombatOutcome.IgnoredUnavailable;
            }

            Tick(nowSeconds);
            attacker.Tick(nowSeconds);

            if (attacker.IsIncapacitated)
            {
                return PegaActorCombatOutcome.IgnoredUnavailable;
            }

            if (IsIncapacitated)
            {
                return PegaActorCombatOutcome.IgnoredIncapacitated;
            }

            if (IsAttackProtected(nowSeconds))
            {
                return PegaActorCombatOutcome.IgnoredProtected;
            }

            if (attacker.AttackCapacity < Resistance)
            {
                return PegaActorCombatOutcome.KnockbackOnly;
            }

            IsIncapacitated = true;
            _incapacitatedUntilSeconds = nowSeconds + _incapacitationDurationSeconds;
            return PegaActorCombatOutcome.Incapacitated;
        }

        public void Tick(double nowSeconds)
        {
            if (!IsFinite(nowSeconds) || !IsIncapacitated || nowSeconds < _incapacitatedUntilSeconds)
            {
                return;
            }

            IsIncapacitated = false;
            _protectedUntilSeconds = Math.Max(
                _protectedUntilSeconds,
                _incapacitatedUntilSeconds + _recoveryProtectionDurationSeconds);
            _incapacitatedUntilSeconds = 0d;
        }

        public static bool TryAssist(
            PegaActorCombatModel helper,
            PegaActorCombatModel target,
            bool sameAssistGroup,
            double nowSeconds)
        {
            if (helper == null || target == null || ReferenceEquals(helper, target) ||
                !sameAssistGroup || !IsFinite(nowSeconds))
            {
                return false;
            }

            helper.Tick(nowSeconds);
            target.Tick(nowSeconds);
            if (helper.IsIncapacitated || !target.IsIncapacitated)
            {
                return false;
            }

            target.IsIncapacitated = false;
            target._protectedUntilSeconds = Math.Max(
                target._protectedUntilSeconds,
                nowSeconds + target._recoveryProtectionDurationSeconds);
            target._incapacitatedUntilSeconds = 0d;
            helper._protectedUntilSeconds = Math.Max(
                helper._protectedUntilSeconds,
                nowSeconds + helper._recoveryProtectionDurationSeconds);
            return true;
        }

        private static bool IsPositiveFinite(double value) => value > 0d && IsFinite(value);
        private static bool IsNonNegativeFinite(double value) => value >= 0d && IsFinite(value);
        private static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
    }
}
