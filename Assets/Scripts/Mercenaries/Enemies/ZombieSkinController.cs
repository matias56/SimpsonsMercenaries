using System;
using System.Collections.Generic;
using UnityEngine;

namespace SimpsonsMercenaries.Enemies
{
    [Serializable]
    public class ZombieSkinVariant
    {
        public string skinName = "Zombie";
        public Mesh skinnedMesh;
        public Material[] materials;
        public Vector3 scaleMultiplier = Vector3.one;
    }

    /*Randomizador de skins de enemigos. */
    public class ZombieSkinController : MonoBehaviour
    {
        [Header("Objetivo Renderizador")]
        public SkinnedMeshRenderer targetRenderer;
        public Transform visualScaleTarget;

        [Header("Selección de Skins")]
        public bool randomizeOnSpawn = true;
        [Min(0)] public int defaultSkinIndex = 0;

        [Header("Variantes de Skins")]
        public List<ZombieSkinVariant> skinVariants = new List<ZombieSkinVariant>();

        private int _activeSkinIndex = -1;
        private Vector3 _baseVisualScale = Vector3.one;
        private bool _baseScaleCaptured;
        private bool _initializedRuntime;
        private Mesh _baseRiggedMesh;

        private static readonly List<int> SkinShuffleBag = new List<int>();
        private static int _shuffleBagVariantCount = -1;
        private static int _lastPickedShuffleIndex = -1;
        private static readonly Dictionary<(int srcId, int refId), Mesh> RuntimeTransferredMeshCache = new Dictionary<(int, int), Mesh>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticRuntimeState()
        {
            SkinShuffleBag.Clear();
            _shuffleBagVariantCount = -1;
            _lastPickedShuffleIndex = -1;
            RuntimeTransferredMeshCache.Clear();
        }

        public int SkinCount => skinVariants != null ? skinVariants.Count : 0;
        public int ActiveSkinIndex => _activeSkinIndex;
        public bool IsInitializedRuntime => _initializedRuntime;
        public string ActiveSkinName =>
            (skinVariants != null && _activeSkinIndex >= 0 && _activeSkinIndex < skinVariants.Count && skinVariants[_activeSkinIndex] != null)
                ? skinVariants[_activeSkinIndex].skinName
                : "Default";

        public event Action<int, string> OnSkinApplied;

        private void Reset()
        {
            ResolveTargetRenderer();
        }

        private void Awake()
        {
            ResolveTargetRenderer();
            CaptureBaseScale();
            CaptureBaseRiggedMesh();
        }

        private void Start()
        {
            if (!_initializedRuntime)
            {
                InitializeForSpawn();
            }
        }

        private void OnValidate()
        {
            if (Application.isPlaying) return;
            ResolveTargetRenderer();
            if (skinVariants != null && skinVariants.Count > 0)
            {
                defaultSkinIndex = Mathf.Clamp(defaultSkinIndex, 0, skinVariants.Count - 1);
                ZombieSkinVariant preview = skinVariants[defaultSkinIndex];
                if (preview != null && preview.skinnedMesh != null && preview.skinnedMesh.bindposeCount > 0)
                {
                    ApplySkin(defaultSkinIndex, notify: false);
                }
            }
        }

        public void InitializeForSpawn(bool force = false)
        {
            if (_initializedRuntime && !force) return;
            _initializedRuntime = true;
            ResolveTargetRenderer();
            CaptureBaseScale();
            CaptureBaseRiggedMesh();

            if (skinVariants == null || skinVariants.Count == 0) return;

            int index = randomizeOnSpawn
                ? PickRandomSkinIndex()
                : Mathf.Clamp(defaultSkinIndex, 0, skinVariants.Count - 1);

            if (!ApplySkin(index, notify: true) && randomizeOnSpawn)
            {
                for (int offset = 1; offset < skinVariants.Count; offset++)
                {
                    if (ApplySkin((index + offset) % skinVariants.Count, notify: true))
                    {
                        break;
                    }
                }
            }
        }

