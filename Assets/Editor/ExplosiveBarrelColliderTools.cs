#if UNITY_EDITOR
using SimpsonsMercenaries.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SimpsonsMercenaries.Editor
{
    public static class ExplosiveBarrelColliderTools
    {
        [MenuItem("Simpsons Mercenaries/Fit All Explosive Barrel Box Colliders", priority = 16)]
        public static void FitAllExplosiveBarrelsInScene()
        {
            ExplosiveBarrel[] barrels = Object.FindObjectsByType<ExplosiveBarrel>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (barrels == null || barrels.Length == 0)
            {
                Debug.LogWarning("[ExplosiveBarrelColliderTools] No ExplosiveBarrel components found in the active scene.");
                return;
            }

            int fittedCount = 0;
            for (int i = 0; i < barrels.Length; i++)
            {
                ExplosiveBarrel barrel = barrels[i];
                if (barrel == null) continue;

                BoxCollider box = barrel.GetComponent<BoxCollider>();
                if (box == null) box = barrel.GetComponentInChildren<BoxCollider>(true);
                if (box == null)
                {
                    box = Undo.AddComponent<BoxCollider>(barrel.gameObject);
                }

                Undo.RecordObject(box, "Fit ExplosiveBarrel BoxCollider");
                if (barrel.FitBoxColliderToMesh(addIfMissing: false))
                {
                    EditorUtility.SetDirty(box);
                    fittedCount++;
                }
            }

            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.IsValid())
            {
                EditorSceneManager.MarkSceneDirty(activeScene);
            }

            Debug.Log($"[ExplosiveBarrelColliderTools] Fitted BoxColliders on {fittedCount}/{barrels.Length} ExplosiveBarrel object(s).");
        }
    }
}
#endif
