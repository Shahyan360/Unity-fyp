using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>Adds conversational café regulars and a small Roman street crowd at runtime.</summary>
public static class WorldCharacterCrowds
{
    private static readonly string[] RomanNames = { "Titus", "Quintus", "Servius", "Gnaeus", "Felix", "Sextus", "Tiberius", "Flavius", "Appius", "Manius", "Vibius", "Spurius", "Numerius", "Postumus" };
    // Each resident has a trade and a manner, so their answers differ from one another.
    private static readonly string[] Trades =
    {
        "a guard on watch near the arena, proud of his polished armour", "a baker who has been up since before dawn",
        "a stonemason working on a new temple, with dust on his hands", "a wine seller from the Aventine who loves to haggle",
        "a guard who keeps order in the market crowds", "a freedman who now runs his own small shop",
        "a retired soldier with stories from the frontier", "a scribe who writes letters for people who cannot",
        "a guard at the temple steps who speaks little but notices everything", "a potter who makes amphorae for oil and wine",
        "a dyer whose hands are stained purple and red", "a fishmonger from the docks on the Tiber",
        "a guard escorting a magistrate's messenger", "a farmer who brought figs and olives in from the countryside"
    };
    public static void Ensure(string sceneName)
    {
        if (sceneName == "Cafestore") EnsureCafePeople();
        else if (sceneName == "HistoricalPlace") EnsureRomanCrowd();
    }

