using System;
using UnityEngine;
using UnityEngine.AI;

/// <summary>Small believable idle, conversation, work and wander loops for ambient people.</summary>
public sealed class AmbientNpcRoutine : MonoBehaviour
{
    private Animator animator;
    private NavMeshAgent agent;
    private Transform head;
    private Transform leftArm;
    private Transform rightArm;
    private Transform leftLeg;
    private Transform rightLeg;
    private Quaternion headRest;
    private Quaternion leftArmRest;
    private Quaternion rightArmRest;
    private Quaternion leftLegRest;
    private Quaternion rightLegRest;
    private System.Random random;
    private Vector3 home;
    private float wanderRadius;
    private float nextDecision;
    private float nextNavMeshRecovery;
    private float actionUntil;
    private float phase;
    private bool isCafeGuest;
    private bool isBarista;
    private bool canWander;
    private bool allowSeated;
    private string activeClip;
    private string activity = "idle";
    // Café guests take turns going up to the counter; one at a time, every so often.
    private static float counterFreeAt;
    private static bool counterWarned;
    private int orderStage;
    private float orderStageUntil;
    private Vector3 counterPoint;
    private AmbientNpcRoutine baristaRoutine;
    private Transform baristaTransform;
    private float nextCall;
    private TMPro.TextMeshPro caption;
    private float captionUntil;
    private static readonly string[] CafeOrders =
    {
        "A flat white, please.", "Could I get a mint tea?", "One croissant and a latte, thanks.",
        "An iced coffee to take away.", "A hot chocolate, please.", "Just an espresso, thank you."
    };
    private static readonly string[] BaristaReplies = { "Coming right up!", "Sure, two minutes.", "Lovely choice.", "Anything else?" };
    private static readonly string[] VendorCalls =
    {
        "Fresh figs! Sweet as honey!", "Olive oil from Campania!", "Bread, still warm!", "Fine wool, best price in Rome!",
        "Amphorae! Strong and sealed!", "Garum! The real thing!"
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetQueue() { counterFreeAt = 0f; counterWarned = false; }

    // Busy only while really serving someone or talking with the visitor, not during idle tidying.
    private float servingUntil;
    private bool orderLogged;
    public bool Busy => Time.time < servingUntil;

    public void Configure(string role, bool wander, float radius, int seed)
    {
        string normalized = (role ?? string.Empty).ToLowerInvariant();
        isCafeGuest = normalized.Contains("guest") || normalized.Contains("citizen");
        isBarista = normalized.Contains("barista") || normalized.Contains("seller") || normalized.Contains("vendor") || normalized.Contains("merchant");
        canWander = wander;
        allowSeated = normalized.Contains("cafe guest") && !wander;
        wanderRadius = Mathf.Max(0.6f, radius);
        random = new System.Random(seed);
        home = transform.position;
        animator = GetComponentInChildren<Animator>();
        KeepAnimationOnVisualRoot();
        agent = GetComponent<NavMeshAgent>();
        CacheBones();
        TryRegisterOnNavMesh();
        nextDecision = Time.time + RandomRange(0.5f, 2.5f);
        nextCall = Time.time + RandomRange(4f, 12f);
        // The first guest heads to the counter soon after the visitor arrives.
        if (isCafeGuest && canWander && counterFreeAt <= 0f) counterFreeAt = Time.time + RandomRange(6f, 10f);
    }

    public void ReactToConversation(float seconds=4.2f)
    {
        if (orderStage != 0) EndOrder();
        activity = "talk";
        actionUntil = Mathf.Max(actionUntil,Time.time+Mathf.Clamp(seconds,.8f,90f));
        servingUntil = actionUntil;
        nextDecision = actionUntil;
        if(agent!=null&&agent.enabled&&agent.isOnNavMesh)agent.isStopped=true;
        TryPlay(isBarista ? new[] { "talk", "wave", "gesture", "idle" } : new[] { "talk", "wave", "gesture", "sit", "idle" });
        Transform player = FindAnyObjectByType<CafeWalkController>()?.transform;
        if (player != null) StartCoroutine(FacePlayerBriefly(player));
    }

    public void HoldConversation(){if(activity=="talk"){actionUntil=Mathf.Max(actionUntil,Time.time+.3f);nextDecision=actionUntil;}}

    public void ReactToOrder(bool ready = false)
    {
        activity = ready ? "serve" : "work";
        actionUntil = Time.time + (ready ? 3.2f : 5f);
        servingUntil = actionUntil;
        nextDecision = actionUntil;
        TryPlay(ready ? new[] { "serve", "work", "gesture", "talk", "idle" } : new[] { "work", "serve", "gesture", "talk", "idle" });
    }

    private void Awake()
    {
        animator = GetComponentInChildren<Animator>();
        KeepAnimationOnVisualRoot();
        agent = GetComponent<NavMeshAgent>();
        home = transform.position;
        random ??= new System.Random(gameObject.name.GetHashCode() ^ transform.position.GetHashCode());
        CacheBones();
    }

    private void Update()
    {
        phase += Time.deltaTime;
        if(agent!=null&&agent.enabled&&agent.isOnNavMesh&&agent.isStopped&&Time.time>=actionUntil)agent.isStopped=false;
        if (canWander && agent != null && agent.enabled && !agent.isOnNavMesh && Time.time >= nextNavMeshRecovery)
        {
            nextNavMeshRecovery = Time.time + 0.75f;
            TryRegisterOnNavMesh();
        }
        UpdateCaption();
        if (orderStage != 0 && UpdateOrder()) { AnimateProceduralFallback(); return; }
        if (isBarista && !isCafeGuest && Time.time >= nextCall) CallOut();
        bool walking = false;
        if (agent != null && agent.enabled && agent.isOnNavMesh)
        {
            walking = agent.velocity.sqrMagnitude > 0.05f;
            if (walking && IsWalkingIntoViewer())
            {
                // Stop short of the visitor instead of walking through the camera.
                agent.ResetPath();
                walking = false;
                activity = "look";
                TryPlay(new[] { "look", "idle" });
                nextDecision = Time.time + RandomRange(1.2f, 2.4f);
            }
            if (walking) TryPlay(new[] { "walk", "walk forward", "idle" });
            else if (Time.time >= nextDecision && Time.time >= actionUntil) ChooseActivity();
        }
        else if (Time.time >= nextDecision && Time.time >= actionUntil) ChooseActivity();
        // Match the walk cycle to the agent's real speed so feet do not slide.
        if (animator != null) animator.speed = walking ? Mathf.Clamp(agent.velocity.magnitude / 1.35f, 0.65f, 1.35f) : 1f;

        AnimateProceduralFallback();
    }

    private void ChooseActivity()
    {
        nextDecision = Time.time + RandomRange(3.4f, 7.2f);
        if (isCafeGuest)
        {
            if (canWander && Time.time >= counterFreeAt && random.NextDouble() < .45 && StartOrder()) return;
            int choice = random.Next(0, 4);
            if (choice == 0) { activity = "eat"; TryPlay(new[] { "eat", "drink", "sit", "idle" }); }
            else if (choice == 1) { activity = "look"; TryPlay(new[] { "look", "sit", "idle" }); }
            else if (choice == 2) { activity = "sit"; TryPlay(new[] { "sit", "look", "idle" }); }
            else { activity = "idle"; TryPlay(new[] { "idle", "sit" }); }
            actionUntil = Time.time + RandomRange(2f, 3.4f);
        }
        else if (isBarista)
        {
            int choice = random.Next(0, 3);
            activity = choice == 0 ? "work" : "idle";
            TryPlay(choice == 0 ? new[] { "work", "serve", "idle" } : choice == 1 ? new[] { "look", "idle" } : new[] { "idle", "work" });
            actionUntil = Time.time + RandomRange(2f, 3.2f);
            if (canWander && random.NextDouble() < 0.3) WalkToNearbyPoint();
        }
        else
        {
            int choice = random.Next(0, 3);
            if (choice == 0 && canWander && WalkToNearbyPoint()) return;
            activity = choice == 1 ? "look" : "idle";
            TryPlay(choice == 1 ? new[] { "look", "idle" } : new[] { "idle", "look" });
            actionUntil = Time.time + RandomRange(2f, 3f);
        }
    }

    private Transform viewer;

    private float PlanarDistanceToViewer(Vector3 position)
    {
        if (viewer == null && Camera.main != null) viewer = Camera.main.transform;
        if (viewer == null) return float.MaxValue;
        Vector3 offset = viewer.position - position; offset.y = 0f;
        return offset.magnitude;
    }

    private bool IsWalkingIntoViewer()
    {
        if (PlanarDistanceToViewer(transform.position) > 1.6f) return false;
        Vector3 toViewer = viewer.position - transform.position; toViewer.y = 0f;
        return Vector3.Dot(agent.velocity, toViewer) > 0f;
    }

    private bool WalkToNearbyPoint()
    {
        if (agent == null || !agent.enabled || !agent.isOnNavMesh) return false;
        Vector2 offset = UnityEngine.Random.insideUnitCircle * wanderRadius;
        Vector3 candidate = home + new Vector3(offset.x, 0f, offset.y);
        if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 1.8f, NavMesh.AllAreas)) return false;
        if (Vector3.Distance(home, hit.position) > wanderRadius + 1.8f) return false;
        // Never stroll to a spot beside the visitor: the camera is their eyes.
        if (PlanarDistanceToViewer(hit.position) < 2.6f) return false;
        TryPlay(new[] { "walk", "walk forward", "idle" });
        return agent.SetDestination(hit.position);
    }

    // ---- Café counter visits ----

    private bool StartOrder()
    {
        if (agent == null || !agent.enabled || !agent.isOnNavMesh) { NoteOrder("not on the walking area"); return false; }
        var chef = GameObject.Find("Cafe_Chef");
        if (chef == null) { NoteOrder("no barista"); return false; }
        baristaTransform = chef.transform;
        baristaRoutine = chef.GetComponent<AmbientNpcRoutine>();
        // Leave the barista alone while the visitor is talking or being served.
        if (baristaRoutine != null && baristaRoutine.Busy) { NoteOrder("barista busy"); counterFreeAt = Time.time + 8f; return false; }
        // The barista faces the customers across the counter: stand on that side, never behind it.
        Vector3 front = baristaTransform.position + baristaTransform.forward * 1.8f;
        if (!NavMesh.SamplePosition(front, out NavMeshHit hit, 1.2f, NavMesh.AllAreas) ||
            Vector3.Dot(hit.position - baristaTransform.position, baristaTransform.forward) < 1f)
        {
            if (!counterWarned) { counterWarned = true; Debug.Log("[Cafe queue] no walkable spot in front of the counter"); }
            counterFreeAt = Time.time + 30f;
            return false;
        }
        if (PlanarDistanceToViewer(hit.position) < 1.3f) { NoteOrder("visitor at the counter"); counterFreeAt = Time.time + 6f; return false; }
        counterPoint = hit.position;
        if (!agent.SetDestination(counterPoint)) { NoteOrder("no route"); return false; }
        agent.isStopped = false;
        orderStage = 1;
        orderStageUntil = Time.time + 25f;
        counterFreeAt = Time.time + 60f;
        activity = "queue";
        TryPlay(new[] { "walk", "walk forward", "idle" });
        Debug.Log("[Cafe queue] " + name + " heads to the counter (" + Vector3.Distance(transform.position, counterPoint).ToString("0.0") + " m)");
        return true;
    }

    /// <summary>Walk up, order, wait, walk back. Returns true while it owns the body.</summary>
    private bool UpdateOrder()
    {
        if (agent == null || !agent.enabled || !agent.isOnNavMesh) { EndOrder(); return false; }
        if (animator != null) animator.speed = agent.velocity.sqrMagnitude > .05f ? Mathf.Clamp(agent.velocity.magnitude / 1.35f, .65f, 1.35f) : 1f;
        if (orderStage == 1)
        {
            bool arrived = !agent.pathPending && agent.remainingDistance <= Mathf.Max(.35f, agent.stoppingDistance + .1f);
            if (!arrived && Time.time < orderStageUntil)
            {
                if (agent.velocity.sqrMagnitude > .05f) TryPlay(new[] { "walk", "walk forward", "idle" });
                if (IsWalkingIntoViewer()) { agent.ResetPath(); EndOrder(); }
                return true;
            }
            if (!arrived) { Debug.Log("[Cafe queue] " + name + " gave up on the way, " + agent.remainingDistance.ToString("0.0") + " m short"); EndOrder(); return false; }
            agent.ResetPath();
            orderStage = 2;
            orderStageUntil = Time.time + 6.5f;
            activity = "talk";
            TryPlay(new[] { "talk", "gesture", "idle" });
            Say(CafeOrders[random.Next(CafeOrders.Length)], 3f);
            Debug.Log("[Cafe queue] " + name + " ordered at the counter");
            baristaRoutine?.ReactToOrder();
            if (baristaRoutine != null) baristaRoutine.StartCoroutine(baristaRoutine.ReplyLater(1.8f));
            return true;
        }
        if (orderStage == 2)
        {
            if (baristaTransform != null)
            {
                Vector3 look = baristaTransform.position - transform.position; look.y = 0f;
                if (look.sqrMagnitude > .01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), Time.deltaTime * 4f);
            }
            if (Time.time < orderStageUntil) return true;
            orderStage = 3;
            orderStageUntil = Time.time + 25f;
            agent.SetDestination(home);
            TryPlay(new[] { "walk", "walk forward", "idle" });
            return true;
        }
        bool back = !agent.pathPending && agent.remainingDistance <= Mathf.Max(.35f, agent.stoppingDistance + .1f);
        if (!back && Time.time < orderStageUntil) { if (IsWalkingIntoViewer()) agent.ResetPath(); return true; }
        EndOrder();
        activity = "eat";
        TryPlay(new[] { "drink", "eat", "idle" });
        actionUntil = Time.time + RandomRange(5f, 8f);
        nextDecision = actionUntil;
        return false;
    }

    private void NoteOrder(string reason)
    {
        if (orderLogged) return;
        orderLogged = true;
        Debug.Log("[Cafe queue] " + name + " cannot order: " + reason);
    }

    private void EndOrder()
    {
        orderStage = 0;
        counterFreeAt = Mathf.Min(counterFreeAt, Time.time + RandomRange(28f, 45f));
    }

    private System.Collections.IEnumerator ReplyLater(float delay)
    {
        yield return new WaitForSeconds(delay);
        Say(BaristaReplies[random.Next(BaristaReplies.Length)], 2.4f);
    }

    /// <summary>Market sellers call out their goods now and then when the visitor is nearby.</summary>
    private void CallOut()
    {
        nextCall = Time.time + RandomRange(9f, 18f);
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "HistoricalPlace") return;
        float distance = PlanarDistanceToViewer(transform.position);
        if (distance > 11f || distance < 1.2f || activity == "talk") return;
        Say(VendorCalls[random.Next(VendorCalls.Length)], 2.8f);
        TryPlay(new[] { "wave", "gesture", "talk", "idle" });
        actionUntil = Time.time + 2.2f;
    }

    /// <summary>A short line floating over the person, readable but quiet.</summary>
    private void Say(string line, float seconds)
    {
        if (caption == null)
        {
            var go = new GameObject("Spoken line");
            go.transform.SetParent(transform, false);
            caption = go.AddComponent<TMPro.TextMeshPro>();
            caption.font = LumenUiStyle.Font;
            caption.fontSize = 2.2f;
            caption.alignment = TMPro.TextAlignmentOptions.Center;
            caption.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            caption.color = new Color(.97f, .97f, .97f, 1f);
            caption.richText = true;
            caption.rectTransform.sizeDelta = new Vector2(4f, .5f);
        }
        Transform top = head != null ? head : transform;
        caption.transform.position = top.position + Vector3.up * (head != null ? .42f : 2.1f);
        caption.text = "<mark=#0E0E10C8 padding=\"18,18,8,8\">" + line + "</mark>";
        caption.gameObject.SetActive(true);
        caption.alpha = 0f;
        captionUntil = Time.time + seconds;
    }

    private void UpdateCaption()
    {
        if (caption == null || !caption.gameObject.activeSelf) return;
        bool show = Time.time < captionUntil;
        caption.alpha = Mathf.MoveTowards(caption.alpha, show ? 1f : 0f, Time.deltaTime * 4f);
        if (!show && caption.alpha <= 0f) { caption.gameObject.SetActive(false); return; }
        if (head != null) caption.transform.position = Vector3.Lerp(caption.transform.position, head.position + Vector3.up * .42f, Time.deltaTime * 8f);
        if (viewer == null && Camera.main != null) viewer = Camera.main.transform;
        if (viewer != null) caption.transform.rotation = Quaternion.LookRotation(caption.transform.position - viewer.position, Vector3.up);
    }

    private void TryRegisterOnNavMesh()
    {
        if (!canWander) return;
        if (agent != null)
        {
            if (agent.enabled && !agent.isOnNavMesh && NavMesh.SamplePosition(transform.position, out NavMeshHit existingHit, 4f, agent.areaMask))
                agent.Warp(existingHit.position);
            return;
        }
        if (!NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 2.2f, NavMesh.AllAreas)) return;
        agent = gameObject.AddComponent<NavMeshAgent>();
        agent.radius = 0.25f;
        agent.height = 1.7f;
        agent.baseOffset = 0f;
        agent.updatePosition = true;
        agent.updateRotation = true;
        agent.updateUpAxis = true;
        agent.speed = RandomRange(0.95f, 1.4f);
        agent.acceleration = 6f;
        agent.angularSpeed = 300f;
        agent.stoppingDistance = 0.22f;
        agent.autoBraking = true;
        agent.obstacleAvoidanceType = ObstacleAvoidanceType.MedQualityObstacleAvoidance;
        agent.Warp(hit.position);
    }

    private void TryPlay(string[] keywords)
    {
        if (animator == null || animator.runtimeAnimatorController == null || animator.avatar == null || !animator.avatar.isHuman) return;
        AnimationClip[] clips = animator.runtimeAnimatorController.animationClips;
        foreach (string keyword in keywords)
        {
            AnimationClip bestClip = null;
            int bestScore = -1;

            foreach (AnimationClip clip in clips)
            {
                if (clip == null) continue;
                string lower = clip.name.ToLowerInvariant();
                // Never play swimming or combat animations during ambient routine
                if (lower.Contains("swim") || lower.Contains("death") || lower.Contains("pistol") || lower.Contains("sword") || lower.Contains("spell"))
                    continue;
                if(!allowSeated&&(lower.Contains("sit")||lower.Contains("crouch")))continue;

                int score = -1;
                if (lower.EndsWith(keyword + "_loop") || lower.EndsWith("|" + keyword + "_loop"))
                    score = 100;
                else if (lower.EndsWith(keyword) || lower.EndsWith("|" + keyword))
                    score = 90;
                else if (lower.Contains(keyword) && lower.Contains("loop"))
                    score = 70;
                else if (lower.Contains(keyword) && !lower.Contains("enter") && !lower.Contains("exit"))
                    score = 50;
                else if (lower.Contains(keyword))
                    score = 20;

                if (score > bestScore)
                {
                    bestScore = score;
                    bestClip = clip;
                }
            }

            if (bestClip == null) continue;
            if (activeClip == bestClip.name) return;
            activeClip = bestClip.name;
            animator.CrossFadeInFixedTime(bestClip.name, 0.24f, 0, 0f);
            return;
        }
    }

    private void KeepAnimationOnVisualRoot()
    {
        foreach (Animator visualAnimator in GetComponentsInChildren<Animator>(true))
            if (visualAnimator != null) visualAnimator.applyRootMotion = false;
    }

    private void CacheBones()
    {
        if (animator != null && animator.avatar != null && animator.avatar.isHuman)
        {
            head = animator.GetBoneTransform(HumanBodyBones.Head);
            leftArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            rightArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            leftLeg = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            rightLeg = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
        }
        head ??= FindChild("head");
        leftArm ??= FindChild("left_arm", "arm_l", "arm left", "leftarm");
        rightArm ??= FindChild("right_arm", "arm_r", "arm right", "rightarm");
        leftLeg ??= FindChild("left_leg", "leg_l", "leg left", "leftleg");
        rightLeg ??= FindChild("right_leg", "leg_r", "leg right", "rightleg");
        headRest = head != null ? head.localRotation : Quaternion.identity;
        leftArmRest = leftArm != null ? leftArm.localRotation : Quaternion.identity;
        rightArmRest = rightArm != null ? rightArm.localRotation : Quaternion.identity;
        leftLegRest = leftLeg != null ? leftLeg.localRotation : Quaternion.identity;
        rightLegRest = rightLeg != null ? rightLeg.localRotation : Quaternion.identity;
    }

    private Transform FindChild(params string[] names)
    {
        foreach (Transform child in GetComponentsInChildren<Transform>(true))
        foreach (string name in names)
            if (child.name.Replace(" ", "_").Equals(name.Replace(" ", "_"), StringComparison.OrdinalIgnoreCase)) return child;
        return null;
    }

    private void AnimateProceduralFallback()
    {
        if (animator != null && animator.avatar != null && animator.avatar.isHuman && animator.runtimeAnimatorController != null) return;
        bool speaking = Time.time < actionUntil;
        float stride = agent != null && agent.enabled && agent.isOnNavMesh && agent.velocity.sqrMagnitude > 0.05f ? Mathf.Sin(phase * 8f) * 24f : 0f;
        float gesture = speaking ? Mathf.Sin(phase * 4.3f) * 10f + 17f : Mathf.Sin(phase * 1.8f) * 2.5f;
        if (head != null) head.localRotation = headRest * Quaternion.Euler(Mathf.Sin(phase * 1.4f) * 2.5f, 0f, 0f);
        float leftGesture = activity == "eat" && speaking ? -58f + Mathf.Sin(phase * 3.8f) * 5f : gesture * 0.6f;
        float rightGesture = activity == "work" && speaking ? -37f + Mathf.Sin(phase * 4f) * 8f : -gesture;
        if (leftArm != null) leftArm.localRotation = leftArmRest * Quaternion.Euler(stride, 0f, leftGesture);
        if (rightArm != null) rightArm.localRotation = rightArmRest * Quaternion.Euler(-stride, 0f, rightGesture);
        if (leftLeg != null) leftLeg.localRotation = leftLegRest * Quaternion.Euler(stride, 0f, 0f);
        if (rightLeg != null) rightLeg.localRotation = rightLegRest * Quaternion.Euler(-stride, 0f, 0f);
    }

    private System.Collections.IEnumerator FacePlayerBriefly(Transform player)
    {
        float stop = Time.time + 0.7f;
        while (player != null && Time.time < stop)
        {
            Vector3 direction = player.position - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.03f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), Time.deltaTime * 5f);
            yield return null;
        }
    }

    private float RandomRange(float min, float max) => random == null ? UnityEngine.Random.Range(min, max) : min + (float)random.NextDouble() * (max - min);
}
