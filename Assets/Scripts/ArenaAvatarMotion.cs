using UnityEngine;

/// <summary>Conecta el controlador existente con el rig y alinea el arma con la retícula.</summary>
[DefaultExecutionOrder(200)]
public sealed class ArenaAvatarMotion : MonoBehaviour
{
    public ArenaPlayer player;
    public ArenaLook look;
    public Animator animator;
    public Transform aimPivot;
    public Transform hips;
    public Transform muzzle;
    MeshRenderer rifleRenderer;
    float rollAngle;
    bool wasRolling;
    Vector3 rollAxis = Vector3.right;

    static readonly int MoveX = Animator.StringToHash("MoveX");
    static readonly int MoveY = Animator.StringToHash("MoveY");
    static readonly int Grounded = Animator.StringToHash("Grounded");
    static readonly int VerticalSpeed = Animator.StringToHash("VerticalSpeed");
    static readonly int FireTrigger = Animator.StringToHash("Fire");
    static readonly int ReloadTrigger = Animator.StringToHash("Reload");
    static readonly int Rolling = Animator.StringToHash("Rolling");

    void Awake()
    {
        if (muzzle != null && muzzle.parent != null)
            rifleRenderer = muzzle.parent.GetComponentInChildren<MeshRenderer>();
    }

    void Update()
    {
        if (player == null || animator == null) return;
        Vector3 local = player.transform.InverseTransformDirection(player.PlanarVelocity);
        float speed = Mathf.Max(.01f, player.sprintSpeed);
        animator.SetFloat(MoveX, local.x / speed, .10f, Time.deltaTime);
        animator.SetFloat(MoveY, local.z / speed, .10f, Time.deltaTime);
        animator.SetBool(Grounded, player.IsGrounded);
        animator.SetFloat(VerticalSpeed, player.VerticalSpeed);
        animator.SetBool(Rolling, player.IsRolling);
        if (animator.layerCount > 1)
            animator.SetLayerWeight(1, Mathf.MoveTowards(animator.GetLayerWeight(1), player.IsRolling ? 0f : 1f, Time.deltaTime * 13f));
        if (rifleRenderer != null) rifleRenderer.enabled = !player.IsRolling;
    }

    void LateUpdate()
    {
        if (player != null && hips != null)
        {
            if (player.IsRolling)
            {
                if (!wasRolling) rollAngle = 0f;
                wasRolling = true;
                Vector3 localMove = player.transform.InverseTransformDirection(player.PlanarVelocity.normalized);
                Vector3 desiredAxis = Vector3.Cross(Vector3.up, localMove);
                if (desiredAxis.sqrMagnitude > .01f)
                    rollAxis = Vector3.Slerp(rollAxis, desiredAxis.normalized, 1f - Mathf.Exp(-12f * Time.deltaTime));
                rollAngle += 360f / Mathf.Max(.2f, player.rollDuration) * Time.deltaTime;
                hips.localRotation = Quaternion.AngleAxis(rollAngle, rollAxis.normalized);
            }
            else
            {
                wasRolling = false;
                hips.localRotation = Quaternion.Slerp(hips.localRotation, Quaternion.identity,
                    1f - Mathf.Exp(-16f * Time.deltaTime));
            }
        }
        if (player != null && player.IsRolling) return;
        if (look == null || look.viewCamera == null || aimPivot == null) return;
        Ray ray = look.viewCamera.ViewportPointToRay(new Vector3(.5f, .5f, 0f));
        Vector3 point = ray.GetPoint(65f);
        if (Physics.Raycast(ray, out RaycastHit hit, 130f, ~(1 << 2), QueryTriggerInteraction.Ignore))
            point = hit.point;
        Vector3 direction = point - aimPivot.position;
        if (direction.sqrMagnitude > .01f)
            aimPivot.rotation = Quaternion.Slerp(aimPivot.rotation,
                Quaternion.LookRotation(direction.normalized, Vector3.up),
                1f - Mathf.Exp(-28f * Time.deltaTime));
    }

    public void Fire()
    {
        if (animator != null) animator.SetTrigger(FireTrigger);
    }

    public void Reload()
    {
        if (animator != null) animator.SetTrigger(ReloadTrigger);
    }
}
