using System;
using System.Collections.Generic;
using SimpsonsMercenaries.Core;
using SimpsonsMercenaries.Data;
using SimpsonsMercenaries.Player;
using UnityEngine;
using UnityEngine.Serialization;

/*
Script para los 5 personajes jugables en general (Homero, Marge, Bart, Apu y Lisa). Requiere de un perfil (Character Profile),
deshabilita el collider del hijo para que el CharacterController del Player padre maneje las físicas apropiadamente
y maneja el cambio de skins, uniones entre las armas y los rigs y continuidad del Animador.
*/
[DisallowMultipleComponent]
public class Character : MonoBehaviour
{
    private const string RuntimeSkinsContainerName = "_RuntimeSkins";
    private static readonly Color DefaultBannerColor = new Color(1f, 0.88f, 0.2f);

    [Header("Character Profile")]
    [FormerlySerializedAs("homerProfile")]
    [FormerlySerializedAs("chPro")]
    [SerializeField] protected CharacterProfile characterProfile;

    [Header("References")]
    [Tooltip("Se puede dejar vacío, es encontrada automáticamente al iniciar el juego.")]
    public RE4PlayerController playerController;

    [Header("Skins")]
    [Tooltip("Opcional. Se deja vacío si se quiere usar el 'Classic <Character>'.")]
    public string defaultSkinName;

    [Tooltip("Son la cantidad de Skins a implementar y elegir (0 = modelo base, 1+ = Skin Variants).")]
    [Min(0)]
    public int startingSkinIndex;

    [Tooltip("Son los prefabs y gameObjects para el cambio de skins.")]
    public GameObject[] skinVariants;

    [Tooltip("Opcional. Los nombres de cada skin.")]
    public string[] skinDisplayNames;

    private struct SkinSlot
    {
        public GameObject visualRoot;
        public Animator animator;
        public string displayName;
        public bool isBase;
        public bool isRuntimeSpawned;
    }

    private struct AnimatorLayerSnapshot
    {
        public int stateHash;
        public float normalizedTime;
        public float weight;
    }

    private struct AnimatorSnapshot
    {
        public List<(int hash, float value)> floats;
        public List<(int hash, int value)> ints;
        public List<(int hash, bool value)> bools;
        public List<AnimatorLayerSnapshot> layers;
    }

    private static readonly string[] AnchorBoneNames =
    {
        "Motion_Root",
        "Balance_Root",
        "Character_Root",
        "Pelvis",
        "Hips",
        "mixamorig:Hips"
    };

    private readonly List<SkinSlot> _runtimeSkins = new List<SkinSlot>();
    private readonly List<Renderer> _baseRenderers = new List<Renderer>();
    private int _activeSkinIndex;
    private RE4PlayerInput _input;
    private GameObject _activeVisualObject;
    private Animator _activeAnimator;
    private Animator _baseAnimator;
    private Transform _runtimeSkinsContainer;
    private bool _skinsPrepared;

    public virtual CharacterProfile Profile => characterProfile;
    public CharacterId CharacterId => Profile != null ? Profile.characterId : CharacterId.Homer;
    public virtual Transform ActiveVisualRoot => _activeVisualObject != null ? _activeVisualObject.transform : transform;
    public virtual Animator ActiveAnimator => _activeAnimator != null ? _activeAnimator : ActiveVisualRoot.GetComponentInChildren<Animator>();
    public virtual int SkinCount => _skinsPrepared ? _runtimeSkins.Count : 1 + CountValidVariants();
    public virtual int ActiveSkinIndex => _activeSkinIndex;
    public virtual string ActiveSkinName => GetSkinName(_activeSkinIndex);

    public event Action<int, string> OnSkinChanged;

    private void Awake()
    {
        ResolveControllerLinks(null);
        _activeVisualObject = gameObject;
        _baseAnimator = FindBaseAnimator();
        _activeAnimator = _baseAnimator;
        playerController = GetComponentInParent<RE4PlayerController>();
    }

    private void Start()
    {
        Initialize(playerController);

        if (playerController != null && Profile != null && playerController.characterProfile == null)
        {
            playerController.BindActiveChildCharacter();
        }
    }

    private void OnEnable()
    {
        if (_skinsPrepared)
        {
            ApplySkin(_activeSkinIndex, notify: false, rebindController: false);
        }
    }

