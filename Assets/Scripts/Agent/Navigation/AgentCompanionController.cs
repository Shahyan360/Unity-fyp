using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class AgentCompanionController : MonoBehaviour
{
    [SerializeField] private NavMeshAgent agent;
    [SerializeField] private Transform player;
    [SerializeField] private float arrivalDistance = 0.7f;
    [SerializeField] private float followDistance = 2.8f;
    [SerializeField] private float sideOffset = -0.85f;
    [SerializeField] private float repathInterval = 0.55f;
    private float nextRepath;
    private float nextNavMeshRecovery;
    private bool navigatingToRequestedTarget;
    private Transform requestedLookTarget;
    private float holdAtRequestedTargetUntil;
    private float conversationUntil;
    private bool voiceHold,holdAfterVoiceArrival;
    private bool motionConfigured,followTargetValid;
    private Vector3 followTarget,lastTargetPlayerPosition,lastPlayerSample,playerVelocity,lastProgressPosition;
    private float stuckFor,nextProgressCheck;
    public void SetVoiceFollow(bool follow)
    {
        voiceHold=!follow;holdAfterVoiceArrival=false;navigatingToRequestedTarget=false;conversationUntil=0;holdAtRequestedTargetUntil=0;
        if(agent!=null&&agent.enabled&&agent.isOnNavMesh){agent.ResetPath();agent.isStopped=!follow;}
    }
    public void HoldAfterVoiceArrival(){holdAfterVoiceArrival=true;voiceHold=false;}
    public bool TryVoiceDestination(Vector3 point)
    {
        if(!RecoverToNavMesh()||!NavMesh.SamplePosition(point,out NavMeshHit hit,2.5f,agent.areaMask))return false;
        var path=new NavMeshPath();
        if(!agent.CalculatePath(hit.position,path)||path.status!=NavMeshPathStatus.PathComplete)return false;
        voiceHold=false;conversationUntil=0;holdAtRequestedTargetUntil=0;requestedLookTarget=null;
        agent.isStopped=false;agent.stoppingDistance=arrivalDistance;stuckFor=0f;
        if(!agent.SetPath(path))return false;
        navigatingToRequestedTarget=true;holdAfterVoiceArrival=true;return true;
    }

    public void AttendToVisitor(float seconds)
    {
        conversationUntil = Time.time + Mathf.Clamp(seconds, 1f, 90f);
    }

    private void Awake()
    {
        agent ??= GetComponent<NavMeshAgent>();
        if (player == null)
        {
            GameObject playerObject = GameObject.Find("Player") ?? GameObject.Find("WorldExplorer") ?? GameObject.Find("Cafe_Player");
            player = playerObject != null ? playerObject.transform : null;
        }
    }

    private void Start()
    {
        if (agent == null) return;

        // NavMeshAgent owns the guide's world position. Keep it anchored to
        // the baked floor and recover scene-authored spawn points that landed
        // just outside the NavMesh after a scene transition.
        agent.updatePosition = true;
        agent.updateRotation = false;
        agent.updateUpAxis = true;
        agent.baseOffset = 0f;
        RecoverToNavMesh();
    }

    private void Update()
    {
        if (agent == null) return;
        if (!agent.enabled || !agent.isOnNavMesh)
        {
            if (Time.time >= nextNavMeshRecovery)
            {
                nextNavMeshRecovery = Time.time + 0.75f;
                RecoverToNavMesh();
            }
            return;
        }
        if (player == null)
        {
            GameObject playerObject = GameObject.Find("Player") ?? GameObject.Find("WorldExplorer") ?? GameObject.Find("Cafe_Player");
            if (playerObject != null) { player = playerObject.transform; lastPlayerSample = player.position; }
        }
        ConfigureMotion();
        TrackPlayerVelocity();
        if(voiceHold){agent.isStopped=true;FacePlayer(3f);return;}
        if (player != null && Time.time < conversationUntil && !navigatingToRequestedTarget)
        {
            agent.isStopped = true;
            FacePlayer(5f);
            return;
        }
        if (player == null) return;

        if (navigatingToRequestedTarget)
        {
            float toGoal = agent.pathPending ? 99f : agent.remainingDistance;
            agent.speed = Mathf.MoveTowards(agent.speed, toGoal > 8f ? 3.1f : 1.75f, Time.deltaTime * 2.5f);
            FaceTravel();
            if (UpdateStuck(toGoal) >= 3f)
            {
                // The route is blocked by a prop or a narrow gap. Arrive rather
                // than leave the guide pacing against an obstacle.
                agent.Warp(agent.destination);
                stuckFor = 0f;
                toGoal = 0f;
            }
            if (agent.pathPending || toGoal > agent.stoppingDistance + 0.2f) return;
            navigatingToRequestedTarget = false;
            if(holdAfterVoiceArrival){voiceHold=true;holdAfterVoiceArrival=false;}
            // Stay with the exhibit long enough for the response, gesture and
            // caption to be useful. Without this short hold the normal follow
            // loop immediately pulls the guide back toward the learner.
            holdAtRequestedTargetUntil = Time.time + 8f;
            FaceRequestedTarget();
        }

        if (Time.time < holdAtRequestedTargetUntil)
        {
            agent.isStopped = true;
            if (agent.hasPath) agent.ResetPath();
            return;
        }
        Follow();
    }

    // Companion following: pick a place just ahead of and beside the visitor,
    // and only pick a new one when the visitor actually moves. Turning on the
    // spot never makes the guide orbit, and small movements do not make it
    // shuffle back and forth.
    private void Follow()
    {
        Vector3 planar = player.position - transform.position;
        planar.y = 0f;
        float distance = planar.magnitude;
        if (distance > 22f || (stuckFor >= 3f && distance > 5f)) { WarpBesideVisitor(); return; }

        bool visitorMoved = (player.position - lastTargetPlayerPosition).sqrMagnitude > 0.36f;
        if ((!followTargetValid || visitorMoved) && Time.time >= nextRepath)
        {
            followTargetValid = TryFollowPoint(out followTarget);
            lastTargetPlayerPosition = player.position;
            nextRepath = Time.time + Mathf.Max(0.25f, repathInterval * 0.6f);
            if (followTargetValid && (followTarget - transform.position).sqrMagnitude > 1.1f * 1.1f)
            {
                agent.isStopped = false;
                agent.stoppingDistance = 0.35f;
                agent.SetDestination(followTarget);
            }
        }

        float toTarget = followTargetValid ? Vector3.Distance(transform.position, followTarget) : 0f;
        bool moving = agent.hasPath && !agent.isStopped && (agent.pathPending || agent.remainingDistance > agent.stoppingDistance + 0.1f);
        if (!moving)
        {
            if (agent.hasPath && !agent.pathPending) agent.ResetPath();
            stuckFor = 0f;
            FacePlayer(distance < 7f ? 4f : 0f);
            return;
        }
        // Walk calmly near the visitor and jog only to catch up.
        float wanted = Mathf.Clamp(1.45f + (toTarget - 1.5f) * 0.55f, 1.45f, 4.6f);
        if (playerVelocity.magnitude > 2.5f && toTarget > 2f) wanted = Mathf.Max(wanted, Mathf.Min(4.6f, playerVelocity.magnitude + 0.6f));
        agent.speed = Mathf.MoveTowards(agent.speed, wanted, Time.deltaTime * 3f);
        FaceTravel();
        if (UpdateStuck(agent.remainingDistance) >= 1.5f && stuckFor < 3f && Time.time >= nextRepath)
        {
            // Try a different side of the visitor before giving up on the route.
            sideOffset = -sideOffset;
            followTargetValid = false;
            nextRepath = Time.time + 0.4f;
        }
    }

    private bool TryFollowPoint(out Vector3 point)
    {
        Vector3 forward = player.forward; forward.y = 0f;
        if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
        forward.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        Vector3 lead = Vector3.ClampMagnitude(playerVelocity, 4f) * 0.35f;
        Vector3[] candidates =
        {
            player.position + forward * followDistance - right * sideOffset * 1.6f + lead,
            player.position + forward * followDistance + right * sideOffset * 1.6f + lead,
            player.position + forward * 1.2f - right * sideOffset * 1.8f,
            player.position - forward * 1.4f - right * sideOffset * 1.4f,
        };
        foreach (Vector3 candidate in candidates)
        {
            if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 1.8f, agent.areaMask)) continue;
            if (Mathf.Abs(hit.position.y - player.position.y) > 1.6f) continue;
            point = hit.position;
            return true;
        }
        point = transform.position;
        return false;
    }

    private void WarpBesideVisitor()
    {
        Vector3 forward = player.forward; forward.y = 0f;
        if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
        forward.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        foreach (Vector3 candidate in new[] { player.position - forward * 2.2f + right * 1.2f, player.position - forward * 2.2f - right * 1.2f, player.position + right * 1.6f, player.position - right * 1.6f })
        {
            if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 1.5f, agent.areaMask)) continue;
            agent.Warp(hit.position);
            transform.rotation = Quaternion.LookRotation(forward);
            stuckFor = 0f;
            followTargetValid = false;
            return;
        }
    }

    private void ConfigureMotion()
    {
        if (motionConfigured) return;
        motionConfigured = true;
        agent.updateRotation = false;
        agent.acceleration = 9f;
        agent.angularSpeed = 720f;
        agent.autoBraking = true;
        agent.obstacleAvoidanceType = ObstacleAvoidanceType.MedQualityObstacleAvoidance;
        agent.speed = 1.6f;
    }

    private void TrackPlayerVelocity()
    {
        if (player == null || Time.deltaTime <= 0.0001f) return;
        Vector3 step = (player.position - lastPlayerSample) / Time.deltaTime;
        step.y = 0f;
        if (step.sqrMagnitude > 100f) step = Vector3.zero; // teleport, not walking
        playerVelocity = Vector3.Lerp(playerVelocity, step, 1f - Mathf.Exp(-Time.deltaTime * 6f));
        lastPlayerSample = player.position;
    }

    private float UpdateStuck(float remaining)
    {
        if (Time.time < nextProgressCheck) return stuckFor;
        nextProgressCheck = Time.time + 0.5f;
        bool shouldMove = agent.hasPath && !agent.isStopped && !agent.pathPending && remaining > agent.stoppingDistance + 0.5f;
        float travelled = Vector3.Distance(transform.position, lastProgressPosition);
        lastProgressPosition = transform.position;
        stuckFor = shouldMove && travelled < 0.15f ? stuckFor + 0.5f : 0f;
        return stuckFor;
    }

    // Turn to face where the guide is actually walking, quickly enough that
    // it never slides sideways or backwards through a corner.
    private void FaceTravel()
    {
        Vector3 travel = agent.velocity.sqrMagnitude > 0.04f ? agent.velocity : agent.desiredVelocity;
        travel.y = 0f;
        if (travel.sqrMagnitude < 0.04f) return;
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(travel), 1f - Mathf.Exp(-Time.deltaTime * 9f));
    }

    private void FacePlayer(float rate)
    {
        if (player == null || rate <= 0f) return;
        Vector3 direction = player.position - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude < .25f) return;
        Quaternion goal = Quaternion.LookRotation(direction);
        // Leave small angles alone so the idle guide does not twitch.
        if (Quaternion.Angle(transform.rotation, goal) < 12f) return;
        transform.rotation = Quaternion.Slerp(transform.rotation, goal, 1f - Mathf.Exp(-Time.deltaTime * rate));
    }

    private bool RecoverToNavMesh()
    {
        if (agent == null) return false;
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name.StartsWith("Home")) return false;
        if (agent.enabled && agent.isOnNavMesh) return true;
        if (!NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 6f, agent.areaMask)) return false;
        // Authored guides start disabled so scene deserialization cannot register
        // them before the baked/runtime NavMesh is present. Enable at a valid point.
        if (!agent.enabled)
        {
            transform.position = hit.position;
            agent.enabled = true;
        }
        return agent.Warp(hit.position);
    }

    public bool TryNavigateToNamedTarget(string targetName)
    {
        if (agent == null || !agent.enabled || string.IsNullOrWhiteSpace(targetName))
            return false;
        // Scene-authored agents can load a little above or beside the baked
        // navigation surface. Snap them onto the nearest walkable point before
        // issuing a destination, otherwise the request silently does nothing.
        if (!agent.isOnNavMesh && NavMesh.SamplePosition(transform.position, out NavMeshHit startHit, 4f, NavMesh.AllAreas))
            agent.Warp(startHit.position);
        if (!agent.isOnNavMesh)
            return false;
        foreach (ObjectMetadata item in FindObjectsByType<ObjectMetadata>(FindObjectsInactive.Exclude))
        {
            if (!item.isActiveAndEnabled || !item.isInteractable) continue;
            if (item.GetDisplayName().IndexOf(targetName, System.StringComparison.OrdinalIgnoreCase) < 0 &&
                targetName.IndexOf(item.GetDisplayName(), System.StringComparison.OrdinalIgnoreCase) < 0) continue;
            Vector3 towardLearner = player != null ? player.position - item.transform.position : transform.position - item.transform.position;
            towardLearner.y = 0f;
            if (towardLearner.sqrMagnitude < 0.05f) towardLearner = Vector3.back;
            towardLearner.Normalize();
            Vector3 screenRight = Camera.main != null ? Camera.main.transform.right : Vector3.Cross(towardLearner, Vector3.up);
            screenRight.y = 0f;
            if (screenRight.sqrMagnitude < 0.05f) screenRight = Vector3.Cross(towardLearner, Vector3.up);
            screenRight.Normalize();
            // Bring the guide into the learner's clear aisle beside the model.
            // A point based on the exhibit itself can land on the far side of
            // classroom desks, leaving the guide hidden behind the plinth.
            Vector3 guideStandPoint;
            if (item.scenario == "museum" || item.scenario == "classroom" || item.scenario == "ancient_rome")
                guideStandPoint = item.transform.position + towardLearner * 3.4f - screenRight * 0.9f;
            else if (player != null)
            {
                Vector3 facing = player.forward;
                facing.y = 0f;
                if (facing.sqrMagnitude < 0.05f) facing = -towardLearner;
                facing.Normalize();
                Vector3 learnerRight = player.right;
                learnerRight.y = 0f;
                if (learnerRight.sqrMagnitude < 0.05f) learnerRight = screenRight;
                learnerRight.Normalize();
                guideStandPoint = player.position + facing * 1.2f - learnerRight * 5.4f;
            }
            else guideStandPoint = item.transform.position + towardLearner * 3.8f + screenRight * 4.0f;

            if (NavMesh.SamplePosition(guideStandPoint, out NavMeshHit hit, 2.5f, NavMesh.AllAreas))
            {
                ClassroomWaypointNavigator waypointNavigator = GetComponent<ClassroomWaypointNavigator>();
                if (waypointNavigator != null) waypointNavigator.StopNavigation();
                agent.stoppingDistance = arrivalDistance;
                agent.isStopped = false;
                requestedLookTarget = item.transform;
                holdAtRequestedTargetUntil = 0f;
                stuckFor = 0f;
                if (!agent.SetDestination(hit.position)) return false;
                navigatingToRequestedTarget = true;
                nextRepath = Time.time + repathInterval;
                return true;
            }
        }
        return false;
    }

    private void FaceRequestedTarget()
    {
        if (requestedLookTarget == null) return;
        Vector3 direction = requestedLookTarget.position - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude > 0.05f) transform.rotation = Quaternion.LookRotation(direction);
        requestedLookTarget = null;
        followTargetValid = false;
    }
}
