using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Gets the visitor out of places the walking network does not connect to,
/// such as a gap behind scenery or a pit. If the visitor keeps trying to move
/// for a few seconds without getting anywhere, and their spot cannot be walked
/// back to from where they arrived, they are returned to the last connected
/// place they stood. Walking into an ordinary wall never triggers it.
/// </summary>
[RequireComponent(typeof(CafeWalkController))]
public sealed class VisitorSafetyNet : MonoBehaviour
{
    private const float TryingSeconds = 4f;
    private const float ProgressMetres = .4f;
    private CafeWalkController walker;
    private CharacterController body;
    private Vector3 anchor;
    private bool hasAnchor;
    private Vector3 lastSafe;
    private bool hasSafe;
    private float nextSafeCheck;
    private float tryingSince = -1f;
    private Vector3 tryingFrom;
    private NavMeshPath path;

    private void Awake()
    {
        walker = GetComponent<CafeWalkController>();
        body = GetComponent<CharacterController>();
        path = new NavMeshPath();
    }

    private void Update()
    {
        if (walker == null || !walker.enabled) return;
        if (!hasAnchor)
        {
            // The arrival point, once the world has finished building its walkways.
            if (Time.timeSinceLevelLoad < 2.5f) return;
            if (!NavMesh.SamplePosition(transform.position, out NavMeshHit start, 2f, NavMesh.AllAreas)) return;
            anchor = start.position; hasAnchor = true; lastSafe = start.position; hasSafe = true;
        }
        if (Time.time >= nextSafeCheck && !walker.IsAirborne)
        {
            nextSafeCheck = Time.time + 1f;
            if (Connected(transform.position, out Vector3 onMesh)) { lastSafe = onMesh; hasSafe = true; }
        }

        bool trying = walker.MoveIntent.sqrMagnitude > .25f;
        Vector3 flat = transform.position; flat.y = 0f;
        if (!trying) { tryingSince = -1f; return; }
        if (tryingSince < 0f || (flat - tryingFrom).sqrMagnitude > ProgressMetres * ProgressMetres)
        {
            tryingSince = Time.time; tryingFrom = flat; return;
        }
        if (Time.time - tryingSince < TryingSeconds) return;
        tryingSince = -1f;
        if (Connected(transform.position, out _) || !hasSafe) return;
        Rescue();
    }

    private bool Connected(Vector3 position, out Vector3 onMesh)
    {
        onMesh = position;
        if (!hasAnchor || !NavMesh.SamplePosition(position, out NavMeshHit hit, 1.2f, NavMesh.AllAreas)) return false;
        onMesh = hit.position;
        return NavMesh.CalculatePath(hit.position, anchor, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
    }

    private void Rescue()
    {
        Vector3 target = lastSafe + Vector3.up * .08f;
        if (body != null) body.enabled = false;
        transform.position = target;
        if (body != null) body.enabled = true;
        Physics.SyncTransforms();
        FindAnyObjectByType<ChatUIManager>()?.AddGuideLine("Looks like you got stuck there, so I've brought you back to the path.");
    }
}
