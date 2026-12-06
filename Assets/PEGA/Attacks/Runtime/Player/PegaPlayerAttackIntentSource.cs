using Immersive.Framework.PlayerParticipation;
using Immersive.Logging.Loggers;
using Immersive.Logging.Records;
using PEGA.Diagnostics;
using PEGA.Interactions.Runtime.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PEGA.Attacks.Runtime.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerGameplayInputReader))]
    [AddComponentMenu("PEGA/Combat/Player/Attack Intent Source")]
    public sealed class PegaPlayerAttackIntentSource : MonoBehaviour, IPegaActorAttackIntentSource
    {
        private const string LogCategory = "PEGA.Gameplay.PlayerAttackIntent";

        [SerializeField]
        [Tooltip("Nome da ação de ataque no mapa atual do PlayerInput.")]
        private string attackActionName = "Attack";

        private PlayerGameplayInputReader _inputReader;
        private PlayerInput _playerInput;
        private PegaPlayerCustodyTransportMechanic _custodyTransportMechanic;
        private InputActionMap _boundActionMap;
        private InputAction _attackAction;
        private ScopedLogger _log;
        private string _lastDiagnostic = string.Empty;
        private bool _isConfigured;

        private void Awake()
        {
            _inputReader = GetComponent<PlayerGameplayInputReader>();
            _playerInput = GetComponentInParent<PlayerInput>();
            _custodyTransportMechanic = GetComponent<PegaPlayerCustodyTransportMechanic>();
            _log = PegaLogging.CreateScopedLogger<PegaPlayerAttackIntentSource>(LogCategory, gameObject.name);
            _isConfigured = _inputReader != null && _playerInput != null &&
                !string.IsNullOrWhiteSpace(attackActionName);
            if (!_isConfigured)
            {
                _log.Error("Player attack requires the Framework input reader, a parent PlayerInput and an action name.",
                    LogFields.Field("actorRoot", gameObject.name),
                    LogFields.Field("inputReaderAvailable", _inputReader != null),
                    LogFields.Field("playerInputAvailable", _playerInput != null),
                    LogFields.Field("attackActionName", attackActionName));
                enabled = false;
                return;
            }

            _log.Info("Player attack intent source initialized from the current PlayerInput map.",
                LogFields.Field("actorRoot", gameObject.name),
                LogFields.Field("actionName", attackActionName));
        }

        bool IPegaActorAttackIntentSource.TryGetIntent(out PegaActorAttackIntent intent)
        {
            intent = PegaActorAttackIntent.None;
            if (!_isConfigured || !isActiveAndEnabled || !_inputReader.RuntimeGameplayAvailable)
                return false;
            if (_custodyTransportMechanic != null && _custodyTransportMechanic.IsCarrying)
            {
                if (TryResolveAttackAction(out InputAction carryingAttackAction, out _) &&
                    carryingAttackAction.WasPressedThisFrame())
                {
                    _log.Info(
                        "Player Attack intent was blocked while carrying an Actor.",
                        LogFields.Field("actorRoot", gameObject.name),
                        LogFields.Field("carriedActor", _custodyTransportMechanic.CarriedActorRoot != null
                            ? _custodyTransportMechanic.CarriedActorRoot.name
                            : "<missing>"));
                }

                return true;
            }
            if (!TryResolveAttackAction(out InputAction action, out string diagnostic))
            {
                ReportInputFailure(diagnostic);
                return false;
            }

            _lastDiagnostic = string.Empty;
            if (!action.WasPressedThisFrame()) return true;
            intent = PegaActorAttackIntent.Request;
            _log.Info("Player Tackle intent was produced.",
                LogFields.Field("actorRoot", gameObject.name),
                LogFields.Field("actionName", attackActionName));
            return true;
        }

        internal string AttackActionName => attackActionName;

        /// <summary>
        /// Reads the Attack press synchronously from PlayerInput's current action map.
        /// </summary>
        internal bool TryWasAttackPressedThisFrame(out bool wasPressed, out string diagnostic)
        {
            wasPressed = false;
            diagnostic = string.Empty;
            if (!_isConfigured || !isActiveAndEnabled)
            {
                diagnostic = "Player attack intent source is not configured or active.";
                return false;
            }

            if (_inputReader == null || !_inputReader.RuntimeGameplayAvailable)
            {
                diagnostic = _inputReader != null
                    ? _inputReader.Diagnostic
                    : "Player gameplay input reader is unavailable.";
                return false;
            }

            if (!TryResolveAttackAction(out InputAction action, out diagnostic))
            {
                ReportInputFailure(diagnostic);
                return false;
            }

            _lastDiagnostic = string.Empty;
            wasPressed = action.WasPressedThisFrame();
            return true;
        }

        private bool TryResolveAttackAction(out InputAction action, out string diagnostic)
        {
            action = null;
            diagnostic = string.Empty;
            InputActionMap currentMap = _playerInput != null ? _playerInput.currentActionMap : null;
            if (currentMap == null)
            {
                diagnostic = "The current PlayerInput action map is not available.";
                return false;
            }

            if (_boundActionMap != currentMap || _attackAction == null)
            {
                _boundActionMap = currentMap;
                _attackAction = currentMap.FindAction(attackActionName, false);
            }

            if (_attackAction == null || !_attackAction.enabled)
            {
                diagnostic = $"Action '{attackActionName}' is missing or disabled in map '{currentMap.name}'.";
                return false;
            }

            action = _attackAction;
            return true;
        }

        private void ReportInputFailure(string diagnostic)
        {
            if (string.Equals(_lastDiagnostic, diagnostic, System.StringComparison.Ordinal)) return;
            _lastDiagnostic = diagnostic;
            _log.Error("Player attack could not read the Attack action from its current map.",
                LogFields.Field("actorRoot", gameObject.name),
                LogFields.Field("actionName", attackActionName),
                LogFields.Field("diagnostic", diagnostic));
        }
    }
}
