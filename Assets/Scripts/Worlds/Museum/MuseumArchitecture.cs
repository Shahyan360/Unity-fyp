using TMPro;
using UnityEngine;

/// <summary>Connected natural-history, painting and historical-collection wings.</summary>
public static class MuseumArchitecture
{
    public static Vector3 ExhibitPosition(string name,Vector3 original)
    {
        switch(name)
        {
            case "Rosetta Stone":return new Vector3(-6,0,22);
            case "Antikythera Mechanism":return new Vector3(-2,0,28);
            case "Roman Coin":return new Vector3(3,0,26);
            case "Terracotta Warrior":return new Vector3(6,0,20);
            case "Greek Amphora":return new Vector3(-7,0,29);
            case "Venus de Milo":return new Vector3(7,0,29);
            case "Sutton Hoo Helmet":return new Vector3(2,0,18);
            case "Gutenberg Press":return new Vector3(-2,0,18);
            case "Triceratops":return new Vector3(-32,0,5);
            case "Cyathea Fern":return new Vector3(-15,0,5);
            case "Apollo 11 Command Module":return new Vector3(6,0,32);
            case "George Washington Bust":return new Vector3(-6,0,33);
            default:return original;
        }
    }

    public static void Extend(Transform gallery)
    {
        Material stone=Mat("Museum wing limestone",new Color(.64f,.59f,.48f));
        var pavers=Resources.Load<Texture2D>("EnvironmentTextures/MuseumLimestone");
        if(pavers!=null){stone.color=Color.white;stone.mainTexture=pavers;stone.mainTextureScale=new Vector2(3,2);stone.SetFloat("_Smoothness",.25f);}
        Material plaster=Mat("Museum wing plaster",new Color(.29f,.25f,.20f));
        Material wood=Mat("Museum wing timber",new Color(.12f,.065f,.035f));
        Material gold=Mat("Museum wing bronze",new Color(.63f,.43f,.18f));
        // Each wing has its own wall colour, as real museums do: sage for natural
        // history, gallery red behind the paintings, slate blue for human stories.
        Wing(gallery,"Natural history wing",new Vector3(-24,0,0),new Vector2(26,18),1,stone,Mat("Natural history wall",new Color(.33f,.37f,.31f)),wood,gold);
        Wing(gallery,"Painting gallery",new Vector3(24,0,0),new Vector2(26,18),-1,stone,Mat("Painting gallery wall",new Color(.44f,.14f,.14f)),wood,gold);
        Wing(gallery,"Historical collections",new Vector3(0,0,24),new Vector2(21,22),0,stone,Mat("Human stories wall",new Color(.19f,.23f,.34f)),wood,gold);
        Box(gallery,"West connecting threshold",new Vector3(-10.5f,-.15f,0),new Vector3(3,.3f,4),stone,true);
        Box(gallery,"East connecting threshold",new Vector3(10.5f,-.15f,0),new Vector3(3,.3f,4),stone,true);
        Box(gallery,"History connecting passage",new Vector3(0,-.15f,11),new Vector3(4,.3f,5),stone,true);
        foreach(int side in new[]{-1,1})Box(gallery,"History passage side",new Vector3(side*2.1f,2,11),new Vector3(.2f,4,4),plaster,true);
        Skeleton(gallery,"TheropodSkeleton",new Vector3(-24,0,0),"THEROPOD SKELETON STUDY");
        Skeleton(gallery,"HornedDinosaurSkeleton",new Vector3(-24,0,-5.5f),"HORNED DINOSAUR / INTERPRETIVE STUDY",.75f);
        Painting(gallery,436535,"Wheat Field with Cypresses","Vincent van Gogh / 1889",new Vector3(16,3.2f,8.30f),gold);
        Painting(gallery,436105,"The Death of Socrates","Jacques Louis David / 1787",new Vector3(24,3.2f,8.30f),gold);
        Painting(gallery,11417,"Washington Crossing the Delaware","Emanuel Leutze / 1851",new Vector3(32,3.2f,8.30f),gold);
        Label(gallery,"NATURAL HISTORY",new Vector3(-24,5.2f,8.72f),3,new Vector2(16,1));
        Label(gallery,"PAINTING / MEMORY / PERSPECTIVE",new Vector3(24,5.9f,8.20f),2.8f,new Vector2(23,1));
        Label(gallery,"HUMAN STORIES",new Vector3(0,5.2f,34.72f),3,new Vector2(16,1));
        Label(gallery,"NATURAL HISTORY  <     HUMAN STORIES  ^     >  PAINTINGS",new Vector3(0,3.5f,7.8f),3.2f,new Vector2(18,1));
        var olive=Resources.Load<GameObject>("LumenCollection/CityOlivePlanter");
        if(olive!=null)foreach(Vector3 p in new[]{new Vector3(-8,0,-6),new Vector3(8,0,-6),new Vector3(13,0,7),new Vector3(35,0,7)})
        {
            var plant=Object.Instantiate(olive,gallery,false);plant.transform.localPosition=p;plant.transform.localScale=Vector3.one*.75f;
            var collider=plant.AddComponent<BoxCollider>();collider.center=Vector3.up*.33f;collider.size=new Vector3(1.3f,.66f,1.3f);
        }
        DressWings(gallery,gold);
        foreach(Vector3 position in new[]{new Vector3(15,0,-5),new Vector3(24,0,-5),new Vector3(33,0,-5),new Vector3(-16,0,7)})
        {
            Box(gallery,"Museum visitor bench",position+Vector3.up*.48f,new Vector3(2.4f,.14f,.65f),wood,true);
            foreach(float x in new[]{-.9f,.9f})Box(gallery,"Bench leg",position+new Vector3(x,.23f,0),new Vector3(.1f,.46f,.5f),gold,false);
        }
    }

