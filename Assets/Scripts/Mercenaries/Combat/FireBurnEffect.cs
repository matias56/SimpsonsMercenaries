using SimpsonsMercenaries.Core;
using SimpsonsMercenaries.Data;
using SimpsonsMercenaries.Enemies;
using SimpsonsMercenaries.Player;
using UnityEngine;

namespace SimpsonsMercenaries.Combat
{
    /*Añade un efecto de partículas para el fuego quemando a los personajes */
    public class FireBurnEffect : MonoBehaviour
    {
        public const float DefaultBurnDuration = 3.0f;
        public const float DefaultTickInterval = 0.5f;
        public const float DefaultPlayerDamagePerSecond = 25f;
        public const float DefaultNpcDamagePerSecond = 24f;

        private static readonly string[] TorsoBoneCandidates =
        {
            "mixamorig:Spine1",
            "mixamorig:Spine",
            "Spine_1",
            "Spine_2",
            "Pelvis",
            "mixamorig:Hips"
        };

        private static Texture2D _sharedFlameTexture;
        private static Material _sharedFlameMaterial;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticResources()
        {
            _sharedFlameTexture = null;
            _sharedFlameMaterial = null;
        }

        public bool IsBurning => _isBurning;
        public float RemainingDuration => _isBurning ? Mathf.Max(0f, _remainingDuration) : 0f;

        private IDamageable _damageable;
        private Transform _followBone;
        private GameObject _instigator;
        private GameObject _vfxRoot;
        private ParticleSystem _flameParticles;
        private ParticleSystem _emberParticles;
        private Light _fireLight;

        private bool _isBurning;
        private float _remainingDuration;
        private float _damagePerSecond;
        private float _tickTimer;
        private float _fadeOutTimer;
        private bool _fadingOut;
        private float _flickerSeed;

        public static FireBurnEffect Ignite(
            GameObject target,
            float duration = DefaultBurnDuration,
            float damagePerSecond = -1f,
            GameObject instigator = null)
        {
            if (target == null) return null;

            IDamageable damageable = target.GetComponent<IDamageable>();
            if (damageable == null) damageable = target.GetComponentInParent<IDamageable>();
            if (damageable == null) return null;

            Component damageableComp = damageable as Component;
            GameObject ownerObj = damageableComp != null ? damageableComp.gameObject : target;
            if (ownerObj == null) return null;

            bool isPlayer = ownerObj.GetComponent<PlayerHealth>() != null || ownerObj.GetComponent<RE4PlayerController>() != null;
            float resolvedDps = damagePerSecond > 0f
                ? damagePerSecond
                : (isPlayer ? DefaultPlayerDamagePerSecond : DefaultNpcDamagePerSecond);

            FireBurnEffect burn = ownerObj.GetComponent<FireBurnEffect>();
            if (burn == null)
            {
                burn = ownerObj.AddComponent<FireBurnEffect>();
            }

            burn.StartOrRefreshBurn(damageable, Mathf.Max(0.25f, duration), resolvedDps, instigator);
            return burn;
        }

        private void Awake()
        {
            _flickerSeed = Random.Range(0f, 100f);
        }

        private void StartOrRefreshBurn(IDamageable damageable, float duration, float dps, GameObject instigator)
        {
            _damageable = damageable;
            _instigator = instigator;
            _damagePerSecond = Mathf.Max(_damagePerSecond, dps);
            _remainingDuration = Mathf.Max(_remainingDuration, duration);

            if (!_isBurning)
            {
                _tickTimer = DefaultTickInterval;
            }

            _isBurning = true;
            _fadingOut = false;
            _fadeOutTimer = 0f;

            ResolveFollowBone();
            EnsureFireVfx();
            SetParticlesEmitting(true);
            SyncVfxPosition();
        }

        private void Update()
        {
            if (!_isBurning && !_fadingOut) return;

            if (MercenariesGameManager.Instance != null && !MercenariesGameManager.Instance.IsGameplayActive)
            {
                return;
            }

            float dt = Time.deltaTime;

            if (_isBurning)
            {
                bool targetDead = _damageable == null || _damageable.IsDead;
                if (targetDead)
                {
                    // Let flames linger briefly on freshly killed targets before extinguishing
                    _remainingDuration = Mathf.Min(_remainingDuration, 1.0f);
                }

                _remainingDuration -= dt;

                if (!targetDead)
                {
                    _tickTimer -= dt;
                    if (_tickTimer <= 0f)
                    {
                        _tickTimer += DefaultTickInterval;
                        ApplyBurnTick(DefaultTickInterval);
                    }
                }

                if (_remainingDuration <= 0f)
                {
                    BeginExtinguish();
                }
            }
            else if (_fadingOut)
            {
                _fadeOutTimer -= dt;
                if (_fadeOutTimer <= 0f)
                {
                    CleanupVfx();
                    _fadingOut = false;
                    enabled = false;
                }
            }

            UpdateFireLight();
        }

