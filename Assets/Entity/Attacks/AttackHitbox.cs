// ============================================================
// AttackHitbox â€” Hitbox serangan: memberi damage & knockback ke target,
// mengatur hitstop dan feedback (mundur/pogo) pada penyerang.
// Dipakai/dihubungkan ke: Damageable (memanggil TakeDamage), PlayerController
// (mengatur gerak penyerang saat hit), PlayerAttack (mengaktifkan/memicu
// hitbox ini via Initialize), GlobalSettings (hitstop â€” belum tersambung),
// Collider2D (trigger).
// ============================================================
using System.Collections.Generic;
using UnityEngine;

public class AttackHitbox : MonoBehaviour
{
    #region Inspector Settings

    [Header("Hitbox Settings")]
    [Tooltip("Referensi ke pemain yang memulai serangan (di-set via Initialize).")]
    public GameObject originatingPlayer;
    public float damage = 5f;
    [Tooltip("Jika true, dinonaktifkan setelah hit pertama.")]
    public bool singleHitPerActivation = false;
    public float hitboxActiveTime = 0f; // Jika > 0, dinonaktifkan setelah waktu ini (belum dipakai)

    [Header("Knockback Settings")]
    public float baseKnockback = 0.5f;
    [Tooltip("Pertumbuhan knockback per persentase HP target (formula ala Smash).")]
    public float knockbackGrowth = 0.1f;
    [Tooltip("Pengali gaya knockback. 0.05 adalah awalan yang bagus untuk gravity scale 2.5.")]
    public float knockbackMultiplier = 0.5f;

    [System.Serializable]
    public struct KnockbackVector
    {
        public float x; // Gunakan -1, 0, atau 1 untuk X, dikalikan faceDirection
        public float y; // Gunakan -1, 0, atau 1 untuk Y
    }

    [Tooltip("Arah knockback relatif arah hadap. (0,0) = otomatis dari posisi relatif target.")]
    public KnockbackVector knockback = new KnockbackVector { x = 1, y = 0 };

    [Header("Hitstop Settings")]
    [Tooltip("Durasi hitstop dalam frame (mis. 7 = 7 frame).")]
    [Range(1, 30)]
    public int hitstopFrames = 7;

    [System.Serializable]
    public enum FeedbackType
    {
        None,           // Tanpa feedback
        Backwards,      // Dorong pemain ke belakang
        Jump,           // Buat pemain melompat (efek pogo)
        BackwardsJump   // Dorong ke belakang dan buat melompat
    }

    [Header("Attacker Feedback Settings")]
    [Tooltip("Jenis feedback pada penyerang saat serangan kena.")]
    public FeedbackType feedbackType = FeedbackType.Backwards;
    [Tooltip("Gaya knockback horizontal ke penyerang saat hit kena.")]
    public float attackerHorizontalForce = 5f;
    [Tooltip("Gaya vertikal ke penyerang (untuk efek lompat/pogo).")]
    public float attackerVerticalForce = 8f;
    [Tooltip("Pengali gaya untuk serangan bergerak (untuk mengatasi momentum).")]
    public float movingAttackForceMultiplier = 2f;

    [Header("On-Hit Behavior")]
    [Tooltip("Hentikan animasi serangan segera saat hit kena.")]
    public bool stopAnimationOnHit = true;
    [Tooltip("Nonaktifkan hitbox segera saat hit kena.")]
    public bool disableHitboxOnHit = true;
    [Tooltip("Hentikan semua coroutine gerakan/serangan yang sedang berjalan.")]
    public bool stopMovementOnHit = true;

    #endregion

    #region Internal State

    private PlayerController playerController;
    private bool hitboxActive = true;
    private HashSet<Damageable> hitThisActivation = new HashSet<Damageable>();
    private Collider2D hitboxCollider;

    #endregion

    private void Awake()
    {
        hitboxCollider = GetComponent<Collider2D>();
        if (hitboxCollider == null)
        {
            Debug.LogError("AttackHitbox membutuhkan Collider2D.");
        }

        // PlayerController = pemilik serangan ini (parent hierarchy: Player/Hitbox)
        playerController = GetComponentInParent<PlayerController>();
        if (playerController == null)
        {
            Debug.LogWarning($"[AttackHitbox] '{gameObject.name}' tidak menemukan PlayerController di parent â€” arah knockback & feedback penyerang tidak akan berfungsi.");
        }
    }

    private void OnEnable()
    {
        hitboxActive = true;
        hitThisActivation.Clear();
        if (hitboxCollider != null)
        {
            hitboxCollider.enabled = true;
        }
    }

    private void OnDisable()
    {
        hitThisActivation.Clear();
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (!hitboxActive) return;

        Damageable target = collision.GetComponentInChildren<Damageable>();
        if (target == null) return;

        // Abaikan diri sendiri (penyerang)
        if (collision == null ||
            collision.gameObject == playerController?.gameObject ||
            collision.gameObject == originatingPlayer ||
            target.gameObject == originatingPlayer)
        {
            return;
        }

        // Cegah hit ganda pada target yang sama dalam satu aktivasi
        if (hitThisActivation.Contains(target)) return;

        ApplyKnockback(target);
        ApplyAttackerFeedback();
        TriggerHitstop();
        hitThisActivation.Add(target);

        // Nonaktifkan hitbox setelah hit pertama sampai aktivasi berikutnya
        if (disableHitboxOnHit && hitboxCollider != null)
        {
            hitboxCollider.enabled = false;
        }
        hitboxActive = false;
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
        Damageable target = collision.GetComponentInChildren<Damageable>();
        if (target != null)
        {
            hitThisActivation.Remove(target);
        }
    }

