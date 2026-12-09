// ============================================================
// Damageable â€” Komponen HP/kerusakan: menerima damage & knockback,
// i-frames, contact damage, dan lock gerak saat knockback (IsLockedByKnockback).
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
    [Header("═══════════════ GAME MODE ═══════════════")]
    [Tooltip("TRUE = Mode Cerita (mati saat mencapai nyawa maksimum) | FALSE = Mode PvP (damage tanpa batas)")]
    [SerializeField] private bool isStoryMode = true;
    [Tooltip("Pemain mati saat nyawa mencapai nilai ini")]
    [SerializeField] private float maxHealthThreshold = 300f;
    [TextArea(2, 3)] [SerializeField] private string storyInfo = "Story Mode:\n• Dies at 300% damage\n• Respawn/Game Over on death";
    [TextArea(2, 3)] [SerializeField] private string pvpInfo = "PvP Mode:\n• Damage accumulates infinitely\n• No death - eliminated by ring-outs";

    [Header("═══════════════ HEALTH & STATUS ═══════════════")]
    [SerializeField] public float currentHealth;
    [SerializeField] public int maxHearts = 3;
    [SerializeField] private bool useIFrames = true;
    [SerializeField] private float iFrameDuration = 2f; // 2 detik kebal

    [Header("═══════════════ CONTACT DAMAGE ═══════════════")]
    [Tooltip("Jika true, entitas ini memberi damage ke yang lain saat bersentuhan.")]
    [SerializeField] private bool dealsContactDamage = true;
    [Tooltip("Jika true, entitas ini menerima damage dari contact damage entitas lain.")]
    [SerializeField] public bool receivesContactDamage = true;
    [SerializeField] private float contactDamage = 5f;
    [SerializeField] private Vector2 contactKnockback = new Vector2(10f, 10f);
    [SerializeField] private float damageInterval = 0.5f;

    [Header("═══════════════ GROUND DETECTION ═══════════════")]
    [SerializeField] private Transform groundCheckPoint;
    [SerializeField] private LayerMask whatIsGround;
    [SerializeField] private float groundCheckRadius = 0.2f;

    [Header("═══════════════ KNOCKBACK INTERRUPT ═══════════════")]
    [Tooltip("Berapa lama gerakan dinonaktifkan setelah terkena hit (membiarkan knockback meluncur)")]
    [SerializeField] private float knockbackInterruptDuration = 0.4f;
    public bool IsLockedByKnockback => knockbackInterruptTimer > 0;

    // ==================== INTERNAL STATE ====================
    private float lastHitTime = -1f;
    private float hitCooldown = 0.05f;
    private float iFrameTimer = 0f;
    private bool isDead = false;
    
    private Dictionary<Damageable, float> damageCooldown = new Dictionary<Damageable, float>();
    private float knockbackInterruptTimer = 0f;
    private HashSet<Damageable> currentlyCollidingWith = new HashSet<Damageable>(); // Lacak tabrakan saat ini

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
        // Saat i-frame baru berakhir, reset pelacakan tabrakan agar knockback bisa diterapkan lagi
        else if (iFrameTimer <= 0 && currentlyCollidingWith.Count > 0)
        {
            Debug.Log($"[Damageable] I-frames ended, resetting collision tracking for {currentlyCollidingWith.Count} targets");
            currentlyCollidingWith.Clear();
        }
        
        // Perbarui timer interupsi knockback
        if (knockbackInterruptTimer > 0)
        {
            knockbackInterruptTimer -= Time.deltaTime;
        }

        // Metode deteksi cadangan menggunakan physics overlap jika trigger tidak bekerja
        DetectNearbyDamageable();
    }

    // Deteksi tabrakan cadangan menggunakan Physics2D
    private void DetectNearbyDamageable()
    {
        if (!dealsContactDamage) return;

        // Ambil SEMUA collider agar kita menjangkau seluruh entitas (badan, kepala, dll.)
        Collider2D[] myColliders = GetComponents<Collider2D>();
        if (myColliders.Length == 0) return;

        HashSet<Damageable> stillColliding = new HashSet<Damageable>();

        foreach (var col in myColliders)
        {
            if (!col.enabled) continue;

            // Gunakan OverlapBox untuk setiap collider dengan sedikit perluasan
            Collider2D[] hits = Physics2D.OverlapBoxAll(col.bounds.center, col.bounds.size * 1.1f, 0f);

            foreach (Collider2D hit in hits)
            {
                if (hit.transform.IsChildOf(transform)) continue; // Lewati diri sendiri dan anak-anaknya

                Damageable otherDamageable = hit.GetComponent<Damageable>();
                if (otherDamageable == null) otherDamageable = hit.GetComponentInChildren<Damageable>();
                if (otherDamageable == null) otherDamageable = hit.GetComponentInParent<Damageable>();

                if (otherDamageable != null && otherDamageable != this)
                {
                    // Hanya terapkan contact damage jika karakter LAIN adalah pemain
                    if (!otherDamageable.receivesContactDamage) continue;

                    stillColliding.Add(otherDamageable);

                    // Periksa cooldown untuk target spesifik ini (dukungan damage berkelanjutan)
                    if (!damageCooldown.ContainsKey(otherDamageable) || Time.time >= damageCooldown[otherDamageable])
                    {
                        // Knockback menjauh dari musuh (relatif terhadap titik tabrakan)
                        Vector2 knockbackDirection = (hit.transform.position - transform.position).normalized;
                        
                        // Pastikan sedikit gaya ke atas untuk tabrakan samping agar bisa mengatasi gesekan
                        if (Mathf.Abs(knockbackDirection.y) < 0.2f) knockbackDirection.y = 0.2f;
                        knockbackDirection.Normalize();

                        Vector2 knockbackDir = new Vector2(knockbackDirection.x * contactKnockback.x, contactKnockback.y);
                        
                        Debug.Log($"[Damageable] CONTACT: Dealing {contactDamage} damage to {otherDamageable.gameObject.name}. Knockback dir: {knockbackDir}");
                        
                        otherDamageable.TakeDamage(contactDamage, knockbackDir, gameObject);
                        damageCooldown[otherDamageable] = Time.time + damageInterval;
                    }

                    if (!currentlyCollidingWith.Contains(otherDamageable))
                    {
                        currentlyCollidingWith.Add(otherDamageable);
                    }
                }
            }
        }

        // Bersihkan objek yang tidak lagi kita sentuh
        var noLongerColliding = new List<Damageable>(currentlyCollidingWith);
        foreach (var obj in noLongerColliding)
        {
            if (!stillColliding.Contains(obj))
            {
                currentlyCollidingWith.Remove(obj);
                Debug.Log($"[Damageable] No longer in contact with {obj.gameObject.name}");
            }
        }
    }

    // ==================== SISTEM DAMAGE INTI ====================
    // Menerapkan damage, knockback, dan stun ke objek
    public void TakeDamage(float damage, Vector2 knockback, GameObject attacker)
    {
        if (isDead) return; // Hanya mode cerita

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

            // Bersihkan pelacakan tabrakan agar knockback bisa diterapkan lagi setelah i-frame berakhir
            currentlyCollidingWith.Clear();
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
            
            Vector2 finalKnockback;
            
            if (isStoryMode)
            {
                // ==================== MODE CERITA: KNOCKBACK KONSISTEN ====================
                // Tanpa penskalaan - gunakan knockback dasar apa adanya
                finalKnockback = knockback;
                Debug.Log($"[STORY MODE] Applying consistent knockback: {finalKnockback}");
            }
            else
            {
                // ==================== MODE PVP: KNOCKBACK BERSKALA ====================
                // Skalakan knockback dengan persentase damage (gaya Smash Bros)
                float damageMultiplier = 1f + (currentHealth / 100f); // 1x pada 0%, 2x pada 100%, 3x pada 200%, dst.
                finalKnockback = knockback * damageMultiplier;
                Debug.Log($"[PVP MODE] Knockback scaled by {damageMultiplier}x (health: {currentHealth}%) = {finalKnockback}");
            }
            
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
            
            // ==================== MODE CERITA: CEK KEMATIAN ====================
            if (isStoryMode && currentHealth >= maxHealthThreshold)
            {
                Debug.Log($"[DEATH CHECK] Health {currentHealth} >= Threshold {maxHealthThreshold} - Calling Die()");
                Die();
            }
            else if (isStoryMode)
            {
                Debug.Log($"[STORY MODE] Health {currentHealth} < Threshold {maxHealthThreshold} - Still alive");
            }
            // ==================== MODE PVP: TANPA KEMATIAN ====================
            // Di PvP, damage terus bertambah untuk penskalaan knockback
            // Pemain dieliminasi oleh ring-out, bukan nyawa
        }
    }
    
    // ==================== METODE MODE CERITA ====================
    // Dipanggil saat pemain mati (hanya mode cerita)
    private void Die()
    {
        if (isDead) return;
        isDead = true;
        
        Debug.Log($"[STORY MODE] {gameObject.name} has died! Health: {currentHealth}/{maxHealthThreshold}");
        
        // Nonaktifkan kontrol pemain
        if (playerController != null)
        {
            playerController.isControllable = false;
        }
        
        // Picu animasi kematian
        if (anim != null)
        {
            anim.SetTrigger("Death");
        }
        
        // Nonaktifkan GameObject pemain atau hancurkan
        StartCoroutine(DeathSequence());
    }
    
    private IEnumerator DeathSequence()
    {
        // Tunggu animasi kematian atau efek
        yield return new WaitForSeconds(1f);
        
        // Despawn/hancurkan pemain
        Debug.Log($"{gameObject.name} despawning...");
        
        // Opsi 1: Nonaktifkan seluruh pemain
        transform.parent.gameObject.SetActive(false);
        
        // Opsi 2: Hancurkan pemain (uncomment jika ingin menghancurkan sebagai gantinya)
        // Destroy(transform.parent.gameObject);
        
        // Opsi 3: Respawn (kamu bisa mengimplementasikan logika respawn di sini)
    }
    
    // ==================== METODE UTILITAS BERSAMA ====================
    // Metode publik untuk mengatur mode permainan
    public void SetStoryMode(bool storyMode)
    {
        isStoryMode = storyMode;
        isDead = false; // Reset status mati saat berganti mode
        Debug.Log($"Game mode set to: {(isStoryMode ? "Story" : "PvP")} for {gameObject.name}");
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

    // Mereset nyawa objek
    public void ResetHealth()
    {
        currentHealth = 0;
        if (maxHearts > 0)
        {
            maxHearts--; // Kehilangan satu hati saat reset/masuk deadzone
            Debug.Log($"Health reset to {currentHealth} for {gameObject.name}. Hearts left: {maxHearts}");
        }

        // Perbarui UI sel individu untuk persentase damage dan warna
        if (cellUI != null)
        {
            cellUI.UpdateMaskColor(this); // Ini akan memperbarui warna dan teks damage menjadi 0% sekaligus
            Debug.Log($"Updated UI for {gameObject.name} - Health: {currentHealth}%, Hearts: {maxHearts}");
        }
        else
        {
            Debug.LogWarning($"cellUI is null for {gameObject.name}. Cannot update damage UI.");
        }

        // Perbarui UI melalui grid (untuk hati) — index pemain ditentukan urutan spawn di GameStarter
        if (GameStarter.Instance != null && GameStarter.Instance.ingameGridUI != null)
        {
            int playerIndex = GameStarter.Instance.GetPlayerIndex(gameObject);
            GameStarter.Instance.ingameGridUI.UpdateAllHearts(new Dictionary<int, int>
            {
                { playerIndex < 0 ? 1 : playerIndex, maxHearts }
            });
        }
        else
        {
            Debug.LogError($"IngameGridUI or GameStarter instance is not assigned for {gameObject.name}.");
        }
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
    // Tangani tabrakan dengan objek Damageable lain
    private void OnTriggerEnter2D(Collider2D collision)
    {
        Debug.Log($"[Damageable] OnTriggerENTER detected: {collision.gameObject.name}, Tag: {collision.gameObject.tag}");
    }

    private void OnTriggerStay2D(Collider2D collision)
    {
        if (!dealsContactDamage) return;

        Debug.Log($"[Damageable] OnTriggerSTAY detected: {collision.gameObject.name}, Tag: {collision.gameObject.tag}");
        
        // Cari Damageable dengan berbagai cara: di objek itu sendiri, anak, atau induk
        Damageable otherDamageable = collision.GetComponent<Damageable>();
        Debug.Log($"[Damageable] GetComponent result: {(otherDamageable != null ? otherDamageable.gameObject.name : "NULL")}");
        
        if (otherDamageable == null)
        {
            otherDamageable = collision.GetComponentInChildren<Damageable>();
            Debug.Log($"[Damageable] GetComponentInChildren result: {(otherDamageable != null ? otherDamageable.gameObject.name : "NULL")}");
        }
        
        if (otherDamageable == null)
        {
            otherDamageable = collision.GetComponentInParent<Damageable>();
            Debug.Log($"[Damageable] GetComponentInParent result: {(otherDamageable != null ? otherDamageable.gameObject.name : "NULL")}");
        }

        if (otherDamageable == null)
        {
            Debug.Log($"[Damageable] No Damageable found anywhere on {collision.gameObject.name}");
            return;
        }

        if (otherDamageable == this)
        {
            Debug.Log($"[Damageable] Self-collision ignored");
            return;
        }

        if (!otherDamageable.receivesContactDamage) return;

        Debug.Log($"[Damageable] Found other Damageable: {otherDamageable.gameObject.name}");

        // Periksa cooldown untuk target spesifik ini
        if (!damageCooldown.ContainsKey(otherDamageable) || Time.time >= damageCooldown[otherDamageable])
        {
            // Hitung arah knockback menjauh dari karakter lain
            Vector2 knockbackDirection = (collision.transform.position - transform.position).normalized; // DIPERBAIKI: Sebelumnya menarik pemain ke dalam
            Vector2 finalKnockback = new Vector2(knockbackDirection.x * contactKnockback.x, contactKnockback.y);
            
            Debug.Log($"[Damageable] APPLYING DAMAGE - Calling TakeDamage on {otherDamageable.gameObject.name}");
            Debug.Log($"[Damageable] Damage: {contactDamage}, Knockback: {finalKnockback}");
            
            // Terapkan damage ke karakter lain
            otherDamageable.TakeDamage(contactDamage, finalKnockback, gameObject);
            
            // Atur cooldown
            damageCooldown[otherDamageable] = Time.time + damageInterval;
        }
        else
        {
            float timeUntilNextHit = damageCooldown[otherDamageable] - Time.time;
            Debug.Log($"[Damageable] Still in cooldown with {otherDamageable.gameObject.name} - {timeUntilNextHit:F2}s remaining");
        }
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
        Debug.Log($"[Damageable] OnTriggerEXIT detected: {collision.gameObject.name}");
    }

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

    // Tangani tabrakan fisik (non-trigger) untuk contact damage
    private void OnCollisionStay2D(Collision2D collision)
    {
        if (!dealsContactDamage) return;

        Damageable otherDamageable = collision.gameObject.GetComponent<Damageable>();
        if (otherDamageable == null) otherDamageable = collision.gameObject.GetComponentInChildren<Damageable>();
        if (otherDamageable == null) otherDamageable = collision.gameObject.GetComponentInParent<Damageable>();

        if (otherDamageable != null && otherDamageable != this)
        {
            // Hanya terapkan contact damage jika karakter LAIN adalah pemain, bukan musuh
            if (!otherDamageable.receivesContactDamage) return;

            // Periksa cooldown untuk target spesifik ini
            if (!damageCooldown.ContainsKey(otherDamageable) || Time.time >= damageCooldown[otherDamageable])
            {
                // Hitung arah knockback menjauh dari karakter lain
                Vector2 knockbackDirection = (collision.transform.position - transform.position).normalized;
                
                // Pastikan sedikit gaya ke atas untuk tabrakan samping agar bisa mengatasi gesekan
                if (Mathf.Abs(knockbackDirection.y) < 0.2f) knockbackDirection.y = 0.2f;
                knockbackDirection.Normalize();

                Vector2 finalKnockback = new Vector2(knockbackDirection.x * contactKnockback.x, contactKnockback.y);
                
                Debug.Log($"[Damageable] COLLISION CONTACT: Dealing {contactDamage} damage to {otherDamageable.gameObject.name}");
                
                otherDamageable.TakeDamage(contactDamage, finalKnockback, gameObject);
                
                // Atur cooldown
                damageCooldown[otherDamageable] = Time.time + damageInterval;
            }
        }
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        OnCollisionStay2D(collision);
    }
}
