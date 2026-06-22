using UnityEngine;

/// <summary>
/// SPINDOWN - First-person bike controller
/// Attach to a GameObject with a CharacterController component.
/// Child the Camera to this object at handlebar height.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class BikeController : MonoBehaviour
{
    [Header("Movement")]
    public float baseSpeed = 10f;
    public float maxSpeed = 50f;
    public float acceleration = 3f;
    public float steerSpeed = 60f;        // degrees per second
    public float steerLeanAngle = 15f;    // camera roll on turn

    [Header("Jump / Air")]
    public float gravity = -20f;
    public float jumpBoostFromRamp = 5f;  // extra upward vel when hitting a ramp trigger

    [Header("Spin Scoring")]
    public float spinBonusPerRotation = 500f;

    [Header("Camera Feel")]
    public float baseFOV = 75f;
    public float fovSpeedScale = 0.4f;    // FOV added per unit of speed above base
    public float fovSmoothing = 5f;
    public float headBobAmount = 0.04f;
    public float headBobSpeed = 12f;
    public float suspensionSmoothing = 8f;

    [Header("References")]
    public Camera cam;
    public GameManager gameManager;       // assign in Inspector

    // ── runtime state ──────────────────────────────────────────────
    [HideInInspector] public float currentSpeed;
    [HideInInspector] public int   spinCount;
    [HideInInspector] public int   spinScore;
    [HideInInspector] public bool  isAlive = true;

    CharacterController cc;
    Vector3  velocity;
    float    yRotation;
    bool     wasGrounded;

    // spin tracking
    float    lastYaw;
    float    accumulatedSpin;

    // camera
    Vector3  camLocalOrigin;
    float    bobTimer;
    float    currentLean;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        if (cam == null) cam = GetComponentInChildren<Camera>();
        camLocalOrigin = cam.transform.localPosition;
    }

    void Update()
    {
        if (!isAlive) return;

        bool grounded = cc.isGrounded;

        // ── acceleration ───────────────────────────────────────────
        currentSpeed = Mathf.MoveTowards(currentSpeed, maxSpeed, acceleration * Time.deltaTime);

        // ── steering ───────────────────────────────────────────────
        float steerInput = Input.GetAxis("Horizontal");   // A/D or arrow keys
        yRotation += steerInput * steerSpeed * Time.deltaTime;
        transform.rotation = Quaternion.Euler(0f, yRotation, 0f);

        // ── gravity / vertical velocity ────────────────────────────
        if (grounded && velocity.y < 0f)
            velocity.y = -2f;                             // keep grounded

        velocity.y += gravity * Time.deltaTime;

        // ── build move vector ──────────────────────────────────────
        Vector3 forward = transform.forward * currentSpeed;
        Vector3 move    = new Vector3(forward.x, velocity.y, forward.z);
        cc.Move(move * Time.deltaTime);

        // ── spin tracking (airborne) ───────────────────────────────
        if (!grounded)
        {
            float yawDelta = Mathf.DeltaAngle(lastYaw, transform.eulerAngles.y);
            accumulatedSpin += Mathf.Abs(yawDelta);

            while (accumulatedSpin >= 360f)
            {
                accumulatedSpin -= 360f;
                spinCount++;
                spinScore += Mathf.RoundToInt(spinBonusPerRotation * (1f + spinCount * 0.2f)); // combo multiplier
            }
        }
        else if (!wasGrounded)
        {
            // just landed — reset spin accumulator
            accumulatedSpin = 0f;
        }

        lastYaw    = transform.eulerAngles.y;
        wasGrounded = grounded;

        // ── camera effects ─────────────────────────────────────────
        UpdateCamera(grounded, steerInput);
    }

    void UpdateCamera(bool grounded, float steerInput)
    {
        // FOV ramp
        float targetFOV = baseFOV + Mathf.Max(0f, currentSpeed - baseSpeed) * fovSpeedScale;
        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFOV, Time.deltaTime * fovSmoothing);

        // Head bob (only while grounded and moving)
        Vector3 bobOffset = Vector3.zero;
        if (grounded && currentSpeed > 1f)
        {
            bobTimer += Time.deltaTime * headBobSpeed;
            bobOffset.y = Mathf.Sin(bobTimer) * headBobAmount;
            bobOffset.x = Mathf.Sin(bobTimer * 0.5f) * headBobAmount * 0.5f;
        }

        // Steering lean
        float targetLean = -steerInput * steerLeanAngle;
        currentLean = Mathf.Lerp(currentLean, targetLean, Time.deltaTime * suspensionSmoothing);

        cam.transform.localPosition = Vector3.Lerp(
            cam.transform.localPosition,
            camLocalOrigin + bobOffset,
            Time.deltaTime * suspensionSmoothing
        );

        cam.transform.localRotation = Quaternion.Euler(0f, 0f, currentLean);
    }

    // Called by ChunkSpawner ramp triggers
    public void ApplyRampBoost()
    {
        velocity.y = jumpBoostFromRamp;
    }

    // Called by ObstacleCollision or OnControllerColliderHit
    void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (!isAlive) return;
        if (hit.gameObject.CompareTag("Obstacle"))
        {
            isAlive = false;
            gameManager?.OnPlayerCrash(spinScore);
        }
    }
}