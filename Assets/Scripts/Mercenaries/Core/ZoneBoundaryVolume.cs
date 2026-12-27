using System.Collections.Generic;
using SimpsonsMercenaries.Data;
using UnityEngine;
using UnityEngine.AI;

namespace SimpsonsMercenaries.Core
{
    /*Cierra las zonas de Springfield con 5 colliders invisibles */
    [ExecuteAlways]
    public class ZoneBoundaryVolume : MonoBehaviour
    {
        [Header("Zona")]
        public int zoneNumber = 1;
        public string zoneName = "Zone";

        [Header("Spawner de Jugador & Zombie")]
        public Transform playerSpawnPoint;
        public List<ZombieSpawnZone> zombieSpawnZones = new List<ZombieSpawnZone>();

        [Header("Límites Jugables")]
        public float minX = -50f;
        public float maxX = 50f;
        public float minZ = -50f;
        public float maxZ = 50f;
        public float centerY = 12f;
        [Min(2f)] public float wallHeight = 24f;
        [Min(0.25f)] public float wallThickness = 2f;

        [Header("Solo visible en el editor")]
        public Color gizmoColor = new Color(0.2f, 0.9f, 1f, 0.9f);
        public bool drawGizmosAlways = true;

        public SpringfieldZoneId ZoneId => (SpringfieldZoneId)Mathf.Clamp(zoneNumber, 1, 5);
        public float Width => Mathf.Max(1f, maxX - minX);
        public float Depth => Mathf.Max(1f, maxZ - minZ);
        public Vector3 Center => new Vector3((minX + maxX) * 0.5f, centerY, (minZ + maxZ) * 0.5f);

        private void OnValidate()
        {
            if (maxX < minX + 1f) maxX = minX + 1f;
            if (maxZ < minZ + 1f) maxZ = minZ + 1f;
            wallHeight = Mathf.Max(2f, wallHeight);
            wallThickness = Mathf.Max(0.25f, wallThickness);
            SyncExistingWalls();
        }

        [ContextMenu("Reconstruye paredes invisibles")]
        public void RebuildWalls()
        {
            if (maxX < minX + 1f) maxX = minX + 1f;
            if (maxZ < minZ + 1f) maxZ = minZ + 1f;

            transform.position = Center;
            transform.rotation = Quaternion.identity;
            transform.localScale = Vector3.one;

            float w = Width;
            float d = Depth;
            float h = wallHeight;
            float t = wallThickness;

            EnsureWall("NorthWall", new Vector3(0f, 0f, d * 0.5f + t * 0.5f), new Vector3(w + t * 2f, h, t));
            EnsureWall("SouthWall", new Vector3(0f, 0f, -d * 0.5f - t * 0.5f), new Vector3(w + t * 2f, h, t));
            EnsureWall("EastWall", new Vector3(w * 0.5f + t * 0.5f, 0f, 0f), new Vector3(t, h, d + t * 2f));
            EnsureWall("WestWall", new Vector3(-w * 0.5f - t * 0.5f, 0f, 0f), new Vector3(t, h, d + t * 2f));
        }

        public void SetWallsEnabled(bool wallsEnabled)
        {
            foreach (BoxCollider col in GetComponentsInChildren<BoxCollider>(true))
            {
                if (col != null)
                {
                    col.enabled = wallsEnabled;
                }
            }
        }

        public bool ContainsPoint(Vector3 worldPoint)
        {
            return worldPoint.x >= minX && worldPoint.x <= maxX &&
                   worldPoint.z >= minZ && worldPoint.z <= maxZ;
        }


        public List<ZombieSpawnZone> GetZombieSpawnZones()
        {
            var result = new List<ZombieSpawnZone>();
            var seen = new HashSet<ZombieSpawnZone>();

            if (zombieSpawnZones != null)
            {
                for (int i = 0; i < zombieSpawnZones.Count; i++)
                {
                    ZombieSpawnZone z = zombieSpawnZones[i];
                    if (z != null && seen.Add(z))
                    {
                        result.Add(z);
                    }
                }
            }

            ZombieSpawnZone[] childZones = GetComponentsInChildren<ZombieSpawnZone>(true);
            for (int i = 0; i < childZones.Length; i++)
            {
                if (childZones[i] != null && seen.Add(childZones[i]))
                {
                    result.Add(childZones[i]);
                }
            }

            return result;
        }


        public bool TryGetPlayerSpawnPose(out Vector3 position, out Quaternion rotation)
        {
            Transform pt = playerSpawnPoint != null ? playerSpawnPoint : transform.Find("PlayerSpawnPoint");
            if (pt != null)
            {
                position = SnapSpawnToGroundOrNavMesh(pt.position);
                rotation = Quaternion.Euler(0f, pt.eulerAngles.y, 0f);
                return true;
            }

            position = Center;
            rotation = Quaternion.identity;
            return false;
        }

