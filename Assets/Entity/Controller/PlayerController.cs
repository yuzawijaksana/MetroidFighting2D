// ============================================================
// PlayerController — Script utama pemain: gerakan (jalan, sprint, lompat,
// wall jump/slide, dash, fast-fall) dan gating combat.
// Dipakai/dihubungkan ke: PlayerAttack (gating serangan), Damageable
// (IsLockedByKnockback), GameInputs (Input System), Rigidbody2D/Animator,
// InputRebindingManager (binding kustom).
// ============================================================
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;

public enum ControlScheme
{
    None,
    Keyboard1,
    Keyboard2
}

public class PlayerController : MonoBehaviour
{
    #region Inspector Settings

    [Header("Control Settings")]
    [SerializeField, Tooltip("Pilih skema kontrol untuk pemain ini.")]
    public ControlScheme controlScheme = ControlScheme.None;
    [SerializeField] public bool isControllable;

    [Header("Player Settings")]
    [SerializeField] private GameObject controlledGameObject;
    [SerializeField] public GameObject hurtbox;
    [SerializeField] public GameObject parentCollider; // Collider induk pemain

    [Header("Ground Check Settings")]
    [SerializeField] public Transform groundCheckPoint;
    [SerializeField] public LayerMask whatIsGround;

    [Header("Movement Settings")]
    [SerializeField] private float walkSpeed = 5.0f;
    [SerializeField] private float deceleration = 0.99f; // Deselerasi dash (dipakai FixedUpdate)
    [SerializeField] private float maxFallSpeed = -15f;

    [Header("Falling Settings")]
    [SerializeField] private float fallingSpeed = 10f;
    [SerializeField] private float fastFallSpeed = -20f; // Kecepatan jatuh maksimum saat menekan bawah

    [Header("Wall Slide Settings")]
    [SerializeField] private Transform wallCheck;
    [SerializeField] private float wallSlidingSpeed = 2f;
    [SerializeField] private LayerMask wallInteractionLayers;
    [SerializeField] private float wallCheckRadius = 0.2f;

    [Header("Jump Settings")]
    [SerializeField] private float jumpForce = 10;
    [SerializeField] private GameObject jumpSmokePrefab;
    [SerializeField] private float jumpSmokeLifetime = 0.5f;
    [SerializeField] private int maxJumps = 2;

    [Header("Wall Jumping Settings")]
    [SerializeField] private float wallJumpingTime = 0.2f;
    [SerializeField] private float wallJumpingDuration = 0.4f;
    [SerializeField] private Vector2 wallJumpingPower = new Vector2(1f, 1f);

    [Header("Dash Settings")]
    [SerializeField] private float dashSpeed = 10f;
    [SerializeField] private GameObject dashSmokePrefab;
    [SerializeField] private float dashSmokeLifetime = 0.5f;
    [SerializeField] private float dashDuration = 0.2f;
    [SerializeField] private float dashMultiplier = 0.8f; // Multiplier kecepatan saat dash berakhir

    [Header("Dash Trail Settings")]
    [SerializeField] private float dashTrailLifetime = 0.5f;
    [SerializeField] private float dashTrailFadeSpeed = 2f;

    [Header("Sprint Settings")]
    [SerializeField, Tooltip("Kecepatan sprint saat tombol dash ditahan (setelah dash selesai).")]
    private float sprintSpeed = 8f;

    [Header("Slow Motion Settings")]
    [SerializeField] private float slowMotionFactor = 0.5f;

    [Header("Platform Settings")]
    [SerializeField] private LayerMask platformLayer;
    [SerializeField] private float platformDropDuration = 0.3f;

    [Header("Recovery Settings")]
    [SerializeField] private int maxFreeRecovery = 1; // 1 recovery gratis

    [Header("Attack Settings")]
    [SerializeField] private bool attackUsesRootMotion = false; // Root motion untuk serangan
    [SerializeField] private float attackDuration = 0.5f; // Durasi serangan bawaan
    [SerializeField] private float attackSpeed = 5f; // Kecepatan gerakan serangan bawaan

    #endregion

    #region References & State

    private GameInputs controls;

    // Referensi komponen
    private Rigidbody2D rb;
    private BoxCollider2D boxCollider;
    private Animator anim;
    private PlayerAttack playerAttack;
    private ICharacterBehavior characterBehavior;
    private Damageable damageable;