    /// <summary>
    /// The wings' walls were bare above and below the exhibits. Each gets a darker
    /// wainscot with a brass rail; the natural history wing gets a timeline of the
    /// dinosaur era and specimen cases, and the other wings more paintings.
    /// </summary>
    private static void DressWings(Transform gallery,Material gold)
    {
        var sage=Mat("Natural history wainscot",new Color(.13f,.24f,.22f));
        var red=Mat("Painting gallery wainscot",new Color(.22f,.06f,.07f));
        var navy=Mat("Human stories wainscot",new Color(.08f,.11f,.20f));
        // Natural history wing (x -37..-11, z -9..9); its east side opens to the hall.
        Wainscot(gallery,new Vector3(-36.85f,0,-8.85f),new Vector3(-36.85f,0,8.85f),Vector3.right,sage,gold);
        Wainscot(gallery,new Vector3(-36.85f,0,8.85f),new Vector3(-11.2f,0,8.85f),Vector3.back,sage,gold);
        Wainscot(gallery,new Vector3(-36.85f,0,-8.85f),new Vector3(-11.2f,0,-8.85f),Vector3.forward,sage,gold);
        // Painting gallery (x 11..37, z -9..9); its west side opens to the hall.
        Wainscot(gallery,new Vector3(36.85f,0,-8.85f),new Vector3(36.85f,0,8.85f),Vector3.left,red,gold);
        Wainscot(gallery,new Vector3(11.2f,0,8.85f),new Vector3(36.85f,0,8.85f),Vector3.back,red,gold);
        Wainscot(gallery,new Vector3(11.2f,0,-8.85f),new Vector3(36.85f,0,-8.85f),Vector3.forward,red,gold);
        // Human stories (x -10.5..10.5, z 13..35); its south side has the doorway.
        Wainscot(gallery,new Vector3(-10.35f,0,13.15f),new Vector3(-10.35f,0,34.85f),Vector3.right,navy,gold);
        Wainscot(gallery,new Vector3(10.35f,0,13.15f),new Vector3(10.35f,0,34.85f),Vector3.left,navy,gold);
        Wainscot(gallery,new Vector3(-10.35f,0,34.85f),new Vector3(10.35f,0,34.85f),Vector3.back,navy,gold);
        Wainscot(gallery,new Vector3(-10.35f,0,13.15f),new Vector3(-2.1f,0,13.15f),Vector3.forward,navy,gold);
        Wainscot(gallery,new Vector3(2.1f,0,13.15f),new Vector3(10.35f,0,13.15f),Vector3.forward,navy,gold);

        // In front of the wall pilasters (their faces are at z 8.65).
        Timeline(gallery,new Vector3(-24,4.0f,8.58f),9f);
        Vitrine(gallery,new Vector3(-36.2f,0,-6.2f),-90f,0,gold);
        Vitrine(gallery,new Vector3(-36.2f,0,-1.6f),-90f,1,gold);
        Vitrine(gallery,new Vector3(-31f,0,-8.2f),180f,2,gold);
        Vitrine(gallery,new Vector3(-17f,0,-8.2f),180f,3,gold);

        Painting(gallery,438817,"The Dance Class","Edgar Degas / 1874",new Vector3(23f,3.0f,-8.70f),gold,180f,2.5f);
        Painting(gallery,436947,"Boating","Edouard Manet / 1874",new Vector3(30.5f,3.0f,-8.70f),gold,180f,3.0f);
        Painting(gallery,10497,"The Oxbow","Thomas Cole / 1836",new Vector3(36.70f,3.1f,0f),gold,90f,4.4f);
        Painting(gallery,437329,"The Abduction of the Sabine Women","Nicolas Poussin / about 1633-34",new Vector3(-10.20f,3.0f,24f),gold,-90f,3.4f);
        Painting(gallery,11122,"The Gulf Stream","Winslow Homer / 1899",new Vector3(10.20f,3.0f,24f),gold,90f,3.4f);
    }

