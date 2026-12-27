using System.Collections;
using System.Collections.Generic;
using SimpsonsMercenaries.Audio;
using SimpsonsMercenaries.Core;
using SimpsonsMercenaries.Data;
using SimpsonsMercenaries.Enemies;
using SimpsonsMercenaries.Player;
using UnityEngine;

namespace SimpsonsMercenaries.Combat
{
    /*Granadas que son lanzadas, rebotan y explotan en un radio. Mano, incendiarias y flash. */
    [RequireComponent(typeof(Rigidbody))]
    public class GrenadeProjectile : MonoBehaviour
    {
        public GrenadeType grenadeType = GrenadeType.Hand;
        public float blastRadius = 7.5f;
        public float damage = 900f;
        public float fuseTime = 1.9f;
        public float knockbackForce = 14f;
        public float incendiaryBurnDuration = FireBurnEffect.DefaultBurnDuration;
        public float incendiaryFireZoneDuration = 3.0f;

        private GameObject _owner;
        private bool _detonated;
        private Rigidbody _rb;

        public static GrenadeProjectile SpawnAndThrow(GrenadeProjectile prefab, WeaponData weapon, Vector3 origin, Vector3 velocity, GameObject owner)
        {
            GameObject visualPrefab = prefab != null
                ? prefab.gameObject
                : (weapon != null ? weapon.customModelPrefab : null);

            GrenadeType type = weapon != null && weapon.grenadeType != GrenadeType.None ? weapon.grenadeType : GrenadeType.Hand;
            float dmg = weapon != null ? weapon.damage : 900f;
            float radius = weapon != null ? weapon.grenadeBlastRadius : 7.5f;
            float fuse = weapon != null ? weapon.grenadeFuseTime : 1.9f;
            float knockback = weapon != null ? weapon.knockbackForce : 14f;

            return SpawnAndThrow(visualPrefab, type, dmg, radius, fuse, knockback, origin, velocity, owner);
        }

        public static GrenadeProjectile SpawnAndThrow(
            GameObject grenadeVisualPrefab,
            GrenadeType type,
            float damage,
            float blastRadius,
            float fuseTime,
            float knockbackForce,
            Vector3 origin,
            Vector3 velocity,
            GameObject owner)
        {
            GrenadeType resolvedType = type == GrenadeType.None ? GrenadeType.Hand : type;
            GrenadeProjectile proj;
            bool isFallbackPrimitive = false;

            if (grenadeVisualPrefab != null)
            {
                GameObject go = Instantiate(grenadeVisualPrefab, origin, Quaternion.identity);
                go.name = $"Grenade_{resolvedType}";

                Rigidbody rb = go.GetComponent<Rigidbody>();
                if (rb == null)
                {
                    rb = go.AddComponent<Rigidbody>();
                    rb.mass = 0.6f;
                    rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                }

                if (go.GetComponentInChildren<Collider>() == null)
                {
                    SphereCollider sc = go.AddComponent<SphereCollider>();
                    Renderer r = go.GetComponentInChildren<Renderer>();
                    if (r != null)
                    {
                        Bounds b = r.bounds;
                        sc.center = go.transform.InverseTransformPoint(b.center);
                        sc.radius = Mathf.Clamp(b.extents.magnitude * 0.55f, 0.06f, 0.25f);
                    }
                    else
                    {
                        sc.radius = 0.09f;
                    }
                }

                proj = go.GetComponent<GrenadeProjectile>();
                if (proj == null)
                {
                    proj = go.AddComponent<GrenadeProjectile>();
                }
            }
            else
            {
                isFallbackPrimitive = true;
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                go.name = $"Grenade_{resolvedType}";
                go.transform.position = origin;
                go.transform.localScale = Vector3.one * 0.22f;
                var rb = go.AddComponent<Rigidbody>();
                rb.mass = 0.6f;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                proj = go.AddComponent<GrenadeProjectile>();
            }

            proj._owner = owner;
            proj.grenadeType = resolvedType;
            proj.blastRadius = blastRadius;
            proj.damage = damage;
            proj.fuseTime = fuseTime;
            proj.knockbackForce = knockbackForce;

            if (isFallbackPrimitive)
            {
                proj.ApplyVisualColor();
            }
            proj.IgnoreOwnerCollisions(owner);
            proj.Launch(velocity);
            return proj;
        }

