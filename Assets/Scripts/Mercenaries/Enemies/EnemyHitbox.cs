using SimpsonsMercenaries.Data;
using UnityEngine;

namespace SimpsonsMercenaries.Enemies
{
    public class EnemyHitbox : MonoBehaviour
    {
        public HitZoneType zoneType = HitZoneType.Torso;
        public MercenaryEnemy enemy;

        private void Awake()
        {
            if (enemy == null)
            {
                enemy = GetComponentInParent<MercenaryEnemy>();
            }
        }
    }
}
