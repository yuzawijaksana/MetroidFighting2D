// ============================================================
// EnemyManager — Singleton. Melacak musuh aktif di scene (register/unregister)
// lewat event OnEnemyRegistered/OnEnemyUnregistered untuk framing kamera.
// Dipakai/dihubungkan ke: TargetGroupManager berlangganan event & membaca ActiveEnemies.
// ============================================================
using UnityEngine;
using System.Collections.Generic;
using System;

/// <summary>
/// Manager singleton global untuk melacak semua musuh aktif di scene.
/// Digunakan oleh sistem seperti kamera untuk mengetahui target mana yang harus di-framing.
/// </summary>
public class EnemyManager : MonoBehaviour
{
    // Instance singleton
    public static EnemyManager Instance { get; private set; }

    // Daftar semua musuh yang saat ini aktif di scene
    private readonly List<Transform> activeEnemies = new List<Transform>();
    public IReadOnlyList<Transform> ActiveEnemies => activeEnemies;

    public event Action<Transform> OnEnemyRegistered;
    public event Action<Transform> OnEnemyUnregistered;

    private void Awake()
    {
        // Implementasi pola singleton
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
        }
        else
        {
            Instance = this;
        }
    }

    public void RegisterEnemy(Transform enemy)
    {
        if (!activeEnemies.Contains(enemy))
        {
            activeEnemies.Add(enemy);
            OnEnemyRegistered?.Invoke(enemy);
        }
    }

    public void UnregisterEnemy(Transform enemy)
    {
        if (activeEnemies.Remove(enemy))
        {
            OnEnemyUnregistered?.Invoke(enemy);
        }
    }
}