        private void IgnoreOwnerCollisions(GameObject owner)
        {
            if (owner == null) return;

            Collider[] projCols = GetComponentsInChildren<Collider>(true);
            Collider[] ownerCols = owner.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < projCols.Length; i++)
            {
                if (projCols[i] == null || !projCols[i].enabled) continue;
                for (int j = 0; j < ownerCols.Length; j++)
                {
                    if (ownerCols[j] == null || !ownerCols[j].enabled) continue;
                    Physics.IgnoreCollision(projCols[i], ownerCols[j], true);
                }
            }
        }

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
        }

        private void ApplyVisualColor()
        {
            var r = GetComponentInChildren<Renderer>();
            if (r == null) return;
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(lit);
            Color c = grenadeType == GrenadeType.Flash
                ? new Color(0.25f, 0.55f, 1f)
                : (grenadeType == GrenadeType.Incendiary ? new Color(0.95f, 0.25f, 0.1f) : new Color(0.22f, 0.45f, 0.2f));
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
            r.sharedMaterial = mat;
        }

        public void Launch(Vector3 velocity)
        {
            if (_rb == null) _rb = GetComponent<Rigidbody>();
            _rb.linearVelocity = velocity;
            _rb.angularVelocity = Random.insideUnitSphere * 8f;
            StartCoroutine(FuseRoutine());
        }

        private IEnumerator FuseRoutine()
        {
            yield return new WaitForSeconds(fuseTime);
            Detonate();
        }

        private void Detonate()
        {
            if (_detonated) return;
            _detonated = true;

            bool isFlash = grenadeType == GrenadeType.Flash;
            bool isIncendiary = grenadeType == GrenadeType.Incendiary;
            ProceduralAudioManager.Instance?.PlayExplosion(isFlash);

            var cam = Camera.main != null ? Camera.main.GetComponent<RE4CameraController>() : null;
            if (cam != null) cam.AddShake(isFlash ? 0.18f : 0.4f);

            Collider[] cols = Physics.OverlapSphere(transform.position, blastRadius, ~0, QueryTriggerInteraction.Collide);
            var damaged = new HashSet<IDamageable>();
            var ignited = new HashSet<GameObject>();
            bool triggeredPlayerFlash = false;
            float playerExplosionBaseDamage = isIncendiary ? 120f : 210f;

            foreach (var col in cols)
            {
                if (col == null) continue;

                var playerHealth = col.GetComponentInParent<PlayerHealth>();
                bool isPlayer = playerHealth != null;

                if (isFlash && isPlayer)
                {
                    if (!triggeredPlayerFlash)
                    {
                        triggeredPlayerFlash = true;
                        float distToPlayer = Vector3.Distance(col.bounds.center, transform.position);
                        float flashStrength = Mathf.Lerp(1f, 0.65f, Mathf.Clamp01(distToPlayer / Mathf.Max(0.1f, blastRadius)));
                        var playerCtrl = col.GetComponentInParent<RE4PlayerController>();
                        if (playerCtrl != null)
                        {
                            playerCtrl.ApplyFlashDisorientation(flashStrength, duration: 4.6f, triggerFlashSpike: true);
                        }
                        else if (cam != null)
                        {
                            cam.TriggerFlashDisorientation(flashStrength, duration: 4.6f, triggerFlashSpike: true);
                        }
                    }
                    continue;
                }

                var target = col.GetComponentInParent<IDamageable>();
                if (target == null || target.IsDead || damaged.Contains(target)) continue;
                damaged.Add(target);

                Vector3 toTarget = col.bounds.center - transform.position;
                float dist = toTarget.magnitude;
                float falloff = Mathf.Lerp(1f, 0.45f, Mathf.Clamp01(dist / Mathf.Max(0.1f, blastRadius)));

                float enemyBlastDmg = isIncendiary
                    ? Mathf.Min(damage, 165f) * falloff
                    : damage * falloff;

                target.TakeDamage(new DamageInfo
                {
                    amount = isFlash ? 20f : (isPlayer ? playerExplosionBaseDamage * falloff : enemyBlastDmg),
                    hitZone = HitZoneType.Torso,
                    hitPoint = col.bounds.center,
                    hitDirection = toTarget.sqrMagnitude > 0.01f ? toTarget.normalized : Vector3.forward,
                    knockbackForce = isFlash ? 0f : knockbackForce * falloff,
                    isExplosion = !isFlash,
                    isFlash = isFlash,
                    bonusStylePoints = isFlash || isPlayer ? 0 : 100,
                    instigator = _owner
                });

                if (isIncendiary)
                {
                    Component targetComp = target as Component;
                    GameObject targetObj = targetComp != null ? targetComp.gameObject : col.gameObject;
                    if (targetObj != null && (isPlayer || targetObj.GetComponent<MercenaryEnemy>() != null) && ignited.Add(targetObj))
                    {
                        FireBurnEffect.Ignite(targetObj, incendiaryBurnDuration, -1f, _owner);
                    }
                }
            }

            if (isIncendiary)
            {
                IncendiaryFireZone.Spawn(
                    transform.position,
                    Mathf.Max(2.2f, blastRadius * 0.65f),
                    incendiaryFireZoneDuration,
                    incendiaryBurnDuration,
                    _owner);
            }

            if (isFlash)
            {
                if (!triggeredPlayerFlash)
                {
                    var playerCtrl = FindFirstObjectByType<RE4PlayerController>();
                    if (playerCtrl != null)
                    {
                        float distToPlayer = Vector3.Distance(playerCtrl.transform.position + Vector3.up * 1.0f, transform.position);
                        if (distToPlayer <= blastRadius)
                        {
                            triggeredPlayerFlash = true;
                            float flashStrength = Mathf.Lerp(1f, 0.65f, Mathf.Clamp01(distToPlayer / Mathf.Max(0.1f, blastRadius)));
                            playerCtrl.ApplyFlashDisorientation(flashStrength, duration: 4.6f, triggerFlashSpike: true);
                        }
                    }
                }

                FlashExplosionZone.Spawn(transform.position, blastRadius, duration: 3.5f, playerInitiallyInside: triggeredPlayerFlash);
            }

            SpawnBlastVisual(
                transform.position,
                blastRadius,
                grenadeType,
                isFlash ? 0f : playerExplosionBaseDamage,
                isFlash ? 0f : knockbackForce,
                _owner);
            Destroy(gameObject);
        }

        public static void SpawnBlastVisual(
            Vector3 pos,
            float radius,
            GrenadeType type,
            float activePlayerDamage = 0f,
            float activeKnockbackForce = 0f,
            GameObject instigator = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "BlastFX";
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * (radius * 0.35f);
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);

            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            var mat = new Material(unlit);
            Color c = type == GrenadeType.Flash
                ? new Color(0.95f, 0.98f, 1f, 0.95f)
                : (type == GrenadeType.Incendiary ? new Color(1f, 0.38f, 0.08f, 0.9f) : new Color(1f, 0.65f, 0.15f, 0.9f));
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
            go.GetComponent<Renderer>().sharedMaterial = mat;

            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = c;
            light.range = radius * 2.2f;
            light.intensity = 10f;

            var expand = go.AddComponent<BlastExpandEffect>();
            expand.grenadeType = type;
            expand.maxScale = radius * 1.45f;
            expand.duration = type == GrenadeType.Flash ? 0.25f : 0.38f;
            expand.blastRadius = radius;
            expand.activePlayerDamage = activePlayerDamage;
            expand.activeKnockbackForce = activeKnockbackForce;
            expand.instigator = instigator;
            expand.checkPlayerExplosionContact = type != GrenadeType.Flash && activePlayerDamage > 0f;
        }
    }

    public class BlastExpandEffect : MonoBehaviour
    {
        public GrenadeType grenadeType = GrenadeType.Hand;
        public float maxScale = 10f;
        public float duration = 0.35f;
        public float blastRadius = 7.5f;
        public float activePlayerDamage;
        public float activeKnockbackForce = 14f;
        public GameObject instigator;
        public bool checkPlayerExplosionContact;

        private float _elapsed;
        private Light _light;
        private bool _hitPlayer;
        private readonly HashSet<GameObject> _ignitedTargets = new HashSet<GameObject>();

        private void Awake()
        {
            _light = GetComponent<Light>();
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_elapsed / Mathf.Max(0.05f, duration));
            float s = Mathf.Lerp(0.8f, maxScale, 1f - (1f - t) * (1f - t));
            transform.localScale = Vector3.one * s;
            if (_light != null) _light.intensity = Mathf.Lerp(10f, 0f, t);

            float currentRadius = Mathf.Min(blastRadius, s * 0.5f);

            // Catch player running into the active expanding fireball
            if (checkPlayerExplosionContact && !_hitPlayer && t < 0.78f)
            {
                var playerCtrl = FindFirstObjectByType<RE4PlayerController>();
                if (playerCtrl != null && !playerCtrl.IsExplosionDowned && playerCtrl.CurrentState != PlayerState.Dead)
                {
                    var playerHealth = playerCtrl.health != null ? playerCtrl.health : playerCtrl.GetComponent<PlayerHealth>();
                    if (playerHealth != null && !playerHealth.IsDead)
                    {
                        Vector3 playerCenter = playerCtrl.transform.position + Vector3.up * 1.0f;
                        Vector3 toPlayer = playerCenter - transform.position;
                        float dist = toPlayer.magnitude;
                        if (dist <= currentRadius)
                        {
                            _hitPlayer = true;
                            float falloff = Mathf.Lerp(1f, 0.45f, Mathf.Clamp01(dist / Mathf.Max(0.1f, blastRadius)));
                            if (!playerHealth.IsInvulnerable)
                            {
                                playerHealth.TakeDamage(new DamageInfo
                                {
                                    amount = activePlayerDamage * falloff,
                                    hitZone = HitZoneType.Torso,
                                    hitPoint = playerCenter,
                                    hitDirection = toPlayer.sqrMagnitude > 0.01f ? toPlayer.normalized : -playerCtrl.transform.forward,
                                    knockbackForce = activeKnockbackForce * falloff,
                                    isExplosion = true,
                                    instigator = instigator
                                });
                            }

                            if (grenadeType == GrenadeType.Incendiary && _ignitedTargets.Add(playerCtrl.gameObject))
                            {
                                FireBurnEffect.Ignite(playerCtrl.gameObject, FireBurnEffect.DefaultBurnDuration, -1f, instigator);
                            }
                        }
                    }
                }
            }

            // Ignite any NPCs or characters touching an expanding incendiary fireball
            if (grenadeType == GrenadeType.Incendiary && t < 0.85f)
            {
                Collider[] cols = Physics.OverlapSphere(transform.position, currentRadius, ~0, QueryTriggerInteraction.Collide);
                for (int i = 0; i < cols.Length; i++)
                {
                    Collider col = cols[i];
                    if (col == null) continue;

                    var enemy = col.GetComponentInParent<MercenaryEnemy>();
                    if (enemy != null && !enemy.IsDead && _ignitedTargets.Add(enemy.gameObject))
                    {
                        FireBurnEffect.Ignite(enemy.gameObject, FireBurnEffect.DefaultBurnDuration, -1f, instigator);
                        continue;
                    }

                    var playerCtrl = col.GetComponentInParent<RE4PlayerController>();
                    if (playerCtrl != null && playerCtrl.CurrentState != PlayerState.Dead && _ignitedTargets.Add(playerCtrl.gameObject))
                    {
                        FireBurnEffect.Ignite(playerCtrl.gameObject, FireBurnEffect.DefaultBurnDuration, -1f, instigator);
                    }
                }
            }

            if (t >= 1f) Destroy(gameObject);
        }
    }

    /*Fuego que deja la granada incendiaria */
    public class IncendiaryFireZone : MonoBehaviour
    {
        public float zoneRadius = 4.8f;
        public float duration = 3.0f;
        public float burnDuration = FireBurnEffect.DefaultBurnDuration;
        public GameObject instigator;

        private float _elapsed;
        private float _scanTimer;
        private ParticleSystem _groundFlames;
        private Light _zoneLight;
        private float _flickerSeed;
        private bool _extinguishing;

        public static IncendiaryFireZone Spawn(
            Vector3 position,
            float radius,
            float duration = 3.0f,
            float burnDuration = FireBurnEffect.DefaultBurnDuration,
            GameObject instigator = null)
        {
            Vector3 groundPos = SnapToGround(position);
            var go = new GameObject("IncendiaryFireZone");
            go.transform.position = groundPos;

            var zone = go.AddComponent<IncendiaryFireZone>();
            zone.zoneRadius = Mathf.Max(1.5f, radius);
            zone.duration = Mathf.Max(0.5f, duration);
            zone.burnDuration = Mathf.Max(0.5f, burnDuration);
            zone.instigator = instigator;
            zone._flickerSeed = Random.Range(0f, 100f);
            zone.BuildVisuals();
            return zone;
        }

        private void BuildVisuals()
        {
            Material fireMat = FireBurnEffect.GetOrCreateFlameMaterial();

            var flamesObj = new GameObject("GroundFlames");
            flamesObj.transform.SetParent(transform, false);
            flamesObj.transform.localPosition = new Vector3(0f, 0.12f, 0f);
            _groundFlames = flamesObj.AddComponent<ParticleSystem>();
            _groundFlames.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = _groundFlames.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.42f, 0.85f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.65f, 1.25f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = -0.35f;
            main.maxParticles = 160;

            var emission = _groundFlames.emission;
            emission.rateOverTime = 75f;

            var shape = _groundFlames.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = zoneRadius * 0.85f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var colOverLife = _groundFlames.colorOverLifetime;
            colOverLife.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.92f, 0.45f), 0.0f),
                    new GradientColorKey(new Color(1f, 0.45f, 0.08f), 0.4f),
                    new GradientColorKey(new Color(0.88f, 0.14f, 0.02f), 0.8f),
                    new GradientColorKey(new Color(0.2f, 0.04f, 0.01f), 1.0f)
                },
                new[]
                {
                    new GradientAlphaKey(0.0f, 0.0f),
                    new GradientAlphaKey(0.9f, 0.15f),
                    new GradientAlphaKey(0.65f, 0.7f),
                    new GradientAlphaKey(0.0f, 1.0f)
                });
            colOverLife.color = new ParticleSystem.MinMaxGradient(grad);

            var sizeOverLife = _groundFlames.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.6f),
                new Keyframe(0.25f, 1.1f),
                new Keyframe(1f, 0.2f)));

            var psRenderer = _groundFlames.GetComponent<ParticleSystemRenderer>();
            psRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            psRenderer.sharedMaterial = fireMat;
            psRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            psRenderer.receiveShadows = false;
            _groundFlames.Play();

            var lightObj = new GameObject("ZoneFireLight");
            lightObj.transform.SetParent(transform, false);
            lightObj.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            _zoneLight = lightObj.AddComponent<Light>();
            _zoneLight.type = LightType.Point;
            _zoneLight.color = new Color(1f, 0.42f, 0.1f);
            _zoneLight.range = zoneRadius * 2.1f;
            _zoneLight.intensity = 5.5f;
            _zoneLight.shadows = LightShadows.None;
        }

        private void Update()
        {
            if (MercenariesGameManager.Instance != null && !MercenariesGameManager.Instance.IsGameplayActive)
            {
                return;
            }

            float dt = Time.deltaTime;
            _elapsed += dt;

            if (!_extinguishing)
            {
                _scanTimer -= dt;
                if (_scanTimer <= 0f)
                {
                    _scanTimer = 0.15f;
                    IgniteContactsInZone();
                }

                if (_elapsed >= duration)
                {
                    _extinguishing = true;
                    if (_groundFlames != null)
                    {
                        var em = _groundFlames.emission;
                        em.enabled = false;
                    }
                }
            }

            if (_zoneLight != null)
            {
                float flicker = 0.8f + 0.4f * Mathf.PerlinNoise(_flickerSeed, Time.time * 12f);
                float fade = _extinguishing
                    ? Mathf.Clamp01(1f - (_elapsed - duration) / 0.85f)
                    : Mathf.Clamp01(1f - (_elapsed / Mathf.Max(0.1f, duration)) * 0.35f);
                _zoneLight.intensity = 5.5f * flicker * fade;
            }

            if (_extinguishing && _elapsed >= duration + 0.95f)
            {
                Destroy(gameObject);
            }
        }

        private void IgniteContactsInZone()
        {
            Collider[] cols = Physics.OverlapSphere(transform.position + Vector3.up * 0.6f, zoneRadius, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < cols.Length; i++)
            {
                Collider col = cols[i];
                if (col == null) continue;

                var enemy = col.GetComponentInParent<MercenaryEnemy>();
                if (enemy != null && !enemy.IsDead)
                {
                    FireBurnEffect.Ignite(enemy.gameObject, burnDuration, -1f, instigator);
                    continue;
                }

                var playerCtrl = col.GetComponentInParent<RE4PlayerController>();
                if (playerCtrl != null && playerCtrl.CurrentState != PlayerState.Dead)
                {
                    FireBurnEffect.Ignite(playerCtrl.gameObject, burnDuration, -1f, instigator);
                }
            }
        }

        private static Vector3 SnapToGround(Vector3 origin)
        {
            RaycastHit[] hits = Physics.RaycastAll(origin + Vector3.up * 1.5f, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore);
            float bestDist = float.MaxValue;
            float bestY = origin.y;
            bool found = false;

            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].collider == null) continue;
                if (hits[i].collider.GetComponentInParent<MercenaryEnemy>() != null) continue;
                if (hits[i].collider.GetComponentInParent<RE4PlayerController>() != null) continue;
                if (hits[i].normal.y < 0.55f) continue;

                if (hits[i].distance < bestDist)
                {
                    bestDist = hits[i].distance;
                    bestY = hits[i].point.y;
                    found = true;
                }
            }

            if (found) origin.y = bestY;
            return origin;
        }
    }

    /// <summary>
    /// Lingering flash grenade explosion zone that makes the player's camera blurry and dizzy
    /// whenever the player is inside or walks into the flash blast area while it dissipates.
    /// </summary>
    public class FlashExplosionZone : MonoBehaviour
    {
        public float zoneRadius = 11f;
        public float duration = 3.5f;

        private float _elapsed;
        private bool _playerWasInside;
        private RE4PlayerController _player;
        private Material _hazeMat;
        private Color _baseColor = new Color(0.88f, 0.95f, 1f, 0.14f);

        public static FlashExplosionZone Spawn(Vector3 position, float radius, float duration = 3.5f, bool playerInitiallyInside = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "FlashExplosionZone";
            go.transform.position = position;
            go.transform.localScale = Vector3.one * (radius * 2f);

            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);

            var zone = go.AddComponent<FlashExplosionZone>();
            zone.zoneRadius = Mathf.Max(1f, radius);
            zone.duration = Mathf.Max(0.5f, duration);
            zone._playerWasInside = playerInitiallyInside;
            zone.SetupVisual(go.GetComponent<Renderer>());
            return zone;
        }

        private void SetupVisual(Renderer rend)
        {
            if (rend == null) return;

            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            _hazeMat = new Material(unlit);
            if (_hazeMat.HasProperty("_Surface")) _hazeMat.SetFloat("_Surface", 1f);
            if (_hazeMat.HasProperty("_Blend")) _hazeMat.SetFloat("_Blend", 0f);
            if (_hazeMat.HasProperty("_SrcBlend")) _hazeMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (_hazeMat.HasProperty("_DstBlend")) _hazeMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (_hazeMat.HasProperty("_ZWrite")) _hazeMat.SetFloat("_ZWrite", 0f);
            if (_hazeMat.HasProperty("_Cull")) _hazeMat.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
            _hazeMat.SetOverrideTag("RenderType", "Transparent");
            _hazeMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _hazeMat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;

            ApplyHazeAlpha(_baseColor.a);
            rend.sharedMaterial = _hazeMat;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
        }

        private void OnDestroy()
        {
            if (_hazeMat != null)
            {
                Destroy(_hazeMat);
                _hazeMat = null;
            }
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_elapsed / Mathf.Max(0.1f, duration));

            float alpha = _baseColor.a * (1f - t) * (1f - t * 0.5f);
            ApplyHazeAlpha(alpha);

            if (_player == null)
            {
                _player = FindFirstObjectByType<RE4PlayerController>();
            }

            if (_player != null && _player.CurrentState != PlayerState.Dead)
            {
                Vector3 playerCenter = _player.transform.position + Vector3.up * 1.0f;
                float dist = Vector3.Distance(playerCenter, transform.position);
                if (dist <= zoneRadius)
                {
                    bool justEntered = !_playerWasInside;
                    _playerWasInside = true;

                    float distFactor = Mathf.Lerp(1f, 0.6f, Mathf.Clamp01(dist / Mathf.Max(0.1f, zoneRadius)));
                    float lifeFactor = Mathf.Lerp(1f, 0.45f, t);
                    float intensity = Mathf.Clamp01(distFactor * lifeFactor);

                    _player.SustainFlashDisorientation(intensity, minRemainingDuration: 2.6f, triggerEntrySpike: justEntered);
                }
                else
                {
                    _playerWasInside = false;
                }
            }

            if (t >= 1f)
            {
                Destroy(gameObject);
            }
        }

        private void ApplyHazeAlpha(float alpha)
        {
            if (_hazeMat == null) return;
            Color c = new Color(_baseColor.r, _baseColor.g, _baseColor.b, Mathf.Clamp01(alpha));
            if (_hazeMat.HasProperty("_BaseColor")) _hazeMat.SetColor("_BaseColor", c);
            if (_hazeMat.HasProperty("_Color")) _hazeMat.SetColor("_Color", c);
        }
    }
}