    // Variabel status
    private bool isGrounded;
    private bool isWallSliding;
    private bool isWallJumping;
    private bool isDashing;
    private bool isSprinting;
    private bool isDoubleJumping;
    private bool isSlowMotionActive = false;
    private bool isAttackLocked = false;
    private bool wasFalling = false; // Pemain jatuh pada frame sebelumnya

    private int jumpCount;
    private int freeRecoveryUsed = 0;
    private Vector2 originalColliderSize;

    private float wallJumpingDirection;
    private float wallJumpingCounter;

    // Input pemain
    public float xAxis;
    public float yAxis { get; private set; }
    public bool isFacingRight = true;

    public bool IsAttackLocked => isAttackLocked;

    // Buffer input (dukungan controller)
    private float jumpBufferTime = 0.15f;
    private float jumpBufferCounter = 0f;
    private float dashBufferTime = 0.15f;
    private float dashBufferCounter = 0f;

    #endregion

    private void Awake()
    {
        // Ambil GameInputs dari InputRebindingManager untuk menggunakan binding kustom
        var rebindManager = InputRebindingManager.Instance;
        if (rebindManager != null)
        {
            controls = rebindManager.gameInputs;
        }
        else
        {
            Debug.LogWarning("InputRebindingManager not found! Player controls may not reflect custom bindings.");
            controls = new GameInputs();
        }
    }

    private void OnEnable()
    {
        controls.Player.Enable();
    }

    private void OnDisable()
    {
        controls.Player.Disable();
    }

    private void Start()
    {
        // Batasi input hanya ke skema kontrol pemain ini (Keyboard1 = WASD/JKL, Keyboard2 = Arrow/Numpad)
        ApplyControlScheme();

        if (controlledGameObject != null)
        {
            rb = controlledGameObject.GetComponent<Rigidbody2D>();
        }
        boxCollider = GetComponent<BoxCollider2D>();
        anim = GetComponent<Animator>();
        playerAttack = GetComponent<PlayerAttack>();
        characterBehavior = GetComponent<ICharacterBehavior>();
        originalColliderSize = boxCollider.size;
        
        damageable = GetComponent<Damageable>();
        if (damageable == null) damageable = GetComponentInChildren<Damageable>();
    }

    // Filter binding sesuai skema: hanya tombol milik pemain ini yang terbaca.
    // Perlu instance GameInputs sendiri (clone), karena bindingMask bersifat per-asset.
    private void ApplyControlScheme()
    {
        // Input sudah dialihkan ke gamepad hasil binding — jangan timpa dengan keyboard scheme
        if (gamepadPaired) return;

        string schemeName = controlScheme switch
        {
            ControlScheme.Keyboard1 => "Keyboard1",
            ControlScheme.Keyboard2 => "Keyboard2",
            _ => null
        };

        if (schemeName == null || controls == null) return;

        // Jika GameInputs dibagikan lewat InputRebindingManager, buat clone agar mask tidak saling menimpa antar pemain
        if (InputRebindingManager.Instance != null && controls == InputRebindingManager.Instance.gameInputs)
        {
            controls = new GameInputs();
        }

        controls.bindingMask = InputBinding.MaskByGroup(schemeName);
        // Catatan: devices tidak dikunci — mask Keyboard1/Keyboard2 sudah menyaring binding
        // (binding gamepad punya group "Gamepad" sehingga tidak lolos mask keyboard).
        controls.Player.Enable();
    }

    // Pasangkan gamepad tertentu (hasil binding dari ControlBindCanvas via GameStarter).
    // Input pemain ini diarahkan HANYA ke gamepad dengan deviceId tersebut.
    public void BindGamepadDevice(int deviceId)
    {
        Gamepad gamepad = null;
        foreach (var gp in Gamepad.all)
        {
            if (gp.deviceId == deviceId) { gamepad = gp; break; }
        }
        if (gamepad == null)
        {
            Debug.LogWarning($"[PlayerController] Gamepad #{deviceId} tidak ditemukan — input pemain ini tidak aktif.");
            return;
        }

        // Kunci asset input pemain ini ke gamepad itu saja (gamepad fisik spesifik)
        if (controls != null)
        {
            if (InputRebindingManager.Instance != null && controls == InputRebindingManager.Instance.gameInputs)
            {
                controls = new GameInputs(); // Clone agar tidak menimpa pemain lain
            }
            controls.devices = new ReadOnlyArray<InputDevice>(new InputDevice[] { gamepad });
            controls.bindingMask = InputBinding.MaskByGroup("Gamepad"); // Hanya binding gamepad
            controls.Player.Enable();
        }

        gamepadPaired = true;
        Debug.Log($"[PlayerController] {gameObject.name} memakai {gamepad.displayName} (#{deviceId}).");
    }

