using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>Retargeted locomotion and conversational gestures; navigation owns the root transform.</summary>
public sealed class AgentAnimator : MonoBehaviour
{
    [SerializeField] private Animator animator;
    [SerializeField] private Renderer[] emotionRenderers;
    [SerializeField] private Light statusLight;
    [SerializeField] private NavMeshAgent navigationAgent;
    private readonly Dictionary<string, int> states = new Dictionary<string, int>();
    private Transform head;
    private Transform viewer;
    private CharacterFacialAnimation face;
    private Quaternion headRest;
    private Vector3 previousPosition;
    private string activeAction = "idle";
    private float actionUntil;
    private float speakingUntil;
    private float nextViewerLookup;
    private float speed;
    private float gazeYaw;
    private float gazePitch;
    private int activeState;
    private bool hasSpeed;
    private bool hasMotionSpeed;
    private bool hasGrounded;
    private bool listening;
    private bool human;
    private AudioSource speech;
    private AmbientNpcRoutine ambientRoutine;
    // Conversational body language layered on top of the clips.
    private Transform chest, leftForearm, rightForearm, leftHand, rightHand, leftUpperArm, rightUpperArm;
    private Transform leftEye, rightEye;
    private Quaternion leftEyeRest, rightEyeRest;
    private float previousBeat, leftPulse, rightPulse, nodPulse;
    private bool nextBeatLeft;
    private float nextSaccade, saccadeYaw, saccadePitch, eyeYaw, eyePitch;
    private float glanceUntil, glanceYaw, glancePitch;
    private float nextListenNod, listenNodStarted = -10f;
    private float talkBlend, phase;

    private void Awake() { RefreshVisual(); }

