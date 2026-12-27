using SimpsonsMercenaries.Audio;
using SimpsonsMercenaries.Core;
using UnityEngine;

namespace SimpsonsMercenaries.Pickups
{
    /*Cofres de Tiempo Bonus (No se usaron al final) */
    public class BonusTimeChest : MonoBehaviour, IInteractable
    {
        public float bonusTimeDuration = 30f;
        public Transform rotatingVisual;

        private bool _opened;

        public string PromptLabel => "BONUS TIME CHEST (+1000/KILL)";
        public int PromptPriority => 95;
        public Vector3 WorldPosition => transform.position;

        private void Update()
        {
            if (_opened || rotatingVisual == null) return;
            rotatingVisual.Rotate(0f, 45f * Time.deltaTime, 0f, Space.World);
        }

        public bool CanInteract(GameObject interactor) => !_opened;

        public void Interact(GameObject interactor)
        {
            if (_opened) return;
            _opened = true;

            ProceduralAudioManager.Instance?.PlayBonusTimeStart();
            MercenariesGameManager.Instance?.ActivateBonusTime(bonusTimeDuration);
            Destroy(gameObject);
        }
    }
}
