using TMPro;
using UnityEngine;

namespace PEGA.GameFlow.Mission.Timing
{
    [DisallowMultipleComponent]
    [AddComponentMenu("PEGA/Game Flow/Mission/Mission Clock Display")]
    public sealed class PegaMissionClockDisplay : MonoBehaviour
    {
        [SerializeField]
        private PegaMissionFlowCoordinator missionFlow;

        [SerializeField]
        private TMP_Text display;

        private int _lastDisplayedSecond = int.MinValue;
        private PegaMissionPhase _lastDisplayedPhase = (PegaMissionPhase)(-1);
        private bool _lastDisplayedStarted;

        private void Awake()
        {
            if (missionFlow == null || display == null)
            {
                enabled = false;
                return;
            }

            Refresh(true);
        }

        private void Update()
        {
            Refresh(false);
        }

        private void Refresh(bool force)
        {
            if (missionFlow == null || display == null)
            {
                return;
            }

            bool hasStarted = missionFlow.HasStarted;
            PegaMissionPhase phase = missionFlow.CurrentPhase;
            int totalSeconds = hasStarted
                ? Mathf.Max(0, Mathf.CeilToInt(missionFlow.RemainingSeconds))
                : 0;

            if (!force &&
                totalSeconds == _lastDisplayedSecond &&
                phase == _lastDisplayedPhase &&
                hasStarted == _lastDisplayedStarted)
            {
                return;
            }

            if (!hasStarted)
            {
                display.text = "AGUARDANDO";
            }
            else
            {
                int minutes = totalSeconds / 60;
                int seconds = totalSeconds % 60;
                display.text = PhaseLabel(phase) + " " +
                    minutes.ToString("00") + ":" +
                    seconds.ToString("00");
            }

            _lastDisplayedSecond = totalSeconds;
            _lastDisplayedPhase = phase;
            _lastDisplayedStarted = hasStarted;
        }

        private static string PhaseLabel(PegaMissionPhase phase)
        {
            switch (phase)
            {
                case PegaMissionPhase.Preparation:
                    return "PREPARAÇÃO";
                case PegaMissionPhase.Assault:
                    return "ASSALTO";
                case PegaMissionPhase.Escape:
                    return "FUGA";
                case PegaMissionPhase.Results:
                    return "RESULTADOS";
                default:
                    return "MISSÃO";
            }
        }
    }
}
