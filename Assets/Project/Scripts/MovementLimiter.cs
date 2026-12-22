using UnityEngine;


public class MovementLimiter : MonoBehaviour
{
    public Transform xrOrigin;      
    public Camera head;             
    public Transform areaCenter;    
    public Vector2 size = new Vector2(30f, 20f);   

    Vector3 startPos;
    float startYaw;

    void Start()
    {
        if (xrOrigin == null) xrOrigin = transform;
        if (head == null) head = Camera.main;
        startPos = xrOrigin.position;
        startYaw = xrOrigin.eulerAngles.y;
    }

    void LateUpdate()
    {
        if (head == null) return;

        Vector3 center = areaCenter != null ? areaCenter.position : startPos;
        float yaw = areaCenter != null ? areaCenter.eulerAngles.y : startYaw;
        Quaternion rot = Quaternion.Euler(0f, yaw, 0f);

        Vector3 local = Quaternion.Inverse(rot) * (head.transform.position - center);
        float cx = Mathf.Clamp(local.x, -size.x * 0.5f, size.x * 0.5f);
        float cz = Mathf.Clamp(local.z, -size.y * 0.5f, size.y * 0.5f);

        Vector3 correction = rot * new Vector3(cx - local.x, 0f, cz - local.z);
        if (correction.sqrMagnitude > 0f) xrOrigin.position += correction;
    }

    void OnDrawGizmosSelected()
    {
        Vector3 center = areaCenter != null ? areaCenter.position : transform.position;
        float yaw = areaCenter != null ? areaCenter.eulerAngles.y : transform.eulerAngles.y;
        Gizmos.color = Color.cyan;
        Gizmos.matrix = Matrix4x4.TRS(center, Quaternion.Euler(0f, yaw, 0f), Vector3.one);
        Gizmos.DrawWireCube(Vector3.zero, new Vector3(size.x, 2f, size.y));
    }
}
