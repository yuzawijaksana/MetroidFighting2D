// ============================================================
// BearController â€” Behavior karakter beruang (ICharacterBehavior): serangan
// light/air dan mekanik "flop" (lunge ke target lalu menyerang saat mendarat).
// Dipakai/dihubungkan ke: PlayerAttack (PerformAttack dipanggil dari sana),
// PlayerController, CharacterAnimationController, Damageable, Animator/Rigidbody2D/BoxCollider2D.
// ============================================================
using System;
using System.Collections.Generic;
using UnityEngine;

// Behavior spesifik beruang. Berbeda dengan burung, beruang tidak pernah terbang lurus:
// SideLight dan SideAir hanyalah pemulai flop. Keduanya meluncurkan beruang ke arah
// target terdekat, dan serangan sebenarnya (playerBear_flop) keluar tepat saat
// beruang menyentuh tanah - jadi side light yang dilakukan dari tepi jurang akan
// flop saat mendarat di bawah. Semua pergantian animator dilakukan langsung dengan
// anim.Play sehingga tidak pernah bergantung pada transisi trigger di controller.
public class BearController : MonoBehaviour, ICharacterBehavior
{
    private BoxCollider2D boxCollider;
    private Vector2 originalColliderSize;
    private Rigidbody2D rb;
    private Animator anim;
    private CharacterAnimationController animController;
    private PlayerController playerController;
    private PlayerAttack playerAttack;
    private Damageable selfDamageable;

    [Header("Bear Collider Settings")]
    [SerializeField] private float wallSlideShrinkX = 1f;
    [SerializeField] private float wallSlideShrinkY = 1f;
    [SerializeField] private float jumpShrinkX = 1f;
    [SerializeField] private float jumpShrinkY = 1f;

    [Header("Flop Attack Settings")]
    [SerializeField, Tooltip("Kecepatan dorongan horizontal saat flop menuju target.")]
    private float flopLungeSpeed = 9f;
    [SerializeField, Tooltip("Gaya ke atas dari lompatan diagonal maju pada side light.")]
    private float sideLightHopForce = 7f;
    [SerializeField, Tooltip("Seberapa jauh beruang mencari target untuk di-flop ke arahnya.")]
    private float enemySearchRadius = 6f;
    [SerializeField, Tooltip("Layer yang dipertimbangkan saat mengarahkan flop ke target.")]
    private LayerMask enemyLayers = ~0;

    private Dictionary<PlayerAttack.AttackType, Action> attackBehaviors;

    // Status flop: diatur saat pemulai dimulai, dihapus saat flop keluar.
    private bool flopQueued;
    private bool flopLeftGround;
    private int flopLungeDirection = 1;

    // Timer untuk serangan yang berakhir dengan sendirinya (flop, neutral light/air).
    private float attackReturnTimer;
    private string currentAttackState;

    private const string IdleState = "playerBear_idle";

    private void Start()
    {
        boxCollider = GetComponent<BoxCollider2D>();
        originalColliderSize = boxCollider.size;
        rb = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();
        animController = GetComponent<CharacterAnimationController>();
        playerController = GetComponent<PlayerController>();
        playerAttack = GetComponent<PlayerAttack>();

        selfDamageable = GetComponentInChildren<Damageable>();

        if (playerAttack == null)
        {
            Debug.LogError("PlayerAttack component not found on the same GameObject.");
        }

        InitializeAttackBehaviors();
    }

    private void InitializeAttackBehaviors()
    {
        attackBehaviors = new Dictionary<PlayerAttack.AttackType, Action>
        {
            { PlayerAttack.AttackType.NeutralLight, HandleNeutralLightAttack },
            { PlayerAttack.AttackType.SideLight, HandleSideLightAttack },
            { PlayerAttack.AttackType.DownLight, () => { } },
            { PlayerAttack.AttackType.NeutralAir, HandleNeutralAirAttack },
            { PlayerAttack.AttackType.SideAir, HandleSideAirAttack },
            { PlayerAttack.AttackType.DownAir, () => { } },
            { PlayerAttack.AttackType.NeutralHeavy, () => { } },
            { PlayerAttack.AttackType.SideHeavy, () => { } },
            { PlayerAttack.AttackType.DownHeavy, () => { } },
            { PlayerAttack.AttackType.Recovery, () => { } },
            { PlayerAttack.AttackType.GroundPound, () => { } },
            { PlayerAttack.AttackType.SprintAttack, HandleSprintAttack }
        };
    }

    public void PerformAttack(PlayerAttack.AttackType attackType)
    {
        if (attackBehaviors.TryGetValue(attackType, out var behavior))
        {
            behavior.Invoke();
        }
        else
        {
            Debug.LogWarning($"No behavior defined for attack type: {attackType}");
        }
    }

    private void HandleSideLightAttack()
    {
        // Side light melompat diagonal maju dulu; flop keluar saat mendarat.
        StartFlopStarter("playerBear_sideLight", sideLightHopForce);
    }

    private void HandleSideAirAttack()
    {
        StartFlopStarter("playerBear_sideAir", 4f);
    }

