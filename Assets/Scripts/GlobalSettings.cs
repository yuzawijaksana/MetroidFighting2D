// ============================================================
// GlobalSettings — Singleton (DontDestroyOnLoad). Pengaturan global: timeScale,
// slow motion, hit pause (TriggerHitPause), dan frame-by-frame debug (tombol backquote/period).
// Dipakai/dihubungkan ke: Sistem combat (TriggerHitPause saat hit), Time.fixedDeltaTime.
// ============================================================
using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;

public class GlobalSettings : MonoBehaviour
{
    public static GlobalSettings Instance { get; private set; }

    [Header("Game Settings")]
    public float globalVolume = 1.0f;
    public bool debugMode = false;

    [Header("Slow Motion Settings")]
    public float slowMotionFactor = 0.5f;
    private bool isSlowMotionActive = false;

    [Header("Hit Pause Settings")]
    public float defaultHitPauseDuration = 0.7f;
    private bool isHitPaused = false;

    [Header("Pixel Game Speed")]
    [SerializeField] private float pixelGameTimeScale = 1f; // 1 = normal, <1 = lebih lambat, >1 = lebih cepat

    private bool isFrameByFramePaused = false;
    private bool advanceOneFrame = false;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        Time.timeScale = pixelGameTimeScale;
        Time.fixedDeltaTime = 0.03f * Time.timeScale;
    }

    private void Update()
    {
        // Toggle jeda frame-by-frame dengan backquote `
        if (Keyboard.current.backquoteKey.wasPressedThisFrame)
        {
            isFrameByFramePaused = !isFrameByFramePaused;
            if (isFrameByFramePaused)
            {
                Time.timeScale = 0f;
            }
            else
            {
                Time.timeScale = pixelGameTimeScale;
            }
        }

        // Majukan satu frame dengan tombol period (>)
        if (isFrameByFramePaused && Keyboard.current.periodKey.wasPressedThisFrame)
        {
            advanceOneFrame = true;
        }

        if (Keyboard.current.backspaceKey.wasPressedThisFrame)
        {
            ToggleSlowMotion();
        }
    }

    private void LateUpdate()
    {
        // Jika sedang majukan satu frame, set timeScale ke 1 selama satu frame, lalu kembali ke 0
        if (isFrameByFramePaused && advanceOneFrame)
        {
            StartCoroutine(AdvanceOneFrame());
            advanceOneFrame = false;
        }
    }

    private IEnumerator AdvanceOneFrame()
    {
        Time.timeScale = 1f;
        yield return null; // Tunggu satu frame
        Time.timeScale = 0f;
    }

    public void ToggleSlowMotion()
    {
        if (isSlowMotionActive)
        {
            Time.timeScale = 1f;
            Time.fixedDeltaTime = 0.02f;
            isSlowMotionActive = false;
        }
        else
        {
            Time.timeScale = slowMotionFactor;
            Time.fixedDeltaTime = Time.timeScale * 0.02f;
            isSlowMotionActive = true;
        }
    }

    public bool IsSlowMotionActive()
    {
        return isSlowMotionActive;
    }

    // Metode baru untuk memicu hit pause
    public void TriggerHitPause(float duration = -1f)
    {
        if (isFrameByFramePaused && !advanceOneFrame) // Jangan lakukan hit pause jika sudah dijeda penuh oleh frame-by-frame, kecuali sedang majukan frame
        {
            return;
        }

        if (!isHitPaused) // Hanya mulai jika belum sedang dalam hit pause
        {
            StartCoroutine(HitPauseCoroutine(duration >= 0 ? duration : defaultHitPauseDuration));
        }
    }

    // Coroutine baru untuk menangani efek hit pause
    private IEnumerator HitPauseCoroutine(float duration)
    {
        isHitPaused = true;
        float originalTimeScale = Time.timeScale;
        
        // Jika frame-by-frame aktif, originalTimeScale akan bernilai 0.
        // Kita ingin hitpause secara efektif "menjeda" game pada kecepatan saat ini, lalu memulihkannya.
        // Jadi, jika originalTimeScale bernilai 0 karena frame-by-frame, kita tetap set ke 0 untuk hitpause.
        Time.timeScale = 0f;

        yield return new WaitForSecondsRealtime(duration); // Tunggu memakai unscaled time

        // Pulihkan ke time scale yang aktif sebelum hitpause ini,
        // kecuali jeda frame-by-frame ingin tetap 0.
        if (isFrameByFramePaused && !advanceOneFrame)
        {
            Time.timeScale = 0f; // Jeda frame-by-frame menimpa dan tetap menjaganya di 0
        }
        else
        {
            Time.timeScale = originalTimeScale; // Pulihkan ke nilai semula
        }
        
        isHitPaused = false;
    }
}
