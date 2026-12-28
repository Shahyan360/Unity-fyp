using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Sculpted hair for Rocketbox heads. The head textures carry photographed hair; this adds a thin
/// shell over the scalp that uses the same texture and UVs, so the hair has real volume and a soft,
/// irregular hairline instead of being painted flat on the skull (or drawn with alpha cards that
/// look torn from behind). Shell thickness and the hairline come from a per-character hair mask
/// (Tools/Art/compose_hair_textures.py). The shell is skinned to the head bones like the head itself.
/// </summary>
public static class CharacterHair
{
    private static readonly Dictionary<Mesh, Mesh> shells = new Dictionary<Mesh, Mesh>();
    private static readonly Dictionary<string, Material> surfaces = new Dictionary<string, Material>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        foreach (var mesh in shells.Values) if (mesh != null) Object.Destroy(mesh);
        shells.Clear();
        foreach (var material in surfaces.Values) if (material != null) Object.Destroy(material);
        surfaces.Clear();
    }

    /// <summary>Hair tints for variety in crowds; 0 is the character's own colour.</summary>
    private static readonly Color[] Tints =
    {
        Color.white, new Color(.55f, .52f, .50f), new Color(1.18f, .92f, .78f), new Color(.80f, .74f, .70f)
    };

    /// <summary>Gives the body a sculpted head of hair. <paramref name="character"/> names the hair
    /// texture (Marcus, Theo). With <paramref name="replaceScalp"/>, the head's own texture is also
    /// swapped for the haired one, so skin and hair meet naturally under the shell's soft edge.</summary>
    public static bool Attach(SkinnedMeshRenderer body, string character, int tint, WardrobeAttachments lifetime, bool replaceScalp)
    {
        if (body == null || body.sharedMesh == null || !body.sharedMesh.isReadable || lifetime == null) return false;
        var hair = Resources.Load<Texture2D>("CharacterHair/" + character + "_hair");
        var mask = Resources.Load<Texture2D>("CharacterHair/" + character + "_hairmask");
        if (hair == null || mask == null || !mask.isReadable) return false;
        var materials = body.sharedMaterials;
        int headIndex = -1;
        for (int i = 0; i < materials.Length; i++)
            if (materials[i] != null && materials[i].name.Contains("_head")) { headIndex = i; break; }
        if (headIndex < 0 || headIndex >= body.sharedMesh.subMeshCount) return false;
        Mesh shell = Shell(body, headIndex, mask);
        if (shell == null) return false;

        Material head = materials[headIndex];
        if (replaceScalp)
        {
            materials[headIndex] = Surface(character + " haired scalp", head, hair, Color.white, false);
            body.sharedMaterials = materials;
        }
        tint = Mathf.Clamp(tint, 0, Tints.Length - 1);
        var part = new GameObject(character + " sculpted hair");
        part.transform.SetParent(body.transform, false);
        var skin = part.AddComponent<SkinnedMeshRenderer>();
        skin.sharedMesh = shell;
        skin.bones = body.bones;
        skin.rootBone = body.rootBone;
        Bounds bounds = body.localBounds; bounds.Expand(.2f); skin.localBounds = bounds;
        skin.sharedMaterial = Surface(character + " hair " + tint, head, hair, Tints[tint], true);
        lifetime.parts.Add(part);
        return true;
    }

    private static Material Surface(string key, Material source, Texture2D texture, Color tint, bool cutout)
    {
        if (surfaces.TryGetValue(key, out var cached) && cached != null) return cached;
        var material = new Material(source) { name = key, hideFlags = HideFlags.DontUnloadUnusedAsset };
        material.SetTexture("_BaseMap", texture);
        material.SetTexture("_MainTex", texture);
        material.SetColor("_BaseColor", tint);
        if (cutout)
        {
            material.SetFloat("_AlphaClip", 1f);
            material.SetFloat("_Cutoff", .42f);
            material.EnableKeyword("_ALPHATEST_ON");
            material.SetOverrideTag("RenderType", "TransparentCutout");
            material.renderQueue = 2450;
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", Mathf.Max(.28f, material.GetFloat("_Smoothness")));
        }
        surfaces[key] = material;
        return material;
    }

    private static float Hairness(Texture2D mask, Vector2 uv)
    {
        Color c = mask.GetPixelBilinear(uv.x, uv.y);
        return mask.format == TextureFormat.Alpha8 ? c.a : c.r;
    }

    private static Mesh Shell(SkinnedMeshRenderer body, int headIndex, Texture2D mask)
    {
        Mesh source = body.sharedMesh;
        if (shells.TryGetValue(source, out var cached) && cached != null) return cached;
        // Units: the distance between the eyes, as in TailoredCharacterWardrobe.CroppedHair.
        int leftEye = -1, rightEye = -1;
        for (int i = 0; i < body.bones.Length; i++)
        {
            string name = body.bones[i] != null ? body.bones[i].name : "";
            if (name.EndsWith(" LEye")) leftEye = i;
            if (name.EndsWith(" REye")) rightEye = i;
        }
        var binds = source.bindposes;
        if (leftEye < 0 || rightEye < 0 || Mathf.Max(leftEye, rightEye) >= binds.Length) return null;
        float eyeSpan = Vector3.Distance(binds[leftEye].inverse.MultiplyPoint3x4(Vector3.zero), binds[rightEye].inverse.MultiplyPoint3x4(Vector3.zero));
        if (eyeSpan < 1e-5f) return null;

        var vertices = source.vertices; var normals = source.normals; var uv = source.uv;
        var tangents = source.tangents; var weights = source.boneWeights;
        if (uv.Length != vertices.Length || normals.Length != vertices.Length) return null;
        var triangles = source.GetTriangles(headIndex);
        var remap = new Dictionary<int, int>();
        var outVertices = new List<Vector3>(); var outNormals = new List<Vector3>(); var outUv = new List<Vector2>();
        var outTangents = new List<Vector4>(); var outWeights = new List<BoneWeight>(); var outTriangles = new List<int>();
        var hairness = new float[vertices.Length];
        for (int v = 0; v < vertices.Length; v++) hairness[v] = -1f;
        float Hair(int v) { if (hairness[v] < 0) hairness[v] = Hairness(mask, uv[v]); return hairness[v]; }
        for (int i = 0; i + 2 < triangles.Length; i += 3)
        {
            int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
            if (Mathf.Max(Hair(a), Mathf.Max(Hair(b), Hair(c))) < .08f) continue;
            foreach (int v in new[] { a, b, c })
            {
                if (!remap.TryGetValue(v, out int index))
                {
                    index = outVertices.Count; remap[v] = index;
                    float h = Hair(v);
                    // Thin at the hairline, fuller over the crown: about 1.5 mm to 7 mm on an adult head.
                    float thickness = eyeSpan * (.025f + .085f * Mathf.SmoothStep(.1f, .85f, h));
                    outVertices.Add(vertices[v] + normals[v].normalized * thickness);
                    outNormals.Add(normals[v]); outUv.Add(uv[v]);
                    if (tangents.Length == vertices.Length) outTangents.Add(tangents[v]);
                    if (weights.Length == vertices.Length) outWeights.Add(weights[v]);
                }
                outTriangles.Add(index);
            }
        }
        if (outTriangles.Count == 0) return null;
        var mesh = new Mesh { name = source.name + " sculpted hair" };
        if (outVertices.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(outVertices); mesh.SetNormals(outNormals); mesh.SetUVs(0, outUv);
        if (outTangents.Count == outVertices.Count) mesh.SetTangents(outTangents);
        mesh.SetTriangles(outTriangles, 0);
        if (outWeights.Count == outVertices.Count) mesh.boneWeights = outWeights.ToArray();
        mesh.bindposes = binds;
        mesh.RecalculateBounds();
        shells[source] = mesh;
        return mesh;
    }
}