    private void StartFlopStarter(string starterState, float upwardForce)
    {
        flopLungeDirection = FindFlopDirection();
        FaceFlopDirection(flopLungeDirection);

        // Hanya animasi pemulai yang dimainkan di sini; flop menunggu kontak dengan tanah.
        anim.Play(starterState, 0, 0f);
        currentAttackState = starterState;

        flopQueued = true;
        flopLeftGround = playerController == null || !playerController.Grounded();
        rb.linearVelocity = new Vector2(flopLungeDirection * flopLungeSpeed, upwardForce);
    }

    private void HandleNeutralLightAttack()
    {
        PlayTimedAttack("playerBear_neutralLight");
    }

    private void HandleNeutralAirAttack()
    {
        PlayTimedAttack("playerBear_neutralAir");
    }

    // Memainkan animasi serangan sekali lalu kembali ke idle saat selesai.
    private void PlayTimedAttack(string stateName)
    {
        anim.Play(stateName, 0, 0f);
        currentAttackState = stateName;
        float length = animController != null ? animController.GetAnimationLength(stateName) : 0f;
        attackReturnTimer = length > 0f ? length : 0.5f;
    }

    // Sprint attack: tackle maju sambil jaga momentum sprint (bear = tumbukan berat).
    private void HandleSprintAttack()
    {
        PlayTimedAttack("playerBear_sprintAttack");
        float sign = playerController != null && !playerController.isFacingRight ? -1f : 1f;
        rb.linearVelocity = new Vector2(sign * 10f, rb.linearVelocity.y);
    }

    private void Update()
    {
        // Terkena hit menginterupsi komitmen serangan yang sedang berjalan.
        if (selfDamageable != null && selfDamageable.IsLockedByKnockback)
        {
            CancelAttack();
            return;
        }

        // Flop keluar begitu beruang sempat berada di udara lalu menyentuh tanah.
        if (flopQueued)
        {
            bool grounded = playerController != null && playerController.Grounded();
            if (!grounded) flopLeftGround = true;
            if (grounded && flopLeftGround)
            {
                TriggerFlop();
            }
            return;
        }

        // Kembali ke idle begitu serangan berwaktu sendiri selesai.
        if (currentAttackState != null)
        {
            attackReturnTimer -= Time.deltaTime;
            if (attackReturnTimer <= 0f)
            {
                currentAttackState = null;
                anim.Play(IdleState, 0, 0f);
            }
        }
    }

    private void FixedUpdate()
    {
        if (!flopQueued) return;
        if (selfDamageable != null && selfDamageable.IsLockedByKnockback) return;

        // Terus dorong beruang menuju titik flop saat meluncur atau jatuh.
        // Gravitasi tidak diubah agar beruang tetap turun dari tepian dan mendaratkan flop di bawah.
        rb.linearVelocity = new Vector2(flopLungeDirection * flopLungeSpeed, rb.linearVelocity.y);
    }

    private void TriggerFlop()
    {
        flopQueued = false;
        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y); // Berhenti mendadak saat kena dampak

        anim.Play("playerBear_flop", 0, 0f);
        currentAttackState = "playerBear_flop";
        float length = animController != null ? animController.GetAnimationLength("playerBear_flop") : 0f;
        attackReturnTimer = length > 0f ? length : 0.5f;
    }

    private void CancelAttack()
    {
        if (!flopQueued && currentAttackState == null) return;
        flopQueued = false;
        flopLeftGround = false;
        currentAttackState = null;

        // Keluar dari state ber-tag serangan agar kunci input bisa dibuka.
        anim.Play(IdleState, 0, 0f);
    }

    private void OnDisable()
    {
        flopQueued = false;
        flopLeftGround = false;
        currentAttackState = null;
    }

    private int FindFlopDirection()
    {
        int direction = playerController != null && playerController.isFacingRight ? 1 : -1;

        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, enemySearchRadius, enemyLayers);
        float closest = float.MaxValue;

        foreach (Collider2D hit in hits)
        {
            Damageable target = hit.GetComponentInParent<Damageable>();
            if (target == null || target == selfDamageable) continue;
            if (target.transform.root == transform.root) continue;

            float dx = target.transform.position.x - transform.position.x;
            if (Mathf.Abs(dx) < 0.05f) continue;

            if (Mathf.Abs(dx) < closest)
            {
                closest = Mathf.Abs(dx);
                direction = dx > 0f ? 1 : -1;
            }
        }

        return direction;
    }

    private void FaceFlopDirection(int direction)
    {
        bool shouldFaceRight = direction > 0;
        if (playerController != null && playerController.isFacingRight != shouldFaceRight)
        {
            transform.localScale = new Vector3(-transform.localScale.x, transform.localScale.y, transform.localScale.z);
            playerController.isFacingRight = shouldFaceRight;
        }
    }

    public void ShrinkCollider(float xFactor, float yFactor)
    {
        boxCollider.size = new Vector2(originalColliderSize.x / xFactor, originalColliderSize.y / yFactor);
    }

    public void ShrinkColliderForWallSlide()
    {
        ShrinkCollider(wallSlideShrinkX, wallSlideShrinkY);
    }

    public void ShrinkColliderForJump()
    {
        ShrinkCollider(jumpShrinkX, jumpShrinkY);
    }

    public void RestoreCollider()
    {
        boxCollider.size = originalColliderSize;
    }
}