    private void OnDisable()
    {
        for (int i = 1; i < _runtimeSkins.Count; i++)
        {
            var slot = _runtimeSkins[i];
            if (slot.visualRoot != null && !slot.visualRoot.transform.IsChildOf(transform))
            {
                slot.visualRoot.SetActive(false);
            }
        }
    }

    private void OnDestroy()
    {
        for (int i = 1; i < _runtimeSkins.Count; i++)
        {
            var slot = _runtimeSkins[i];
            if (slot.visualRoot == null) continue;

            if (slot.isRuntimeSpawned)
            {
                if (!slot.visualRoot.transform.IsChildOf(transform))
                {
                    Destroy(slot.visualRoot);
                }
            }
            else if (!slot.visualRoot.transform.IsChildOf(transform))
            {
                slot.visualRoot.SetActive(false);
            }
        }
    }

    private void Update()
    {
        if (_input == null || !_input.SkinCyclePressedThisFrame || _runtimeSkins.Count <= 1) return;
        if (MercenariesGameManager.Instance != null && !MercenariesGameManager.Instance.IsGameplayActive) return;
        if (playerController != null && playerController.CurrentState == PlayerState.Dead) return;

        CycleSkin();
    }

    public virtual void Initialize(RE4PlayerController owner)
    {
        ResolveControllerLinks(owner);
        DisableVisualColliders();

        if (!_skinsPrepared)
        {
            PrepareSkinInstances();
            int initialIndex = _runtimeSkins.Count > 0 ? Mathf.Clamp(startingSkinIndex, 0, _runtimeSkins.Count - 1) : 0;
            ApplySkin(initialIndex, notify: false, rebindController: false);
        }
        else
        {
            SyncSkinAnimators();
        }
    }

    public virtual void SetProfile(CharacterProfile profile)
    {
        characterProfile = profile;
        SyncSkinAnimators();
    }

    /*
    Deshabilita los colliders para que no interfieran con el Character Controller del Player padre.
    */
    public virtual void DisableVisualColliders()
    {
        DisableCollidersUnder(transform);
        for (int i = 1; i < _runtimeSkins.Count; i++)
        {
            if (_runtimeSkins[i].visualRoot != null)
            {
                DisableCollidersUnder(_runtimeSkins[i].visualRoot.transform);
            }
        }
    }

    protected static void DisableCollidersUnder(Transform root)
    {
        if (root == null) return;
        foreach (var col in root.GetComponentsInChildren<Collider>(true))
        {
            if (!col.isTrigger)
            {
                col.enabled = false;
            }
        }
    }

    [ContextMenu("Cycle Next Skin")]
    public virtual void CycleSkin()
    {
        CycleSkin(1);
    }

    public void CycleSkin(int delta)
    {
        if (!_skinsPrepared)
        {
            Initialize(playerController);
        }

        if (_runtimeSkins.Count <= 1) return;
        SetSkin(_activeSkinIndex + delta, notify: true);
    }

    public virtual void SetSkin(int index, bool notify = true)
    {
        if (!_skinsPrepared)
        {
            Initialize(playerController);
        }

        if (_runtimeSkins.Count == 0) return;
        ApplySkin(index, notify, rebindController: true);
    }

    public string GetSkinName(int index)
    {
        if (index == 0 || !_skinsPrepared || index < 0 || index >= _runtimeSkins.Count)
        {
            return GetDefaultSkinDisplayName();
        }

        return _runtimeSkins[index].displayName;
    }

    private void ResolveControllerLinks(RE4PlayerController owner)
    {
        if (owner != null)
        {
            playerController = owner;
        }
        else if (playerController == null)
        {
            playerController = GetComponentInParent<RE4PlayerController>();
        }

        if (playerController != null && playerController.input != null)
        {
            _input = playerController.input;
        }
        else if (_input == null)
        {
            _input = GetComponentInParent<RE4PlayerInput>();
        }
    }

