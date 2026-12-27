using System.Collections.Generic;
using SimpsonsMercenaries.Enemies;
using UnityEngine;
using UnityEngine.AI;

namespace SimpsonsMercenaries.Menu
{
    /*Controla las posiciones de los assets en el Diorama 3D */
    public class MenuDioramaController : MonoBehaviour
    {
        [Header("Actores 3D")]
        public GameObject homerInstance;
        public List<GameObject> zombieInstances = new List<GameObject>();
        public Camera menuCamera;

        [Header("Vínculos Pistola (Homer Wrist_R)")]
        public GameObject pistolPrefab;
        public string rightHandBoneName = "Wrist_R";
        public Vector3 pistolGripLocalOffset = Vector3.zero;
        public Vector3 pistolGripLocalEuler = new Vector3(0f, 180f, -90f);
        public bool enableRedLaserSight = true;

        [Header("Cámara Cinemática")]
        public bool enableCameraDrift = true;
        public float driftAmplitudeX = 0.08f;
        public float driftAmplitudeY = 0.04f;
        public float driftSpeed = 0.55f;
        public Vector3 lookTargetOffset = new Vector3(0.05f, 1.24f, 0f);

        [Header("Iluminación")]
        public Light dramaticAccentLight;
        public float accentLightBaseIntensity = 2.6f;

        private Animator _homerAnimator;
        private Transform _pistolMount;
        private LineRenderer _laserLine;
        private Vector3 _camBasePos;
        private Quaternion _camBaseRot;
        private bool _camBaseCaptured;

        private static readonly int MoveSpeedHash = Animator.StringToHash("MoveSpeed");
        private static readonly int IsRunningHash = Animator.StringToHash("IsRunning");
        private static readonly int IsAimingHash = Animator.StringToHash("IsAiming");
        private static readonly int WeaponStyleHash = Animator.StringToHash("WeaponStyle");
        private static readonly int MoveAnimSpeedHash = Animator.StringToHash("MoveAnimSpeed");

        private void Start()
        {
            if (menuCamera == null) menuCamera = Camera.main;
            if (menuCamera != null)
            {
                _camBasePos = menuCamera.transform.position;
                _camBaseRot = menuCamera.transform.rotation;
                _camBaseCaptured = true;
            }

            SetupHomerPoseAndWeapon();
            SetupSurroundingZombies();
            SetupRedLaserSight();
        }

        private void SetupHomerPoseAndWeapon()
        {
            if (homerInstance == null) return;

            global::Character charComp = homerInstance.GetComponentInChildren<global::Character>(true);
            if (charComp != null) charComp.enabled = false;

            foreach (Collider col in homerInstance.GetComponentsInChildren<Collider>(true))
            {
                if (col != null) col.enabled = false;
            }

            if (menuCamera != null)
            {
                Vector3 toCam = menuCamera.transform.position - homerInstance.transform.position;
                toCam.y = 0f;
                if (toCam.sqrMagnitude > 0.001f)
                {
                    homerInstance.transform.rotation = Quaternion.LookRotation(toCam.normalized, Vector3.up);
                }
            }

            _homerAnimator = homerInstance.GetComponentInChildren<Animator>(true);
            if (_homerAnimator != null)
            {
                _homerAnimator.applyRootMotion = false;
                _homerAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                ApplyHomerAimParameters(_homerAnimator);
                if (_homerAnimator.HasState(0, Animator.StringToHash("Pistol Aim")))
                {
                    _homerAnimator.Play("Pistol Aim", 0, 0f);
                }
                _homerAnimator.Update(0.05f);
            }

            EnsurePistolMounted();
        }