    private static void EnsureCafePeople()
    {
        GameObject barista = GameObject.Find("Cafe_Chef");
        if (barista != null) SetupCafePerson(barista, "barista", false, 0f, 101);
        int guestIndex = 0;
        foreach (Transform guest in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
        {
            if (guest == null || !guest.name.StartsWith("CafeGuest_", System.StringComparison.OrdinalIgnoreCase)) continue;
            if (guest.parent != null && guest.parent.name.StartsWith("CafeGuest_", System.StringComparison.OrdinalIgnoreCase)) continue;
            bool wander = guestIndex % 3 == 1;
            SetupCafePerson(guest.gameObject, "cafe guest", wander, 1.15f, 200 + guestIndex);
            guestIndex++;
        }
    }

    private static void SetupCafePerson(GameObject person, string role, bool wander, float radius, int seed)
    {
        Transform visualRoot = person.transform.Find("NpcAssetVisual");
        if (visualRoot == null)
        {
            string resource = person.name.IndexOf("woman", System.StringComparison.OrdinalIgnoreCase) >= 0
                ? "ScenarioCharacters/Ada" : "ScenarioCharacters/Marcus";
            if(role=="barista")resource="ScenarioCharacters/Maya";
            GameObject prefab = Resources.Load<GameObject>(resource);
            if (prefab != null)
            {
                foreach (Renderer oldRenderer in person.GetComponentsInChildren<Renderer>(true))
                    if (oldRenderer.transform != person.transform) oldRenderer.enabled = false;
                foreach (Collider oldCollider in person.GetComponentsInChildren<Collider>(true))
                    if (oldCollider.transform != person.transform) oldCollider.enabled = false;
                GameObject visual = Object.Instantiate(prefab, person.transform, false);
                visual.name = "NpcAssetVisual";
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = Vector3.one;
                foreach (Collider collider in visual.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
                foreach (Rigidbody rb in visual.GetComponentsInChildren<Rigidbody>(true)) Object.Destroy(rb);
                foreach (CharacterController cc in visual.GetComponentsInChildren<CharacterController>(true)) cc.enabled = false;
                foreach (MonoBehaviour script in visual.GetComponentsInChildren<MonoBehaviour>(true))
                    script.enabled = false;
                foreach (Animator animator in visual.GetComponentsInChildren<Animator>(true))
                {
                    animator.enabled = true;
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                }
            }
        }

        AmbientNpcRoutine routine = person.GetComponent<AmbientNpcRoutine>();
        if (routine == null) routine = person.AddComponent<AmbientNpcRoutine>();
        routine.Configure(role, wander, radius, seed);
        var expression=person.GetComponent<AgentAnimator>();if(expression==null)expression=person.AddComponent<AgentAnimator>();else expression.RefreshVisual();

        // Keep these runtime-swapped humanoids' feet on the real floor instead of
        // sinking into it when their NavMesh/seat height differs from the deck.
        Transform npcVisual = person.transform.Find("NpcAssetVisual");
        if (npcVisual != null)
        {
            CharacterGrounding grounding = person.GetComponent<CharacterGrounding>();
            if (grounding == null) grounding = person.AddComponent<CharacterGrounding>();
            grounding.Initialize(npcVisual);
        }
    }

    private static void EnsureRomanCrowd()
    {
        if (GameObject.Find("AncientRome_CitizenCrowd") != null) return;
        GameObject crowd = new GameObject("AncientRome_CitizenCrowd");
        Transform market = FindMarker("Waypoint_west_market_clearance", "market");
        Transform forum = FindMarker("Waypoint_forum_entry", "Roman_Forum_Landmark", "forum");
        Transform arena = FindMarker("Colosseum_Landmark", "colosseum");
        Vector3 marketCenter = GroundPosition(market, new Vector3(-12f, 0f, 4f));
        Vector3 forumCenter = GroundPosition(forum, new Vector3(0f, 0f, 0f));
        Vector3 arenaCenter = GroundPosition(arena, new Vector3(12f, 0f, -10f));

        // Use actual imported humanoids; the old primitive tunic crowd is retired.
        SpawnImportedVisitor(crowd.transform, GroundPosition(null, marketCenter + new Vector3(1.8f, 0f, -1.6f)), 0, "market");
        SpawnImportedVisitor(crowd.transform, GroundPosition(null, forumCenter + new Vector3(-2.3f, 0f, 1.5f)), 1, "forum");
        SpawnImportedVisitor(crowd.transform, GroundPosition(null, arenaCenter + new Vector3(2.2f, 0f, 1.6f)), 2, "Colosseum");
        int citizenId=3;
        foreach (Vector3 position in new[]{new Vector3(-6f,0f,-22f),new Vector3(6f,0f,-23f),new Vector3(-20f,0f,3f),new Vector3(20f,0f,2f),new Vector3(-18f,0f,18f)})
            SpawnImportedVisitor(crowd.transform,GroundPosition(null,position),citizenId++,"city street");
        // A busier city: people on the temple steps, at the arena approach and along the market street.
        foreach (Vector3 position in new[]{new Vector3(-24f,0f,9.5f),new Vector3(24f,0f,9.5f),new Vector3(-5.5f,0f,-12.5f),new Vector3(5.5f,0f,-12.5f),new Vector3(-10f,0f,-17f),new Vector3(10f,0f,-18f)})
            SpawnImportedVisitor(crowd.transform,GroundPosition(null,position),citizenId++,position.z>5f?"temple":position.z>-14f?"Colosseum":"market");
    }

    // Romans dyed wool with madder, weld, woad and ochre; vary the tunics so
    // the street is not one beige crowd.
    private static readonly Color[] TunicDyes =
    {
        new Color(.70f, .26f, .22f), new Color(.46f, .52f, .30f), new Color(.80f, .62f, .30f),
        new Color(.32f, .44f, .64f), new Color(.52f, .32f, .48f), new Color(.86f, .82f, .72f)
    };
    private static readonly System.Collections.Generic.Dictionary<(Material, int), Material> dyed = new System.Collections.Generic.Dictionary<(Material, int), Material>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDyes() { dyed.Clear(); }

    private static void TintTunic(GameObject visual, int id)
    {
        int dye = (id * 5 + 2) % TunicDyes.Length;
        foreach (var skin in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (skin.GetComponent<TailoredClothingMesh>() == null) continue;
            var materials = skin.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < materials.Length; i++)
            {
                var source = materials[i];
                if (source == null || source.name.IndexOf("woven cloth", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (!dyed.TryGetValue((source, dye), out var tinted) || tinted == null)
                {
                    tinted = LumenRuntimeResources.Own(new Material(source) { name = source.name + " dyed " + dye });
                    tinted.color = TunicDyes[dye];
                    dyed[(source, dye)] = tinted;
                }
                materials[i] = tinted; changed = true;
            }
            if (changed) skin.sharedMaterials = materials;
        }
    }

    private static void SpawnImportedVisitor(Transform parent, Vector3 position, int id, string place)
    {
        // Soldiers, and townspeople in plain dyed tunics on both faces; only the guide wears the cloak.
        string style=id%4==0?"RomanGuard":id%4==2?"RomanWorker":"RomanCommoner";
        string resource = "ScenarioCharacters/"+CharacterWardrobe.Resource(style);
        GameObject prefab = Resources.Load<GameObject>(resource);
        if (prefab == null) return;

        GameObject visitor = new GameObject("RomanCitizen_" + id.ToString("00"));
        visitor.transform.SetParent(parent, true);
        visitor.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, (id * 137) % 360, 0f));
        GameObject visual = Object.Instantiate(prefab, visitor.transform, false);
        visual.name = "Imported Quaternius Humanoid";
        visual.transform.localPosition = Vector3.zero;
        visual.transform.localRotation = Quaternion.identity;
        visual.transform.localScale = Vector3.one;
        foreach (Collider collider in visual.GetComponentsInChildren<Collider>(true)) Object.Destroy(collider);
        foreach (MonoBehaviour behaviour in visual.GetComponentsInChildren<MonoBehaviour>(true))
            behaviour.enabled = false;
        foreach (Animator animator in visual.GetComponentsInChildren<Animator>(true))
        {
            animator.enabled = true;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }

        CharacterWardrobe.Apply(visual.transform,style);
        if (style != "RomanGuard") TintTunic(visual, id);
        CapsuleCollider select = visitor.AddComponent<CapsuleCollider>();
        select.center = new Vector3(0f, 0.88f, 0f);
        select.height = 1.8f;
        select.radius = 0.36f;
        select.isTrigger = true;
        CharacterGrounding grounding = visitor.GetComponent<CharacterGrounding>();
        if (grounding == null) grounding = visitor.AddComponent<CharacterGrounding>();
        grounding.Initialize(visual.transform);
        AmbientNpcRoutine routine = visitor.AddComponent<AmbientNpcRoutine>();
        routine.Configure("Roman resident", true, 2.8f, 1800 + id);
        visitor.AddComponent<AgentAnimator>();

        ObjectMetadata metadata = visitor.AddComponent<ObjectMetadata>();
        metadata.objectId = "rome_visitor_" + id;
        // Real Roman first names (praenomina/cognomina); none repeats a guide's name.
        string personName = RomanNames[id % RomanNames.Length];
        string role = id % 4 == 0 ? "Roman guard" : place == "market" ? "market shopper" : place == "Colosseum" ? "arena visitor" : "Roman citizen";
        visitor.name = "RomanCitizen_" + id.ToString("00") + "_" + personName;
        metadata.displayName = personName;
        metadata.objectName = metadata.displayName;
        metadata.category = "Person";
        metadata.descriptionSummary = personName + " is a fictional " + role + ", " + Trades[id % Trades.Length] + ", in this interpretive reconstruction of Ancient Rome, near the " + place +
            ". Speak in the first person, warmly and briefly, about your own day and work, with one concrete everyday detail when it fits. This role-play is not an ancient eyewitness account.";
        metadata.description = metadata.descriptionSummary;
        metadata.contextualTags = "ancient rome, resident, conversation, " + role + ", " + place;
        metadata.isInteractable = true;
        metadata.interactionHint = "Press E to talk with " + personName;
        metadata.scenario = "ancient_rome";
    }

    private static Transform FindMarker(params string[] candidates)
    {
        foreach (string candidate in candidates)
        {
            GameObject exact = GameObject.Find(candidate);
            if (exact != null) return exact.transform;
        }
        Transform[] transforms = Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude);
        foreach (string candidate in candidates)
        foreach (Transform item in transforms)
            if (item.name.IndexOf(candidate, System.StringComparison.OrdinalIgnoreCase) >= 0) return item;
        return null;
    }

    private static Vector3 GroundPosition(Transform marker, Vector3 fallback)
    {
        Vector3 point = marker != null ? marker.position : fallback;
        if (NavMesh.SamplePosition(point, out NavMeshHit walkable, 16f, NavMesh.AllAreas)) return walkable.position;
        point.y = Mathf.Max(point.y, 0f);
        if (Physics.Raycast(point + Vector3.up * 14f, Vector3.down, out RaycastHit hit, 40f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            point.y = hit.point.y;
        return point;
    }
}