    private void PrepareSkinInstances()
    {
        _skinsPrepared = true;
        _runtimeSkins.Clear();
        CacheBaseRenderers();

        if (_baseAnimator == null)
        {
            _baseAnimator = FindBaseAnimator();
        }

        RuntimeAnimatorController targetController = ResolveAnimatorController();
        Avatar baseAvatar = _baseAnimator != null ? _baseAnimator.avatar : null;
        Transform baseAnimRoot = _baseAnimator != null ? _baseAnimator.transform : transform;
        string baseArmatureRootName = FindArmatureRootName(baseAnimRoot);

        if (_baseAnimator != null)
        {
            if (_baseAnimator.runtimeAnimatorController == null && targetController != null)
            {
                _baseAnimator.runtimeAnimatorController = targetController;
            }
            _baseAnimator.applyRootMotion = false;
            _baseAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }

        // Index 0 = Base character visual
        _runtimeSkins.Add(new SkinSlot
        {
            visualRoot = gameObject,
            animator = _baseAnimator,
            displayName = GetDefaultSkinDisplayName(),
            isBase = true,
            isRuntimeSpawned = false
        });
        _activeSkinIndex = 0;
        _activeVisualObject = gameObject;
        _activeAnimator = _baseAnimator;

        if (skinVariants == null || skinVariants.Length == 0) return;

        for (int i = 0; i < skinVariants.Length; i++)
        {
            GameObject entry = skinVariants[i];
            if (entry == null || entry == gameObject) continue;
            if (ContainsVisualRoot(entry)) continue;

            bool isSceneObject = entry.scene.IsValid();
            GameObject instance;

            if (isSceneObject)
            {
                instance = entry;
            }
            else
            {
                Transform container = EnsureRuntimeSkinsContainer();
                instance = Instantiate(entry, container);
                instance.name = entry.name;
                instance.transform.localPosition = Vector3.zero;
                instance.transform.localRotation = Quaternion.identity;
                instance.transform.localScale = entry.transform.localScale;

                // Strip nested character scripts if a full character prefab is used as a skin variant
                foreach (var nestedChar in instance.GetComponentsInChildren<Character>(true))
                {
                    Destroy(nestedChar);
                }
            }

            DisableCollidersUnder(instance.transform);
            foreach (var cc in instance.GetComponentsInChildren<CharacterController>(true))
            {
                cc.enabled = false;
            }

            // Rename skin armature root (e.g. h_donut, h_evil, h_fat) to match the base character's
            // armature root (e.g. "homer") so Generic animation curves bind cleanly to every skin.
            Animator anim = instance.GetComponentInChildren<Animator>(true);
            Transform animRoot = anim != null ? anim.transform : instance.transform;
            bool renamedRoot = NormalizeArmatureRootName(animRoot, baseArmatureRootName);

            if (anim == null) anim = instance.AddComponent<Animator>();

            bool useSharedGenericAvatar = baseAvatar != null && (!anim.isHuman || anim.avatar == null);
            if (useSharedGenericAvatar)
            {
                anim.avatar = baseAvatar;
            }
            if (targetController != null && (anim.runtimeAnimatorController == null || anim.runtimeAnimatorController != targetController))
            {
                anim.runtimeAnimatorController = targetController;
            }
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            if ((renamedRoot || useSharedGenericAvatar) && instance.activeInHierarchy)
            {
                anim.Rebind();
            }

            instance.SetActive(false);

            _runtimeSkins.Add(new SkinSlot
            {
                visualRoot = instance,
                animator = anim,
                displayName = GetVariantDisplayName(i, instance.name),
                isBase = false,
                isRuntimeSpawned = !isSceneObject
            });
        }
    }

