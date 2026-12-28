using UnityEngine;

/// <summary>Shared fitted clothing meshes using the character's original bind poses and skin weights.</summary>
public sealed class TailoredCharacterWardrobe : MonoBehaviour
{
    public string character;
    public Mesh maskedBody;
    public Mesh garments;
    public Material[] garmentSurfaces;
    public Material[] nativeSurfaces;

    // The museum guide's top hat and the guard's bowl helmet read as out of place on
    // these faces, so those two costumes are worn bare-headed.
    private static bool BareHeaded(string style)=>style=="MuseumMystic"||style=="RomanGuard"||style=="RomanWorker";
    private static readonly System.Collections.Generic.Dictionary<Mesh,Mesh> bareHeaded=new System.Collections.Generic.Dictionary<Mesh,Mesh>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCache()
    {
        foreach(var mesh in bareHeaded.Values)if(mesh!=null)Destroy(mesh);bareHeaded.Clear();
        foreach(var mesh in cropped.Values)if(mesh!=null)Destroy(mesh);cropped.Clear();
    }
    private static readonly System.Collections.Generic.Dictionary<Mesh,Mesh> cropped=new System.Collections.Generic.Dictionary<Mesh,Mesh>();

    /// <summary>
    /// The body's afro is modelled into the head itself, so with the hair shells
    /// hidden it left a ragged dark cap. Pull the head surface above the brow (and
    /// behind the face) in to a skull-sized ellipsoid: the curls painted on the
    /// head then read as short curly hair. The ellipsoid is scaled from the
    /// distance between the eyes, so it fits whatever units the mesh uses.
    /// </summary>
    private static Mesh CroppedHair(Mesh source,SkinnedMeshRenderer body)
    {
        if(source==null||!source.isReadable)return source;
        if(cropped.TryGetValue(source,out var cached)&&cached!=null)return cached;
        int head=-1,leftEye=-1,rightEye=-1,root=-1;
        for(int i=0;i<body.bones.Length;i++)
        {
            string name=body.bones[i]!=null?body.bones[i].name:"";
            if(head<0&&name.EndsWith(" Head"))head=i;
            if(name.EndsWith(" LEye"))leftEye=i;
            if(name.EndsWith(" REye"))rightEye=i;
            if(root<0&&(name.Contains("Pelvis")||name.Contains("Hips")))root=i;
        }
        var binds=source.bindposes;
        if(head<0||leftEye<0||rightEye<0||root<0||Mathf.Max(Mathf.Max(head,leftEye),Mathf.Max(rightEye,root))>=binds.Length)return cropped[source]=source;
        Vector3 Joint(int bone)=>binds[bone].inverse.MultiplyPoint3x4(Vector3.zero);
        Vector3 eyes=(Joint(leftEye)+Joint(rightEye))*.5f;float d=Vector3.Distance(Joint(leftEye),Joint(rightEye));
        Vector3 up=(Joint(head)-Joint(root)).normalized;
        Vector3 forward=Vector3.ProjectOnPlane(eyes-Joint(head),up);
        if(d<1e-5f||forward.sqrMagnitude<1e-10f)return cropped[source]=source;
        forward.Normalize();Vector3 side=Vector3.Cross(up,forward);
        Vector3 centre=eyes+up*(.35f*d)-forward*(1.35f*d);
        float rSide=1.42f*d,rForward=1.65f*d,rUp=1.75f*d;
        var copy=Instantiate(source);copy.name=source.name+" short hair";
        var vertices=copy.vertices;var weights=copy.boneWeights;
        for(int v=0;v<vertices.Length&&v<weights.Length;v++)
        {
            var w=weights[v];float onHead=(w.boneIndex0==head?w.weight0:0)+(w.boneIndex1==head?w.weight1:0)+(w.boneIndex2==head?w.weight2:0)+(w.boneIndex3==head?w.weight3:0);
            if(onHead<.5f)continue;
            Vector3 fromEyes=vertices[v]-eyes;float height=Vector3.Dot(fromEyes,up);
            Vector3 offset=vertices[v]-centre;
            float a=Vector3.Dot(offset,side)/rSide,b=Vector3.Dot(offset,forward)/rForward,c=Vector3.Dot(offset,up)/rUp;
            float k=Mathf.Sqrt(a*a+b*b+c*c);if(k<=1f)continue;
            // Face and ears are left alone: above the brow fully, the back of the head too.
            bool back=Vector3.Dot(offset,forward)<-.2f*d&&height>-.6f*d;
            float blend=back?1f:Mathf.Clamp01((height-.1f*d)/(.4f*d));
            if(blend<=0f)continue;
            vertices[v]=Vector3.Lerp(vertices[v],centre+offset/k,blend*Mathf.Clamp01((onHead-.5f)*4f));
        }
        copy.vertices=vertices;copy.RecalculateBounds();
        return cropped[source]=copy;
    }