    /// <summary>A darker band along the lower wall, topped by a brass rail.</summary>
    private static void Wainscot(Transform parent,Vector3 from,Vector3 to,Vector3 inward,Material band,Material rail)
    {
        Vector3 along=to-from;float length=along.magnitude;if(length<.1f)return;
        bool alongX=Mathf.Abs(along.x)>Mathf.Abs(along.z);
        Vector3 middle=(from+to)*.5f;
        Box(parent,"Wainscot",middle+inward*.025f+Vector3.up*.55f,alongX?new Vector3(length,1.1f,.04f):new Vector3(.04f,1.1f,length),band,false);
        Box(parent,"Wainscot rail",middle+inward*.05f+Vector3.up*1.13f,alongX?new Vector3(length,.06f,.07f):new Vector3(.07f,.06f,length),rail,false);
        Box(parent,"Skirting",middle+inward*.04f+Vector3.up*.06f,alongX?new Vector3(length,.12f,.05f):new Vector3(.05f,.12f,length),rail,false);
    }

    /// <summary>The three periods of the dinosaur era, drawn to scale, on the wall behind the skeletons.</summary>
    private static void Timeline(Transform parent,Vector3 centre,float width)
    {
        var periods=new[]{("TRIASSIC","252-201 million years ago",51f,new Color(.55f,.30f,.48f)),("JURASSIC","201-145 million years ago",56f,new Color(.20f,.48f,.46f)),("CRETACEOUS","145-66 million years ago",79f,new Color(.76f,.52f,.20f))};
        float total=186f,x=centre.x-width/2f;
        Box(parent,"Timeline backing",centre+new Vector3(0,.05f,.02f),new Vector3(width+.3f,1.25f,.03f),Mat("Timeline backing",new Color(.06f,.06f,.05f)),false);
        foreach(var (name,years,span,colour) in periods)
        {
            float w=width*span/total;
            var band=Mat("Timeline "+name,colour);band.EnableKeyword("_EMISSION");band.SetColor("_EmissionColor",colour*.35f);
            Box(parent,"Timeline "+name,new Vector3(x+w/2f,centre.y,centre.z-.01f),new Vector3(w-.04f,.62f,.03f),band,false);
            Text(parent,name,new Vector3(x+w/2f,centre.y+.10f,centre.z-.04f),2.2f,new Vector2(w-.1f,.3f),Color.white,FontStyles.Bold);
            Text(parent,years,new Vector3(x+w/2f,centre.y-.15f,centre.z-.04f),1.3f,new Vector2(w-.1f,.25f),new Color(1,1,1,.85f),FontStyles.Normal);
            x+=w;
        }
        Text(parent,"THE AGE OF DINOSAURS",new Vector3(centre.x,centre.y+.48f,centre.z-.04f),1.9f,new Vector2(width,.25f),new Color(.88f,.80f,.63f),FontStyles.Bold);
    }

