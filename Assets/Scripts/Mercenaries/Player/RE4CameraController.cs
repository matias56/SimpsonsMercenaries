using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SimpsonsMercenaries.Player
{
    /*Cámara RE4 en tercera persona */
    public class RE4CameraController : MonoBehaviour
    {
        [Header("Objetivo")]
        public Transform target;
        public RE4PlayerController playerController;

        [Header("Seguimiento Normal")]
        public Vector3 normalOffset = new Vector3(0.55f, 1.55f, -2.65f);
        public Vector3 normalLookOffset = new Vector3(0.25f, 1.38f, 4.5f);
        public float normalFov = 58f;

        [Header("Sobre el Hombro")]
        public Vector3 aimOffset = new Vector3(0.58f, 1.48f, -1.42f);
        public Vector3 aimLookOffset = new Vector3(0.18f, 1.38f, 8.0f);
        public float aimFov = 42f;

        [Header("Acciones Melé")]
        public Vector3 meleeOffset = new Vector3(0.95f, 1.45f, -2.15f);
        public float meleeFov = 52f;

        [Header("Pose de Victoria")]
        public Vector3 victoryOffset = new Vector3(0.55f, 1.42f, 2.55f);
        public Vector3 victoryLookOffset = new Vector3(0f, 1.18f, 0f);
        public float victoryFov = 48f;

        [Header("Colisiones")]
        public float positionSmooth = 11f;
        public float rotationSmooth = 13f;
        public float fovSmooth = 12f;
        public float collisionRadius = 0.24f;
        public LayerMask collisionMask = ~0;

        [Header("Efecto Granada Flash")]
        public float flashDefaultDuration = 4.6f;
        public float flashFadeOutDuration = 2.2f;
        [Range(0.5f, 1.5f)] public float flashMaxBlurRadius = 1.5f;
        [Range(0f, 1f)] public float flashMaxChromaticAberration = 0.92f;
        [Range(0f, 0.5f)] public float flashMaxLensDistortion = 0.26f;
        public float flashMaxRollDegrees = 10.5f;
        public float flashMaxSwayDegrees = 3.4f;
        public float flashMaxFovPulse = 6.5f;

        private Camera _cam;
        private float _shakeIntensity;
        private float _shakeDecay = 6.5f;
        private float _recoilPitchKick;

        private float _flashDizzyTimer;
        private float _flashPeakIntensity;
        private float _flashDizzyWeight;
        private float _flashSpikeIntensity;
        private float _flashDizzyPhase;
        private Volume _flashVolume;
        private VolumeProfile _flashProfile;
        private DepthOfField _flashDof;
        private ChromaticAberration _flashChromatic;
        private LensDistortion _flashLensDistortion;
        private ColorAdjustments _flashColorAdjust;
        private Bloom _flashBloom;
        private Vignette _flashVignette;
        private MotionBlur _flashMotionBlur;

        public bool IsFlashDisoriented => _flashDizzyWeight > 0.01f || _flashDizzyTimer > 0f;

        private void Awake()
        {
            _cam = GetComponent<Camera>();
            EnsureFlashPostProcessVolume();
        }

        private void OnDestroy()
        {
            if (_flashVolume != null)
            {
                Destroy(_flashVolume.gameObject);
                _flashVolume = null;
            }
            if (_flashProfile != null)
            {
                Destroy(_flashProfile);
                _flashProfile = null;
            }
        }

        public void AddShake(float intensity)
        {
            _shakeIntensity = Mathf.Min(0.45f, _shakeIntensity + intensity);
        }

        public void AddRecoilKick(float kick)
        {
            _recoilPitchKick = Mathf.Min(8f, _recoilPitchKick + kick);
            AddShake(kick * 0.045f);
        }


        public void TriggerFlashDisorientation(float intensity = 1f, float duration = -1f, bool triggerFlashSpike = true)
        {
            EnsureFlashPostProcessVolume();
            float clamped = Mathf.Clamp01(intensity);
            if (clamped <= 0.01f) return;

            float targetDuration = duration > 0f ? duration : flashDefaultDuration;
            _flashPeakIntensity = Mathf.Max(_flashPeakIntensity, clamped);
            _flashDizzyTimer = Mathf.Max(_flashDizzyTimer, targetDuration);
            if (triggerFlashSpike)
            {
                _flashSpikeIntensity = Mathf.Max(_flashSpikeIntensity, clamped);
            }
            AddShake(0.14f * clamped);
        }


        public void SustainFlashDisorientation(float intensity, float minRemainingDuration = 2.4f, bool triggerEntrySpike = false)
        {
            EnsureFlashPostProcessVolume();
            float clamped = Mathf.Clamp01(intensity);
            if (clamped <= 0.01f) return;

            _flashPeakIntensity = Mathf.Max(_flashPeakIntensity, clamped);
            _flashDizzyTimer = Mathf.Max(_flashDizzyTimer, Mathf.Max(0.4f, minRemainingDuration));
            if (triggerEntrySpike)
            {
                _flashSpikeIntensity = Mathf.Max(_flashSpikeIntensity, clamped * 0.65f);
                AddShake(0.08f * clamped);
            }
        }

        public void ClearFlashDisorientation()
        {
            _flashDizzyTimer = 0f;
            _flashPeakIntensity = 0f;
            _flashDizzyWeight = 0f;
            _flashSpikeIntensity = 0f;
            if (_flashVolume != null)
            {
                _flashVolume.weight = 0f;
            }
        }


        public void SnapImmediateToTarget()
        {
            if (target == null) return;
            if (_cam == null) _cam = GetComponent<Camera>();

            Quaternion basisRot = Quaternion.Euler(7f, target.eulerAngles.y, 0f);
            Vector3 pivot = target.position + Vector3.up * normalOffset.y;
            Vector3 horizontalOffset = basisRot * new Vector3(normalOffset.x, 0f, normalOffset.z);
            Vector3 desiredPos = pivot + horizontalOffset;

            Vector3 toCam = desiredPos - pivot;
            float camDist = toCam.magnitude;
            if (camDist > 0.05f)
            {
                RaycastHit[] hits = Physics.SphereCastAll(pivot, collisionRadius, toCam.normalized, camDist, collisionMask, QueryTriggerInteraction.Ignore);
                System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                for (int i = 0; i < hits.Length; i++)
                {
                    if (hits[i].transform.IsChildOf(target)) continue;
                    if (hits[i].collider.GetComponentInParent<SimpsonsMercenaries.Enemies.MercenaryEnemy>() != null) continue;
                    desiredPos = pivot + toCam.normalized * Mathf.Max(0.45f, hits[i].distance - 0.1f);
                    break;
                }
            }

            transform.position = desiredPos;
            Vector3 lookTarget = target.position + target.TransformDirection(normalLookOffset);
            Vector3 lookDir = lookTarget - transform.position;
            if (lookDir.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
            }
            if (_cam != null)
            {
                _cam.fieldOfView = normalFov;
            }
        }

        private void EnsureFlashPostProcessVolume()
        {
            if (_cam == null) _cam = GetComponent<Camera>();
            if (_cam != null)
            {
                var urpData = _cam.GetUniversalAdditionalCameraData();
                if (urpData != null)
                {
                    urpData.renderPostProcessing = true;
                }
            }

            if (_flashVolume != null && _flashProfile != null) return;

            var volObj = new GameObject("FlashDizzyPostProcessVolume");
            volObj.transform.SetParent(transform, false);
            volObj.layer = 0;

            _flashVolume = volObj.AddComponent<Volume>();
            _flashVolume.isGlobal = true;
            _flashVolume.priority = 100f;
            _flashVolume.weight = 0f;

            _flashProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            _flashProfile.name = "RuntimeFlashDizzyProfile";

            _flashDof = _flashProfile.Add<DepthOfField>(true);
            _flashDof.mode.Override(DepthOfFieldMode.Gaussian);
            _flashDof.gaussianStart.Override(0f);
            _flashDof.gaussianEnd.Override(0.05f);
            _flashDof.gaussianMaxRadius.Override(flashMaxBlurRadius);
            _flashDof.highQualitySampling.Override(true);

            _flashChromatic = _flashProfile.Add<ChromaticAberration>(true);
            _flashChromatic.intensity.Override(flashMaxChromaticAberration);

            _flashLensDistortion = _flashProfile.Add<LensDistortion>(true);
            _flashLensDistortion.intensity.Override(-flashMaxLensDistortion);
            _flashLensDistortion.scale.Override(1.06f);

            _flashColorAdjust = _flashProfile.Add<ColorAdjustments>(true);
            _flashColorAdjust.postExposure.Override(0f);
            _flashColorAdjust.saturation.Override(-28f);

            _flashBloom = _flashProfile.Add<Bloom>(true);
            _flashBloom.threshold.Override(0.65f);
            _flashBloom.intensity.Override(1.65f);
            _flashBloom.scatter.Override(0.82f);

            _flashVignette = _flashProfile.Add<Vignette>(true);
            _flashVignette.color.Override(new Color(0.92f, 0.96f, 1f, 1f));
            _flashVignette.intensity.Override(0.32f);
            _flashVignette.smoothness.Override(0.72f);

            _flashMotionBlur = _flashProfile.Add<MotionBlur>(true);
            _flashMotionBlur.intensity.Override(0.8f);

            _flashVolume.profile = _flashProfile;
        }

        private void UpdateFlashDisorientation()
        {
            float dt = Time.deltaTime;
            float targetWeight = 0f;

            if (_flashDizzyTimer > 0f)
            {
                _flashDizzyTimer = Mathf.Max(0f, _flashDizzyTimer - dt);
                float fadeTime = Mathf.Max(0.25f, flashFadeOutDuration);
                float fadeFactor = _flashDizzyTimer < fadeTime ? Mathf.Clamp01(_flashDizzyTimer / fadeTime) : 1f;
                fadeFactor = fadeFactor * fadeFactor * (3f - 2f * fadeFactor);
                targetWeight = _flashPeakIntensity * fadeFactor;

                if (_flashDizzyTimer <= 0f)
                {
                    _flashPeakIntensity = 0f;
                }
            }

            float blendRate = targetWeight > _flashDizzyWeight ? 11f : 4.5f;
            _flashDizzyWeight = Mathf.Lerp(_flashDizzyWeight, targetWeight, 1f - Mathf.Exp(-blendRate * dt));
            if (_flashDizzyWeight < 0.001f && _flashDizzyTimer <= 0f)
            {
                _flashDizzyWeight = 0f;
            }

            _flashSpikeIntensity = Mathf.MoveTowards(_flashSpikeIntensity, 0f, 3.0f * dt);

            if (_flashDizzyWeight > 0.001f || _flashSpikeIntensity > 0.001f)
            {
                _flashDizzyPhase += dt;
            }

            if (_flashVolume != null)
            {
                float volWeight = Mathf.Clamp01(Mathf.Max(_flashDizzyWeight, _flashSpikeIntensity));
                _flashVolume.weight = volWeight;

                if (volWeight > 0.001f)
                {
                    float blurWeight = Mathf.Clamp01(_flashDizzyWeight);
                    if (_flashDof != null)
                    {
                        _flashDof.gaussianMaxRadius.Override(Mathf.Lerp(0.5f, flashMaxBlurRadius, blurWeight));
                    }
                    if (_flashChromatic != null)
                    {
                        float caWave = 0.85f + 0.15f * Mathf.Sin(_flashDizzyPhase * 3.1f);
                        _flashChromatic.intensity.Override(flashMaxChromaticAberration * blurWeight * caWave);
                    }
                    if (_flashLensDistortion != null)
                    {
                        float distortWave = (-0.65f + 0.45f * Mathf.Sin(_flashDizzyPhase * 2.4f)) * flashMaxLensDistortion * blurWeight;
                        _flashLensDistortion.intensity.Override(distortWave);
                        _flashLensDistortion.xMultiplier.Override(1f + Mathf.Sin(_flashDizzyPhase * 1.9f) * 0.25f * blurWeight);
                        _flashLensDistortion.yMultiplier.Override(1f + Mathf.Cos(_flashDizzyPhase * 2.1f) * 0.25f * blurWeight);
                    }
                    if (_flashColorAdjust != null)
                    {
                        _flashColorAdjust.postExposure.Override((_flashSpikeIntensity * 2.5f) + (0.28f * blurWeight));
                        _flashColorAdjust.saturation.Override(-32f * blurWeight);
                    }
                    if (_flashVignette != null)
                    {
                        float vigPulse = 0.24f + 0.10f * Mathf.Sin(_flashDizzyPhase * 2.8f);
                        _flashVignette.intensity.Override(vigPulse * blurWeight);
                    }
                }
            }
        }

        private void LateUpdate()
        {
            UpdateFlashDisorientation();
            if (target == null) return;

            bool isVictory = playerController != null && playerController.IsInVictoryPose;
            bool isAiming = !isVictory && playerController != null && (playerController.IsAimingGun || playerController.IsAimingKnife || (playerController.IsThrowingGrenade && playerController.IsThrowAiming));
            bool isMeleeOrDowned = !isVictory && playerController != null && (playerController.IsPerformingMelee || playerController.IsExplosionDowned);

            Quaternion basisRot;
            Vector3 desiredLocalOffset;
            float targetFov;

            if (isVictory)
            {
                basisRot = Quaternion.Euler(0f, target.eulerAngles.y, 0f);
                desiredLocalOffset = victoryOffset;
                targetFov = victoryFov;
            }
            else if (isAiming)
            {
                basisRot = Quaternion.Euler(playerController.AimPitch - _recoilPitchKick, playerController.AimYaw, 0f);
                desiredLocalOffset = aimOffset;
                targetFov = aimFov;
            }
            else if (isMeleeOrDowned)
            {
                basisRot = Quaternion.Euler(8f, target.eulerAngles.y, 0f);
                desiredLocalOffset = meleeOffset;
                targetFov = meleeFov;
            }
            else
            {
                basisRot = Quaternion.Euler(7f, target.eulerAngles.y, 0f);
                desiredLocalOffset = normalOffset;
                targetFov = normalFov;
            }

            if (_flashDizzyWeight > 0.001f)
            {
                float dizzyFov = (Mathf.Sin(_flashDizzyPhase * 2.5f) * flashMaxFovPulse + flashMaxFovPulse * 0.55f) * _flashDizzyWeight;
                targetFov += dizzyFov;
            }

            Vector3 pivot = target.position + Vector3.up * desiredLocalOffset.y;
            Vector3 horizontalOffset = basisRot * new Vector3(desiredLocalOffset.x, 0f, desiredLocalOffset.z);
            Vector3 desiredPos = pivot + horizontalOffset;

            Vector3 toCam = desiredPos - pivot;
            float camDist = toCam.magnitude;
            if (camDist > 0.05f)
            {
                RaycastHit[] hits = Physics.SphereCastAll(pivot, collisionRadius, toCam.normalized, camDist, collisionMask, QueryTriggerInteraction.Ignore);
                System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                for (int i = 0; i < hits.Length; i++)
                {
                    if (hits[i].transform.IsChildOf(target)) continue;
                    if (hits[i].collider.GetComponentInParent<SimpsonsMercenaries.Enemies.MercenaryEnemy>() != null) continue;
                    desiredPos = pivot + toCam.normalized * Mathf.Max(0.45f, hits[i].distance - 0.1f);
                    break;
                }
            }

            Vector3 shakeOffset = Vector3.zero;
            if (_shakeIntensity > 0.001f)
            {
                shakeOffset = Random.insideUnitSphere * _shakeIntensity;
                _shakeIntensity = Mathf.MoveTowards(_shakeIntensity, 0f, _shakeDecay * Time.deltaTime);
            }

            if (_flashDizzyWeight > 0.001f)
            {
                float swayX = Mathf.Sin(_flashDizzyPhase * 1.75f) * 0.09f * _flashDizzyWeight;
                float swayY = Mathf.Cos(_flashDizzyPhase * 2.25f) * 0.06f * _flashDizzyWeight;
                shakeOffset += transform.right * swayX + transform.up * swayY;
            }

            _recoilPitchKick = Mathf.MoveTowards(_recoilPitchKick, 0f, 18f * Time.deltaTime);

            float posLerp = 1f - Mathf.Exp(-positionSmooth * Time.deltaTime);
            transform.position = Vector3.Lerp(transform.position, desiredPos + shakeOffset, posLerp);

            Vector3 lookTarget;
            if (isVictory)
            {
                lookTarget = target.position + victoryLookOffset;
            }
            else if (isAiming)
            {
                Vector3 aimDir = basisRot * Vector3.forward;
                Vector3 shoulderAnchor = target.position + Vector3.up * aimLookOffset.y + (basisRot * Vector3.right) * aimLookOffset.x;
                lookTarget = shoulderAnchor + aimDir * 25f;
            }
            else
            {
                lookTarget = target.position + target.TransformDirection(normalLookOffset);
            }

            Quaternion desiredRot = Quaternion.LookRotation((lookTarget - transform.position).normalized, Vector3.up);
            if (_flashDizzyWeight > 0.001f)
            {
                float dizzyRoll = (Mathf.Sin(_flashDizzyPhase * 2.05f) * flashMaxRollDegrees + Mathf.Cos(_flashDizzyPhase * 1.15f) * (flashMaxRollDegrees * 0.38f)) * _flashDizzyWeight;
                float dizzyYaw = (Mathf.Sin(_flashDizzyPhase * 1.6f) * flashMaxSwayDegrees + Mathf.Cos(_flashDizzyPhase * 0.9f) * (flashMaxSwayDegrees * 0.45f)) * _flashDizzyWeight;
                float dizzyPitch = (Mathf.Cos(_flashDizzyPhase * 1.95f) * (flashMaxSwayDegrees * 0.7f) + Mathf.Sin(_flashDizzyPhase * 1.05f) * (flashMaxSwayDegrees * 0.35f)) * _flashDizzyWeight;
                desiredRot = desiredRot * Quaternion.Euler(dizzyPitch, dizzyYaw, dizzyRoll);
            }

            float rotLerp = 1f - Mathf.Exp(-rotationSmooth * Time.deltaTime);
            transform.rotation = Quaternion.Slerp(transform.rotation, desiredRot, rotLerp);

            if (_cam != null)
            {
                _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, targetFov, 1f - Mathf.Exp(-fovSmooth * Time.deltaTime));
            }
        }
    }
}
