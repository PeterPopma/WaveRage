using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.HighDefinition;

public class BoatController : MonoBehaviour
{
    [SerializeField] private WaterSurface waterSurface;

    [Header("Buoyancy")]
    [SerializeField] private Transform[] floatPointsFront;
    [SerializeField] private Transform[] floatPointsRear;
    [SerializeField] private float springStrength = 4000f;
    [SerializeField] private float maxAllowedDepth = 0.8f;

    [Header("Camera")]
    [SerializeField] private Transform cameraTarget;
    [SerializeField] private float cameraAlignSpeed = 1; // Speed at which camera aligns behind the player

    [Header("Stabilization")]
    [SerializeField] private float uprightTorqueStrength = 2000f;
    [SerializeField] private float angularDamping = 0.95f;

    [Header("Movement")]
    [SerializeField] private float moveSpeed = 50000f;
    [SerializeField] private float turnSpeed = 8000f;

    [Header("Sound")]
    [SerializeField] private AudioSource motorSound;
    [SerializeField] private AudioSource waterHit;

    [Header("Effects")]
    [SerializeField] private GameObject bowWave;
    [SerializeField] private GameObject motorSplash;

    private Rigidbody rb;
    private WaterSearchParameters searchParams = new WaterSearchParameters();
    private WaterSearchResult searchResult = new WaterSearchResult();
    private bool grounded, wasGrounded;
    private Vector2 look;
    private Vector2 move;
    private float speed;

    // camera
    private float cinemachineTargetYaw;
    private float cinemachineTargetPitch;
    private float delayFollowCamera;

    void Start()
    {
        rb = GetComponent<Rigidbody>();
    }

    void FixedUpdate()
    {
        speed = rb.linearVelocity.magnitude;
        if (grounded)
        {
            HandleMovement();
        }
        HandleBuoyancy();
        StabilizeBoat();
        CorrectSubmersion(); 
        HandleSound();
        HandleEffects();
    }

    private void HandleEffects()
    {
        if (grounded)
        {
            motorSplash.SetActive(true);
        }
        else
        {
            motorSplash.SetActive(false);
        }
        if (grounded && speed > 0.8f)
        {
            bowWave.SetActive(true);
        }
        else
        {
            bowWave.SetActive(false);
        }
    }

    private void LateUpdate()
    {
        if (delayFollowCamera > 0)
        {
            delayFollowCamera -= Time.deltaTime;
            CameraRotation();
        }
        else
        {
            AlignCameraBehindPlayer();
        }
    }

    private void CameraRotation()
    {
        cinemachineTargetYaw += look.x;
        cinemachineTargetPitch += look.y;

        // Cinemachine will follow this target
        cameraTarget.rotation = Quaternion.Euler(cinemachineTargetPitch, cinemachineTargetYaw, 0.0f);
    }

    private void AlignCameraBehindPlayer()
    {
        float targetYaw = transform.eulerAngles.y;   // Where the player is facing
        float targetPitch = 0f;
        float currentYaw = cinemachineTargetYaw;

        // Smoothly interpolate the yaw toward the player's yaw
        cinemachineTargetYaw = Mathf.LerpAngle(currentYaw, targetYaw, Time.deltaTime * cameraAlignSpeed);
        cinemachineTargetPitch = Mathf.Lerp(cinemachineTargetPitch, targetPitch, Time.deltaTime * cameraAlignSpeed);

        // Pitch can stay as-is or return to a neutral value if you want
        cameraTarget.rotation = Quaternion.Euler(cinemachineTargetPitch, cinemachineTargetYaw, 0.0f);
    }

    void HandleMovement()
    {
        Vector3 forwardForce = transform.forward * move.y * moveSpeed;
        rb.AddForce(forwardForce, ForceMode.Force);
        rb.AddTorque(Vector3.up * move.x * turnSpeed, ForceMode.Force);
    }

    public void OnLook(InputValue value)
    {
        look = value.Get<Vector2>();
        delayFollowCamera = 2.0f;
    }

    public void OnMove(InputValue value)
    {
        move = value.Get<Vector2>();
    }

    private void HandleBuoyancy()
    {
        wasGrounded = grounded;
        grounded = false;
        foreach (Transform point in floatPointsFront)
        {
            ApplyBuoyancy(point.position, true);
        }
        foreach (Transform point in floatPointsRear)
        {
            ApplyBuoyancy(point.position, false);
        }
    }

    private void CorrectSubmersion()
    {
        float deepestSubmersion = 0f;
        foreach (var point in floatPointsFront.Concat(floatPointsRear))
        {
            float waterHeight = SampleWaterHeight(point.position);
            float depth = waterHeight - point.position.y - maxAllowedDepth;

            if (depth > deepestSubmersion)
                deepestSubmersion = depth;
        }

        if (deepestSubmersion > 0f)
        {
            // Move the boat up to bring it back above water
            rb.position += new Vector3(0f, deepestSubmersion, 0f);

            // Optional: cancel downward velocity to prevent sinking again immediately
            Vector3 velocity = rb.linearVelocity;
            if (velocity.y < 0)
                rb.linearVelocity = new Vector3(velocity.x, 0f, velocity.z);
        }
    }
    private void ApplyBuoyancy(Vector3 point, bool isFront)
    {
        float waterHeight = SampleWaterHeight(point);
        if (isFront && rb.linearVelocity.magnitude > 0.3f && grounded)
        {
            waterHeight += 0.6f;
        }
        float depth = waterHeight - point.y;

        if (depth > 0f)
        {
            grounded = true;

            // Get local vertical velocity
            float vy = rb.GetPointVelocity(point).y;

            // Calculate forces
            float springForce = depth * springStrength;

            // Apply force
            rb.AddForceAtPosition(Vector3.up * springForce, point);

            //Debug.Log($"[Buoyancy] Depth={depth:F2}, Vy={vy:F2}, Spring={springForce:F2}");
        }
    }

    float SampleWaterHeight(Vector3 worldPos)
    {
        searchParams.startPositionWS = worldPos + Vector3.up * 5f;
        searchParams.targetPositionWS = worldPos - Vector3.up * 5f;
        searchParams.error = 0.01f;
        searchParams.maxIterations = 8;

        if (waterSurface.ProjectPointOnWaterSurface(searchParams, out searchResult))
            return searchResult.projectedPositionWS.y;

        return waterSurface.transform.position.y;
    }

    void StabilizeBoat()
    {
        // Dampen spin
        rb.angularVelocity *= angularDamping;

        // Upright stabilization using torque
        Quaternion current = transform.rotation;
        Quaternion target = Quaternion.FromToRotation(transform.up, Vector3.up) * current;
        Vector3 torque = new Vector3(target.x, 0f, target.z) * uprightTorqueStrength;
        rb.AddTorque(torque, ForceMode.Force);
    }

    private void HandleSound()
    {
        if (grounded & !wasGrounded)
        {
            waterHit.volume = Mathf.Clamp01(speed / 200.0f);
            waterHit.Play();
        }
        float motorVolume = Mathf.Clamp01(speed / 200.0f);
        motorSound.volume = motorVolume;
        motorSound.pitch = 0.2f + motorVolume * 0.8f;
    }

}