    /// <summary>A glass-topped specimen case with a lit display and a small caption.</summary>
    private static void Vitrine(Transform parent,Vector3 position,float yaw,int kind,Material brass)
    {
        var holder=new GameObject("Specimen case").transform;holder.SetParent(parent,false);holder.localPosition=position;holder.localRotation=Quaternion.Euler(0,yaw,0);
        var cabinet=Mat("Specimen cabinet",new Color(.16f,.10f,.06f));
        Box(holder,"Case cabinet",new Vector3(0,.45f,0),new Vector3(1.8f,.9f,.75f),cabinet,true);
        Box(holder,"Case display bed",new Vector3(0,.915f,0),new Vector3(1.7f,.03f,.65f),Mat("Specimen bed",new Color(.80f,.74f,.62f)),false);
        // An open case: brass posts and lid frame the specimens. (A transparent
        // pane rendered opaque in the player build and hid them.)
        Box(holder,"Case lid",new Vector3(0,1.655f,0),new Vector3(1.86f,.04f,.81f),brass,false);
        foreach(int sx in new[]{-1,1})foreach(int sz in new[]{-1,1})Box(holder,"Case post",new Vector3(sx*.89f,1.28f,sz*.365f),new Vector3(.03f,.72f,.03f),brass,false);
        string title;
        switch(kind)
        {
            case 0:
                title="AMMONITES / about 200 million years old";
                var shell=Mat("Ammonite stone",new Color(.62f,.50f,.36f));
                foreach(float x in new[]{-.55f,0f,.55f})
                    for(int i=0;i<10;i++)
                    {
                        // A logarithmic spiral of shrinking chambers reads as a coiled shell.
                        float a=i*.75f,radius=.16f*Mathf.Exp(-.17f*i);
                        var chamber=GameObject.CreatePrimitive(PrimitiveType.Sphere);Object.Destroy(chamber.GetComponent<Collider>());
                        chamber.transform.SetParent(holder,false);chamber.transform.localPosition=new Vector3(x+Mathf.Cos(a)*radius*.8f,1.10f+Mathf.Sin(a)*radius*.8f,.05f);
                        chamber.transform.localScale=new Vector3(radius*.9f,radius*.9f,.07f);chamber.GetComponent<Renderer>().sharedMaterial=shell;
                    }
                break;
            case 1:
                title="MINERALS / crystals grown deep underground";
                var tones=new[]{new Color(.55f,.30f,.80f),new Color(.82f,.90f,1f),new Color(.95f,.68f,.18f),new Color(.18f,.62f,.42f),new Color(.80f,.26f,.30f)};
                for(int i=0;i<5;i++)
                {
                    var m=Mat("Mineral "+i,tones[i]);m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",tones[i]*.45f);m.SetFloat("_Smoothness",.85f);
                    for(int j=0;j<3;j++)
                    {
                        var crystal=GameObject.CreatePrimitive(PrimitiveType.Cube);Object.Destroy(crystal.GetComponent<Collider>());
                        crystal.transform.SetParent(holder,false);crystal.transform.localPosition=new Vector3(-.64f+i*.32f+(j-1)*.05f,1.0f+j*.02f,(j-1)*.06f);
                        crystal.transform.localRotation=Quaternion.Euler(12f*(j-1),25f*i+30f*j,18f*(1-j));crystal.transform.localScale=new Vector3(.06f,.16f+.05f*j,.06f);
                        crystal.GetComponent<Renderer>().sharedMaterial=m;
                    }
                }
                break;
            case 2:
                title="SHELLS AND CORALS / life of ancient seas";
                var coral=Mat("Coral",new Color(.92f,.45f,.32f));var pink=Mat("Sea shell",new Color(.95f,.78f,.70f));
                for(int i=0;i<4;i++)
                {
                    var branch=GameObject.CreatePrimitive(PrimitiveType.Cylinder);Object.Destroy(branch.GetComponent<Collider>());
                    branch.transform.SetParent(holder,false);branch.transform.localPosition=new Vector3(-.5f+(i%2)*.08f,1.06f,(i-1.5f)*.06f);
                    branch.transform.localRotation=Quaternion.Euler(0,0,-30f+i*20f);branch.transform.localScale=new Vector3(.03f,.14f,.03f);branch.GetComponent<Renderer>().sharedMaterial=coral;
                }
                foreach(float x in new[]{.0f,.3f,.6f})
                {
                    var s1=GameObject.CreatePrimitive(PrimitiveType.Sphere);Object.Destroy(s1.GetComponent<Collider>());
                    s1.transform.SetParent(holder,false);s1.transform.localPosition=new Vector3(x,.97f,0);s1.transform.localScale=new Vector3(.18f,.07f,.14f);s1.GetComponent<Renderer>().sharedMaterial=pink;
                }
                break;
            default:
                title="FOSSIL TEETH / casts of predator teeth";
                var tooth=Mat("Fossil tooth",new Color(.86f,.80f,.66f));
                for(int i=0;i<6;i++)
                {
                    var t=GameObject.CreatePrimitive(PrimitiveType.Capsule);Object.Destroy(t.GetComponent<Collider>());
                    t.transform.SetParent(holder,false);t.transform.localPosition=new Vector3(-.6f+i*.24f,1.0f,0);
                    t.transform.localRotation=Quaternion.Euler(0,0,12f);t.transform.localScale=new Vector3(.05f,.06f+.012f*i,.05f);t.GetComponent<Renderer>().sharedMaterial=tooth;
                }
                break;
        }
        Box(holder,"Case caption",new Vector3(0,.78f,-.39f),new Vector3(1.5f,.16f,.02f),Mat("Case caption slate",new Color(.05f,.06f,.06f)),false);
        Text(holder,title,new Vector3(0,.78f,-.405f),.9f,new Vector2(1.45f,.14f),new Color(.88f,.80f,.63f),FontStyles.Bold);
        var glow=new GameObject("Case light");glow.transform.SetParent(holder,false);glow.transform.localPosition=new Vector3(0,1.55f,0);
        var light=glow.AddComponent<Light>();light.type=LightType.Point;light.range=1.8f;light.intensity=1.6f;light.color=new Color(1f,.92f,.78f);light.shadows=LightShadows.None;
    }

