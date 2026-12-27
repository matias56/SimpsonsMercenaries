using System.Collections.Generic;
using SimpsonsMercenaries.Audio;
using SimpsonsMercenaries.Core;
using SimpsonsMercenaries.Data;
using SimpsonsMercenaries.Player;
using UnityEngine;

namespace SimpsonsMercenaries.Combat
{
    /*Barriles explosivos al estilo de los de RE4 */
    public class ExplosiveBarrel : MonoBehaviour, IDamageable
    {
        public float blastRadius = 8.5f;
        public float blastDamage = 1100f;
        public float knockbackForce = 16f;

        [Header("Collider Auto-Fit")]
        public bool autoFitBoxCollider = true;
        public Vector3 colliderPadding = new Vector3(0.04f, 0.04f, 0.04f);

        public bool IsDead { get; private set; }

        private void Reset()
        {
            if (autoFitBoxCollider)
            {
                FitBoxColliderToMesh(addIfMissing: true);
            }
        }

        private void OnValidate()
        {
            if (autoFitBoxCollider)
            {
                FitBoxColliderToMesh(addIfMissing: false);
            }
        }

        private void Awake()
        {
            if (autoFitBoxCollider)
            {
                FitBoxColliderToMesh(addIfMissing: GetComponentInChildren<Collider>(true) == null);
            }
        }

        [ContextMenu("Fit BoxCollider To Mesh")]
        public bool FitBoxColliderToMesh()
        {
            return FitBoxColliderToMesh(addIfMissing: true);
        }

        public bool FitBoxColliderToMesh(bool addIfMissing)
        {
            BoxCollider box = GetComponent<BoxCollider>();
            if (box == null) box = GetComponentInChildren<BoxCollider>(true);
            if (box == null)
            {
                if (!addIfMissing) return false;
                box = gameObject.AddComponent<BoxCollider>();
            }

            Transform boxTransform = box.transform;
            MeshFilter[] meshFilters = GetComponentsInChildren<MeshFilter>(true);
            bool hasBounds = false;
            Bounds localBounds = default;

            for (int i = 0; i < meshFilters.Length; i++)
            {
                MeshFilter mf = meshFilters[i];
                if (mf == null || mf.sharedMesh == null) continue;

                Bounds meshBounds = mf.sharedMesh.bounds;
                Vector3 min = meshBounds.min;
                Vector3 max = meshBounds.max;

                for (int cx = 0; cx < 2; cx++)
                {
                    for (int cy = 0; cy < 2; cy++)
                    {
                        for (int cz = 0; cz < 2; cz++)
                        {
                            Vector3 corner = new Vector3(
                                cx == 0 ? min.x : max.x,
                                cy == 0 ? min.y : max.y,
                                cz == 0 ? min.z : max.z);
                            Vector3 worldCorner = mf.transform.TransformPoint(corner);
                            Vector3 boxLocalCorner = boxTransform.InverseTransformPoint(worldCorner);

                            if (!hasBounds)
                            {
                                localBounds = new Bounds(boxLocalCorner, Vector3.zero);
                                hasBounds = true;
                            }
                            else
                            {
                                localBounds.Encapsulate(boxLocalCorner);
                            }
                        }
                    }
                }
            }

            if (!hasBounds) return false;

            Vector3 pad = new Vector3(
                Mathf.Max(0f, colliderPadding.x),
                Mathf.Max(0f, colliderPadding.y),
                Mathf.Max(0f, colliderPadding.z));

            box.center = localBounds.center;
            box.size = localBounds.size + pad * 2f;
            return true;
        }

        private Vector3 GetBlastOriginWorld()
        {
            BoxCollider box = GetComponent<BoxCollider>();
            if (box == null) box = GetComponentInChildren<BoxCollider>(true);
            if (box != null) return box.bounds.center;

            Renderer r = GetComponentInChildren<Renderer>(true);
            if (r != null) return r.bounds.center;

            return transform.position + Vector3.up * 0.6f;
        }

        public void TakeDamage(DamageInfo info)
        {
            if (IsDead) return;
            Explode(info.instigator);
        }

        private void Explode(GameObject instigator)
        {
            IsDead = true;
            Vector3 blastOrigin = GetBlastOriginWorld();
            ProceduralAudioManager.Instance?.PlayExplosion(false);

            var cam = Camera.main != null ? Camera.main.GetComponent<RE4CameraController>() : null;
            if (cam != null) cam.AddShake(0.42f);

            Collider[] cols = Physics.OverlapSphere(blastOrigin, blastRadius, ~0, QueryTriggerInteraction.Collide);
            var hitSet = new HashSet<IDamageable>();

            foreach (var col in cols)
            {
                if (col.transform.IsChildOf(transform)) continue;
                var dmg = col.GetComponentInParent<IDamageable>();
                if (dmg == null || dmg.IsDead || hitSet.Contains(dmg)) continue;
                hitSet.Add(dmg);

                bool isPlayer = col.GetComponentInParent<PlayerHealth>() != null;
                Vector3 toTarget = col.bounds.center - blastOrigin;
                float dist = toTarget.magnitude;
                float falloff = Mathf.Lerp(1f, 0.45f, Mathf.Clamp01(dist / blastRadius));

                dmg.TakeDamage(new DamageInfo
                {
                    amount = isPlayer ? 220f * falloff : blastDamage * falloff,
                    hitZone = HitZoneType.Torso,
                    hitPoint = col.bounds.center,
                    hitDirection = toTarget.sqrMagnitude > 0.01f ? toTarget.normalized : Vector3.forward,
                    knockbackForce = knockbackForce * falloff,
                    isExplosion = true,
                    bonusStylePoints = 150,
                    instigator = instigator
                });
            }

            GrenadeProjectile.SpawnBlastVisual(blastOrigin, blastRadius, GrenadeType.Hand, 220f, knockbackForce, instigator);
            Destroy(gameObject);
        }
    }
}