    // This body's curly hair is drawn as alpha shells that stand out from the
    // head; from a few metres away they read as a wide-brimmed hat. The scalp
    // texture already carries the curls, so hide the shells for these looks.
    private static Material hiddenShell;
    private static Material[] WithoutHairShells(Material[] surfaces)
    {
        if(surfaces==null)return surfaces;
        var copy=(Material[])surfaces.Clone();
        for(int i=0;i<copy.Length;i++)
        {
            if(copy[i]==null||copy[i].name.IndexOf("opacity",System.StringComparison.OrdinalIgnoreCase)<0)continue;
            if(hiddenShell==null)
            {
                // Shared by every scene, so it must not belong to one scene's resources:
                // a scene-owned copy was destroyed while the next world still drew it.
                hiddenShell=new Material(copy[i]){name="Hidden hair shell",hideFlags=HideFlags.DontUnloadUnusedAsset};
                hiddenShell.SetFloat("_AlphaClip",1f);hiddenShell.EnableKeyword("_ALPHATEST_ON");hiddenShell.SetFloat("_Cutoff",1f);
                hiddenShell.color=new Color(1f,1f,1f,0f);
            }
            copy[i]=hiddenShell;
        }
        return copy;
    }

    /// <summary>A copy of the garments without the triangles carried by the head bones.</summary>
    private static Mesh WithoutHeadwear(Mesh garments,SkinnedMeshRenderer body)
    {
        if(garments==null)return null;
        if(bareHeaded.TryGetValue(garments,out var cached)&&cached!=null)return cached;
        var head=new System.Collections.Generic.HashSet<int>();
        for(int i=0;i<body.bones.Length;i++)
        {
            string name=body.bones[i]!=null?body.bones[i].name:"";
            if(name.Contains("Head")||name.Contains("Ponytail")||name.Contains("Jaw")||name.Contains("Eye")||name.Contains("Brow"))head.Add(i);
        }
        var copy=Instantiate(garments);copy.name=garments.name+" bare-headed";
        var weights=copy.boneWeights;
        bool OnHead(int v)
        {
            if(v>=weights.Length)return false;
            var w=weights[v];float onHead=0;
            if(head.Contains(w.boneIndex0))onHead+=w.weight0;if(head.Contains(w.boneIndex1))onHead+=w.weight1;
            if(head.Contains(w.boneIndex2))onHead+=w.weight2;if(head.Contains(w.boneIndex3))onHead+=w.weight3;
            return onHead>.5f;
        }
        // Hat brims and crests are often weighted to the neck as well, so the
        // weights alone leave fragments. Also drop any garment triangle that
        // lies wholly above the head bone in the bind pose: clothing never
        // reaches above the jaw, headwear always does.
        int headBone=-1,neckBone=-1,hipsBone=-1;
        for(int i=0;i<body.bones.Length;i++)
        {
            string name=body.bones[i]!=null?body.bones[i].name:"";
            if(headBone<0&&name.EndsWith("Head"))headBone=i;
            if(neckBone<0&&name.Contains("Neck"))neckBone=i;
            if(hipsBone<0&&name.Contains("Hips"))hipsBone=i;
        }
        var binds=copy.bindposes;var vertices=copy.vertices;
        bool useHeight=headBone>=0&&neckBone>=0&&hipsBone>=0&&headBone<binds.Length&&neckBone<binds.Length&&hipsBone<binds.Length;
        Vector3 up=Vector3.up;float cut=float.MaxValue;
        if(useHeight)
        {
            Vector3 Joint(int bone)=>binds[bone].inverse.MultiplyPoint3x4(Vector3.zero);
            up=(Joint(headBone)-Joint(hipsBone)).normalized;
            float headHeight=Vector3.Dot(Joint(headBone),up),neckHeight=Vector3.Dot(Joint(neckBone),up);
            cut=headHeight+.1f*Mathf.Abs(headHeight-neckHeight);
        }
        bool AboveHead(int v)=>useHeight&&v<vertices.Length&&Vector3.Dot(vertices[v],up)>cut;
        for(int sub=0;sub<copy.subMeshCount;sub++)
        {
            var source=copy.GetTriangles(sub);var kept=new System.Collections.Generic.List<int>(source.Length);
            for(int i=0;i+2<source.Length;i+=3)
            {
                if(OnHead(source[i])&&OnHead(source[i+1])&&OnHead(source[i+2]))continue;
                if(AboveHead(source[i])&&AboveHead(source[i+1])&&AboveHead(source[i+2]))continue;
                kept.Add(source[i]);kept.Add(source[i+1]);kept.Add(source[i+2]);
            }
            copy.SetTriangles(kept,sub);
        }
        return bareHeaded[garments]=copy;
    }