        private int PickRandomSkinIndex()
        {
            int count = skinVariants.Count;
            if (count <= 1) return 0;

            if (_shuffleBagVariantCount != count)
            {
                SkinShuffleBag.Clear();
                _shuffleBagVariantCount = count;
                _lastPickedShuffleIndex = -1;
            }

            if (SkinShuffleBag.Count == 0)
            {
                for (int i = 0; i < count; i++)
                {
                    ZombieSkinVariant v = skinVariants[i];
                    if (v != null && v.skinnedMesh != null)
                    {
                        SkinShuffleBag.Add(i);
                    }
                }

                if (SkinShuffleBag.Count == 0)
                {
                    return 0;
                }

                // Fisher-Yates shuffle so waves spawn varied zombie skins in random order
                for (int i = SkinShuffleBag.Count - 1; i > 0; i--)
                {
                    int j = UnityEngine.Random.Range(0, i + 1);
                    int tmp = SkinShuffleBag[i];
                    SkinShuffleBag[i] = SkinShuffleBag[j];
                    SkinShuffleBag[j] = tmp;
                }

                // Avoid back-to-back repeat across bag refills when multiple skins exist
                if (SkinShuffleBag.Count > 1 && SkinShuffleBag[SkinShuffleBag.Count - 1] == _lastPickedShuffleIndex)
                {
                    int swapIdx = UnityEngine.Random.Range(0, SkinShuffleBag.Count - 1);
                    int tmp = SkinShuffleBag[SkinShuffleBag.Count - 1];
                    SkinShuffleBag[SkinShuffleBag.Count - 1] = SkinShuffleBag[swapIdx];
                    SkinShuffleBag[swapIdx] = tmp;
                }
            }

            int lastIdx = SkinShuffleBag.Count - 1;
            int picked = SkinShuffleBag[lastIdx];
            SkinShuffleBag.RemoveAt(lastIdx);
            _lastPickedShuffleIndex = picked;
            return picked;
        }

        [ContextMenu("Cycle Next Skin")]
        public void CycleSkin()
        {
            if (skinVariants == null || skinVariants.Count == 0) return;
            int next = ((_activeSkinIndex < 0 ? defaultSkinIndex : _activeSkinIndex) + 1) % skinVariants.Count;
            defaultSkinIndex = next;
            ApplySkin(next, notify: true);
        }

        [ContextMenu("Cycle Previous Skin")]
        public void CyclePreviousSkin()
        {
            if (skinVariants == null || skinVariants.Count == 0) return;
            int prev = ((_activeSkinIndex < 0 ? defaultSkinIndex : _activeSkinIndex) - 1 + skinVariants.Count) % skinVariants.Count;
            defaultSkinIndex = prev;
            ApplySkin(prev, notify: true);
        }

        public bool ApplySkin(int index, bool notify = true)
        {
            ResolveTargetRenderer();
            CaptureBaseScale();
            CaptureBaseRiggedMesh();

            if (targetRenderer == null || skinVariants == null || skinVariants.Count == 0)
            {
                return false;
            }

            int wrapped = ((index % skinVariants.Count) + skinVariants.Count) % skinVariants.Count;
            ZombieSkinVariant variant = skinVariants[wrapped];
            if (variant == null || variant.skinnedMesh == null)
            {
                return false;
            }

            Mesh meshToApply = variant.skinnedMesh;

            // Guard against assigning raw unrigged FBX meshes (0 bindposes) onto a SkinnedMeshRenderer,
            // which would shrink Blender-exported meshes to 0.01x and break skeleton animation.
            if (meshToApply.bindposeCount == 0)
            {
                if (Application.isPlaying && TryBuildRuntimeTransferredMesh(meshToApply, out Mesh transferred))
                {
                    meshToApply = transferred;
                }
                else
                {
                    Debug.LogWarning(
                        $"[ZombieSkinController] '{variant.skinnedMesh.name}' is an unrigged mesh (0 bindposes) and cannot be used directly on a SkinnedMeshRenderer. " +
                        "Run 'Simpsons Mercenaries -> Bake Zombie Skins (Zombie 1-5) onto Zombie Prefab' to transfer Mixamo rig weights first.",
                        this);
                    return false;
                }
            }

            targetRenderer.sharedMesh = meshToApply;
            if (variant.materials != null && variant.materials.Length > 0)
            {
                targetRenderer.sharedMaterials = variant.materials;
            }

            // Generous localBounds prevent frustum culling during Knockdown / Stand Up / Dying animations
            targetRenderer.localBounds = new Bounds(new Vector3(0f, 0.95f, 0f), new Vector3(2.8f, 2.5f, 2.8f));

            if (visualScaleTarget != null)
            {
                Vector3 mult = variant.scaleMultiplier.sqrMagnitude > 0.0001f ? variant.scaleMultiplier : Vector3.one;
                visualScaleTarget.localScale = Vector3.Scale(_baseVisualScale, mult);
            }

            _activeSkinIndex = wrapped;
            if (notify)
            {
                OnSkinApplied?.Invoke(_activeSkinIndex, variant.skinName);
            }
            return true;
        }

