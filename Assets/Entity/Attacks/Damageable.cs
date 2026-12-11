// ============================================================
// Damageable - Komponen HP/kerusakan PvP: menerima damage & knockback berskala,
// i-frames kedip hitam, dan lock gerak saat knockback (IsLockedByKnockback).
// Dipakai/dihubungkan ke: PlayerController (mengambil groundCheckPoint &
// mengunci movement via IsLockedByKnockback), AttackHitbox & EnemyContactKnockback
// (memanggil TakeDamage), CharacterIngameCellUI (HUD), Rigidbody2D/Animator.
// ============================================================
using UnityEngine;
using System.Collections;
using System.Threading.Tasks;
using System.Collections.Generic;

public class Damageable : MonoBehaviour
{
    // ==================== SHARED COMPONENTS ====================
    private Rigidbody2D rb;
    private Animator anim;
    private SpriteRenderer spriteRenderer;
    private PlayerController playerController;
    public CharacterIngameCellUI cellUI;

    // ==================== INSPECTOR SETTINGS ====================
    [Header("â•â•â•â•â•â•â•â•â•â•â•â•â•â•â• HEALTH & STATUS â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•")]
    [SerializeField] public float currentHealth;
    [SerializeField] public int maxHearts = 3;
    [SerializeField] private bool useIFrames = true;
    [SerializeField] private float iFrameDuration = 2f; // 2 detik kebal

    [Header("â•â•â•â•â•â•â•â•â•â•â•â•â•â•â• GROUND DETECTION â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•")]
    [SerializeField] private Transform groundCheckPoint;
    [SerializeField] private LayerMask whatIsGround;
    [SerializeField] private float groundCheckRadius = 0.2f;

    [Header("â•â•â•â•â•â•â•â•â•â•â•â•â•â•â• KNOCKBACK INTERRUPT â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•")]
    [Tooltip("Berapa lama gerakan dinonaktifkan setelah terkena hit (membiarkan knockback meluncur)")]
    [SerializeField] private float knockbackInterruptDuration = 0.4f;
    public bool IsLockedByKnockback => knockbackInterruptTimer > 0;

    // ==================== INTERNAL STATE ====================
    private float lastHitTime = -1f;
    private float hitCooldown = 0.05f;
    private float iFrameTimer = 0f;
    private float knockbackInterruptTimer = 0f;

    // ==================== INITIALIZATION ====================
    private void Start()
    {
        currentHealth = 0f;
        rb = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();
        spriteRenderer = GetComponentInParent<SpriteRenderer>();
        playerController = GetComponentInParent<PlayerController>();

        if (playerController != null)
        {
            groundCheckPoint = playerController.groundCheckPoint;
            whatIsGround = playerController.whatIsGround;
        }

        // Perbarui warna mask dan inisialisasi hati saat mulai
        if (cellUI != null)
        {
            cellUI.UpdateMaskColor(this);
            cellUI.InitHearts(maxHearts);
            cellUI.SetHearts(maxHearts);
            Debug.Log($"Damageable UI initialized for {gameObject.name}");
        }
        else
        {
            Debug.Log($"cellUI is null for {gameObject.name} - will be linked later by GameStarter");
        }
    }

    private void Update()
    {
        // Perbarui timer i-frame
        if (iFrameTimer > 0)
        {
            iFrameTimer -= Time.deltaTime;
        }

        // Perbarui timer interupsi knockback
        if (knockbackInterruptTimer > 0)
        {
            knockbackInterruptTimer -= Time.deltaTime;
        }
    }

