using TMPro;
using UnityEngine;

/// <summary>Removes the old product name that was modelled into two authored props,
/// and gives the museum banners real words instead.</summary>
public static class ModelBranding
{
    public static void ScrubCourtyard(GameObject courtyard)
    {
        if (courtyard == null) return;
        // The two facade banners carry the old product name in their geometry.
        // Hang a clean panel of the same cloth just in front of each one and
        // give it a real word, so the name is hidden from every viewing angle.
        string[] words = { "ART", "HISTORY" };
        foreach (var renderer in courtyard.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (renderer.gameObject.name.IndexOf("banner", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
            var filter = renderer.GetComponent<MeshFilter>();
            Bounds all = new Bounds(courtyard.transform.InverseTransformPoint(renderer.bounds.center), renderer.bounds.size);
            Bounds left = new Bounds(), right = new Bounds();
            bool hasLeft = false, hasRight = false;
            Mesh mesh = filter != null ? filter.sharedMesh : null;
            if (mesh != null && mesh.isReadable)
            {
                foreach (Vector3 local in mesh.vertices)
                {
                    Vector3 world = courtyard.transform.InverseTransformPoint(renderer.transform.TransformPoint(local));
                    if (world.x < all.center.x) { if (!hasLeft) { left = new Bounds(world, Vector3.zero); hasLeft = true; } else left.Encapsulate(world); }
                    else { if (!hasRight) { right = new Bounds(world, Vector3.zero); hasRight = true; } else right.Encapsulate(world); }
                }
            }
            if (!hasLeft || !hasRight)
            {
                // Fall back to splitting the combined bounds in half.
                float quarter = all.size.x * .25f;
                left = new Bounds(all.center - Vector3.right * quarter * 1.6f, new Vector3(all.size.x * .18f, all.size.y, all.size.z));
                right = new Bounds(all.center + Vector3.right * quarter * 1.6f, left.size);
            }
            CoverBanner(courtyard.transform, renderer.sharedMaterial, left, words[0]);
            CoverBanner(courtyard.transform, renderer.sharedMaterial, right, words[1]);
            break;
        }
    }

    private static void CoverBanner(Transform parent, Material cloth, Bounds banner, string word)
    {
        if (banner.size.x < .2f || banner.size.y < .4f) return;
        var panel = GameObject.CreatePrimitive(PrimitiveType.Quad);
        panel.name = "Banner panel " + word;
        Object.Destroy(panel.GetComponent<Collider>());
        panel.transform.SetParent(parent, false);
        panel.transform.SetLocalPositionAndRotation(new Vector3(banner.center.x, banner.center.y, banner.min.z - .05f), Quaternion.identity);
        panel.transform.localScale = new Vector3(banner.size.x * 1.02f, banner.size.y * .99f, 1f);
        var surface = panel.GetComponent<MeshRenderer>();
        if (cloth != null) surface.sharedMaterial = cloth;
        surface.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        var go = new GameObject("Banner word " + word, typeof(TextMeshPro));
        go.transform.SetParent(parent, false);
        go.transform.SetLocalPositionAndRotation(new Vector3(banner.center.x, banner.center.y + banner.size.y * .12f, banner.min.z - .07f), Quaternion.identity);
        var text = go.GetComponent<TextMeshPro>();
        text.text = word;
        text.fontStyle = FontStyles.Bold;
        text.characterSpacing = 14f;
        text.color = new Color(.97f, .84f, .55f);
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.rectTransform.sizeDelta = new Vector2(banner.size.x * .8f, banner.size.y * .25f);
        text.enableAutoSizing = true; text.fontSizeMin = .6f; text.fontSizeMax = 2.4f; // the same size for both words

        // A thin gold rule under the word, like an embroidered border.
        var rule = GameObject.CreatePrimitive(PrimitiveType.Quad);
        rule.name = "Banner rule " + word;
        Object.Destroy(rule.GetComponent<Collider>());
        rule.transform.SetParent(parent, false);
        rule.transform.SetLocalPositionAndRotation(new Vector3(banner.center.x, banner.center.y - banner.size.y * .06f, banner.min.z - .06f), Quaternion.identity);
        rule.transform.localScale = new Vector3(banner.size.x * .5f, .035f, 1f);
        var gold = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = new Color(.92f, .72f, .36f) };
        rule.GetComponent<MeshRenderer>().sharedMaterial = LumenRuntimeResources.Own(gold, rule);
    }

    public static void ScrubEspresso(GameObject machine)
    {
        if (machine == null) return;
        foreach (var renderer in machine.GetComponentsInChildren<MeshRenderer>(true))
        {
            string name = renderer.gameObject.name;
            if (name.Replace(" ", "").ToUpperInvariant().Contains("LUMEN")) { renderer.enabled = false; continue; }
            if (name.IndexOf("graphite", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
            // The old name was engraved in graphite letters across the top of
            // the chassis, 1.51 to 1.58 m up. No other graphite part sits at
            // that height, so cut exactly those triangles.
            var filter = renderer.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null || !filter.sharedMesh.isReadable) continue;
            Mesh source = filter.sharedMesh;
            var vertices = source.vertices;
            var local = new Vector3[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
                local[i] = machine.transform.InverseTransformPoint(renderer.transform.TransformPoint(vertices[i]));
            bool Lettering(int v) => local[v].y > 1.50f && local[v].y < 1.59f && Mathf.Abs(local[v].x) < .26f;
            Mesh copy = Object.Instantiate(source);
            copy.name = source.name + " without engraving";
            bool changed = false;
            for (int sub = 0; sub < copy.subMeshCount; sub++)
            {
                int[] triangles = copy.GetTriangles(sub);
                var kept = new System.Collections.Generic.List<int>(triangles.Length);
                for (int i = 0; i + 2 < triangles.Length; i += 3)
                {
                    if (Lettering(triangles[i]) && Lettering(triangles[i + 1]) && Lettering(triangles[i + 2])) { changed = true; continue; }
                    kept.Add(triangles[i]); kept.Add(triangles[i + 1]); kept.Add(triangles[i + 2]);
                }
                copy.SetTriangles(kept, sub);
            }
            if (!changed) { Object.Destroy(copy); continue; }
            filter.sharedMesh = LumenRuntimeResources.Own(copy, machine);
        }
    }
}