        private void CaptureBaseRiggedMesh()
        {
            if (_baseRiggedMesh != null || targetRenderer == null || targetRenderer.sharedMesh == null) return;
            if (targetRenderer.sharedMesh.bindposeCount > 0)
            {
                _baseRiggedMesh = targetRenderer.sharedMesh;
            }
        }

        private bool TryBuildRuntimeTransferredMesh(Mesh srcMesh, out Mesh transferred)
        {
            transferred = null;
            if (srcMesh == null || !srcMesh.isReadable) return false;
            if (_baseRiggedMesh == null || !_baseRiggedMesh.isReadable || _baseRiggedMesh.bindposeCount == 0) return false;

            var key = (srcMesh.GetInstanceID(), _baseRiggedMesh.GetInstanceID());
            if (RuntimeTransferredMeshCache.TryGetValue(key, out Mesh cached) && cached != null)
            {
                transferred = cached;
                return true;
            }

            Vector3[] refVerts = _baseRiggedMesh.vertices;
            BoneWeight[] refWeights = _baseRiggedMesh.boneWeights;
            Matrix4x4[] refBindposes = _baseRiggedMesh.bindposes;
            Vector3[] srcVerts = srcMesh.vertices;

            if (refVerts == null || refVerts.Length == 0 ||
                refWeights == null || refWeights.Length != refVerts.Length ||
                refBindposes == null || refBindposes.Length == 0 ||
                srcVerts == null || srcVerts.Length == 0)
            {
                return false;
            }

            Bounds refBounds = ComputeMeshBounds(refVerts);
            Bounds srcBounds = ComputeMeshBounds(srcVerts);

            // Detect dominant vertical axis (Blender Z-up vs Unity Y-up) and align feet + center
            bool zUp = refBounds.size.z > refBounds.size.y;
            float alignX = refBounds.center.x - srcBounds.center.x;
            float alignVert = zUp ? (refBounds.min.z - srcBounds.min.z) : (refBounds.min.y - srcBounds.min.y);
            float scaleX = srcBounds.extents.x > 0.01f ? (refBounds.extents.x / srcBounds.extents.x) : 1f;
            float scaleVert = zUp
                ? (srcBounds.size.z > 0.01f ? (refBounds.size.z / srcBounds.size.z) : 1f)
                : (srcBounds.size.y > 0.01f ? (refBounds.size.y / srcBounds.size.y) : 1f);

            Vector3[] alignedVerts = new Vector3[srcVerts.Length];
            BoneWeight[] weights = new BoneWeight[srcVerts.Length];

            const int kNearest = 6;
            int[] bestIdx = new int[kNearest];
            float[] bestDistSq = new float[kNearest];
            var accum = new Dictionary<int, float>(12);

            for (int v = 0; v < srcVerts.Length; v++)
            {
                Vector3 raw = srcVerts[v];
                Vector3 aligned = zUp
                    ? new Vector3(raw.x + alignX, raw.y, raw.z + alignVert)
                    : new Vector3(raw.x + alignX, raw.y + alignVert, raw.z);
                alignedVerts[v] = aligned;

                Vector3 query = zUp
                    ? new Vector3(
                        refBounds.center.x + (aligned.x - refBounds.center.x) * scaleX,
                        aligned.y,
                        refBounds.min.z + (aligned.z - refBounds.min.z) * scaleVert)
                    : new Vector3(
                        refBounds.center.x + (aligned.x - refBounds.center.x) * scaleX,
                        refBounds.min.y + (aligned.y - refBounds.min.y) * scaleVert,
                        aligned.z);

                for (int k = 0; k < kNearest; k++)
                {
                    bestIdx[k] = -1;
                    bestDistSq[k] = float.MaxValue;
                }

                for (int r = 0; r < refVerts.Length; r++)
                {
                    Vector3 d = refVerts[r] - query;
                    float distSq = d.x * d.x + d.y * d.y + d.z * d.z;
                    if (distSq < bestDistSq[kNearest - 1])
                    {
                        int ins = kNearest - 1;
                        while (ins > 0 && distSq < bestDistSq[ins - 1])
                        {
                            bestDistSq[ins] = bestDistSq[ins - 1];
                            bestIdx[ins] = bestIdx[ins - 1];
                            ins--;
                        }
                        bestDistSq[ins] = distSq;
                        bestIdx[ins] = r;
                    }
                }

                if (bestIdx[0] >= 0 && bestDistSq[0] <= 0.000004f)
                {
                    weights[v] = refWeights[bestIdx[0]];
                    continue;
                }

                accum.Clear();
                for (int k = 0; k < kNearest; k++)
                {
                    int ri = bestIdx[k];
                    if (ri < 0) continue;
                    float factor = 1f / (bestDistSq[k] + 0.0004f);
                    AccumulateWeight(accum, refWeights[ri], factor);
                }

                weights[v] = NormalizeBoneWeight(accum);
            }

            Mesh runtimeMesh = new Mesh
            {
                name = $"{srcMesh.name}_RuntimeSkinned"
            };
            runtimeMesh.vertices = alignedVerts;
            if (srcMesh.normals != null && srcMesh.normals.Length == alignedVerts.Length) runtimeMesh.normals = srcMesh.normals;
            if (srcMesh.tangents != null && srcMesh.tangents.Length == alignedVerts.Length) runtimeMesh.tangents = srcMesh.tangents;
            if (srcMesh.uv != null && srcMesh.uv.Length == alignedVerts.Length) runtimeMesh.uv = srcMesh.uv;

            runtimeMesh.subMeshCount = srcMesh.subMeshCount;
            for (int s = 0; s < srcMesh.subMeshCount; s++)
            {
                runtimeMesh.SetTriangles(srcMesh.GetTriangles(s), s);
            }

            runtimeMesh.boneWeights = weights;
            runtimeMesh.bindposes = refBindposes;
            if (runtimeMesh.normals == null || runtimeMesh.normals.Length == 0)
            {
                runtimeMesh.RecalculateNormals();
            }
            runtimeMesh.RecalculateBounds();

            RuntimeTransferredMeshCache[key] = runtimeMesh;
            transferred = runtimeMesh;
            return true;
        }