    // ==================== SISTEM DAMAGE INTI ====================
    // Menerapkan damage, knockback, dan stun ke objek
    public void TakeDamage(float damage, Vector2 knockback, GameObject attacker)
    {

        // Periksa apakah dalam i-frame (kebal)
        if (iFrameTimer > 0)
        {
            Debug.Log($"[Damageable] {gameObject.name} is invulnerable for {iFrameTimer:F1}s more");
            return;
        }
        
        // Atur timer i-frame dan mulai kedip
        if (useIFrames)
        {
            iFrameTimer = iFrameDuration;
            StopCoroutine(nameof(BlinkBlackCoroutine)); // Hentikan kedip yang sudah ada
            StartCoroutine(BlinkBlackCoroutine(iFrameDuration));
        }
        
        // Cegah penerapan ganda dalam frame yang sama
        if (Time.time - lastHitTime < hitCooldown)
            return;
        lastHitTime = Time.time;

        Debug.Log($"Applying hit effect: Damage={damage}, Knockback={knockback}, Attacker={attacker?.name}");

        if (attacker == transform.parent?.gameObject) return;

        if (damage > 0)
        {
            currentHealth += damage;
            Debug.Log($"Health updated to {currentHealth} for {gameObject.name}");
        }
        
        // Terapkan Hit Pause
        if (GlobalSettings.Instance != null)
        {
            GlobalSettings.Instance.TriggerHitPause();
        }

        // Picu Camera Shake
        if (CameraController.Instance != null)
        {
            CameraController.Instance.Shake(5f, 0.1f); // Contoh: intensitas 5 selama 0,1 detik
        }
        
        // Terapkan Interupsi Knockback (nonaktifkan kontrol gerak sebentar)
        knockbackInterruptTimer = knockbackInterruptDuration;

        // Terapkan knockback berdasarkan mode permainan
        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb == null)
            rb = GetComponentInParent<Rigidbody2D>();
        if (rb != null)
        {
            // Reset momentum sebelum menerapkan knockback baru
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;

            // Knockback berskala gaya Smash Bros: makin tinggi damage, makin jauh terpental
            float damageMultiplier = 1f + (currentHealth / 100f); // 1x pada 0%, 2x pada 100%, 3x pada 200%, dst.
            Vector2 finalKnockback = knockback * damageMultiplier;
            Debug.Log($"Knockback scaled by {damageMultiplier}x (health: {currentHealth}%) = {finalKnockback}");

            rb.AddForce(finalKnockback, ForceMode2D.Impulse);
        }