    public void RefreshVisual()
    {
        Transform visual=transform.Find("LumenGuideVisual")??transform.Find("NpcAssetVisual")??transform.Find("CitizenVisual");
        animator = visual!=null?visual.GetComponentInChildren<Animator>():GetComponentInChildren<Animator>();
        ambientRoutine=GetComponent<AmbientNpcRoutine>();
        navigationAgent = GetComponent<NavMeshAgent>();
        previousPosition = transform.position;
        states.Clear();
        activeState = 0;
        head = null;
        human = animator != null && animator.avatar != null && animator.avatar.isHuman && animator.avatar.isValid;
        hasSpeed = hasMotionSpeed = hasGrounded = false;
        if (animator != null)
        {
            animator.applyRootMotion = false;
            if (human)
            {
                RuntimeAnimatorController controller = Resources.Load<RuntimeAnimatorController>("LumenPeople/QuaterniusHumanoid");
                if (controller != null) animator.runtimeAnimatorController = controller;
                head = animator.GetBoneTransform(HumanBodyBones.Head);
            }
            if (animator.runtimeAnimatorController != null)
            {
                foreach (AnimatorControllerParameter parameter in animator.parameters)
                {
                    if (parameter.name == "Speed" && parameter.type == AnimatorControllerParameterType.Float) hasSpeed = true;
                    if (parameter.name == "MotionSpeed" && parameter.type == AnimatorControllerParameterType.Float) hasMotionSpeed = true;
                    if (parameter.name == "Grounded" && parameter.type == AnimatorControllerParameterType.Bool) hasGrounded = true;
                }
                foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
                {
                    if (clip == null) continue;
                    string name = clip.name.ToLowerInvariant();
                    int hash = Animator.StringToHash(clip.name);
                    if (name.EndsWith("|idle_loop")) states["idle"] = hash;
                    else if (name.EndsWith("|walk_loop")) states["walk"] = hash;
                    else if (name.EndsWith("|jog_fwd_loop")) states["jog"] = hash;
                    else if (name.EndsWith("|idle_talking_loop")) states["talk"] = hash;
                    else if (name.EndsWith("|interact")) states["point"] = hash;
                }
            }
        }
        if (head == null)
            foreach (Transform item in GetComponentsInChildren<Transform>())
                if (item.name.Equals("head", System.StringComparison.OrdinalIgnoreCase)) { head = item; break; }
        if (head != null) headRest = head.localRotation;
        chest = leftForearm = rightForearm = leftHand = rightHand = leftUpperArm = rightUpperArm = leftEye = rightEye = null;
        if (human)
        {
            chest = animator.GetBoneTransform(HumanBodyBones.UpperChest) ?? animator.GetBoneTransform(HumanBodyBones.Chest) ?? animator.GetBoneTransform(HumanBodyBones.Spine);
            leftUpperArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm); rightUpperArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            leftForearm = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm); rightForearm = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand); rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            leftEye = animator.GetBoneTransform(HumanBodyBones.LeftEye); rightEye = animator.GetBoneTransform(HumanBodyBones.RightEye);
        }
        if ((leftEye == null || rightEye == null) && head != null)
            foreach (Transform item in head.GetComponentsInChildren<Transform>())
            {
                string n = item.name.ToLowerInvariant().Replace(" ", "").Replace("_", "");
                if (leftEye == null && (n.EndsWith("leye") || n.EndsWith("lefteye") || n == "eyel" || n == "eyeleft")) leftEye = item;
                else if (rightEye == null && (n.EndsWith("reye") || n.EndsWith("righteye") || n == "eyer" || n == "eyeright")) rightEye = item;
            }
        if (leftEye != null) leftEyeRest = leftEye.localRotation;
        if (rightEye != null) rightEyeRest = rightEye.localRotation;
        phase = Random.Range(0f, 50f);
        nextSaccade = Time.unscaledTime + Random.Range(.4f, 1.6f);
        nextListenNod = Time.unscaledTime + Random.Range(1.5f, 3f);
        if (statusLight == null) statusLight = GetComponentInChildren<Light>();
        face = GetComponent<CharacterFacialAnimation>();
        if (face == null) face = gameObject.AddComponent<CharacterFacialAnimation>();
        face.RefreshVisual();
    }

    public void ApplyResponseTags(string action, string emotion)
    {
        ApplyEmotion(emotion);
        PlayAction(action);
    }

    public void ApplyEmotion(string emotion)
    {
        if (face != null) face.SetEmotion(emotion);
        if (statusLight == null) return;
        statusLight.color = (emotion ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "excited" => new Color(0.25f, 0.95f, 0.65f),
            "concerned" => new Color(1f, 0.58f, 0.32f),
            "thinking" => new Color(0.42f, 0.66f, 1f),
            "confident" => new Color(0.78f, 0.45f, 1f),
            _ => new Color(0.30f, 0.88f, 1f)
        };
    }

    public void PlayAction(string action)
    {
        activeAction = string.IsNullOrWhiteSpace(action) ? "idle" : action.Trim().ToLowerInvariant();
        actionUntil = Time.unscaledTime + (activeAction == "idle" || activeAction == "listen" ? 0.6f : 2.2f);
    }

    public void SetListening(bool value) { listening = value; }

    public void SpeakFor(float seconds)
    {
        speakingUntil = Time.unscaledTime + Mathf.Clamp(seconds, 0.8f, 90f);
        if(ambientRoutine!=null&&ambientRoutine.enabled)ambientRoutine.ReactToConversation(seconds);
    }

    public void BeginSpeech(AudioSource source,System.Func<float> nativeLevel=null)
    {
        speech = source;
        speakingUntil = 0f;
        listening = false;
        if (face != null) face.BeginSpeech(source,nativeLevel);
        if(ambientRoutine!=null&&ambientRoutine.enabled)ambientRoutine.ReactToConversation(source!=null&&source.clip!=null?source.clip.length:4.2f);
    }

    public void EndSpeech()
    {
        speech = null;
        speakingUntil = 0f;
        if (face != null) face.EndSpeech();
    }

    private void Update()
    {
        if (navigationAgent == null) navigationAgent = GetComponent<NavMeshAgent>();
        Vector3 delta = transform.position - previousPosition;
        delta.y = 0f;
        float measuredSpeed = navigationAgent != null && navigationAgent.enabled && navigationAgent.isOnNavMesh
            ? navigationAgent.velocity.magnitude : Time.deltaTime > 0.0001f ? delta.magnitude / Time.deltaTime : 0f;
        previousPosition = transform.position;
        speed = Mathf.Lerp(speed, Mathf.Min(measuredSpeed, 6f), 1f - Mathf.Exp(-Time.deltaTime * 10f));
        if(ambientRoutine!=null&&ambientRoutine.enabled){if(speech!=null&&speech.isPlaying)ambientRoutine.HoldConversation();return;} // Routine owns body clips; this component owns speech/face/gaze.
        if (animator == null || animator.runtimeAnimatorController == null) return;
        if (hasSpeed) animator.SetFloat("Speed", speed);
        if (hasMotionSpeed) animator.SetFloat("MotionSpeed", Mathf.Clamp01(speed / 1.4f));
        if (hasGrounded) animator.SetBool("Grounded", true);
        if (hasSpeed) return;

        bool talking = speech != null ? speech.isPlaying : Time.unscaledTime < speakingUntil;
        bool gesturing = Time.unscaledTime < actionUntil && activeAction != "idle" && activeAction != "listen";
        // Separate start and stop thresholds so a guide easing to a halt does
        // not flicker between the walk and idle clips.
        bool wasJog = activeState != 0 && states.TryGetValue("jog", out int jogState) && activeState == jogState;
        bool wasWalk = activeState != 0 && states.TryGetValue("walk", out int walkState) && activeState == walkState;
        bool jog = states.ContainsKey("jog") && speed > (wasJog ? 2.05f : 2.6f);
        bool walk = speed > (wasWalk || wasJog ? 0.12f : 0.3f);
        string desired = jog ? "jog" : walk ? "walk" : talking || gesturing ? "talk" : "idle";
        if (speed <= 0.16f && Time.unscaledTime < actionUntil &&
            (activeAction == "point" || activeAction == "show_model" || activeAction == "show_catalog")) desired = "point";
        // Match the stride to the actual ground speed so feet do not slide.
        animator.speed = desired == "walk" ? Mathf.Clamp(speed / 1.35f, 0.8f, 1.35f) : desired == "jog" ? Mathf.Clamp(speed / 3.1f, 0.8f, 1.35f) : 1f;
        if (!states.TryGetValue(desired, out int state) && !states.TryGetValue("idle", out state)) return;
        if (state == activeState || !animator.HasState(0, state)) return;
        activeState = state;
        animator.CrossFadeInFixedTime(state, desired == "walk" || desired == "jog" ? 0.18f : 0.32f, 0, 0f);
    }

    private void LateUpdate()
    {
        if (head == null) return;
        if (viewer == null && Time.unscaledTime >= nextViewerLookup)
        {
            nextViewerLookup = Time.unscaledTime + 1f;
            if (Camera.main != null) viewer = Camera.main.transform;
        }
        float now = Time.unscaledTime, dt = Time.unscaledDeltaTime;
        bool talking = speech != null ? speech.isPlaying : now < speakingUntil;
        talkBlend = Mathf.MoveTowards(talkBlend, talking ? 1f : 0f, dt * 2.2f);
        float t = now + phase;

        // Stressed syllables from the voice drive nods and alternating hand beats,
        // so the body moves with the words rather than on a fixed sine.
        float beat = face != null ? face.Beat : 0f;
        float energy = face != null ? face.SpeechEnergy : 0f;
        if (talking && beat > previousBeat + .18f)
        {
            nodPulse = Mathf.Max(nodPulse, beat);
            if (Random.value < .7f) nextBeatLeft = !nextBeatLeft;
            if (nextBeatLeft) leftPulse = Mathf.Max(leftPulse, beat); else rightPulse = Mathf.Max(rightPulse, beat * .85f);
        }
        previousBeat = beat;
        nodPulse = Mathf.MoveTowards(nodPulse, 0f, dt * 3.2f);
        leftPulse = Mathf.MoveTowards(leftPulse, 0f, dt * 1.7f);
        rightPulse = Mathf.MoveTowards(rightPulse, 0f, dt * 1.7f);

        float nod = 0f;
        if (now < actionUntil && activeAction == "nod") nod = Mathf.Sin(now * 7f) * 5f;
        else if (talkBlend > 0f) nod = (nodPulse * nodPulse * 5.5f + Mathf.Sin(t * .71f) * 1.1f) * talkBlend;
        // While the visitor speaks the guide gives small, irregular listening nods.
        if (listening && !talking && now >= nextListenNod) { listenNodStarted = now; nextListenNod = now + Random.Range(2.6f, 5.5f); }
        float listenNod = now - listenNodStarted < .7f ? Mathf.Sin((now - listenNodStarted) / .7f * Mathf.PI) * 4f : 0f;
        // A slow conversational drift of the head and upper body so nobody stands frozen.
        float driftYaw = (Mathf.Sin(t * .53f) * 3.2f + Mathf.Sin(t * 1.31f) * 1.1f) * (.35f + .65f * talkBlend);
        float driftRoll = Mathf.Sin(t * .43f) * (1f + 1.4f * talkBlend);

        float yaw = 0f;
        float pitch = 0f;
        float gazeStep = 1f - Mathf.Exp(-dt * 5f);
        bool facingViewer = false;
        Vector3 toViewer = Vector3.zero;
        if (viewer != null && speed < 0.18f)
        {
            toViewer = viewer.position - head.position;
            Vector3 direction = transform.InverseTransformDirection(toViewer);
            float distance = direction.magnitude;
            if (distance < 6f && direction.z > 0f)
            {
                facingViewer = true;
                yaw = Mathf.Clamp(Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg, -28f, 28f) * (listening ? 0.9f : 0.65f);
                pitch = -Mathf.Clamp(Mathf.Atan2(direction.y, new Vector2(direction.x, direction.z).magnitude) * Mathf.Rad2Deg, -15f, 15f);
            }
        }
        // Humanoid Animator writes a fresh base pose each frame; add small head motion without flattening limb animation.
        if(!human||animator==null||!animator.enabled||animator.runtimeAnimatorController==null)head.localRotation=headRest;
        // Ease the gaze so the head turns naturally instead of snapping at the 6 m edge.
        gazeYaw=Mathf.Lerp(gazeYaw,yaw,gazeStep);gazePitch=Mathf.Lerp(gazePitch,pitch,gazeStep);
        if (chest != null && speed < 0.2f)
            chest.rotation = Quaternion.AngleAxis(driftYaw * .45f + gazeYaw * .18f, transform.up) * Quaternion.AngleAxis(nod * .25f, transform.right) * chest.rotation;
        // Source head bones have different local axes. Apply gaze around the
        // companion's world axes rather than rolling a source-specific bone.
        float headYaw = gazeYaw + driftYaw * .6f;
        float headPitch = gazePitch + nod + listenNod;
        head.rotation=Quaternion.AngleAxis(headYaw,transform.up)*Quaternion.AngleAxis(headPitch,transform.right)*
            Quaternion.AngleAxis((listening?2.5f:0f)+driftRoll,transform.forward)*head.rotation;

        if (human && speed < 0.2f && talkBlend > 0f)
        {
            float lift = talkBlend * (3.5f + energy * 6f);
            Gesture(leftUpperArm, leftForearm, leftHand, lift + leftPulse * 16f + Mathf.Sin(t * 1.7f) * 2f, leftPulse * 5f);
            Gesture(rightUpperArm, rightForearm, rightHand, lift + rightPulse * 16f + Mathf.Sin(t * 1.9f + 1.3f) * 2f, rightPulse * 5f);
        }
        Eyes(now, talking, facingViewer, toViewer, headYaw, headPitch);
    }

    /// <summary>Flexes the elbow so the hand rises toward the listener, plus a little shoulder lift.</summary>
    private void Gesture(Transform upper, Transform fore, Transform hand, float elbow, float shoulder)
    {
        if (fore == null || hand == null) return;
        Vector3 up = transform.up, front = transform.forward;
        if (upper != null && shoulder > .01f)
        {
            Vector3 arm = (fore.position - upper.position).normalized;
            Vector3 axis = Vector3.Cross(arm, front);
            if (axis.sqrMagnitude > .01f) upper.rotation = Quaternion.AngleAxis(shoulder, axis.normalized) * upper.rotation;
        }
        Vector3 f = (hand.position - fore.position).normalized;
        Vector3 aim = Vector3.Cross(f, (front * .7f + up * .7f).normalized);
        if (aim.sqrMagnitude > .01f) fore.rotation = Quaternion.AngleAxis(Mathf.Clamp(elbow, -6f, 26f), aim.normalized) * fore.rotation;
    }

    /// <summary>Eyes lead the head: they hold on the visitor with tiny saccades, and glance aside while thinking.</summary>
    private void Eyes(float now, bool talking, bool facingViewer, Vector3 toViewer, float headYaw, float headPitch)
    {
        if (leftEye == null && rightEye == null) return;
        if (now >= nextSaccade)
        {
            float oldYaw = saccadeYaw;
            saccadeYaw = Random.Range(-2.6f, 2.6f); saccadePitch = Random.Range(-1.6f, 1.4f);
            nextSaccade = now + (talking ? Random.Range(.5f, 1.8f) : Random.Range(.9f, 2.8f));
            // Speakers look away briefly while forming a thought.
            if (talking && Random.value < .2f)
            {
                glanceUntil = now + Random.Range(.5f, 1.1f);
                glanceYaw = Random.value < .5f ? -9f : 9f; glancePitch = Random.Range(-5f, 3f);
                if (face != null) { face.BlinkSoon(); face.SetGazeDown(glancePitch < -2f ? .6f : 0f); }
            }
            else if (face != null && Mathf.Abs(saccadeYaw - oldYaw) > 4f) face.BlinkSoon();
        }
        bool glancing = now < glanceUntil;
        if (!glancing && face != null) face.SetGazeDown(0f);
        Vector3 headFacing = Quaternion.AngleAxis(headYaw, transform.up) * Quaternion.AngleAxis(headPitch, transform.right) * transform.forward;
        float wantYaw = saccadeYaw + (glancing ? glanceYaw : 0f), wantPitch = saccadePitch + (glancing ? glancePitch : 0f);
        if (facingViewer)
        {
            Vector3 local = Quaternion.Inverse(Quaternion.LookRotation(headFacing, transform.up)) * toViewer;
            wantYaw += Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
            wantPitch += -Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg;
        }
        wantYaw = Mathf.Clamp(wantYaw, -15f, 15f); wantPitch = Mathf.Clamp(wantPitch, -10f, 10f);
        // Saccades are fast; ease only a little so the eyes do not tremble.
        float step = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 22f);
        eyeYaw = Mathf.Lerp(eyeYaw, wantYaw, step); eyePitch = Mathf.Lerp(eyePitch, wantPitch, step);
        Vector3 headRight = Vector3.Cross(transform.up, headFacing).normalized;
        Quaternion turn = Quaternion.AngleAxis(eyeYaw, transform.up) * Quaternion.AngleAxis(eyePitch, headRight);
        if (leftEye != null) { leftEye.localRotation = leftEyeRest; leftEye.rotation = turn * leftEye.rotation; }
        if (rightEye != null) { rightEye.localRotation = rightEyeRest; rightEye.rotation = turn * rightEye.rotation; }
    }

    private void OnDisable() { EndSpeech(); }
}
