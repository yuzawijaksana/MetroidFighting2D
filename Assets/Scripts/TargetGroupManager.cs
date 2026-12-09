// ============================================================
// TargetGroupManager — Mengisi CinemachineTargetGroup dengan semua player (tag "Player")
// dan musuh aktif, serta set CinemachineBrain ke unscaled time.
// Dipakai/dihubungkan ke: GameStarter memanggil UpdateTargets(); berlangganan event
// EnemyManager.OnEnemyRegistered/OnEnemyUnregistered.
// ============================================================
using UnityEngine;
using Unity.Cinemachine;
using System.Collections.Generic;

public class TargetGroupManager : MonoBehaviour
{
    [Header("Target Group Settings")]
    [SerializeField] private CinemachineTargetGroup targetGroup;

    [Header("Player Tag")]
    [SerializeField] private string playerTag = "Player";

    private void Start()
    {
        if (targetGroup == null)
        {
            targetGroup = GetComponent<CinemachineTargetGroup>();
            if (targetGroup == null)
            {
                Debug.LogError("CinemachineTargetGroup component is not assigned or missing.");
                return;
            }
        }

        // Set CinemachineBrain agar memakai unscaled time
        var brain = Camera.main != null ? Camera.main.GetComponent<CinemachineBrain>() : null;
        if (brain != null)
        {
            // Gunakan properti API publik, bukan field internal
            brain.UpdateMethod = CinemachineBrain.UpdateMethods.LateUpdate;
            brain.IgnoreTimeScale = true;
        }

        // Berlangganan event EnemyManager untuk melacak musuh secara dinamis
        if (EnemyManager.Instance != null)
        {
            EnemyManager.Instance.OnEnemyRegistered += AddEnemyTarget;
            EnemyManager.Instance.OnEnemyUnregistered += RemoveEnemyTarget;
        }

        UpdateTargets();
    }

    private void OnDestroy()
    {
        // Berhenti berlangganan untuk mencegah memory leak
        if (EnemyManager.Instance != null)
        {
            EnemyManager.Instance.OnEnemyRegistered -= AddEnemyTarget;
            EnemyManager.Instance.OnEnemyUnregistered -= RemoveEnemyTarget;
        }
    }

    public void UpdateTargets()
    {
        targetGroup.Targets.Clear();
        
        // Tambahkan Player
        foreach (Transform target in FindTargets(playerTag))
        {
            targetGroup.AddMember(target, 1f, 2f); // Tambahkan dengan weight dan radius default
        }

        // Tambahkan musuh aktif saat ini
        if (EnemyManager.Instance != null)
        {
            foreach (var enemy in EnemyManager.Instance.ActiveEnemies)
            {
                AddEnemyTarget(enemy);
            }
        }

        Debug.Log($"Target group updated with {targetGroup.Targets.Count} targets.");
    }

    public void ResetTargets()
    {
        targetGroup.Targets.Clear();
        Debug.Log("Target group has been reset.");
    }

    private IEnumerable<Transform> FindTargets(string tag)
    {
        foreach (GameObject obj in GameObject.FindGameObjectsWithTag(tag))
        {
            yield return obj.transform;
        }
    }

    private void AddEnemyTarget(Transform enemy)
    {
        if (enemy != null) targetGroup.AddMember(enemy, 1f, 2f);
    }

    private void RemoveEnemyTarget(Transform enemy)
    {
        if (enemy != null) targetGroup.RemoveMember(enemy);
    }
}