        if (damage > 0)
        {
            // Mulai efek kilatan hit
            StartCoroutine(HitFlashEffect());
            
            // Perbarui UI
            if (cellUI != null)
            {
                cellUI.UpdateMaskColor(this); // Ini akan memperbarui warna dan teks damage sekaligus
                Debug.Log($"UI updated for {gameObject.name}");
            }
            else
            {
                Debug.LogError($"cellUI is null for {gameObject.name}. UI will not update.");
            }
            
            // Di mode PvP ini, damage terus bertambah untuk penskalaan knockback.
            // Pemain dieliminasi oleh ring-out (deadzone), bukan oleh nyawa habis.
        }
    }

    // Memeriksa apakah objek menyentuh tanah
    public bool IsGrounded()
    {
        if (groundCheckPoint == null)
        {
            Debug.LogError($"GroundCheckPoint is not assigned for {gameObject.name}. Ensure it is set in the inspector or via PlayerController.");
            return false;
        }

        return Physics2D.OverlapCircle(groundCheckPoint.position, groundCheckRadius, whatIsGround);
    }

    // Reset damage% SAJA — tanpa kehilangan hati.
    // (Dipakai saat cycle map: pemain yang gak jatuh gak boleh kena penalti.)
    public void ResetHealth()
    {
        currentHealth = 0;

        // Perbarui UI sel individu untuk persentase damage dan warna
        if (cellUI != null)
        {
            cellUI.UpdateMaskColor(this);
            Debug.Log($"Updated UI for {gameObject.name} - Health: {currentHealth}%, Hearts: {maxHearts}");
        }
        else
        {
            Debug.LogWarning($"cellUI is null for {gameObject.name}. Cannot update damage UI.");
        }

        // Perbarui hati via grid — index pemain dari urutan spawn di GameStarter
        UpdateHeartsUI();
    }

    // Kehilangan SATU hati (penalti jatuh ke deadzone) + update UI
    public void LoseHeart()
    {
        if (maxHearts > 0) maxHearts--;
        Debug.Log($"[Damageable] {gameObject.name} kehilangan hati. Sisa: {maxHearts}");
        UpdateHeartsUI();
    }

    // Perbarui hati di UI grid sesuai index pemain yang benar.
    // gameObject komponen ini = Hurtbox (CHILD), bukan root pemain — jadi index
    // dicari dengan menelusuri parent sampai ketemu yang terdaftar di spawnedPlayers.
    // Kalau sampai root tetap gak ketemu: JANGAN menulis ke sel pemain lain!
    private void UpdateHeartsUI()
    {
        if (GameStarter.Instance == null || GameStarter.Instance.ingameGridUI == null)
        {
            Debug.LogError($"IngameGridUI or GameStarter instance is not assigned for {gameObject.name}.");
            return;
        }

        int playerIndex = -1;
        Transform t = transform;
        while (t != null && playerIndex < 0)
        {
            playerIndex = GameStarter.Instance.GetPlayerIndex(t.gameObject);
            t = t.parent;
        }

        if (playerIndex < 0)
        {
            Debug.LogWarning($"[Damageable] {gameObject.name} tidak terdaftar di spawnedPlayers — UI hati tidak diperbarui.");
            return;
        }
        GameStarter.Instance.ingameGridUI.UpdateAllHearts(new Dictionary<int, int>
        {
            { playerIndex, maxHearts }
        });
    }

    // Kilat warna saat terkena hit berdasarkan nyawa (gradasi halus: 0=putih terang, 150=kuning, 300=merah)
    private IEnumerator HitFlashEffect()
    {
        if (spriteRenderer != null)
        {
            // Warna kilat didasarkan pada nyawa: putih terang pada 0, kuning pada 150, merah pada 300
            float t = Mathf.Clamp01(currentHealth / 150f);
            Color brightWhite = new Color(1.5f, 1.5f, 1.5f); // lebih terang dari putih biasa
            Color yellow = Color.yellow;
            Color red = Color.red;

            Color flashColor;
            if (t < 0.5f)
            {
                // 0 ke 150: putih terang ke kuning
                flashColor = Color.Lerp(brightWhite, yellow, t * 2f);
            }
            else
            {
                // 150 ke 300: kuning ke merah
                flashColor = Color.Lerp(yellow, red, (t - 0.5f) * 2f);
            }

            spriteRenderer.color = flashColor;
            yield return new WaitForSeconds(0.15f);
            spriteRenderer.color = Color.white;
        }
    }

    public Color GetHealthColor()
    {
        // Batasi nyawa antara 0 dan 150 untuk interpolasi warna
        float t = Mathf.Clamp01(currentHealth / 150f);

        if (t < 0.5f)
        {
            // 0 ke 75: putih ke kuning
            return Color.Lerp(Color.white, Color.yellow, t * 2f);
        }
        else
        {
            // 75 ke 150: kuning ke merah
            return Color.Lerp(Color.yellow, Color.red, (t - 0.5f) * 2f);
        }
    }

    // ==================== SISTEM CONTACT DAMAGE ====================
    // (Dihapus: contact damage badan tidak dipakai lagi di PvP.
    //  Damage hanya datang dari serangan via AttackHitbox -> TakeDamage.)

    // Kedipkan pemain menjadi hitam selama i-frame
    private IEnumerator BlinkBlackCoroutine(float duration)
    {
        SpriteRenderer parentRenderer = spriteRenderer;
        if (parentRenderer == null)
        {
            parentRenderer = GetComponentInParent<SpriteRenderer>();
        }

        if (parentRenderer == null) yield break;

        // Kembalikan ke putih murni dulu
        parentRenderer.color = Color.white;

        Color blackColor = Color.black;
        float blinkSpeed = 0.1f; // Kecepatan kedip
        float elapsedTime = 0f;

        while (elapsedTime < duration)
        {
            elapsedTime += Time.deltaTime;
            // Bergantian antara putih dan hitam
            float blink = Mathf.Sin(elapsedTime * (Mathf.PI / blinkSpeed)) * 0.5f + 0.5f;
            parentRenderer.color = Color.Lerp(Color.white, blackColor, blink);
            yield return null;
        }

        // Kembalikan ke putih murni
        parentRenderer.color = Color.white;
    }
}