        private Vector3 SnapSpawnToGroundOrNavMesh(Vector3 rawPos)
        {
            if (NavMesh.SamplePosition(rawPos, out NavMeshHit navHit, 5f, NavMesh.AllAreas) && ContainsPoint(navHit.position))
            {
                return navHit.position + Vector3.up * 0.08f;
            }

            Vector3 rayOrigin = new Vector3(rawPos.x, rawPos.y + 8f, rawPos.z);
            if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, 25f, ~0, QueryTriggerInteraction.Ignore))
            {
                return hit.point + Vector3.up * 0.12f;
            }

            return rawPos;
        }

        private void SyncExistingWalls()
        {
            transform.position = Center;
            transform.rotation = Quaternion.identity;
            transform.localScale = Vector3.one;

            float w = Width;
            float d = Depth;
            float h = wallHeight;
            float t = wallThickness;

            UpdateWallIfPresent("NorthWall", new Vector3(0f, 0f, d * 0.5f + t * 0.5f), new Vector3(w + t * 2f, h, t));
            UpdateWallIfPresent("SouthWall", new Vector3(0f, 0f, -d * 0.5f - t * 0.5f), new Vector3(w + t * 2f, h, t));
            UpdateWallIfPresent("EastWall", new Vector3(w * 0.5f + t * 0.5f, 0f, 0f), new Vector3(t, h, d + t * 2f));
            UpdateWallIfPresent("WestWall", new Vector3(-w * 0.5f - t * 0.5f, 0f, 0f), new Vector3(t, h, d + t * 2f));
        }

        private void EnsureWall(string wallName, Vector3 localPos, Vector3 size)
        {
            Transform child = transform.Find(wallName);
            if (child == null)
            {
                var go = new GameObject(wallName);
                child = go.transform;
                child.SetParent(transform, false);
            }

            child.localPosition = localPos;
            child.localRotation = Quaternion.identity;
            child.localScale = Vector3.one;

            BoxCollider col = child.GetComponent<BoxCollider>();
            if (col == null) col = child.gameObject.AddComponent<BoxCollider>();
            col.isTrigger = false;
            col.center = Vector3.zero;
            col.size = size;
        }

        private void UpdateWallIfPresent(string wallName, Vector3 localPos, Vector3 size)
        {
            Transform child = transform.Find(wallName);
            if (child == null) return;

            child.localPosition = localPos;
            child.localRotation = Quaternion.identity;
            child.localScale = Vector3.one;

            BoxCollider col = child.GetComponent<BoxCollider>();
            if (col != null)
            {
                col.isTrigger = false;
                col.center = Vector3.zero;
                col.size = size;
            }
        }

        private void OnDrawGizmos()
        {
            if (drawGizmosAlways)
            {
                DrawBoundaryGizmo(0.45f);
            }
        }

        private void OnDrawGizmosSelected()
        {
            DrawBoundaryGizmo(0.95f);
        }

        private void DrawBoundaryGizmo(float alpha)
        {
            Color wire = new Color(gizmoColor.r, gizmoColor.g, gizmoColor.b, alpha);
            Color fill = new Color(gizmoColor.r, gizmoColor.g, gizmoColor.b, alpha * 0.14f);

            Gizmos.matrix = Matrix4x4.identity;
            Gizmos.color = wire;
            Gizmos.DrawWireCube(Center, new Vector3(Width, wallHeight, Depth));

            float w = Width;
            float d = Depth;
            float h = wallHeight;
            float t = wallThickness;
            Vector3 c = Center;

            Gizmos.color = fill;
            Gizmos.DrawCube(c + new Vector3(0f, 0f, d * 0.5f + t * 0.5f), new Vector3(w + t * 2f, h, t));
            Gizmos.DrawCube(c + new Vector3(0f, 0f, -d * 0.5f - t * 0.5f), new Vector3(w + t * 2f, h, t));
            Gizmos.DrawCube(c + new Vector3(w * 0.5f + t * 0.5f, 0f, 0f), new Vector3(t, h, d + t * 2f));
            Gizmos.DrawCube(c + new Vector3(-w * 0.5f - t * 0.5f, 0f, 0f), new Vector3(t, h, d + t * 2f));

            Transform spawnPt = playerSpawnPoint != null ? playerSpawnPoint : transform.Find("PlayerSpawnPoint");
            if (spawnPt != null)
            {
                Gizmos.color = new Color(0.2f, 1f, 0.45f, Mathf.Clamp01(alpha + 0.35f));
                Vector3 p = spawnPt.position;
                Gizmos.DrawWireSphere(p + Vector3.up * 0.9f, 0.65f);
                Gizmos.DrawLine(p + Vector3.up * 0.9f, p + Vector3.up * 0.9f + spawnPt.forward * 2.2f);
            }

#if UNITY_EDITOR
            UnityEditor.Handles.color = wire;
            UnityEditor.Handles.Label(
                c + Vector3.up * (h * 0.55f),
                $"Zone {zoneNumber}: {zoneName}\n({Width:0}m x {Depth:0}m)");
#endif
        }
    }
}
