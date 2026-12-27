using UnityEngine;

namespace SimpsonsMercenaries.Data
{

    [CreateAssetMenu(fileName = "MercenariesAudioLibrary", menuName = "Simpsons Mercenaries/Audio Library")]
    public class MercenariesAudioLibrary : ScriptableObject
    {
        [Header("Menu Musica")]
        public AudioClip menuMusicClip;

        [Header("Clips SFX de Armas")]
        public AudioClip handgunClip;
        public AudioClip shotgunClip;
        public AudioClip smgClip;
        public AudioClip rifleClip;
        public AudioClip magnumClip;
        public AudioClip bowClip;
        public AudioClip knifeClip;
        public AudioClip grenadeThrowClip;
        public AudioClip emptyClickClip;
        public AudioClip reloadClip;
        public AudioClip meleeHitClip;
        public AudioClip heavyMeleeClip;
        public AudioClip headshotClip;
        public AudioClip enemyHitClip;
        public AudioClip playerHurtClip;
        public AudioClip explosionClip;
        public AudioClip flashbangClip;
        public AudioClip pickupClip;
        public AudioClip timeBonusClip;
        public AudioClip bonusTimeStartClip;
        public AudioClip healClip;
        public AudioClip bossWarningClip;
        public AudioClip tickClip;
        public AudioClip victoryClip;
        public AudioClip gameOverClip;
        public AudioClip menuClickClip;
        public AudioClip menuLockedClip;
    }
}