    #region Knockback & Damage

    private void ApplyKnockback(Damageable target)
    {
        if (target == null) return;
        if (hitThisActivation.Contains(target)) return; // Cegah knockback ganda per hit

        Vector2 knockbackDir;

        if (knockback.x == 0 && knockback.y == 0)
        {
            // Arah otomatis: dari pusat hitbox ke target
            knockbackDir = ((Vector2)target.transform.position - (Vector2)transform.position).normalized;
        }
        else
        {
            // Arah fixed, dikalikan arah hadap penyerang
            int faceDirection = (playerController != null && playerController.isFacingRight) ? 1 : -1;
            knockbackDir = new Vector2(knockback.x * faceDirection, knockback.y).normalized;
        }

        // Formula ala Smash: makin rendah HP target, makin jauh terpental
        float percent = (target.currentHealth <= 0f) ? 1f : target.currentHealth;
        float knockbackForce = (baseKnockback + (percent * knockbackGrowth)) * knockbackMultiplier;

        target.TakeDamage(damage, knockbackDir * knockbackForce, originatingPlayer);
        hitThisActivation.Add(target);
    }

    private void TriggerHitstop()
    {
        // Hitstop belum tersambung: HitStop.cs kosong & TriggerHitPause belum diimplementasi
        if (GlobalSettings.Instance != null && hitstopFrames > 0)
        {
            float hitstopDurationSeconds = hitstopFrames / 60.0f; // Baseline 60 FPS
            // GlobalSettings.Instance.TriggerHitPause(hitstopDurationSeconds);
        }
    }

    #endregion

    #region Attacker Feedback

    private void ApplyAttackerFeedback()
    {
        if (playerController == null || feedbackType == FeedbackType.None) return;

        Rigidbody2D playerRb = playerController.GetComponent<Rigidbody2D>();
        if (playerRb == null)
        {
            Debug.LogWarning("Rigidbody2D penyerang tidak ditemukan untuk feedback.");
            return;
        }

        if (stopMovementOnHit)
        {
            StopAttackerMovement(playerRb);
        }

        // Serangan bergerak (momentum tinggi) butuh gaya feedback lebih besar
        float forceMultiplier = IsMovingAttack(playerRb) ? movingAttackForceMultiplier : 1f;

        switch (feedbackType)
        {
            case FeedbackType.Backwards:
                ApplyBackwardsFeedback(playerRb, forceMultiplier);
                break;
            case FeedbackType.Jump:
                ApplyJumpFeedback(playerRb, forceMultiplier);
                break;
            case FeedbackType.BackwardsJump:
                ApplyBackwardsFeedback(playerRb, forceMultiplier);
                ApplyJumpFeedback(playerRb, forceMultiplier);
                break;
        }

        if (stopAnimationOnHit)
        {
            ForceIdleAnimation();
        }
    }

    private void StopAttackerMovement(Rigidbody2D playerRb)
    {
        // Hentikan coroutine serangan bergerak (mis. flight Bird)
        playerController.StopAllCoroutines();
        BirdController birdController = playerController.GetComponent<BirdController>();
        if (birdController != null)
        {
            birdController.StopAllCoroutines();
        }

        // Reset gravitasi & rotasi yang mungkin diubah serangan terbang/diagonal
        if (playerRb.gravityScale != 2.5f)
        {
            playerRb.gravityScale = 2.5f;
        }
        if (playerController.transform.rotation != Quaternion.identity)
        {
            playerController.transform.rotation = Quaternion.identity;
        }
    }

    private void ApplyBackwardsFeedback(Rigidbody2D playerRb, float forceMultiplier)
    {
        int backwardSign = playerController.isFacingRight ? -1 : 1;
        playerRb.linearVelocity = new Vector2(0f, playerRb.linearVelocity.y);
        playerRb.AddForce(
            new Vector2(backwardSign * attackerHorizontalForce * forceMultiplier, 0f),
            ForceMode2D.Impulse);
    }

    private void ApplyJumpFeedback(Rigidbody2D playerRb, float forceMultiplier)
    {
        playerRb.linearVelocity = new Vector2(playerRb.linearVelocity.x, 0f);
        playerRb.AddForce(
            new Vector2(0f, attackerVerticalForce * forceMultiplier),
            ForceMode2D.Impulse);
    }

    private void ForceIdleAnimation()
    {
        Animator playerAnimator = playerController.GetComponent<Animator>();
        if (playerAnimator != null)
        {
            playerAnimator.SetBool("Idle", true);
            playerAnimator.SetTrigger("Idle");
        }
    }

    // Deteksi serangan bergerak: penyerang punya kecepatan signifikan
    private bool IsMovingAttack(Rigidbody2D playerRb)
    {
        return playerRb != null && playerRb.linearVelocity.magnitude > 5f;
    }

    #endregion

    #region Public API

    // Dipanggil PlayerAttack.PerformAttack() untuk mencatat siapa penyerangnya
    public void Initialize(GameObject player)
    {
        originatingPlayer = player;
    }

    #endregion
}
