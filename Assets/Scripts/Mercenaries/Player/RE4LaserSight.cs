using SimpsonsMercenaries.Core;
using SimpsonsMercenaries.Enemies;
using UnityEngine;

namespace SimpsonsMercenaries.Player
{
    /*Mira Laser al apuntar */
    public class RE4LaserSight : MonoBehaviour
    {
        [Header("Opciones Visuales")]
        public float beamWidth = 0.011f;
        public float dotRadius = 0.045f;
        public float maxDistance = 75f;
        public Color defaultColor = new Color(1f, 0.07f, 0.07f, 0.92f);
        public LayerMask hitMask = ~0;

        private LineRenderer _line;
        private GameObject _dotObj;
        private Material _beamMat;
        private Material _dotMat;
        private bool _active;

        public Vector3 CurrentOrigin { get; private set; }
        public Vector3 CurrentDirection { get; private set; }
        public Vector3 CurrentHitPoint { get; private set; }
        public bool HasHit { get; private set; }
        public RaycastHit LastHit { get; private set; }

        private void Awake()
        {
            BuildVisuals();
            SetVisible(false);
        }

        private void BuildVisuals()
        {
            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlitShader == null) unlitShader = Shader.Find("Unlit/Color");
            if (unlitShader == null) unlitShader = Shader.Find("Sprites/Default");

            var beamObj = new GameObject("RE4_LaserBeam");
            beamObj.transform.SetParent(transform, false);
            _line = beamObj.AddComponent<LineRenderer>();
            _line.positionCount = 2;
            _line.startWidth = beamWidth;
            _line.endWidth = beamWidth * 0.7f;
            _line.useWorldSpace = true;
            _line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _line.receiveShadows = false;

            _beamMat = new Material(unlitShader);
            SetMatColor(_beamMat, defaultColor);
            _line.sharedMaterial = _beamMat;

            _dotObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _dotObj.name = "RE4_LaserDot";
            _dotObj.transform.SetParent(transform, false);
            _dotObj.transform.localScale = Vector3.one * dotRadius;
            var col = _dotObj.GetComponent<Collider>();
            if (col != null) Destroy(col);

            var mr = _dotObj.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            _dotMat = new Material(unlitShader);
            SetMatColor(_dotMat, new Color(1f, 0.2f, 0.15f, 1f));
            mr.sharedMaterial = _dotMat;
        }

        private static void SetMatColor(Material mat, Color color)
        {
            if (mat == null) return;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        }

        public void SetColor(Color color)
        {
            SetMatColor(_beamMat, color);
            SetMatColor(_dotMat, Color.Lerp(color, Color.white, 0.25f));
        }

        public void SetVisible(bool visible)
        {
            _active = visible;
            if (_line != null) _line.enabled = visible;
            if (_dotObj != null) _dotObj.SetActive(visible);
        }

        public void UpdateBeam(Vector3 origin, Vector3 direction, float range, Transform ignoreRoot)
        {
            if (!_active) return;

            CurrentOrigin = origin;
            CurrentDirection = direction.normalized;
            float dist = Mathf.Min(range > 0f ? range : maxDistance, maxDistance);

            RaycastHit[] hits = Physics.RaycastAll(origin, CurrentDirection, dist, hitMask, QueryTriggerInteraction.Collide);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            HasHit = false;
            Vector3 endPoint = origin + CurrentDirection * dist;

            for (int i = 0; i < hits.Length; i++)
            {
                if (ignoreRoot != null && hits[i].transform.IsChildOf(ignoreRoot)) continue;
                if (hits[i].collider.isTrigger &&
                    hits[i].collider.GetComponent<EnemyHitbox>() == null &&
                    hits[i].collider.GetComponent<IDamageable>() == null)
                {
                    continue;
                }
                HasHit = true;
                LastHit = hits[i];
                endPoint = hits[i].point;
                break;
            }

            CurrentHitPoint = endPoint;

            if (_line != null)
            {
                _line.SetPosition(0, origin);
                _line.SetPosition(1, endPoint);
            }

            if (_dotObj != null)
            {
                _dotObj.SetActive(HasHit);
                if (HasHit)
                {
                    _dotObj.transform.position = endPoint - CurrentDirection * 0.015f;
                    float scale = Mathf.Clamp(dotRadius * (0.7f + LastHit.distance * 0.02f), dotRadius * 0.8f, dotRadius * 2.2f);
                    _dotObj.transform.localScale = Vector3.one * scale;
                }
            }
        }
    }
}