    private static void Text(Transform parent,string content,Vector3 p,float size,Vector2 dimensions,Color colour,FontStyles style)
    {
        var go=new GameObject(content,typeof(TextMeshPro));go.transform.SetParent(parent,false);go.transform.localPosition=p;
        var t=go.GetComponent<TextMeshPro>();t.text=content;t.fontSize=size;t.color=colour;t.fontStyle=style;t.alignment=TextAlignmentOptions.Center;t.rectTransform.sizeDelta=dimensions;
        t.enableAutoSizing=true;t.fontSizeMin=size*.5f;t.fontSizeMax=size;
    }

    public static void Populate(Transform gallery)
    {
        int i=0;
        foreach(Vector3 p in new[]{new Vector3(-18,0,2),new Vector3(-29,0,6),new Vector3(-20,0,-6),new Vector3(16,0,4),new Vector3(28,0,4),new Vector3(32,0,-2),new Vector3(-4,0,23),new Vector3(4,0,29)})
            ScenarioPopulation.Spawn(gallery,"Museum visitor "+(++i),gallery.TransformPoint(p),i%2==0?"CafeWoman":"Modern","museum visitor",true,"museum");
    }

    private static void Wing(Transform gallery,string name,Vector3 centre,Vector2 size,int doorSide,Material floor,Material wall,Material wood,Material gold)
    {
        var root=new GameObject(name);root.transform.SetParent(gallery,false);root.transform.localPosition=centre;
        float x=size.x/2,z=size.y/2;
        Box(root.transform,"Wing walkable floor",new Vector3(0,-.15f,0),new Vector3(size.x,.3f,size.y),floor,true);
        Box(root.transform,"Coffered ceiling",new Vector3(0,6.4f,0),new Vector3(size.x,.2f,size.y),wood,false);
        foreach(int side in new[]{-1,1})
        {
            if(side==doorSide)
            {
                foreach(int end in new[]{-1,1})Box(root.transform,"Side entrance wing",new Vector3(side*x,3.2f,end*(z+2)/2),new Vector3(.3f,6.4f,z-2),wall,true);
                Box(root.transform,"Side door lintel",new Vector3(side*x,5,0),new Vector3(.3f,2.8f,4),wall,true);
            }
            else Box(root.transform,"Wing side wall",new Vector3(side*x,3.2f,0),new Vector3(.3f,6.4f,size.y),wall,true);
            if(doorSide==0&&side==-1)
            {
                foreach(int end in new[]{-1,1})Box(root.transform,"History doorway wall",new Vector3(end*(x+2)/2,3.2f,-z),new Vector3(x-2,6.4f,.3f),wall,true);
                Box(root.transform,"History door lintel",new Vector3(0,5,-z),new Vector3(4,2.8f,.3f),wall,true);
            }
            else Box(root.transform,"Wing end wall",new Vector3(0,3.2f,side*z),new Vector3(size.x,6.4f,.3f),wall,true);
        }
        for(float p=-x+2;p<x;p+=4)
        {
            Box(root.transform,"Stone wall pilaster",new Vector3(p,3,z-.2f),new Vector3(.35f,6,.3f),floor,false);
            Box(root.transform,"Ceiling cross beam",new Vector3(p,6.12f,0),new Vector3(.22f,.3f,size.y),floor,false);
        }
        foreach(float p in new[]{-size.x*.25f,size.x*.25f})
        {
            var go=new GameObject("Warm museum wing fill");go.transform.SetParent(root.transform,false);go.transform.localPosition=new Vector3(p,5,0);
            var light=go.AddComponent<Light>();light.type=LightType.Point;light.color=new Color(1,.88f,.68f);light.intensity=30;light.range=22;
            Box(root.transform,"Gallery light fixture",new Vector3(p,5.8f,0),new Vector3(1.5f,.08f,.15f),gold,false);
        }
    }

