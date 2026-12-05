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

    public enum PegaActorCombatPhase
    {
        Unavailable = 0,
        Active = 10,
        Knockdown = 20,
        Incapacitated = 30,
        Recovery = 40,
        InCustody = 50
    }

    /// <summary>
    /// Framework-independent combat state and rules for one Actor occurrence.
    /// Gameplay phases are authoritative here; animation is presentation only.
    /// </summary>
    public sealed class PegaActorCombatModel
    {
        private readonly int _attackCapacity;
        private readonly int _resistance;
        private readonly double _recoveryProtectionDurationSeconds;
        private double _protectedUntilSeconds;

        public PegaActorCombatModel(
            int attackCapacity,
            int resistance,
            double recoveryProtectionDurationSeconds)
        {
            if (attackCapacity < 0)
                throw new ArgumentOutOfRangeException(nameof(attackCapacity));
            if (resistance < 1)
                throw new ArgumentOutOfRangeException(nameof(resistance));
            if (!IsNonNegativeFinite(recoveryProtectionDurationSeconds))
                throw new ArgumentOutOfRangeException(nameof(recoveryProtectionDurationSeconds));

            _attackCapacity = attackCapacity;
            _resistance = resistance;
            _recoveryProtectionDurationSeconds = recoveryProtectionDurationSeconds;
            CurrentPhase = PegaActorCombatPhase.Active;
        }

        public int AttackCapacity => _attackCapacity;
        public int Resistance => _resistance;
        public PegaActorCombatPhase CurrentPhase { get; private set; }
        public bool IsIncapacitated =>
            CurrentPhase == PegaActorCombatPhase.Knockdown ||
            CurrentPhase == PegaActorCombatPhase.Incapacitated;
        public bool CanBeAssisted => IsIncapacitated;
        public bool CanAct => CurrentPhase == PegaActorCombatPhase.Active;
        public bool CanEnterCustody => CurrentPhase == PegaActorCombatPhase.Incapacitated;

        public bool IsAttackProtected(double nowSeconds) =>
            IsFinite(nowSeconds) && nowSeconds < _protectedUntilSeconds;

        public PegaActorCombatOutcome ReceiveAttack(
            PegaActorCombatModel attacker,
            double nowSeconds)
        {
            if (attacker == null || !IsFinite(nowSeconds) || !attacker.CanAct)
                return PegaActorCombatOutcome.IgnoredUnavailable;

            if (!CanAct)
            {
                return IsIncapacitated
                    ? PegaActorCombatOutcome.IgnoredIncapacitated
                    : PegaActorCombatOutcome.IgnoredProtected;
            }

            if (IsAttackProtected(nowSeconds))
                return PegaActorCombatOutcome.IgnoredProtected;

            if (attacker.AttackCapacity < Resistance)
                return PegaActorCombatOutcome.KnockbackOnly;

            CurrentPhase = PegaActorCombatPhase.Knockdown;
            return PegaActorCombatOutcome.Incapacitated;
        }

        internal bool BeginIncapacitated()
        {
            if (CurrentPhase != PegaActorCombatPhase.Knockdown)
                return false;

            CurrentPhase = PegaActorCombatPhase.Incapacitated;
            return true;
        }

        internal bool Recover()
        {
            if (!IsIncapacitated)
                return false;

            CurrentPhase = PegaActorCombatPhase.Recovery;
            return true;
        }

        internal bool CompleteRecovery(double nowSeconds)
        {
            if (!IsFinite(nowSeconds) || CurrentPhase != PegaActorCombatPhase.Recovery)
                return false;

            CurrentPhase = PegaActorCombatPhase.Active;
            _protectedUntilSeconds = Math.Max(
                _protectedUntilSeconds,
                nowSeconds + _recoveryProtectionDurationSeconds);
            return true;
        }

        internal bool TryEnterCustody()
        {
            if (!CanEnterCustody)
                return false;

            CurrentPhase = PegaActorCombatPhase.InCustody;
            return true;
        }

        public static bool TryAssist(
            PegaActorCombatModel helper,
            PegaActorCombatModel target,
            bool sameAssistGroup,
            double nowSeconds)
        {
            if (helper == null || target == null || ReferenceEquals(helper, target) ||
                !sameAssistGroup || !IsFinite(nowSeconds))
                return false;

            if (!helper.CanAct || !target.CanBeAssisted || !target.Recover())
                return false;

            helper._protectedUntilSeconds = Math.Max(
                helper._protectedUntilSeconds,
                nowSeconds + helper._recoveryProtectionDurationSeconds);
            return true;
        }

        private static bool IsNonNegativeFinite(double value) =>
            value >= 0d && IsFinite(value);

        private static bool IsFinite(double value) =>
            !double.IsNaN(value) && !double.IsInfinity(value);
    }
}
