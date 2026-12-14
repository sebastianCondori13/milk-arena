using UnityEngine;

/// <summary>Mouse X a la derecha -> cámara gira a la derecha (no invertido).</summary>
public class ArenaLook : MonoBehaviour
{
    public Transform target;
    public Camera viewCamera;
    public float sensitivity = 2.15f;
    public float yaw = 0f;
    public float pitch = 2f;
    public float distance = 4.35f;
    public float shoulder = 0.45f;
    public float cameraRise = 0.77f;
    public float focusHeight = 1.43f;
    public bool invertY = false;
    public bool locked = true;
    public float fovNormal = 65f;
    public float fovAiming = 50f;
    public float kick;
    public float recoilPitchPerShot = .72f;
    public float recoilYawPerShot = .17f;

    public void AddShotRecoil(int shotNumber)
    {
        pitch = Mathf.Clamp(pitch - recoilPitchPerShot, -34f, 65f);
        yaw += Mathf.Sin(shotNumber * 2.37f) * recoilYawPerShot;
        kick = Mathf.Min(kick + .46f, 1.45f);
    }

    void Start()
    {
        if (viewCamera == null) viewCamera = GetComponent<Camera>();
        SetLock(true);
        transform.position = target.position + new Vector3(0f, 2f, -distance);
    }

    public void SetLock(bool state)
    {
        locked = state;
        Cursor.lockState = state ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !state;
    }

    void LateUpdate()
    {
        if (target == null) return;
        if (Input.GetKeyDown(KeyCode.Escape)) SetLock(false);
        if (!locked && Input.GetMouseButtonDown(0)) SetLock(true);
        if (Input.GetKeyDown(KeyCode.V)) invertY = !invertY;

        if (locked)
        {
            // No usar un signo menos aquí: esa era la inversión del prototipo anterior.
            yaw += Input.GetAxis("Mouse X") * sensitivity;
            pitch -= Input.GetAxis("Mouse Y") * sensitivity * (invertY ? -1f : 1f);
            pitch = Mathf.Clamp(pitch, -34f, 65f);
        }

        kick = Mathf.MoveTowards(kick, 0f, Time.deltaTime * 18f);
        Quaternion orbit = Quaternion.Euler(pitch - kick, yaw, 0f);
        Vector3 focus = target.position + Vector3.up * focusHeight;
        float shoulderNow = Input.GetMouseButton(1) ? shoulder * .72f : shoulder;
        Vector3 desired = focus - orbit * Vector3.forward * distance + orbit * Vector3.right * shoulderNow + Vector3.up * cameraRise;
        Vector3 heading = desired - focus;
        float length = heading.magnitude;
        if (length > 0.01f && Physics.SphereCast(focus, 0.18f, heading / length, out RaycastHit block, length, ~(1 << 2), QueryTriggerInteraction.Ignore))
        {
            // La cámara no debe chocar contra el propio personaje: target y subpartes van en Ignore Raycast.
            desired = focus + heading.normalized * Mathf.Max(0.3f, block.distance - 0.19f);
        }
        transform.position = Vector3.Lerp(transform.position, desired, 1f - Mathf.Exp(-23f * Time.deltaTime));
        // La retícula converge con la línea de mira del personaje a una distancia de combate corta.
        // Así el desplazamiento de hombro no hace que los disparos pasen al lado del objetivo.
        Vector3 aimPoint = focus + orbit * Vector3.forward * 10f + Vector3.up * cameraRise;
        transform.rotation = Quaternion.LookRotation(aimPoint - transform.position, Vector3.up);
        float wantedFov = Input.GetMouseButton(1) ? fovAiming : fovNormal;
        viewCamera.fieldOfView = Mathf.Lerp(viewCamera.fieldOfView, wantedFov, 1f - Mathf.Exp(-12f * Time.deltaTime));
    }
}