    private void ApplySkin(int targetIndex, bool notify, bool rebindController)
    {
        if (_runtimeSkins.Count == 0) return;

        int wrappedIndex = ((targetIndex % _runtimeSkins.Count) + _runtimeSkins.Count) % _runtimeSkins.Count;
        Animator previousAnimator = _activeAnimator;
        bool hasSnapshot = TryCaptureAnimatorSnapshot(previousAnimator, out AnimatorSnapshot snapshot);

        _activeSkinIndex = wrappedIndex;
        bool usingBase = _activeSkinIndex == 0;
        SetBaseRenderersActive(usingBase);

        for (int i = 1; i < _runtimeSkins.Count; i++)
        {
            GameObject root = _runtimeSkins[i].visualRoot;
            if (root != null)
            {
                root.SetActive(i == _activeSkinIndex);
            }
        }

        SkinSlot activeSlot = _runtimeSkins[_activeSkinIndex];
        _activeVisualObject = activeSlot.visualRoot != null ? activeSlot.visualRoot : gameObject;
        _activeAnimator = activeSlot.animator != null ? activeSlot.animator : _activeVisualObject.GetComponentInChildren<Animator>();

        if (_activeAnimator != null)
        {
            bool needsRebind = false;
            Avatar baseAvatar = _baseAnimator != null ? _baseAnimator.avatar : null;
            if (!usingBase && baseAvatar != null && !_activeAnimator.isHuman && _activeAnimator.avatar != baseAvatar)
            {
                _activeAnimator.avatar = baseAvatar;
                needsRebind = true;
            }

            RuntimeAnimatorController ctrl = ResolveAnimatorController();
            if (ctrl != null && _activeAnimator.runtimeAnimatorController != ctrl)
            {
                _activeAnimator.runtimeAnimatorController = ctrl;
                needsRebind = true;
            }

            _activeAnimator.applyRootMotion = false;
            _activeAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            if (needsRebind && _activeAnimator.isActiveAndEnabled)
            {
                _activeAnimator.Rebind();
            }

            if (hasSnapshot && _activeAnimator != previousAnimator)
            {
                ApplyAnimatorSnapshot(_activeAnimator, snapshot);
            }
        }

        if (rebindController && playerController != null)
        {
            playerController.RebindVisualRig(ActiveVisualRoot, ActiveAnimator);
        }

        string skinName = GetSkinName(_activeSkinIndex);
        OnSkinChanged?.Invoke(_activeSkinIndex, skinName);

        if (notify)
        {
            Color bannerColor = Profile != null ? Profile.accentColor : DefaultBannerColor;
            MercenariesGameManager.Instance?.NotifyBanner($"SKIN: {skinName.ToUpper()}", bannerColor, 1.4f);
        }
    }

    private void SyncSkinAnimators()
    {
        RuntimeAnimatorController ctrl = Profile != null ? Profile.animatorController : null;
        if (ctrl == null) return;

        if (_baseAnimator != null)
        {
            _baseAnimator.runtimeAnimatorController = ctrl;
            _baseAnimator.applyRootMotion = false;
        }

        for (int i = 0; i < _runtimeSkins.Count; i++)
        {
            Animator anim = _runtimeSkins[i].animator;
            if (anim != null)
            {
                anim.runtimeAnimatorController = ctrl;
                anim.applyRootMotion = false;
            }
        }
    }

    private RuntimeAnimatorController ResolveAnimatorController()
    {
        if (Profile != null && Profile.animatorController != null)
        {
            return Profile.animatorController;
        }

        if (_baseAnimator != null && _baseAnimator.runtimeAnimatorController != null)
        {
            return _baseAnimator.runtimeAnimatorController;
        }

        return null;
    }

    private Transform EnsureRuntimeSkinsContainer()
    {
        if (_runtimeSkinsContainer == null)
        {
            var containerObj = new GameObject(RuntimeSkinsContainerName);
            _runtimeSkinsContainer = containerObj.transform;
            _runtimeSkinsContainer.SetParent(transform, false);
            _runtimeSkinsContainer.localPosition = Vector3.zero;
            _runtimeSkinsContainer.localRotation = Quaternion.identity;
            _runtimeSkinsContainer.localScale = Vector3.one;
        }
        return _runtimeSkinsContainer;
    }

    private Animator FindBaseAnimator()
    {
        Animator rootAnim = GetComponent<Animator>();
        if (rootAnim != null) return rootAnim;

        foreach (var anim in GetComponentsInChildren<Animator>(true))
        {
            if (anim == null) continue;
            if (IsUnderSkinVariantOrContainer(anim.transform)) continue;
            return anim;
        }

        return null;
    }

    private void CacheBaseRenderers()
    {
        _baseRenderers.Clear();
        foreach (var r in GetComponentsInChildren<Renderer>(true))
        {
            if (r == null) continue;
            if (IsUnderSkinVariantOrContainer(r.transform)) continue;
            if (IsInsideWeaponMount(r.transform)) continue;
            _baseRenderers.Add(r);
        }
    }

    private void SetBaseRenderersActive(bool active)
    {
        if (_baseRenderers.Count == 0)
        {
            CacheBaseRenderers();
        }

        for (int i = 0; i < _baseRenderers.Count; i++)
        {
            Renderer r = _baseRenderers[i];
            if (r != null)
            {
                r.enabled = active;
            }
        }
    }

