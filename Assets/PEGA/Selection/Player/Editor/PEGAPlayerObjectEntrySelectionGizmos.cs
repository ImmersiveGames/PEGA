using UnityEditor;
using PEGA.Player.Perception;
using UnityEngine;

namespace PEGA.Selection.Player.Editor
{
    public static class PEGAPlayerObjectEntrySelectionGizmos
    {
        [DrawGizmo(GizmoType.Selected | GizmoType.NonSelected)]
        private static void Draw(
            PegaPlayerObjectEntrySelectionSource source,
            GizmoType gizmoType)
        {
            bool selected = (gizmoType & GizmoType.Selected) != 0;
            if (!selected && !source.ShowGeometryWhenUnselected)
            {
                return;
            }

            PegaPlayerObjectEntryDiscoverySource discovery = source.DiscoverySource;
            if (discovery == null)
            {
                return;
            }

            Matrix4x4 previousMatrix = Gizmos.matrix;
            Color previousColor = Gizmos.color;
            Gizmos.matrix = Matrix4x4.identity;
            Gizmos.color = new Color(1f, 0.78f, 0.12f, 0.7f);
            Vector3 origin = discovery.GetInteractionOriginWorld();
            Gizmos.DrawWireSphere(origin, source.SelectionReachMeters);

            PegaPlayerObjectEntryCandidate focus = source.CurrentSelection;
            if (focus != null && focus.TryGetClosestSurfacePoint(origin, out Vector3 point, out _))
            {
                Gizmos.color = new Color(1f, 0.9f, 0.1f, 0.95f);
                Gizmos.DrawLine(origin, point);
                Gizmos.DrawWireSphere(point, 0.1f);
            }

            Gizmos.matrix = previousMatrix;
            Gizmos.color = previousColor;
        }
    }
}