        private static Bounds ComputeMeshBounds(Vector3[] verts)
        {
            Bounds b = new Bounds(verts[0], Vector3.zero);
            for (int i = 1; i < verts.Length; i++) b.Encapsulate(verts[i]);
            return b;
        }

        private static void AccumulateWeight(Dictionary<int, float> accum, BoneWeight bw, float factor)
        {
            AddBoneWeight(accum, bw.boneIndex0, bw.weight0 * factor);
            AddBoneWeight(accum, bw.boneIndex1, bw.weight1 * factor);
            AddBoneWeight(accum, bw.boneIndex2, bw.weight2 * factor);
            AddBoneWeight(accum, bw.boneIndex3, bw.weight3 * factor);
        }

        private static void AddBoneWeight(Dictionary<int, float> accum, int boneIndex, float weight)
        {
            if (weight <= 0.00001f) return;
            accum[boneIndex] = accum.TryGetValue(boneIndex, out float cur) ? cur + weight : weight;
        }

        private static BoneWeight NormalizeBoneWeight(Dictionary<int, float> accum)
        {
            var list = new List<KeyValuePair<int, float>>(accum);
            list.Sort((a, b) => b.Value.CompareTo(a.Value));

            int count = Mathf.Min(4, list.Count);
            float total = 0f;
            for (int i = 0; i < count; i++) total += list[i].Value;

            var bw = new BoneWeight();
            if (total <= 0.00001f)
            {
                bw.boneIndex0 = 0;
                bw.weight0 = 1f;
                return bw;
            }

            if (count > 0) { bw.boneIndex0 = list[0].Key; bw.weight0 = list[0].Value / total; }
            if (count > 1) { bw.boneIndex1 = list[1].Key; bw.weight1 = list[1].Value / total; }
            if (count > 2) { bw.boneIndex2 = list[2].Key; bw.weight2 = list[2].Value / total; }
            if (count > 3) { bw.boneIndex3 = list[3].Key; bw.weight3 = list[3].Value / total; }
            return bw;
        }

        private void ResolveTargetRenderer()
        {
            if (targetRenderer == null)
            {
                targetRenderer = GetComponentInChildren<SkinnedMeshRenderer>(true);
            }
            if (visualScaleTarget == null && targetRenderer != null)
            {
                Animator anim = GetComponentInChildren<Animator>(true);
                visualScaleTarget = anim != null ? anim.transform : targetRenderer.transform.parent;
            }
        }

        private void CaptureBaseScale()
        {
            if (_baseScaleCaptured || visualScaleTarget == null) return;
            _baseVisualScale = visualScaleTarget.localScale;
            _baseScaleCaptured = true;
        }
    }
}