    private bool IsUnderSkinVariantOrContainer(Transform candidate)
    {
        if (candidate == null) return false;
        if (_runtimeSkinsContainer != null && candidate.IsChildOf(_runtimeSkinsContainer)) return true;

        if (skinVariants != null)
        {
            for (int i = 0; i < skinVariants.Length; i++)
            {
                GameObject variant = skinVariants[i];
                if (variant != null && variant != gameObject && variant.scene.IsValid() && candidate.IsChildOf(variant.transform))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private bool IsInsideWeaponMount(Transform candidate)
    {
        Transform cur = candidate;
        while (cur != null && cur != transform)
        {
            if (cur.name == "WeaponMountPoint" || cur.name.StartsWith("Weapon_", StringComparison.Ordinal))
            {
                return true;
            }
            cur = cur.parent;
        }
        return false;
    }

    private bool ContainsVisualRoot(GameObject obj)
    {
        for (int i = 0; i < _runtimeSkins.Count; i++)
        {
            if (_runtimeSkins[i].visualRoot == obj) return true;
        }
        return false;
    }

    private int CountValidVariants()
    {
        if (skinVariants == null) return 0;
        int count = 0;
        for (int i = 0; i < skinVariants.Length; i++)
        {
            if (skinVariants[i] != null && skinVariants[i] != gameObject) count++;
        }
        return count;
    }

    private string GetDefaultSkinDisplayName()
    {
        if (!string.IsNullOrWhiteSpace(defaultSkinName))
        {
            return defaultSkinName.Trim();
        }

        if (Profile != null)
        {
            return $"Classic {Profile.characterId}";
        }

        return $"Classic {gameObject.name}";
    }

    private string GetVariantDisplayName(int variantIndex, string fallbackName)
    {
        if (skinDisplayNames != null && variantIndex >= 0 && variantIndex < skinDisplayNames.Length)
        {
            string custom = skinDisplayNames[variantIndex];
            if (!string.IsNullOrWhiteSpace(custom))
            {
                return custom.Trim();
            }
        }

        return fallbackName;
    }

    private static string FindArmatureRootName(Transform animRoot)
    {
        Transform armatureRoot = FindArmatureRootTransform(animRoot);
        return armatureRoot != null ? armatureRoot.name : null;
    }

    private static bool NormalizeArmatureRootName(Transform animRoot, string expectedRootName)
    {
        if (animRoot == null || string.IsNullOrEmpty(expectedRootName)) return false;

        Transform armatureRoot = FindArmatureRootTransform(animRoot);
        if (armatureRoot == null || armatureRoot.name == expectedRootName) return false;

        armatureRoot.name = expectedRootName;
        return true;
    }

    private static Transform FindArmatureRootTransform(Transform animRoot)
    {
        if (animRoot == null) return null;

        // 1. Prefer well-known skeleton anchor bones (Hit & Run Motion_Root / Pelvis / Mixamo Hips)
        for (int i = 0; i < AnchorBoneNames.Length; i++)
        {
            Transform anchor = FindDescendantByName(animRoot, AnchorBoneNames[i]);
            if (anchor != null)
            {
                return GetDirectChildContaining(animRoot, anchor);
            }
        }

        // 2. Fallback: trace from SkinnedMeshRenderer.rootBone up to the direct child of animRoot
        SkinnedMeshRenderer smr = animRoot.GetComponentInChildren<SkinnedMeshRenderer>(true);
        if (smr != null && smr.rootBone != null && smr.rootBone.IsChildOf(animRoot))
        {
            return GetDirectChildContaining(animRoot, smr.rootBone);
        }

        return null;
    }

    private static Transform FindDescendantByName(Transform root, string targetName)
    {
        if (root == null) return null;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child.name == targetName) return child;
            if (child.name == RuntimeSkinsContainerName) continue;

            Transform nested = FindDescendantByName(child, targetName);
            if (nested != null) return nested;
        }
        return null;
    }

    private static Transform GetDirectChildContaining(Transform animRoot, Transform descendant)
    {
        Transform cur = descendant;
        while (cur != null && cur.parent != animRoot)
        {
            cur = cur.parent;
        }
        return cur != animRoot ? cur : null;
    }

    private static bool TryCaptureAnimatorSnapshot(Animator anim, out AnimatorSnapshot snapshot)
    {
        snapshot = default;
        if (anim == null || !anim.isActiveAndEnabled || !anim.isInitialized || anim.runtimeAnimatorController == null)
        {
            return false;
        }

        snapshot.floats = new List<(int, float)>();
        snapshot.ints = new List<(int, int)>();
        snapshot.bools = new List<(int, bool)>();
        snapshot.layers = new List<AnimatorLayerSnapshot>();

        AnimatorControllerParameter[] parameters = anim.parameters;
        if (parameters != null)
        {
            for (int i = 0; i < parameters.Length; i++)
            {
                var p = parameters[i];
                switch (p.type)
                {
                    case AnimatorControllerParameterType.Float:
                        snapshot.floats.Add((p.nameHash, anim.GetFloat(p.nameHash)));
                        break;
                    case AnimatorControllerParameterType.Int:
                        snapshot.ints.Add((p.nameHash, anim.GetInteger(p.nameHash)));
                        break;
                    case AnimatorControllerParameterType.Bool:
                        snapshot.bools.Add((p.nameHash, anim.GetBool(p.nameHash)));
                        break;
                }
            }
        }

        int layerCount = anim.layerCount;
        for (int layer = 0; layer < layerCount; layer++)
        {
            AnimatorStateInfo stateInfo = anim.IsInTransition(layer)
                ? anim.GetNextAnimatorStateInfo(layer)
                : anim.GetCurrentAnimatorStateInfo(layer);

            float normalizedTime = stateInfo.loop
                ? Mathf.Repeat(stateInfo.normalizedTime, 1f)
                : Mathf.Clamp01(stateInfo.normalizedTime);

            snapshot.layers.Add(new AnimatorLayerSnapshot
            {
                stateHash = stateInfo.fullPathHash,
                normalizedTime = normalizedTime,
                weight = anim.GetLayerWeight(layer)
            });
        }

        return snapshot.floats.Count > 0 || snapshot.ints.Count > 0 || snapshot.bools.Count > 0 || snapshot.layers.Count > 0;
    }

    private static void ApplyAnimatorSnapshot(Animator anim, AnimatorSnapshot snapshot)
    {
        if (anim == null || !anim.isActiveAndEnabled || !anim.isInitialized || anim.runtimeAnimatorController == null)
        {
            return;
        }

        AnimatorControllerParameter[] targetParams = anim.parameters;
        if (targetParams != null && targetParams.Length > 0)
        {
            var validHashes = new HashSet<int>();
            for (int i = 0; i < targetParams.Length; i++)
            {
                validHashes.Add(targetParams[i].nameHash);
            }

            if (snapshot.floats != null)
            {
                for (int i = 0; i < snapshot.floats.Count; i++)
                {
                    if (validHashes.Contains(snapshot.floats[i].hash))
                    {
                        anim.SetFloat(snapshot.floats[i].hash, snapshot.floats[i].value);
                    }
                }
            }

            if (snapshot.ints != null)
            {
                for (int i = 0; i < snapshot.ints.Count; i++)
                {
                    if (validHashes.Contains(snapshot.ints[i].hash))
                    {
                        anim.SetInteger(snapshot.ints[i].hash, snapshot.ints[i].value);
                    }
                }
            }

            if (snapshot.bools != null)
            {
                for (int i = 0; i < snapshot.bools.Count; i++)
                {
                    if (validHashes.Contains(snapshot.bools[i].hash))
                    {
                        anim.SetBool(snapshot.bools[i].hash, snapshot.bools[i].value);
                    }
                }
            }
        }

        if (snapshot.layers != null)
        {
            int layersToApply = Mathf.Min(snapshot.layers.Count, anim.layerCount);
            for (int layer = 0; layer < layersToApply; layer++)
            {
                AnimatorLayerSnapshot layerSnap = snapshot.layers[layer];
                if (layer > 0)
                {
                    anim.SetLayerWeight(layer, layerSnap.weight);
                }
                if (layerSnap.stateHash != 0)
                {
                    anim.Play(layerSnap.stateHash, layer, layerSnap.normalizedTime);
                }
            }
        }

        anim.Update(0f);
    }
}
