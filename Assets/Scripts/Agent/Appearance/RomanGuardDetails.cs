using UnityEngine;

/// <summary>
/// Period details for the Roman guard costume: a red horsehair crest on the helmet and a
/// sheathed short sword (gladius) on the right hip, where legionaries wore it. The crest is
/// built from simple shapes; the sword reuses the project's own arena sword prop with a metal finish.
/// Every part follows its bone and is removed with the costume.
/// </summary>
public static class RomanGuardDetails
{
    private static Material wool, bronze, iron, leather;

    public static void Attach(Transform visual, WardrobeAttachments lifetime)
    {
        var animator = visual.GetComponentInParent<Animator>();
        if (animator == null) animator = visual.GetComponentInChildren<Animator>();
        if (animator == null || !animator.isHuman || lifetime == null) return;
        Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
        Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
        Transform root = animator.transform;
        float scale = Mathf.Max(.5f, root.lossyScale.y);
        EnsureMaterials();
        if (wool == null) return;
        if (head != null) lifetime.parts.Add(Crest(head, root, scale));
        if (hips != null)
        {
            var sword = Sword(hips, root, scale);
            if (sword != null) lifetime.parts.Add(sword);
        }
    }

    private static GameObject Crest(Transform head, Transform root, float scale)
    {
        // Posed in the character's own space, then carried by the head bone.
        var crest = new GameObject("Guard helmet crest");
        crest.transform.SetPositionAndRotation(head.position + root.up * (.25f * scale), root.rotation);
        crest.transform.localScale = Vector3.one * scale;
        crest.transform.SetParent(head, true);
        Part(PrimitiveType.Cylinder, crest.transform, "Crest holder", new Vector3(0f, -.02f, 0f), new Vector3(.028f, .02f, .028f), bronze);
        // Runs front to back over the helmet, slightly taller towards the back.
        Part(PrimitiveType.Sphere, crest.transform, "Horsehair plume", new Vector3(0f, .035f, -.015f), new Vector3(.042f, .10f, .26f), wool);
        Part(PrimitiveType.Sphere, crest.transform, "Plume fall", new Vector3(0f, .005f, -.12f), new Vector3(.036f, .085f, .09f), wool);
        return crest;
    }

    private static GameObject Sword(Transform hips, Transform root, float scale)
    {
        var prefab = Resources.Load<GameObject>("LumenCollection/ArenaPracticeSword");
        if (prefab == null) return null;
        // Hilt at the belt on the right hip; the scabbard hangs down and a little back.
        var holder = new GameObject("Guard gladius");
        holder.transform.SetPositionAndRotation(
            hips.position + root.right * (.21f * scale) + root.forward * (.04f * scale) + root.up * (.07f * scale),
            root.rotation * Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler(0f, 0f, 168f));
        holder.transform.localScale = Vector3.one * scale;
        holder.transform.SetParent(hips, true);
        var sword = Object.Instantiate(prefab, holder.transform, false);
        sword.name = "Gladius";
        foreach (var collider in sword.GetComponentsInChildren<Collider>()) Object.Destroy(collider);
        // The prop is a wooden practice sword: give the blade and guard a metal finish.
        foreach (var renderer in sword.GetComponentsInChildren<MeshRenderer>())
            if (renderer.name.IndexOf("grip", System.StringComparison.OrdinalIgnoreCase) < 0) renderer.sharedMaterial = iron;
        Part(PrimitiveType.Cube, holder.transform, "Scabbard", new Vector3(0f, .33f, 0f), new Vector3(.062f, .58f, .03f), leather);
        Part(PrimitiveType.Cube, holder.transform, "Scabbard chape", new Vector3(0f, .625f, 0f), new Vector3(.068f, .035f, .034f), bronze);
        Part(PrimitiveType.Cube, holder.transform, "Scabbard band", new Vector3(0f, .1f, 0f), new Vector3(.068f, .025f, .034f), bronze);
        return holder;
    }

    private static GameObject Part(PrimitiveType shape, Transform parent, string name, Vector3 position, Vector3 size, Material material)
    {
        var part = GameObject.CreatePrimitive(shape);
        part.name = name;
        Object.Destroy(part.GetComponent<Collider>());
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localScale = size;
        part.GetComponent<Renderer>().sharedMaterial = material;
        return part;
    }

    private static void EnsureMaterials()
    {
        if (wool != null) return;
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null) return;
        wool = Make(lit, "Guard crest wool", new Color(.58f, .07f, .06f), .05f, 0f);
        bronze = Make(lit, "Guard bronze fittings", new Color(.55f, .40f, .20f), .5f, .8f);
        iron = Make(lit, "Guard sword iron", new Color(.62f, .63f, .64f), .55f, .85f);
        leather = Make(lit, "Guard scabbard leather", new Color(.24f, .14f, .08f), .25f, 0f);
    }

    private static Material Make(Shader shader, string name, Color color, float smoothness, float metallic)
    {
        var material = new Material(shader) { name = name, color = color };
        material.SetFloat("_Smoothness", smoothness);
        material.SetFloat("_Metallic", metallic);
        material.hideFlags = HideFlags.DontUnloadUnusedAsset;
        return material;
    }
}