    private static void Skeleton(Transform parent,string resource,Vector3 p,string title,float scale=1)
    {
        var prefab=Resources.Load<GameObject>("LumenCollection/"+resource);if(prefab==null)return;
        var exhibit=Object.Instantiate(prefab,parent,false);exhibit.transform.localPosition=p;exhibit.transform.localScale=Vector3.one*scale;
        exhibit.name=title;var data=exhibit.AddComponent<ObjectMetadata>();data.objectName=title;data.displayName=title;data.scenario="museum";data.category="Interpretive skeletal reconstruction";data.isInteractable=true;
        data.description="An original schematic skeletal reconstruction made for this exhibit. It shows the spine, ribs, limbs, tail and open skull structure. It is not a scanned specimen or a scientifically exact anatomical reconstruction.";data.descriptionSummary=data.description;
        Box(parent,"Exhibit caption backing",p+new Vector3(0,.43f,-2.0f),new Vector3(4.9f,.55f,.045f),Mat("Skeleton caption slate",new Color(.045f,.075f,.08f)),false);
        Label(parent,title,p+new Vector3(0,.55f,-2.04f),1.15f,new Vector2(4.7f,.24f));
        Label(parent,"ORIGINAL INTERPRETIVE MODEL / NOT A SCANNED SPECIMEN",p+new Vector3(0,.30f,-2.04f),.80f,new Vector2(4.7f,.20f));
        LearningModelInspection.MakeSelectable(exhibit);
        var spot=new GameObject("Skeleton exhibit lighting");spot.transform.SetParent(parent,false);spot.transform.localPosition=p+new Vector3(0,4.8f,-2.8f);spot.transform.LookAt(parent.TransformPoint(p+Vector3.up*1.5f));
        var light=spot.AddComponent<Light>();light.type=LightType.Spot;light.spotAngle=65;light.range=10;light.intensity=9;light.color=new Color(.96f,.94f,.87f);light.shadows=LightShadows.None;
    }

