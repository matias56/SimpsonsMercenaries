using SimpsonsMercenaries.Audio;
using SimpsonsMercenaries.Core;
using UnityEngine;

namespace SimpsonsMercenaries.Pickups
{
    /*Tiempo Bonus al matar enemigos */
    public class TimeBonusPickup : MonoBehaviour, IInteractable
    {
        [Header("RE4 Time Bonus")]
        public float bonusSeconds = 30f;
        public Transform rotatingVisual;
        public float spinSpeed = 75f;

        private bool _collected;
        private Vector3 _basePos;

        public string PromptLabel => $"+{Mathf.RoundToInt(bonusSeconds)}s TIME BONUS";
        public int PromptPriority => 90;
        public Vector3 WorldPosition => transform.position;

        private void Start()
        {
            _basePos = rotatingVisual != null ? rotatingVisual.localPosition : Vector3.zero;
        }

        private void Update()
        {
            if (_collected || rotatingVisual == null) return;
            rotatingVisual.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);
            rotatingVisual.localPosition = _basePos + Vector3.up * (Mathf.Sin(Time.time * 3f) * 0.12f);
        }

        public bool CanInteract(GameObject interactor) => !_collected;

        public void Interact(GameObject interactor)
        {
            if (_collected) return;
            _collected = true;

            ProceduralAudioManager.Instance?.PlayTimeBonus();
            MercenariesGameManager.Instance?.AddTimeBonus(bonusSeconds);
            Destroy(gameObject);
        }
    }
}
