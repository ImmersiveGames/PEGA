using UnityEditor;
using UnityEngine;

namespace PEGA.Player.Perception.Editor
{
    public static class PEGAPlayerObjectEntryDiscoveryGizmos
    {
        [DrawGizmo(GizmoType.Selected | GizmoType.NonSelected)]
        private static void Draw(
            PegaPlayerObjectEntryDiscoverySource source,
            GizmoType gizmoType)
        {
            bool selected = (gizmoType & GizmoType.Selected) != 0;
            if (!selected && !source.ShowGeometryWhenUnselected)
            {
                return;
            }

            Matrix4x4 previousMatrix = Gizmos.matrix;
            Color previousColor = Gizmos.color;
            source.GetDiscoveryBox(out Vector3 center, out Vector3 halfExtents, out Quaternion rotation);
            Gizmos.matrix = Matrix4x4.TRS(center, rotation, Vector3.one);
            Gizmos.color = new Color(0.12f, 0.72f, 1f, 0.8f);
            Gizmos.DrawWireCube(Vector3.zero, halfExtents * 2f);

            Gizmos.matrix = Matrix4x4.identity;
            Gizmos.color = new Color(0.1f, 0.85f, 1f, 0.9f);
            if (source.IsSnapshotComplete)
            {
                Vector3 origin = source.GetInteractionOriginWorld();
                for (int index = 0; index < source.Candidates.Count; index++)
                {
                    PegaPlayerObjectEntryCandidate candidate = source.Candidates[index];
                    if (candidate != null && candidate.TryGetClosestSurfacePoint(origin, out Vector3 point, out _))
                    {
                        Gizmos.DrawWireSphere(point, 0.06f);
                    }
                }
            }

            Gizmos.matrix = previousMatrix;
            Gizmos.color = previousColor;
        }
    }
}
