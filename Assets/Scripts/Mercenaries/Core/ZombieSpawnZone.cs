using SimpsonsMercenaries.Data;
using UnityEngine;
using UnityEngine.AI;

namespace SimpsonsMercenaries.Core
{
    /*Spawner de zombies dependiendo de la zona elegida */
    [ExecuteAlways]
    public class ZombieSpawnZone : MonoBehaviour
    {
        [Header("Asignación de Zona")]
        public SpringfieldZoneId zoneId = SpringfieldZoneId.EvergreenHouses;

        [Header("Volumen de la zona spawn")]
        public Vector3 areaSize = new Vector3(10f, 3f, 10f);

        [Header("Lineas que dan forma al area de spawn (Solo visible en el editor)")]
        public Color gizmoColor = new Color(1f, 0.20f, 0.18f, 0.90f);
        public bool drawGizmosAlways = true;

        public Vector3 WorldCenter => transform.position;

        private void OnValidate()
        {
            areaSize.x = Mathf.Max(2f, areaSize.x);
            areaSize.y = Mathf.Max(1f, areaSize.y);
            areaSize.z = Mathf.Max(2f, areaSize.z);

            ZoneBoundaryVolume parentZone = GetComponentInParent<ZoneBoundaryVolume>();
            if (parentZone != null)
            {
                zoneId = parentZone.ZoneId;
            }
        }


        public bool TryGetRandomSpawnPosition(ZoneBoundaryVolume boundary, out Vector3 spawnPosition)
        {
            const int attempts = 8;
            Vector3 half = areaSize * 0.5f;

            for (int i = 0; i < attempts; i++)
            {
                Vector3 localOffset = new Vector3(
                    Random.Range(-half.x, half.x),
                    0f,
                    Random.Range(-half.z, half.z));

                Vector3 worldCandidate = transform.TransformPoint(localOffset);

                float probeY = worldCandidate.y;
                Vector3 rayOrigin = new Vector3(worldCandidate.x, worldCandidate.y + Mathf.Max(6f, half.y + 4f), worldCandidate.z);
                if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit groundHit, 30f, ~0, QueryTriggerInteraction.Ignore))
                {
                    probeY = groundHit.point.y + 0.15f;
                }

                Vector3 probe = new Vector3(worldCandidate.x, probeY, worldCandidate.z);
                if (NavMesh.SamplePosition(probe, out NavMeshHit navHit, 8f, NavMesh.AllAreas))
                {
                    if (boundary == null || boundary.ContainsPoint(navHit.position))
                    {
                        spawnPosition = navHit.position;
                        return true;
                    }
                }
            }

            if (NavMesh.SamplePosition(transform.position, out NavMeshHit centerHit, 12f, NavMesh.AllAreas))
            {
                if (boundary == null || boundary.ContainsPoint(centerHit.position))
                {
                    spawnPosition = centerHit.position;
                    return true;
                }
            }

            spawnPosition = transform.position;
            return false;
        }

        private void OnDrawGizmos()
        {
            if (drawGizmosAlways)
            {
                DrawZoneGizmo(0.45f);
            }
        }

        private void OnDrawGizmosSelected()
        {
            DrawZoneGizmo(0.95f);
        }

        private void DrawZoneGizmo(float alpha)
        {
            Matrix4x4 prevMatrix = Gizmos.matrix;
            Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);

            Gizmos.color = new Color(gizmoColor.r, gizmoColor.g, gizmoColor.b, alpha * 0.18f);
            Gizmos.DrawCube(Vector3.up * (areaSize.y * 0.5f), areaSize);

            Gizmos.color = new Color(gizmoColor.r, gizmoColor.g, gizmoColor.b, alpha);
            Gizmos.DrawWireCube(Vector3.up * (areaSize.y * 0.5f), areaSize);

            Gizmos.matrix = prevMatrix;

#if UNITY_EDITOR
            if (alpha > 0.6f)
            {
                UnityEditor.Handles.color = new Color(gizmoColor.r, gizmoColor.g, gizmoColor.b, alpha);
                UnityEditor.Handles.Label(
                    transform.position + Vector3.up * (areaSize.y + 0.4f),
                    $"{name} ({zoneId})");
            }
#endif
        }
    }
}