    #region Join (Press To Start)

    private bool gamepadPaired = false;
    private bool hasJoined = false; // Keyboard: pemain sudah tekan tombolnya sendiri

    // Cek apakah pemain menekan tombol dari set-nya sendiri (terfilter oleh bindingMask scheme).
    private bool WasAnyOwnKeyPressed()
    {
        return controls.Player.Movement.WasPerformedThisFrame() ||
               controls.Player.Jump.WasPressedThisFrame() ||
               controls.Player.Attack.WasPressedThisFrame() ||
               controls.Player.SpecialAttack.WasPressedThisFrame() ||
               controls.Player.Dash.WasPressedThisFrame() ||
               controls.Player.Interact.WasPressedThisFrame();
    }

    #endregion

    private void Update()
    {
        if (!isControllable) return;
        if (controlScheme == ControlScheme.None && !gamepadPaired) return; // Pemain gamepak: scheme None tapi gamepad ter-bind
        if (damageable != null && damageable.IsLockedByKnockback) return; // Fisika bekerja saat knockback

        // Join: sebelum pemain menekan tombol miliknya sendiri, tahan semua input
        if (!hasJoined && !gamepadPaired)
        {
            if (WasAnyOwnKeyPressed())
            {
                hasJoined = true;
                Debug.Log($"[PlayerController] {gameObject.name} bergabung (keyboard {(int)controlScheme}).");
            }
            return;
        }
        // Catatan: gamepad yang belum pair tetap bisa join lewat pengecekan di WaitForGamepadButton()

        UpdateInputBuffers();

        // Kunci semua input saat serangan aktif; buka kunci saat animasi Attack selesai
        if (isAttackLocked)
        {
            if (anim != null && !anim.GetCurrentAnimatorStateInfo(0).IsTag("Attack"))
            {
                isAttackLocked = false;
            }
            return;
        }

        GetInputs();
        HandlePlatformDrop();

        if (!isDashing)
        {
            Move();
            WallSlide();
            Jump();
            WallJump();
            if (!isWallJumping) Flip(); // Jangan balik arah saat wall jump
        }
        else
        {
            JumpWhileDashing();
        }

        HandleDash();
        UpdateSprint();

        UpdateColliderShape();
        UpdateFallingAnimations();

        if (Keyboard.current.rKey.wasPressedThisFrame) ResetPosition();

        isGrounded = Grounded();
        HandleAttackInput();
        UpdateIdleAnimation();
    }

    private void UpdateInputBuffers()
    {
        // Buffer input lompatan & dash (input "hampir telat" tetap terbaca)
        jumpBufferCounter = controls.Player.Jump.WasPressedThisFrame()
            ? jumpBufferTime
            : jumpBufferCounter - Time.deltaTime;

        dashBufferCounter = controls.Player.Dash.WasPressedThisFrame()
            ? dashBufferTime
            : dashBufferCounter - Time.deltaTime;
    }

    // Atur bentuk collider karakter via ICharacterBehavior (lompat/wall slide)
    private void UpdateColliderShape()
    {
        if (!Grounded()) characterBehavior?.ShrinkColliderForJump();
        else characterBehavior?.RestoreCollider();
    }

    private void UpdateFallingAnimations()
    {
        if (isWallSliding)
        {
            characterBehavior?.ShrinkColliderForWallSlide();
            anim.SetBool("Jumping", false);
            anim.SetBool("Falling", false);
            wasFalling = false;
        }
        else if (!Grounded() && rb.linearVelocity.y < 0)
        {
            anim.SetBool("Falling", true);
            anim.SetBool("Jumping", false);
            wasFalling = true;
        }
        else if (Grounded() && wasFalling)
        {
            anim.SetTrigger("Landing"); // Baru mendarat setelah jatuh
            anim.SetBool("Falling", false);
            wasFalling = false;
        }
        else
        {
            anim.SetBool("Falling", false);
            wasFalling = false;
        }
    }