        private void LateUpdate()
        {
            if (_vfxRoot != null)
            {
                SyncVfxPosition();
            }
        }

        private void OnDisable()
        {
            if (_vfxRoot != null)
            {
                _vfxRoot.SetActive(false);
            }
        }

        private void OnEnable()
        {
            if (_vfxRoot != null && (_isBurning || _fadingOut))
            {
                _vfxRoot.SetActive(true);
            }
        }

        private void OnDestroy()
        {
            CleanupVfx();
        }

        private void ApplyBurnTick(float interval)
        {
            if (_damageable == null || _damageable.IsDead) return;

            float tickDamage = _damagePerSecond * interval;
            if (tickDamage <= 0f) return;

            Vector3 hitPos = GetBurnCenterWorld();
            _damageable.TakeDamage(new DamageInfo
            {
                amount = tickDamage,
                hitZone = HitZoneType.Torso,
                hitPoint = hitPos,
                hitDirection = Vector3.up,
                knockbackForce = 0f,
                isBurn = true,
                instigator = _instigator
            });
        }

        private void BeginExtinguish()
        {
            _isBurning = false;
            _fadingOut = true;
            _fadeOutTimer = 0.75f;
            SetParticlesEmitting(false);
        }

        private void ResolveFollowBone()
        {
            if (_followBone != null && _followBone.gameObject.activeInHierarchy) return;
            _followBone = null;

            for (int i = 0; i < TorsoBoneCandidates.Length; i++)
            {
                Transform found = FindChildRecursive(transform, TorsoBoneCandidates[i]);
                if (found != null && found.gameObject.activeInHierarchy)
                {
                    _followBone = found;
                    return;
                }
            }
        }

        private Vector3 GetBurnCenterWorld()
        {
            if (_followBone != null && _followBone.gameObject.activeInHierarchy)
            {
                return _followBone.position;
            }

            MercenaryEnemy enemy = GetComponent<MercenaryEnemy>();
            if (enemy != null) return enemy.CenterPosition;

            return transform.position + Vector3.up * 0.95f;
        }

        private void SyncVfxPosition()
        {
            if (_vfxRoot == null) return;
            if (_followBone == null || !_followBone.gameObject.activeInHierarchy)
            {
                ResolveFollowBone();
            }

            _vfxRoot.transform.position = GetBurnCenterWorld();
            _vfxRoot.transform.rotation = Quaternion.identity;
        }

        private void EnsureFireVfx()
        {
            enabled = true;
            if (_vfxRoot != null)
            {
                _vfxRoot.SetActive(true);
                return;
            }

            _vfxRoot = new GameObject("FireBurnVFX");
            _vfxRoot.transform.SetParent(transform, false);
            _vfxRoot.transform.localScale = Vector3.one;

            Material fireMat = GetOrCreateFlameMaterial();

            var flameObj = new GameObject("Flames");
            flameObj.transform.SetParent(_vfxRoot.transform, false);
            _flameParticles = flameObj.AddComponent<ParticleSystem>();
            ConfigureFlameParticles(_flameParticles, fireMat);

            var emberObj = new GameObject("Embers");
            emberObj.transform.SetParent(_vfxRoot.transform, false);
            _emberParticles = emberObj.AddComponent<ParticleSystem>();
            ConfigureEmberParticles(_emberParticles, fireMat);

            var lightObj = new GameObject("FireLight");
            lightObj.transform.SetParent(_vfxRoot.transform, false);
            lightObj.transform.localPosition = new Vector3(0f, 0.2f, 0f);
            _fireLight = lightObj.AddComponent<Light>();
            _fireLight.type = LightType.Point;
            _fireLight.color = new Color(1f, 0.45f, 0.1f);
            _fireLight.range = 3.8f;
            _fireLight.intensity = 2.8f;
            _fireLight.shadows = LightShadows.None;
        }

        private void SetParticlesEmitting(bool emit)
        {
            if (_flameParticles != null)
            {
                var em = _flameParticles.emission;
                em.enabled = emit;
                if (emit && !_flameParticles.isPlaying) _flameParticles.Play();
            }
            if (_emberParticles != null)
            {
                var em = _emberParticles.emission;
                em.enabled = emit;
                if (emit && !_emberParticles.isPlaying) _emberParticles.Play();
            }
        }

        private void UpdateFireLight()
        {
            if (_fireLight == null) return;

            float flicker = 0.78f + 0.42f * Mathf.PerlinNoise(_flickerSeed, Time.time * 14f);
            if (_isBurning)
            {
                float endFade = Mathf.Clamp01(_remainingDuration / 0.45f);
                _fireLight.intensity = 2.8f * flicker * endFade;
            }
            else if (_fadingOut)
            {
                _fireLight.intensity = 2.0f * flicker * Mathf.Clamp01(_fadeOutTimer / 0.75f);
            }
            else
            {
                _fireLight.intensity = 0f;
            }
        }

