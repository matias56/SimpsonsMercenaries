using UnityEngine;

namespace SimpsonsMercenaries.Data
{

    [CreateAssetMenu(fileName = "MercenariesHudTheme", menuName = "Simpsons Mercenaries/HUD Theme")]
    public class MercenariesHudTheme : ScriptableObject
    {
        [Header("Fuente")]
        public Font hudFont;
        public Font simpsonsTitleFont;

        [Header("Iconos de Munición e Items")]
        public Sprite handgunBulletsIcon;
        public Sprite shotgunShellsIcon;
        public Sprite pebblesIcon;
        public Sprite donutIcon;
        public Sprite duffCanIcon;
        public Sprite fragGrenadeIcon;
        public Sprite incendiaryGrenadeIcon;
        public Sprite flashGrenadeIcon;

        [Header("Fotos de personajes")]
        public Sprite homerPortrait;
        public Sprite margePortrait;
        public Sprite bartPortrait;
        public Sprite apuPortrait;
        public Sprite lisaPortrait;

        [Header("Menu Musica")]
        public AudioClip menuMusicClip;

        public Sprite GetCharacterPortrait(CharacterId id)
        {
            switch (id)
            {
                case CharacterId.Homer: return homerPortrait;
                case CharacterId.Marge: return margePortrait;
                case CharacterId.Bart: return bartPortrait;
                case CharacterId.Apu: return apuPortrait;
                case CharacterId.Lisa: return lisaPortrait;
                default: return homerPortrait;
            }
        }

        public bool IsComplete =>
            hudFont != null &&
            simpsonsTitleFont != null &&
            handgunBulletsIcon != null &&
            shotgunShellsIcon != null &&
            pebblesIcon != null &&
            donutIcon != null &&
            duffCanIcon != null &&
            fragGrenadeIcon != null &&
            incendiaryGrenadeIcon != null &&
            flashGrenadeIcon != null &&
            homerPortrait != null &&
            margePortrait != null &&
            bartPortrait != null &&
            apuPortrait != null &&
            lisaPortrait != null &&
            menuMusicClip != null;
    }
}