    private void HandleAttackInput()
    {
        if (controlledGameObject == null || isWallSliding) return; // Cegah serangan saat wall sliding

        PlayerAttack controlledPlayerAttack = controlledGameObject.GetComponent<PlayerAttack>();
        if (controlledPlayerAttack == null) return;

        // Ambang batas arah serangan (anti serangan netral tidak sengaja di gamepad)
        const float directionThreshold = 0.3f;
        float attackVertical = Mathf.Abs(yAxis) > directionThreshold ? yAxis : 0f;
        float attackHorizontal = Mathf.Abs(xAxis) > directionThreshold ? xAxis : 0f;

        // Serangan ringan
        if (controls.Player.Attack.WasPressedThisFrame() && !isAttackLocked)
        {
            controlledPlayerAttack.isSprinting = isSprinting; // Sinkronkan status sprint (untuk sprint attack)
            if (controlledPlayerAttack.HandleAttack(isGrounded, attackVertical, attackHorizontal, true))
            {
                isAttackLocked = true;
            }
        }
        // Serangan berat / spesial (di udara = recovery, memakai 1 lompatan)
        else if (controls.Player.SpecialAttack.WasPressedThisFrame() && !isAttackLocked)
        {
            if (!isGrounded && jumpCount > 0)
            {
                controlledPlayerAttack.isSprinting = false;
                if (controlledPlayerAttack.HandleAttack(isGrounded, attackVertical, attackHorizontal, false))
                {
                    jumpCount--;
                    isAttackLocked = true;
                }
            }
        }
    }

    private void UpdateIdleAnimation()
    {
        bool isIdle =
            Grounded() &&
            Mathf.Abs(rb.linearVelocity.x) < 0.1f &&
            !anim.GetBool("Jumping") &&
            !anim.GetBool("Falling") &&
            !anim.GetBool("Sliding") &&
            !isAttackLocked &&
            !isDashing &&
            !isSprinting;

        anim.SetBool("Idle", isIdle);
    }