        private void ApplyHomerAimParameters(Animator anim)
        {
            if (anim == null || anim.runtimeAnimatorController == null) return;
            foreach (AnimatorControllerParameter p in anim.parameters)
            {
                if (p.nameHash == MoveSpeedHash && p.type == AnimatorControllerParameterType.Float)
                    anim.SetFloat(MoveSpeedHash, 0f);
                else if (p.nameHash == IsRunningHash && p.type == AnimatorControllerParameterType.Bool)
                    anim.SetBool(IsRunningHash, false);
                else if (p.nameHash == IsAimingHash && p.type == AnimatorControllerParameterType.Bool)
                    anim.SetBool(IsAimingHash, true);
                else if (p.nameHash == WeaponStyleHash && p.type == AnimatorControllerParameterType.Int)
                    anim.SetInteger(WeaponStyleHash, 0);
            }
        }

        private void EnsurePistolMounted()
        {
            if (homerInstance == null) return;

            Transform handBone = FindChildRecursive(homerInstance.transform, rightHandBoneName);
            if (handBone == null)
            {
                handBone = FindChildRecursive(homerInstance.transform, "RightHand");
            }
            if (handBone == null) return;

            _pistolMount = handBone.Find("MenuPistolMount");
            if (_pistolMount == null)
            {
                var mountGo = new GameObject("MenuPistolMount");
                _pistolMount = mountGo.transform;
                _pistolMount.SetParent(handBone, false);
            }

            Vector3 parentLossy = handBone.lossyScale;
            Vector3 invScale = new Vector3(
                Mathf.Abs(parentLossy.x) > 0.0001f ? 1f / parentLossy.x : 1f,
                Mathf.Abs(parentLossy.y) > 0.0001f ? 1f / parentLossy.y : 1f,
                Mathf.Abs(parentLossy.z) > 0.0001f ? 1f / parentLossy.z : 1f);

            _pistolMount.localScale = invScale;
            _pistolMount.localPosition = Vector3.Scale(pistolGripLocalOffset, invScale);
            _pistolMount.localEulerAngles = pistolGripLocalEuler;

            if (_pistolMount.childCount == 0 && pistolPrefab != null)
            {
                GameObject gun = Instantiate(pistolPrefab, _pistolMount);
                gun.name = "MenuBlacktailPistol";
                gun.transform.localPosition = Vector3.zero;
                gun.transform.localRotation = Quaternion.identity;
                gun.transform.localScale = Vector3.one;

                foreach (Collider col in gun.GetComponentsInChildren<Collider>(true))
                {
                    if (col != null) Destroy(col);
                }
            }
        }

        private void SetupSurroundingZombies()
        {
            Vector3 homerPos = homerInstance != null ? homerInstance.transform.position : Vector3.zero;

            for (int i = 0; i < zombieInstances.Count; i++)
            {
                GameObject z = zombieInstances[i];
                if (z == null) continue;

                MercenaryEnemy enemy = z.GetComponent<MercenaryEnemy>();
                if (enemy != null) enemy.enabled = false;

                ZombieAnimatorBridge bridge = z.GetComponent<ZombieAnimatorBridge>();
                if (bridge != null) bridge.enabled = false;

                NavMeshAgent agent = z.GetComponent<NavMeshAgent>();
                if (agent != null) agent.enabled = false;

                foreach (Collider col in z.GetComponentsInChildren<Collider>(true))
                {
                    if (col != null) col.enabled = false;
                }

                ZombieSkinController skin = z.GetComponentInChildren<ZombieSkinController>(true);
                if (skin != null && skin.SkinCount > 0)
                {
                    skin.randomizeOnSpawn = false;
                    skin.defaultSkinIndex = i % skin.SkinCount;
                    skin.ApplySkin(skin.defaultSkinIndex, notify: false);
                }

                Vector3 toHomer = homerPos - z.transform.position;
                toHomer.y = 0f;
                if (toHomer.sqrMagnitude > 0.01f)
                {
                    z.transform.rotation = Quaternion.LookRotation(toHomer.normalized, Vector3.up);
                }

                Animator zAnim = z.GetComponentInChildren<Animator>(true);
                if (zAnim != null)
                {
                    zAnim.applyRootMotion = false;
                    zAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    zAnim.speed = 0.72f + (i % 3) * 0.14f;

                    bool playSlowCreep = (i % 2 == 0);
                    foreach (AnimatorControllerParameter p in zAnim.parameters)
                    {
                        if (p.nameHash == MoveSpeedHash && p.type == AnimatorControllerParameterType.Float)
                            zAnim.SetFloat(MoveSpeedHash, playSlowCreep ? 0.55f : 0f);
                        else if (p.nameHash == MoveAnimSpeedHash && p.type == AnimatorControllerParameterType.Float)
                            zAnim.SetFloat(MoveAnimSpeedHash, 0.75f);
                    }

                    string targetState = playSlowCreep ? "Walk" : "Idle";
                    if (zAnim.HasState(0, Animator.StringToHash(targetState)))
                    {
                        zAnim.Play(targetState, 0, (i * 0.23f) % 1f);
                    }
                }
            }
        }

