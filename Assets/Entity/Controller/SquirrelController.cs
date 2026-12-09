// ============================================================
// SquirrelController â€” Behavior karakter tupai (ICharacterBehavior): gravity
// khusus dan serangan light/heavy/air.
// Dipakai/dihubungkan ke: PlayerAttack (PerformAttack dipanggil dari sana),
// PlayerController, Animator/Rigidbody2D/BoxCollider2D.
// ============================================================
using UnityEngine;
using System.Collections.Generic;
using System;
using System.Collections;

public class SquirrelController : MonoBehaviour, ICharacterBehavior
{
    private BoxCollider2D boxCollider;
    private Vector2 originalColliderSize;
    private Rigidbody2D rb;
    private Animator anim;
    private PlayerAttack playerAttack;
    private PlayerController playerController;

    [Header("Squirrel Settings")]
    [SerializeField] private float squirrelGravityReset = 2.5f; // Skala gravitasi untuk tupai

    [Header("Squirrel Collider Settings")]
    [SerializeField] private float wallSlideShrinkX = 1.0f;
    [SerializeField] private float wallSlideShrinkY = 1.0f;
    [SerializeField] private float jumpShrinkX = 1.0f;
    [SerializeField] private float jumpShrinkY = 1.0f;

    private Dictionary<PlayerAttack.AttackType, Action> attackBehaviors;

    private void Start()
    {
        boxCollider = GetComponent<BoxCollider2D>();
        originalColliderSize = boxCollider.size;
        rb = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();
        playerAttack = GetComponent<PlayerAttack>();
        playerController = GetComponent<PlayerController>();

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
            { PlayerAttack.AttackType.DownLight, HandleDownLightAttack },
            { PlayerAttack.AttackType.NeutralAir, HandleNeutralAirAttack },
            { PlayerAttack.AttackType.SideAir, HandleSideAirAttack },
            { PlayerAttack.AttackType.DownAir, HandleDownAirAttack },
            { PlayerAttack.AttackType.NeutralHeavy, HandleNeutralHeavyAttack },
            { PlayerAttack.AttackType.SideHeavy, HandleSideHeavyAttack },
            { PlayerAttack.AttackType.DownHeavy, HandleDownHeavyAttack },
            { PlayerAttack.AttackType.Recovery, HandleRecoveryAttack },
            { PlayerAttack.AttackType.GroundPound, HandleGroundPoundAttack },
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

    private void RevertGravityScale()
    {
        rb.gravityScale = squirrelGravityReset;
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

    private void HandleNeutralLightAttack()
    {
        // Handler kosong untuk Neutral Light Attack
    }

    private void HandleSideLightAttack()
    {
        // Handler kosong untuk Side Light Attack
    }

    private void HandleDownLightAttack()
    {
        // Handler kosong untuk Down Light Attack
    }

    private void HandleNeutralAirAttack()
    {
        // Handler kosong untuk Neutral Air Attack
    }

    private void HandleSideAirAttack()
    {
        // Handler kosong untuk Side Air Attack
    }

    private void HandleDownAirAttack()
    {
        // Handler kosong untuk Down Air Attack
    }

    private void HandleNeutralHeavyAttack()
    {
        // Handler kosong untuk Neutral Heavy Attack
    }

    private void HandleSideHeavyAttack()
    {
        // Handler kosong untuk Side Heavy Attack
    }

    private void HandleDownHeavyAttack()
    {
        // Handler kosong untuk Down Heavy Attack
    }

    private void HandleRecoveryAttack()
    {
        // Handler kosong untuk Recovery Attack
    }

    private void HandleGroundPoundAttack()
    {
        // Handler kosong untuk Ground Pound Attack
    }

    private void HandleSprintAttack()
    {
        // Sprint attack: lunge cepat ke depan sambil animasi serangan
        Debug.Log("Performing Sprint Attack");
        anim.SetTrigger("SprintAttack");
        StartCoroutine(SprintLunge(0.4f));
    }

    private IEnumerator SprintLunge(float duration)
    {
        float sign = playerController != null && !playerController.isFacingRight ? -1f : 1f;
        float originalGravity = rb.gravityScale;
        rb.gravityScale = 0;
        float elapsedTime = 0f;
        while (elapsedTime < duration)
        {
            // Jaga momentum sprint selama animasi sprint attack
            rb.linearVelocity = new Vector2(sign * 10f, 0);
            elapsedTime += Time.deltaTime;
            yield return null;
        }
        rb.gravityScale = originalGravity;
        anim.SetBool("Idle", true);
    }
}