        private void CleanupVfx()
        {
            if (_vfxRoot != null)
            {
                Destroy(_vfxRoot);
                _vfxRoot = null;
                _flameParticles = null;
                _emberParticles = null;
                _fireLight = null;
            }
        }

        private static void ConfigureFlameParticles(ParticleSystem ps, Material mat)
        {
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.62f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.45f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.68f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = -0.35f;
            main.maxParticles = 80;

            var emission = ps.emission;
            emission.rateOverTime = 34f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.34f;

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.96f, 0.55f), 0.0f),
                    new GradientColorKey(new Color(1f, 0.52f, 0.08f), 0.35f),
                    new GradientColorKey(new Color(0.92f, 0.16f, 0.03f), 0.75f),
                    new GradientColorKey(new Color(0.25f, 0.05f, 0.02f), 1.0f)
                },
                new[]
                {
                    new GradientAlphaKey(0.0f, 0.0f),
                    new GradientAlphaKey(0.95f, 0.12f),
                    new GradientAlphaKey(0.75f, 0.68f),
                    new GradientAlphaKey(0.0f, 1.0f)
                });
            colOverLife.color = new ParticleSystem.MinMaxGradient(grad);

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            AnimationCurve sizeCurve = new AnimationCurve(
                new Keyframe(0f, 0.55f),
                new Keyframe(0.22f, 1.05f),
                new Keyframe(1f, 0.18f));
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private static void ConfigureEmberParticles(ParticleSystem ps, Material mat)
        {
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.1f, 2.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.13f);
            main.gravityModifier = -0.25f;
            main.maxParticles = 40;

            var emission = ps.emission;
            emission.rateOverTime = 16f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 28f;
            shape.radius = 0.28f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.95f, 0.65f), 0.0f),
                    new GradientColorKey(new Color(1f, 0.45f, 0.08f), 0.7f),
                    new GradientColorKey(new Color(0.8f, 0.15f, 0.02f), 1.0f)
                },
                new[]
                {
                    new GradientAlphaKey(1f, 0.0f),
                    new GradientAlphaKey(0.85f, 0.65f),
                    new GradientAlphaKey(0f, 1.0f)
                });
            colOverLife.color = new ParticleSystem.MinMaxGradient(grad);

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        public static Material GetOrCreateFlameMaterial()
        {
            if (_sharedFlameMaterial != null) return _sharedFlameMaterial;

            if (_sharedFlameTexture == null)
            {
                _sharedFlameTexture = BuildSoftRadialTexture(64);
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Particles/Standard Unlit")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Sprites/Default");

            _sharedFlameMaterial = new Material(shader)
            {
                name = "Mat_ProceduralFireParticle"
            };

            if (_sharedFlameMaterial.HasProperty("_BaseMap")) _sharedFlameMaterial.SetTexture("_BaseMap", _sharedFlameTexture);
            if (_sharedFlameMaterial.HasProperty("_MainTex")) _sharedFlameMaterial.SetTexture("_MainTex", _sharedFlameTexture);
            if (_sharedFlameMaterial.HasProperty("_BaseColor")) _sharedFlameMaterial.SetColor("_BaseColor", Color.white);
            if (_sharedFlameMaterial.HasProperty("_Color")) _sharedFlameMaterial.SetColor("_Color", Color.white);
            if (_sharedFlameMaterial.HasProperty("_Surface")) _sharedFlameMaterial.SetFloat("_Surface", 1f);
            if (_sharedFlameMaterial.HasProperty("_Blend")) _sharedFlameMaterial.SetFloat("_Blend", 2f); // Additive
            if (_sharedFlameMaterial.HasProperty("_SrcBlend")) _sharedFlameMaterial.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (_sharedFlameMaterial.HasProperty("_DstBlend")) _sharedFlameMaterial.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            if (_sharedFlameMaterial.HasProperty("_ZWrite")) _sharedFlameMaterial.SetFloat("_ZWrite", 0f);
            if (_sharedFlameMaterial.HasProperty("_Cull")) _sharedFlameMaterial.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);

            _sharedFlameMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _sharedFlameMaterial.SetOverrideTag("RenderType", "Transparent");
            _sharedFlameMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;

            return _sharedFlameMaterial;
        }

        private static Texture2D BuildSoftRadialTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Tex_ProceduralSoftFlame",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color[] pixels = new Color[size * size];
            float half = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(1f - dist);
                    alpha = alpha * alpha * (3f - 2f * alpha); // Smooth radial falloff
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return tex;
        }

        private static Transform FindChildRecursive(Transform root, string targetName)
        {
            if (root == null || string.IsNullOrEmpty(targetName)) return null;
            if (root.name == targetName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindChildRecursive(root.GetChild(i), targetName);
                if (found != null) return found;
            }
            return null;
        }
    }
}