        private void SetupRedLaserSight()
        {
            if (!enableRedLaserSight || _pistolMount == null) return;

            var laserGo = new GameObject("MenuRedLaser");
            laserGo.transform.SetParent(transform, false);
            _laserLine = laserGo.AddComponent<LineRenderer>();
            _laserLine.useWorldSpace = true;
            _laserLine.positionCount = 2;
            _laserLine.startWidth = 0.008f;
            _laserLine.endWidth = 0.004f;
            _laserLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _laserLine.receiveShadows = false;

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            Material mat = new Material(shader);
            Color laserCol = new Color(1f, 0.07f, 0.07f, 0.85f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", laserCol);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", laserCol);
            _laserLine.material = mat;
            _laserLine.startColor = laserCol;
            _laserLine.endColor = new Color(1f, 0.05f, 0.05f, 0.25f);
        }

        private void LateUpdate()
        {
            if (_homerAnimator != null)
            {
                ApplyHomerAimParameters(_homerAnimator);
            }

            if (enableCameraDrift && menuCamera != null && _camBaseCaptured)
            {
                float t = Time.unscaledTime * driftSpeed;
                Vector3 drift = new Vector3(
                    Mathf.Sin(t) * driftAmplitudeX,
                    Mathf.Cos(t * 0.78f) * driftAmplitudeY,
                    Mathf.Sin(t * 0.45f) * 0.04f);

                menuCamera.transform.position = _camBasePos + drift;

                if (homerInstance != null)
                {
                    Vector3 target = homerInstance.transform.position + lookTargetOffset;
                    target += menuCamera.transform.right * -0.45f;
                    Quaternion desired = Quaternion.LookRotation((target - menuCamera.transform.position).normalized, Vector3.up);
                    menuCamera.transform.rotation = Quaternion.Slerp(_camBaseRot, desired, 0.35f);
                }
            }

            if (dramaticAccentLight != null)
            {
                float flicker = 0.90f + 0.10f * Mathf.Sin(Time.unscaledTime * 3.1f) + 0.04f * Mathf.Sin(Time.unscaledTime * 11.7f);
                dramaticAccentLight.intensity = accentLightBaseIntensity * flicker;
            }

            if (_laserLine != null && _pistolMount != null && menuCamera != null)
            {
                Vector3 start = _pistolMount.position + _pistolMount.forward * 0.14f + Vector3.up * 0.04f;
                Vector3 toCam = (menuCamera.transform.position + Vector3.down * 0.08f) - start;
                float dist = Mathf.Max(0.4f, toCam.magnitude - 0.35f);
                Vector3 end = start + toCam.normalized * dist;
                _laserLine.SetPosition(0, start);
                _laserLine.SetPosition(1, end);
            }
        }

        private static Transform FindChildRecursive(Transform root, string exactName)
        {
            if (root == null || string.IsNullOrEmpty(exactName)) return null;
            if (root.name == exactName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindChildRecursive(root.GetChild(i), exactName);
                if (found != null) return found;
            }
            return null;
        }
    }
}