    /// <summary>The arrival hall: paintings on its walls, so the first room already feels like a museum.</summary>
    public static void DressArrivalHall(Transform gallery)
    {
        Material gold=Mat("Arrival hall gilt frame",new Color(.70f,.52f,.22f));
        // Back wall, either side of the passage to Human Stories (viewer faces +z).
        Painting(gallery,437881,"Young Woman with a Water Pitcher","Johannes Vermeer / about 1662",new Vector3(-6.1f,3.05f,8.78f),gold,0f,2.6f);
        Painting(gallery,437394,"Aristotle with a Bust of Homer","Rembrandt / 1653",new Vector3(6.1f,3.05f,8.78f),gold,0f,2.6f);
        // Side walls, either side of the doorways to the two wings.
        Painting(gallery,436524,"Sunflowers","Vincent van Gogh / 1887",new Vector3(-10.10f,2.75f,-3.9f),gold,-90f,2.8f);
        Painting(gallery,435809,"The Harvesters","Pieter Bruegel the Elder / 1565",new Vector3(-10.10f,2.75f,6.0f),gold,-90f,3.3f);
        Painting(gallery,436528,"Irises","Vincent van Gogh / 1890",new Vector3(10.10f,2.75f,-3.9f),gold,90f,2.9f);
        Painting(gallery,435868,"The Card Players","Paul Cézanne / 1890-92",new Vector3(10.10f,2.75f,6.0f),gold,90f,3.1f);
        // The painting wing gets one more portrait beside its entrance.
        Painting(gallery,436532,"Self-Portrait with a Straw Hat","Vincent van Gogh / 1887",new Vector3(16f,3.0f,-8.70f),gold,180f,2.4f);
    }

    private static void Painting(Transform parent,int number,string title,string artist,Vector3 position,Material frame)=>Painting(parent,number,title,artist,position,frame,0f,5.8f);