    public static bool TryApply(Transform visual,string style)
    {
        var definition=Resources.Load<GameObject>("TailoredCharacters/"+style)?.GetComponent<TailoredCharacterWardrobe>();
        if(definition==null)return false;
        var native=Resources.Load<GameObject>("ScenarioCharacters/"+definition.character)?.GetComponentInChildren<SkinnedMeshRenderer>();
        var body=visual.GetComponentInChildren<SkinnedMeshRenderer>();
        if(body==null||native==null||body.bones.Length!=native.bones.Length)return false;
        var mask=visual.GetComponent<WardrobeBodyMask>();
        if(mask==null)mask=visual.gameObject.AddComponent<WardrobeBodyMask>();
        mask.body=body;mask.original=native.sharedMesh;mask.originalMaterials=definition.nativeSurfaces;mask.style=style;
        // The professor's alpha hair cards looked torn from behind; his sculpted hair replaces them.
        bool sculpted=style=="Professor";
        body.sharedMesh=BareHeaded(style)?CroppedHair(definition.maskedBody,body):definition.maskedBody;body.sharedMaterials=BareHeaded(style)||sculpted?WithoutHairShells(definition.nativeSurfaces):definition.nativeSurfaces;
        var owner=new GameObject("CharacterWardrobe");owner.transform.SetParent(visual,false);
        var lifetime=owner.AddComponent<WardrobeAttachments>();
        if(sculpted)CharacterHair.Attach(body,"Theo",0,lifetime,false);
        else if(definition.character=="Marcus")
        {
            // Aurelius has a full head of hair. Townspeople sharing his face vary:
            // some keep the balding look, others get hair in different shades.
            bool guide=visual.GetComponentInParent<ScenarioCharacterIdentity>()!=null;
            int seed=guide?0:Mathf.Abs(visual.GetHashCode()*7919)%5;
            if(guide||seed>0)CharacterHair.Attach(body,"Marcus",guide?0:seed-1,lifetime,true);
        }
        var fitted=new GameObject(style+" fitted garments");fitted.transform.SetParent(body.transform,false);
        lifetime.parts.Add(fitted);
        var skin=fitted.AddComponent<SkinnedMeshRenderer>();skin.sharedMesh=BareHeaded(style)?WithoutHeadwear(definition.garments,body):definition.garments;
        skin.bones=body.bones;skin.rootBone=body.rootBone;skin.sharedMaterials=definition.garmentSurfaces;
        // The original renderer's bounds are expressed around this root bone.
        // Raw mesh bounds use the FBX's different axes and caused premature culling.
        Bounds bounds=body.localBounds;bounds.Expand(.45f);skin.localBounds=bounds;
        fitted.AddComponent<TailoredClothingMesh>();
        skin.updateWhenOffscreen=false;
        // The guard costume also gets its helmet crest and sword (removed with the costume).
        if(style=="RomanGuard")RomanGuardDetails.Attach(visual,lifetime);
        return true;
    }
}

