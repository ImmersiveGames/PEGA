using Immersive.Framework.PlayerParticipation;
using Immersive.Logging.Loggers;
using Immersive.Logging.Records;
using PEGA.Diagnostics;
using PEGA.Movement.Actor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PEGA.Movement.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerGameplayInputReader))]
    [AddComponentMenu("PEGA/Movement/Player/Intent Source")]
    public sealed class PegaPlayerMovementIntentSource : MonoBehaviour, IPegaPlanarMovementIntentSource
    {
        private const string LogCategory = "PEGA.Gameplay.Movement";
        private const float InputMagnitudeThreshold = 0.0001f;

        [SerializeField]
        [Tooltip("Nome da ação de movimento no mapa atual do PlayerInput.")]
        private string moveActionName = "Move";

        [SerializeField, Range(0f, 0.95f)]
        private float additionalMoveDeadzone;

        [SerializeField, Min(0.1f)]
        private float analogResponseExponent = 1f;

        private PlayerGameplayInputReader _inputReader;
        private PlayerInput _playerInput;
        private InputActionMap _boundActionMap;
        private InputAction _moveAction;
        private ScopedLogger _log;
        private bool _isConfigured;
        private string _lastDiagnostic = string.Empty;

        private void Awake()
        {
            _inputReader = GetComponent<PlayerGameplayInputReader>();
            _playerInput = GetComponentInParent<PlayerInput>();
            _log = PegaLogging.CreateScopedLogger<PegaPlayerMovementIntentSource>(LogCategory, gameObject.name);
            _isConfigured = _inputReader != null && _playerInput != null &&
                !string.IsNullOrWhiteSpace(moveActionName) &&
                IsFinite(additionalMoveDeadzone) && additionalMoveDeadzone >= 0f && additionalMoveDeadzone <= 0.95f &&
                IsPositiveFinite(analogResponseExponent);
            if (!_isConfigured)
            {
                _log.Error("Player movement requires the Framework input reader, a parent PlayerInput and valid Move settings.",
                    LogFields.Field("actorRoot", gameObject.name),
                    LogFields.Field("inputReaderAvailable", _inputReader != null),
                    LogFields.Field("playerInputAvailable", _playerInput != null),
                    LogFields.Field("moveActionName", moveActionName));
                enabled = false;
            }
        }

        bool IPegaPlanarMovementIntentSource.TryGetIntent(float deltaTime, out PegaPlanarMovementIntent intent)
        {
            intent = PegaPlanarMovementIntent.Zero;
            if (!_isConfigured || !isActiveAndEnabled || !_inputReader.RuntimeGameplayAvailable)
                return false;
            if (!TryResolveMoveAction(out InputAction action, out string diagnostic))
            {
                ReportInputFailure(diagnostic);
                return false;
            }

            _lastDiagnostic = string.Empty;
            Vector2 input = Vector2.ClampMagnitude(action.ReadValue<Vector2>(), 1f);
            float magnitude = input.magnitude;
            if (magnitude <= additionalMoveDeadzone || magnitude <= InputMagnitudeThreshold)
                return true;

            float normalizedMagnitude = Mathf.InverseLerp(additionalMoveDeadzone, 1f, magnitude);
            float responseMagnitude = Mathf.Pow(normalizedMagnitude, analogResponseExponent);
            Vector2 responsiveInput = input / magnitude * responseMagnitude;
            Vector3 worldDirection = new Vector3(responsiveInput.x, 0f, responsiveInput.y).normalized;
            intent = new PegaPlanarMovementIntent(worldDirection, responsiveInput.magnitude);
            return true;
        }

        private bool TryResolveMoveAction(out InputAction action, out string diagnostic)
        {
            action = null;
            diagnostic = string.Empty;
            InputActionMap currentMap = _playerInput != null ? _playerInput.currentActionMap : null;
            if (currentMap == null)
            {
                diagnostic = "The current PlayerInput action map is not available.";
                return false;
            }

            if (_boundActionMap != currentMap || _moveAction == null)
            {
                _boundActionMap = currentMap;
                _moveAction = currentMap.FindAction(moveActionName, false);
            }

            if (_moveAction == null || !_moveAction.enabled)
            {
                diagnostic = $"Action '{moveActionName}' is missing or disabled in map '{currentMap.name}'.";
                return false;
            }

            action = _moveAction;
            return true;
        }

        private void ReportInputFailure(string diagnostic)
        {
            if (string.Equals(_lastDiagnostic, diagnostic, System.StringComparison.Ordinal)) return;
            _lastDiagnostic = diagnostic;
            _log.Error("Player movement could not read the Move action from its current map.",
                LogFields.Field("actorRoot", gameObject.name),
                LogFields.Field("moveActionName", moveActionName),
                LogFields.Field("diagnostic", diagnostic));
        }

        private static bool IsPositiveFinite(float value) => value > 0f && IsFinite(value);
        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