    private static void Painting(Transform parent,int number,string title,string artist,Vector3 position,Material frame,float yaw,float width)
    {
        Texture2D texture=Resources.Load<Texture2D>("MuseumPaintings/Met"+number);if(texture==null)return;
        var holder=new GameObject(title+" (hung)");holder.transform.SetParent(parent,false);holder.transform.localPosition=position;holder.transform.localRotation=Quaternion.Euler(0,yaw,0);
        parent=holder.transform;position=Vector3.zero;
        // Textures are scaled to powers of two on import (so they compress); the
        // painting's real proportions come from the manifest.
        float aspect=PaintingAspect(number,(float)texture.width/texture.height);
        float height=width/aspect;
        if(height>width*1.35f){height=width*1.35f;width=height*aspect;}
        var quad=GameObject.CreatePrimitive(PrimitiveType.Quad);quad.name=title;quad.transform.SetParent(parent,false);quad.transform.localPosition=position;quad.transform.localScale=new Vector3(width,height,1);
        var template=Resources.Load<Material>("MuseumPaintings/PaintingSurface");
        var material=template!=null?LumenRuntimeResources.Own(new Material(template)):LumenRuntimeResources.Own(new Material(Shader.Find("Universal Render Pipeline/Unlit")));
        material.mainTexture=texture;quad.GetComponent<Renderer>().sharedMaterial=material;
        foreach(int s in new[]{-1,1})
        {
            Box(parent,"Bronze painting frame",position+new Vector3(s*(width/2+.06f),0,0),new Vector3(.12f,height+.24f,.10f),frame,false);
            Box(parent,"Bronze painting frame",position+new Vector3(0,s*(height/2+.06f),0),new Vector3(width+.24f,.12f,.10f),frame,false);
        }
        Vector3 caption=position+new Vector3(0,-height/2-.45f,-.22f);
        // Dark plaques keep the captions readable across pale wall pilasters.
        float plaque=Mathf.Max(3.2f,width+.8f);
        Box(parent,"Painting caption plaque",caption+new Vector3(0,0,.03f),new Vector3(plaque,.75f,.035f),Mat("Painting caption backing",new Color(.045f,.035f,.025f)),false);
        Label(parent,title,caption+Vector3.up*.13f,width<4?1.9f:2.4f,new Vector2(plaque-.2f,.32f));
        Label(parent,artist+" / The Met / Public Domain",caption-Vector3.up*.17f,width<4?1.15f:1.4f,new Vector2(plaque-.2f,.28f));
        var lamp=new GameObject("Picture light");lamp.transform.SetParent(parent,false);lamp.transform.localPosition=position+new Vector3(0,height/2+.9f,-1.3f);
        lamp.transform.LookAt(parent.TransformPoint(position));
        var spot=lamp.AddComponent<Light>();spot.type=LightType.Spot;spot.spotAngle=58;spot.range=5.5f;spot.intensity=5f;spot.color=new Color(1f,.93f,.80f);spot.shadows=LightShadows.None;
        var data=quad.AddComponent<ObjectMetadata>();data.objectName=title;data.displayName=title;data.scenario="museum";data.category="Historical painting";data.isInteractable=true;
        data.description=title+" by "+artist+". Public-domain image from The Metropolitan Museum of Art Open Access collection, object "+number+". Interpret the painting as an artist's composition, not a photographic record.";data.descriptionSummary=data.description;
        LearningModelInspection.MakeSelectable(quad);
    }
    private static System.Collections.Generic.Dictionary<int,float> aspects;
    /// <summary>Width over height of the original image, from MuseumPaintings/manifest.json.</summary>
    public static float PaintingAspect(int number,float fallback)
    {
        if(aspects==null)
        {
            aspects=new System.Collections.Generic.Dictionary<int,float>();
            var manifest=Resources.Load<TextAsset>("MuseumPaintings/manifest");
            if(manifest!=null)
                foreach(System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(manifest.text,
                    "\"id\":\\s*(\\d+)[^{}]*?\"width\":\\s*(\\d+),\\s*\"height\":\\s*(\\d+)"))
                {
                    float w=float.Parse(m.Groups[2].Value),h=float.Parse(m.Groups[3].Value);
                    if(h>0)aspects[int.Parse(m.Groups[1].Value)]=w/h;
                }
        }
        return aspects.TryGetValue(number,out float aspect)?aspect:fallback;
    }

    private static GameObject Box(Transform parent,string name,Vector3 p,Vector3 scale,Material material,bool collision)
    {
        var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.SetParent(parent,false);go.transform.localPosition=p;go.transform.localScale=scale;go.GetComponent<Renderer>().sharedMaterial=material;go.GetComponent<Collider>().enabled=collision;return go;
    }
    private static void Label(Transform parent,string content,Vector3 p,float size,Vector2 dimensions)
    {
        var go=new GameObject(content,typeof(TextMeshPro));go.transform.SetParent(parent,false);go.transform.localPosition=p;
        var t=go.GetComponent<TextMeshPro>();t.text=content;t.fontSize=size;t.color=new Color(.88f,.80f,.63f);t.alignment=TextAlignmentOptions.Center;t.rectTransform.sizeDelta=dimensions;
    }
    private static Material Mat(string name,Color color)=>LumenRuntimeResources.Own(new Material(Shader.Find("Universal Render Pipeline/Lit")){name=name,color=color});
}
