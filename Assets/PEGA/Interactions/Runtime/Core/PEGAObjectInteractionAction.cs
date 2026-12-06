using System;
using System.Threading;
using UnityEngine;

namespace PEGA.Interactions.Core
{
    /// <summary>Shared eligibility and execution lifecycle for an Object Entry operation.</summary>
    public abstract class PegaObjectInteractionAction : MonoBehaviour
    {
        private static long _nextExecutionId;

        private PegaObjectInteractionRequest _activeRequest;
        private long _activeExecutionId;

        public abstract string DisplayName { get; }

        public bool IsExecuting => _activeExecutionId != 0;
        /// <summary>Whether discovery authority must remain valid throughout this action execution.</summary>
        protected virtual bool RequiresCurrentAuthorityDuringExecution => true;

        public event Action<long, PegaObjectInteractionExecutionStatus, string> ExecutionCompleted;

        public bool CanStart(PegaObjectInteractionRequest request, out string diagnostic)
        {
            diagnostic = string.Empty;
            if (!isActiveAndEnabled || !gameObject.activeInHierarchy || IsExecuting ||
                request.TargetRoot != gameObject ||
                !request.TryValidateCurrentAuthority(out diagnostic))
            {
                if (string.IsNullOrWhiteSpace(diagnostic))
                {
                    diagnostic = "The Object Entry action is inactive, already executing, or the request targets another root.";
                }

                return false;
            }

            PegaObjectEntryInteractionAggregator aggregator =
                GetComponent<PegaObjectEntryInteractionAggregator>();
            if (aggregator == null || !aggregator.IsOfferedTo(this, request.Participant))
            {
                diagnostic = "The action is not composed on this Object Entry for the requesting participant.";
                return false;
            }

            return CanExecute(request, out diagnostic);
        }

        public bool TryStart(
            PegaObjectInteractionRequest request,
            out long executionId,
            out string diagnostic)
        {
            executionId = 0;
            if (!CanStart(request, out diagnostic))
            {
                return false;
            }

            long candidateExecutionId = Interlocked.Increment(ref _nextExecutionId);
            if (candidateExecutionId <= 0)
            {
                Interlocked.Exchange(ref _nextExecutionId, 1);
                candidateExecutionId = 1;
            }

            if (!BeginExecution(request, candidateExecutionId, out diagnostic))
            {
                OnExecutionCompleted(
                    request,
                    candidateExecutionId,
                    PegaObjectInteractionExecutionStatus.Failed,
                    diagnostic);
                return false;
            }

            _activeRequest = request;
            _activeExecutionId = candidateExecutionId;
            executionId = candidateExecutionId;
            diagnostic = string.Empty;
            return true;
        }

        private void Update()
        {
            if (_activeExecutionId == 0)
            {
                return;
            }

            if (RequiresCurrentAuthorityDuringExecution)
            {
                if (!_activeRequest.TryValidateCurrentAuthority(out string diagnostic))
                {
                    CompleteExecution(
                        _activeExecutionId,
                        PegaObjectInteractionExecutionStatus.Failed,
                        diagnostic);
                    return;
                }
            }

            TickExecution(_activeRequest, _activeExecutionId);
        }

        protected void CompleteExecution(
            long executionId,
            PegaObjectInteractionExecutionStatus status,
            string diagnostic)
        {
            if (executionId == 0 || executionId != _activeExecutionId)
            {
                return;
            }

            PegaObjectInteractionRequest request = _activeRequest;
            _activeRequest = default;
            _activeExecutionId = 0;
            string resultDiagnostic = diagnostic ?? string.Empty;
            OnExecutionCompleted(request, executionId, status, resultDiagnostic);
            ExecutionCompleted?.Invoke(executionId, status, resultDiagnostic);
        }

        protected virtual void OnDisable()
        {
            if (_activeExecutionId != 0)
            {
                CompleteExecution(
                    _activeExecutionId,
                    PegaObjectInteractionExecutionStatus.Cancelled,
                    "The action was disabled before execution completed.");
            }
        }

        protected abstract bool CanExecute(
            PegaObjectInteractionRequest request,
            out string diagnostic);

        protected abstract bool BeginExecution(
            PegaObjectInteractionRequest request,
            long executionId,
            out string diagnostic);

        protected abstract void TickExecution(
            PegaObjectInteractionRequest request,
            long executionId);

        protected abstract void OnExecutionCompleted(
            PegaObjectInteractionRequest request,
            long executionId,
            PegaObjectInteractionExecutionStatus status,
            string diagnostic);
    }
}