    private void FixedUpdate()
    {
        if (damageable != null && damageable.IsLockedByKnockback) return;
        if (isSprinting) return; // Kecepatan sprint dikunci oleh UpdateSprint()

        if (!isAttackLocked && yAxis < -0.5f) // Fast fall saat tidak menyerang
        {
            rb.AddForce(new Vector2(0, -fallingSpeed), ForceMode2D.Force);
            if (rb.linearVelocity.y < fastFallSpeed)
            {
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, fastFallSpeed);
            }
        }
        else if (rb.linearVelocity.y < maxFallSpeed)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, maxFallSpeed);
        }

        // Deselerasi bertahap saat dash
        if (isDashing)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x * deceleration, rb.linearVelocity.y);
            if (Mathf.Abs(rb.linearVelocity.x) < 0.1f)
            {
                rb.linearVelocity = new Vector2(0, rb.linearVelocity.y);
            }
        }
    }

    private void GetInputs()
    {
        if (controlScheme == ControlScheme.None && !gamepadPaired) return;

        // Ambil gerakan dari Input Actions
        Vector2 movement = controls.Player.Movement.ReadValue<Vector2>();
        xAxis = movement.x;
        yAxis = movement.y;
    }

    private void HandleDash()
    {
        if (dashBufferCounter > 0 && !isDashing && !isSprinting && Grounded())
        {
            dashBufferCounter = 0; // Konsumsi input yang dibuffer
            Dash();
        }
    }

    // Sprint: aktif jika tombol dash masih ditahan setelah dash selesai.
    // Diakhiri jika tombol dilepas, tidak di tanah, attack lock, atau wall slide.
    private void UpdateSprint()
    {
        if (!isSprinting) return;

        // Serangan sprint memutus sprint (biar momentum attack yang bekerja)
        bool dashHeld = controls.Player.Dash.IsPressed();
        if (!dashHeld || !Grounded() || isAttackLocked || isWallSliding || isWallJumping)
        {
            isSprinting = false;
            return;
        }

        // Kunci kecepatan horizontal ke arah hadap (prioritas arah input jika ada)
        float direction = xAxis != 0 ? Mathf.Sign(xAxis) : (isFacingRight ? 1f : -1f);
        rb.linearVelocity = new Vector2(direction * sprintSpeed, rb.linearVelocity.y);

        // Pakai animasi jalan selama sprint (belum ada animasi sprint khusus)
        anim.SetBool("Walking", true);
    }

    private void Move()
    {
        if (controlledGameObject == null) return;
        if (isSprinting) return; // Kecepatan sprint dikunci oleh UpdateSprint()

        Rigidbody2D controlledRb = controlledGameObject.GetComponent<Rigidbody2D>();
        if (controlledRb == null) return;

        float targetSpeed = walkSpeed * xAxis; // Kecepatan target berdasarkan input
        float acceleration = Grounded() ? 25f : 15f; // Akselerasi lebih cepat di tanah
        float deceleration = Grounded() ? 20f : 10f; // Deselerasi lebih cepat di tanah

        // Percepat atau perlambat secara bertahap berdasarkan input
        if (xAxis != 0)
        {
            controlledRb.linearVelocity = new Vector2(
                Mathf.MoveTowards(controlledRb.linearVelocity.x, targetSpeed, acceleration * Time.deltaTime),
                controlledRb.linearVelocity.y
            );
        }
        else
        {
            // Deselerasi hingga berhenti saat tidak ada input
            controlledRb.linearVelocity = new Vector2(
                Mathf.MoveTowards(controlledRb.linearVelocity.x, 0, deceleration * Time.deltaTime),
                controlledRb.linearVelocity.y
            );
        }

        // Aktifkan animasi jalan hanya jika menyentuh tanah dan bergerak
        anim.SetBool("Walking", Grounded() && Mathf.Abs(controlledRb.linearVelocity.x) > 0.1f);
    }

    private void Flip()
    {
        if ((xAxis < 0 && isFacingRight) || (xAxis > 0 && !isFacingRight))
        {
            transform.localScale = new Vector2(-transform.localScale.x, transform.localScale.y);
            isFacingRight = !isFacingRight;
        }
    }

    public bool Grounded()
    {
        float groundCheckRadius = 0.2f;
        return Physics2D.OverlapCircle(groundCheckPoint.position, groundCheckRadius, whatIsGround);
    }

    private bool IsTouchingWall()
    {
        return Physics2D.OverlapCircle(wallCheck.position, wallCheckRadius, wallInteractionLayers);
    }

    private void WallSlide()
    {
        if (IsTouchingWall() && !Grounded())
        {
            isWallSliding = true;
            isWallJumping = false; // <-- Reset status wall jump saat menyentuh dinding lagi
            jumpCount = 3; // Reset jumlah lompatan saat menyentuh dinding
            characterBehavior?.ShrinkColliderForWallSlide();
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, Mathf.Clamp(rb.linearVelocity.y, -wallSlidingSpeed, float.MaxValue));
            anim.SetBool("Sliding", isWallSliding);
        }
        else
        {
            isWallSliding = false;
            characterBehavior?.RestoreCollider();
            anim.SetBool("Sliding", isWallSliding);
        }
    }

    private void Jump()
    {
        if (isAttackLocked) return;

        if (Grounded())
        {
            jumpCount = maxJumps; // Reset jumlah lompatan saat menyentuh tanah
            isDoubleJumping = false;
        }

        bool jumpPressed = jumpBufferCounter > 0;

        if (jumpPressed && jumpCount > 0)
        {
            jumpBufferCounter = 0; // Konsumsi input yang dibuffer
            characterBehavior?.ShrinkColliderForJump();
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, 0);
            rb.AddForce(new Vector2(0, jumpForce), ForceMode2D.Impulse);
            jumpCount--; // Kurangi jumlah lompatan

            // Set animasi Jumping ke true saat lompat ditekan
            anim.SetBool("Jumping", true);

            if (!Grounded() && jumpCount == 0)
            {
                isDoubleJumping = true;
                anim.SetBool("DoubleJumping", true);
            }

            if (isDashing) isDashing = false;
        }

        // Logika pelepasan lompatan
        bool jumpReleased = controls.Player.Jump.WasReleasedThisFrame();

        if (jumpReleased && rb.linearVelocity.y > 0)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, 0);
        }

        if (yAxis < -0.5f && !Grounded())
        {
            rb.AddForce(new Vector2(0, -fallingSpeed), ForceMode2D.Impulse);
        }

        // Reset animasi Jumping saat menyentuh tanah
        anim.SetBool("Jumping", !Grounded());
        anim.SetBool("DoubleJumping", isDoubleJumping && !Grounded());
    }

    private void WallJump()
    {
        if (isWallSliding)
        {
            isWallJumping = false;
            wallJumpingDirection = -transform.localScale.x;
            wallJumpingCounter = wallJumpingTime;
            CancelInvoke(nameof(StopWallJumping));
        }
        else
        {
            wallJumpingCounter -= Time.deltaTime;
        }

        bool jumpPressed = jumpBufferCounter > 0;

        if (jumpPressed && wallJumpingCounter > 0f)
        {
            jumpBufferCounter = 0; // Konsumsi input yang dibuffer
            isWallJumping = true;
            SmoothWallJump();
            wallJumpingCounter = 0f;

            if (transform.localScale.x != wallJumpingDirection)
            {
                isFacingRight = !isFacingRight;
                transform.localScale = new Vector2(wallJumpingDirection, transform.localScale.y);
            }

            jumpCount = 1;
            isDoubleJumping = false;

            // Balik ke arah dinding jika input gerakan mengarah ke dinding setelah wall jump
            if (xAxis != 0 && Mathf.Sign(xAxis) != Mathf.Sign(wallJumpingDirection))
            {
                isFacingRight = !isFacingRight;
                transform.localScale = new Vector2(-transform.localScale.x, transform.localScale.y);
            }

            Invoke(nameof(StopWallJumping), wallJumpingDuration);
        }
    }

    private async void SmoothWallJump()
    {
        float jumpDuration = 0.15f;
        float elapsedTime = 0f;

        Vector2 initialPosition = rb.position;
        Vector2 targetPosition = initialPosition + new Vector2(wallJumpingDirection * wallJumpingPower.x, wallJumpingPower.y);

        // Pertahankan kecepatan ke atas jika lebih besar dari kecepatan y target
        float currentYVelocity = rb.linearVelocity.y;
        float targetYVelocity = wallJumpingPower.y / jumpDuration;
        float finalYVelocity = Mathf.Max(currentYVelocity, targetYVelocity);

        while (elapsedTime < jumpDuration)
        {
            float t = elapsedTime / jumpDuration;
            Vector2 lerped = Vector2.Lerp(initialPosition, targetPosition, t);
            // Pertahankan kecepatan ke atas yang lebih tinggi jika ada
            rb.position = new Vector2(lerped.x, lerped.y);
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, finalYVelocity);
            elapsedTime += Time.deltaTime;
            await Task.Yield();
        }

        rb.position = targetPosition;
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, finalYVelocity);
    }

    private void StopWallJumping()
    {
        isWallJumping = false;
    }

    private void Dash()
    {
        isDashing = true;

        float dashForce = dashSpeed;

        if (Grounded() && rb.linearVelocity.y == 0)
        {
            rb.linearVelocity = new Vector2(isFacingRight ? dashForce : -dashForce, 0);
        }
        else
        {
            // Kunci kecepatan vertikal saat dash
            rb.linearVelocity = new Vector2(isFacingRight ? dashForce : -dashForce, 0);
        }

        SpawnDashSmoke();
        SpawnMultipleDashTrails(); // Spawn beberapa jejak dash

        DashDuration(dashDuration);
    }

    private async void DashDuration(float duration)
    {
        await Task.Delay((int)(duration * 1000)); // Konversi detik ke milidetik
        isDashing = false;
        rb.linearVelocity = new Vector2(rb.linearVelocity.x * dashMultiplier, rb.linearVelocity.y);

        // Lanjut ke sprint jika tombol dash masih ditahan (Swift Step style)
        if (Grounded() && controls.Player.Dash.IsPressed())
        {
            isSprinting = true;
        }
    }

    private async void SpawnMultipleDashTrails()
    {
        int trailCount = 4; // Jumlah jejak
        float trailDelay = 0.05f; // Jeda antara setiap jejak

        for (int i = 0; i < trailCount; i++)
        {
            float opacity = 1f - (i * 0.25f); // Kurangi opasitas secara bertahap untuk setiap jejak
            SpawnDashTrail(opacity);
            await Task.Delay((int)(trailDelay * 1000)); // Konversi detik ke milidetik
        }
    }

    private void SpawnDashTrail(float opacity)
    {
        GameObject trail = new GameObject("DashTrail");
        SpriteRenderer trailRenderer = trail.AddComponent<SpriteRenderer>();
        trailRenderer.sprite = GetComponent<SpriteRenderer>().sprite;
        trailRenderer.color = new Color(1f, 1f, 1f, opacity); // Warnai ulang dengan opasitas bervariasi
        trail.transform.position = transform.position;
        trail.transform.localScale = transform.localScale;

        FadeAndDestroyTrail(trailRenderer);
    }

    private async void FadeAndDestroyTrail(SpriteRenderer trailRenderer)
    {
        float elapsedTime = 0f;
        Color initialColor = trailRenderer.color;

        while (elapsedTime < dashTrailLifetime)
        {
            elapsedTime += Time.deltaTime;
            float alpha = Mathf.Lerp(initialColor.a, 0, elapsedTime / dashTrailLifetime);
            trailRenderer.color = new Color(initialColor.r, initialColor.g, initialColor.b, alpha);
            await Task.Yield();
        }

        Destroy(trailRenderer.gameObject);
    }

    private void SpawnDashSmoke()
    {
        if (dashSmokePrefab != null)
        {
            GameObject smoke = Instantiate(dashSmokePrefab, transform.position, Quaternion.identity);
            Destroy(smoke, dashSmokeLifetime);
        }
    }

    private void JumpWhileDashing()
    {
        if (isDashing && jumpBufferCounter > 0)
        {
            jumpBufferCounter = 0; // Konsumsi input yang dibuffer
            isDashing = false;
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, 0);
            rb.AddForce(new Vector2(0, jumpForce), ForceMode2D.Impulse);
            anim.SetBool("Jumping", true);
        }
    }

    #region Debug & Utility

    private void ToggleSlowMotion()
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

    private void ResetPosition()
    {
        transform.position = Vector3.zero;
    }

    public void LockAttack(float duration)
    {
        isAttackLocked = true;
        UnlockAttackAfterDuration(duration);
    }

    private async void UnlockAttackAfterDuration(float duration)
    {
        await Task.Delay((int)(duration * 1000));
        isAttackLocked = false;
        if (rb != null) rb.linearVelocity = Vector2.zero;
    }

    #endregion

    private async void HandlePlatformDrop()
    {
        bool dropPressed = false;
        bool attackInputActive = false;
        if (gamepadPaired)
        {
            // Gamepad: turun platform = dpad/stick bawah; serangan = tombol barat/timur
            dropPressed = controls.Player.Movement.ReadValue<Vector2>().y < -0.5f;
            attackInputActive = false; // Serangan gamepad terpisah dari dpad — aman
        }
        else if (controlScheme == ControlScheme.Keyboard1)
        {
            dropPressed = Keyboard.current.sKey.wasPressedThisFrame;
            // Periksa apakah input serangan aktif (serangan ringan atau berat)
            attackInputActive = Keyboard.current.jKey.wasPressedThisFrame || Keyboard.current.kKey.wasPressedThisFrame;
        }
        else if (controlScheme == ControlScheme.Keyboard2)
        {
            dropPressed = Keyboard.current.downArrowKey.wasPressedThisFrame;
            attackInputActive = Keyboard.current.numpad4Key.wasPressedThisFrame || Keyboard.current.numpad5Key.wasPressedThisFrame;
        }

        // Hanya izinkan turun platform jika TIDAK sedang menyerang pada frame ini
        if (dropPressed && !attackInputActive)
        {
            await DisablePlatformCollision();
        }
    }

    private async Task DisablePlatformCollision()
    {
        Collider2D platformCollider = Physics2D.OverlapCircle(groundCheckPoint.position, 0.2f, platformLayer);
        if (platformCollider != null)
        {
            Physics2D.IgnoreCollision(boxCollider, platformCollider, true);
            await Task.Delay((int)(platformDropDuration * 1000)); // Konversi detik ke milidetik
            Physics2D.IgnoreCollision(boxCollider, platformCollider, false);
        }
    }

    public void HandleRespawning(bool isRespawning)
    {
        if (hurtbox != null) hurtbox.SetActive(!isRespawning);
        if (isRespawning && rb != null) rb.linearVelocity = Vector2.zero;
    }

    // Mengatur apakah pemain bisa dikontrol
    public void SetControllable(bool state)
    {
        isControllable = state;
    }
}
