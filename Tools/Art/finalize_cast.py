"""Locally authored, weighted wardrobe pass; reads preserved Unity anatomy exports.
Writes only this implementation's Art directory. No provider or network calls.
"""
from pathlib import Path
import sys, math, json, hashlib
HERE=Path(__file__).resolve()
PROJECT=HERE.parents[2]
source=(HERE.parent/'create_tailored_characters.py').read_text()
source=source[:source.index('selection=sys.argv')]
# Ease the curator mantle over the shoulders and use interpolated rig weights.
source=source.replace("[(neck-.25,.305,.19),(neck-.13,.29,.18),(neck-.015,.19,.115),(neck+.015,.09,.083)]", "[(neck-.43,.255,.175),(neck-.31,.275,.175),(neck-.17,.265,.155),(neck-.045,.19,.115),(neck+.012,.091,.083)]")
source=source.replace("[(neck-.25,.308,.193),(neck-.235,.307,.192)]", "[(neck-.43,.258,.178),(neck-.415,.258,.178)]")
source=source.replace("(.018,.025,.032) if mystic", "(.055,.075,.082) if mystic")
source=source.replace('dist=.00005','dist=.004')
source=source.replace('scene.render.threads=4','scene.render.threads=2')
source=source.replace('scene.render.resolution_x=1100;scene.render.resolution_y=1300','scene.render.resolution_x=750 if "--quick" in sys.argv else 1100;scene.render.resolution_y=900 if "--quick" in sys.argv else 1300')
source=source.replace("            for o in PARTS[-2:]:\n                o.vertex_groups.clear();g=o.vertex_groups.new(name='Bip01 Spine2');g.add(list(range(len(o.data.vertices))),1,'REPLACE')", "            # Mantle retains barycentrically transferred shoulder/spine weights.")
# Keep Kai's authored native hair silhouette and scalp; the former replacement
# exposed a white strip and protruding tubular locks in neutral-light review.
source=source.replace("kai_scalp=hero and '_head'", "kai_scalp=False and hero and '_head'")
source=source.replace("(hero and 'opacity'", "(False and hero and 'opacity'")
hair_start=source.index("        scalp=[(fi,tri)");hair_end=source.index("        scar=material",hair_start)
source=source[:hair_start]+source[hair_end:]
source=source.replace("],ivory if hero else trim)","],leather if hero else trim)")
source=source.replace("node.image=tex", "node.image=bpy.data.images.load(str(DEST/(name+'.png')),check_existing=False)")
source=source.replace("shell('Split tailored coat tails',[(hip-.23,width+.045,depth+.035),(hip-.12,width+.03,depth+.020),(hip+.04,width+.01,depth),(hip+.12,width,depth)],plain,split=.035 if hero else .065,pleats=.0025)","draped_skirt('Fitted split explorer coat',hip-.23,hip+.12,plain,split=.035 if hero else .065)")
source=source.replace("shell('Woven waist sash' if hero else 'Waistcoat belt',[(hip+.09,width+.014,depth+.014),(hip+.13,width+.012,depth+.012)],leather if hero else trim)","conformal_band('Fitted explorer waist belt',hip+.09,hip+.13,leather if hero else trim)")
exec(compile(source,str(HERE.parent/'create_tailored_characters.py'),'exec'),globals())
# Reuse the original exact-anatomy preparation without its outfit design.
prefix=source[source.index('def create(character,style):'):source.index("    hip=BONES['Bip01 Pelvis'].z;neck=BONES['Bip01 Neck'].z",source.index('def create(character,style):'))]
exec(prefix.replace('def create(character,style):','def prepare(character,style):'),globals())

def waist_points(z,ease=.006):
    result=[]
    for i in range(64):
        # Begin inside the A-pose wrists: an outside ray can hit a hand/forearm
        # at waist height and incorrectly expand a skirt toward the arms.
        t=i*math.tau/64;axis=Vector((math.cos(t),math.sin(t),0));hit=BVH.ray_cast(axis*.29+Vector((0,0,z)),-axis,.55)[0]
        radius=max(.08,min(.245,hit.dot(axis))) if hit else .17
        result.append((axis,radius+ease))
    return result

def conformal_band(name,bottom,top,mat,ease=.013):
    vv=[];ff=[]
    for z in [bottom,top]:
        for axis,radius in waist_points(z,ease):p=axis*radius;vv.append((p.x,p.y,z))
    for i in range(64):b=(i+1)%64;ff.append((i,b,b+64,i+64))
    mesh=bpy.data.meshes.new(name);mesh.from_pydata(vv,[],ff);mesh.update();o=bpy.data.objects.new(name,mesh);bpy.context.collection.objects.link(o);return finish(o,name,mat)

def draped_skirt(name,bottom,top,mat,split=0,hem=None,stripes=None,hem_height=.018,waist_ease=.008):
    base=waist_points(top,waist_ease);vv=[];ff=[]
    for row in range(9):
        progress=row/8;z=bottom+(top-bottom)*progress
        for i,(axis,radius) in enumerate(base):
            ease=.038*(1-progress)**1.5+.0025*math.sin(i*math.tau/64*12)*(1-progress)
            p=axis*(radius+ease);vv.append((p.x,p.y,z))
    for row in range(8):
        for i in range(64):
            t=(i+.5)*math.tau/64
            if split and row<7 and math.sin(t)<-.7 and abs(math.cos(t))*base[i][1]<split:continue
            a=row*64+i;b=row*64+(i+1)%64;ff.append((a,b,b+64,a+64))
    if max(abs(v[0]) for v in vv)>.29:raise ValueError('Garment ease exceeds torso bounds: '+name)
    mesh=bpy.data.meshes.new(name);mesh.from_pydata(vv,[],ff);mesh.update();o=bpy.data.objects.new(name,mesh);bpy.context.collection.objects.link(o);finish(o,name,mat)
    if hem:
        mesh.materials.append(hem)
        for face in mesh.polygons:
            if face.center.z<bottom+hem_height:face.material_index=1
    if stripes:
        # Clavi: two vertical bands running down the front and back.
        stripe_mat,stripe_x,half=stripes
        mesh.materials.append(stripe_mat);index=len(mesh.materials)-1
        for face in mesh.polygons:
            if face.material_index==0 and abs(abs(face.center.x)-stripe_x)<half:face.material_index=index
    return o

PROJ=None
def projection_surface(objects):
    """Projection target for details: the fitted garments plus any outer layers (skirt)."""
    global PROJ
    vv=[];ff=[]
    for o in objects:
        off=len(vv);vv.extend(o.matrix_world@v.co for v in o.data.vertices)
        ff.extend(tuple(off+i for i in f.vertices) for f in o.data.polygons)
    PROJ=BVHTree.FromPolygons(vv,ff,all_triangles=False)

def project(origin,direction,reach=.6):
    """First garment hit along a ray, with an outward-facing normal."""
    tree=PROJ or BVH
    hit,normal,_,_=tree.ray_cast(Vector(origin),Vector(direction).normalized(),reach)
    if hit is None:return None,None
    if normal.dot(Vector(direction))>0:normal=-normal
    return hit,normal

def surface_ribbon(name,points,width,mat,back=False,offset=.005):
    """A strip lying on the garment (front or back), not floating in front of it."""
    sign=1 if back else -1;vv=[]
    for x,z in points:
        for dx in (-width/2,width/2):
            hit,normal=project((x+dx,sign*.6,z),(0,-sign,0))
            vv.append(tuple(hit+normal*offset) if hit else (x+dx,sign*.16,z))
    ff=[(i,i+1,i+3,i+2) if not back else (i+2,i+3,i+1,i) for i in range(0,len(vv)-2,2)]
    mesh=bpy.data.meshes.new(name);mesh.from_pydata(vv,[],ff);mesh.update()
    o=bpy.data.objects.new(name,mesh);bpy.context.collection.objects.link(o)
    orient(o,lambda c:Vector((0,sign,0)));return finish(o,name,mat)

def draped_mantle(name,top,bottom,width,mat,border,folds=5,amp=.0065,ease=.016,border_width=.034):
    """A broad wool mantle wrapped diagonally: over one shoulder, across the chest and
    back, under the other arm. The loop is where a tilted plane meets the garment;
    the cloth is projected onto the garment and given soft lengthwise folds."""
    tx,tz=top;bx,bz=bottom
    along=Vector((tx-bx,0,tz-bz)).normalized();depth=Vector((0,1,0))
    across=depth.cross(along).normalized()
    centre=Vector(((tx+bx)/2,.012,(tz+bz)/2))
    N=120;K=13;loop=[]
    for i in range(N):
        phi=i*math.tau/N;r=(math.cos(phi)*along+math.sin(phi)*depth).normalized()
        hit,normal=project(centre+r*.7,-r,1.0)
        loop.append([hit if hit else centre+r*.17,r])
    for _ in range(3):
        pts=[p for p,_ in loop]
        for i in range(N):loop[i][0]=(pts[i-1]+pts[i]*2+pts[(i+1)%N])/4
    vv=[];uvs=[];length=0
    for i,(h,r) in enumerate(loop):
        if i:length+=(h-loop[i-1][0]).length
        for k in range(K):
            f=k/(K-1);a=(f-.5)*width
            s=h+across*a
            hit,normal=project(s+r*.22,-r,.45)
            base=hit if hit else s
            n=normal if hit else r
            fold=amp*(.5+.5*math.cos(math.tau*folds*f))*(1-abs(f-.5)*1.2)
            vv.append(tuple(base+n*(ease+fold)));uvs.append((length*2.2,f))
    ff=[];mats=[]
    for i in range(N):
        j=(i+1)%N
        for k in range(K-1):
            ff.append((i*K+k,i*K+k+1,j*K+k+1,j*K+k))
            centre_f=(k+.5)/(K-1)
            mats.append(1 if min(centre_f,1-centre_f)*width<border_width else 0)
    # Relax the cloth along its length so the fold lines run smoothly.
    grid=[Vector(v) for v in vv]
    for _ in range(2):
        grid=[(grid[((i-1)%N)*K+k]+grid[i*K+k]*2+grid[((i+1)%N)*K+k])/4 for i in range(N) for k in range(K)]
    vv=[tuple(v) for v in grid]
    mesh=bpy.data.meshes.new(name);mesh.from_pydata(vv,[],ff);mesh.update()
    o=bpy.data.objects.new(name,mesh);bpy.context.collection.objects.link(o)
    uv=mesh.uv_layers.new(name='UVMap')
    for poly in mesh.polygons:
        for li in poly.loop_indices:uv.data[li].uv=uvs[mesh.loops[li].vertex_index]
    finish(o,name,mat)
    mesh.materials.append(border)
    for poly,m in zip(mesh.polygons,mats):poly.material_index=m
    return o

def hanging_end(name,x,top,bottom,width_top,width_bottom,mat,border,back=False,ease=.030,folds=3,amp=.008,border_width=.03):
    """The free end of a mantle falling from the shoulder, front or back."""
    sign=1 if back else -1;rows=18;K=9;vv=[];uvs=[]
    for j in range(rows):
        t=j/(rows-1);z=top+(bottom-top)*t;w=width_top+(width_bottom-width_top)*t
        for k in range(K):
            f=k/(K-1);px=x+(f-.5)*w
            hit,normal=project((px,sign*.6,z),(0,-sign,0))
            fold=amp*(.5+.5*math.cos(math.tau*folds*f+t*1.3))*min(1,t*3)
            base=hit if hit else Vector((px,sign*.15,z));n=normal if hit else Vector((0,sign,0))
            vv.append(tuple(base+n*(ease+fold+.012*t)));uvs.append((f*w*2.2,z*2.2))
    ff=[];mats=[]
    for j in range(rows-1):
        for k in range(K-1):
            a=j*K+k;quad=(a,a+1,a+K+1,a+K)
            ff.append(quad if back else quad[::-1])
            f=(k+.5)/(K-1);w=width_top+(width_bottom-width_top)*(j+.5)/(rows-1)
            mats.append(1 if min(f,1-f)*w<border_width or j>=rows-2 else 0)
    mesh=bpy.data.meshes.new(name);mesh.from_pydata(vv,[],ff);mesh.update()
    o=bpy.data.objects.new(name,mesh);bpy.context.collection.objects.link(o)
    uv=mesh.uv_layers.new(name='UVMap')
    for poly in mesh.polygons:
        for li in poly.loop_indices:uv.data[li].uv=uvs[mesh.loops[li].vertex_index]
    orient(o,lambda c:Vector((0,1 if back else -1,0)))
    finish(o,name,mat);mesh.materials.append(border)
    for poly,m in zip(mesh.polygons,mats):poly.material_index=m
    return o

def back_cloak(name,top,bottom,mat,border,rows=22,K=27,border_width=.022):
    """A wool cloak hanging from the shoulders down the back, with soft vertical folds.
    It stays clear of the arms: narrow across the shoulders, wider below the armpits."""
    vv=[];uvs=[]
    for j in range(rows):
        t=j/(rows-1);z=top+(bottom-top)*t
        spread=math.radians(50+38*min(1,max(0,t-.12)/.3))
        ease=.016+.055*t*t;amp=.003+.013*t
        for k in range(K):
            f=k/(K-1);theta=-spread+2*spread*f
            direction=Vector((math.sin(theta),math.cos(theta),0))
            # Start inside the raised A-pose arms so the cloak never wraps onto them.
            hit,normal=project(Vector((0,.01,z))+direction*.29,-direction,.3)
            base=hit if hit else Vector((0,.01,z))+direction*.17
            fold=amp*math.sin(theta*7+t*1.1)
            p=base+direction*(ease+fold)
            if j==0:p.z+=.012
            vv.append(tuple(p));uvs.append((theta*.18*2.2,z*2.2))
    ff=[];mats=[]
    for j in range(rows-1):
        for k in range(K-1):
            a=j*K+k;ff.append((a,a+K,a+K+1,a+1))
            f=(k+.5)/(K-1)
            mats.append(1 if j>=rows-3 or min(f,1-f)<.035 else 0)
    mesh=bpy.data.meshes.new(name);mesh.from_pydata(vv,[],ff);mesh.update()
    o=bpy.data.objects.new(name,mesh);bpy.context.collection.objects.link(o)
    uv=mesh.uv_layers.new(name='UVMap')
    for poly in mesh.polygons:
        for li in poly.loop_indices:uv.data[li].uv=uvs[mesh.loops[li].vertex_index]
    orient(o,None)
    finish(o,name,mat);mesh.materials.append(border)
    for poly,m in zip(mesh.polygons,mats):poly.material_index=m
    return o

def orient(o,expected=None):
    """Make every face of a generated part point outward (Unity lights the front side only)."""
    if expected is None:expected=lambda c:Vector((c.x,c.y-.01,0))
    score=sum(p.normal.dot(expected(p.center)) for p in o.data.polygons)
    if score<0:
        bm=bmesh.new();bm.from_mesh(o.data);bmesh.ops.reverse_faces(bm,faces=list(bm.faces));bm.to_mesh(o.data);bm.free();o.data.update()
    return o

def surface_patch(name,x0,x1,z0,z1,mat,back=False,offset=.012,nx=14,nz=9):
    """A rectangular plate projected onto the front or back of the garment."""
    sign=1 if back else -1;vv=[]
    for j in range(nz):
        z=z1+(z0-z1)*j/(nz-1)
        for i in range(nx):
            x=x0+(x1-x0)*i/(nx-1)
            hit,normal=project((x,sign*.6,z),(0,-sign,0))
            vv.append(tuple(hit+normal*offset) if hit else (x,sign*.15,z))
    ff=[(j*nx+i,j*nx+i+1,(j+1)*nx+i+1,(j+1)*nx+i) for j in range(nz-1) for i in range(nx-1)]
    mesh=bpy.data.meshes.new(name);mesh.from_pydata(vv,[],ff);mesh.update()
    o=bpy.data.objects.new(name,mesh);bpy.context.collection.objects.link(o)
    orient(o,lambda c:Vector((0,sign,0)));return finish(o,name,mat)

def shoulder_plate(name,x,width,mat,offset=.016,depth=.082,n=9):
    """A curved plate over the top of the shoulder, projected from above."""
    vv=[]
    for j in range(n):
        y=-depth+2*depth*j/(n-1)
        for i in range(5):
            px=x-width/2+width*i/4
            hit,normal=project((px,y,1.9),(0,0,-1),.8)
            vv.append(tuple(hit+normal*offset) if hit else (px,y,1.35))
    # Relax the plate so its ends curve smoothly instead of following stray hits.
    pts=[Vector(v) for v in vv]
    for _ in range(3):
        pts=[(pts[max(0,j-1)*5+i]+pts[j*5+i]*2+pts[min(n-1,j+1)*5+i])/4 for j in range(n) for i in range(5)]
    vv=[tuple(v) for v in pts]
    ff=[(j*5+i,j*5+i+1,(j+1)*5+i+1,(j+1)*5+i) for j in range(n-1) for i in range(4)]
    mesh=bpy.data.meshes.new(name);mesh.from_pydata(vv,[],ff);mesh.update()
    o=bpy.data.objects.new(name,mesh);bpy.context.collection.objects.link(o)
    orient(o,lambda c:Vector((0,0,1)));return finish(o,name,mat)

def components(data,points):
    groups=[]
    for sub,s in enumerate(data['surfaces']):
        adj={}
        for k in range(0,len(s['triangles']),3):
            tri=s['triangles'][k:k+3]
            for i in tri:adj.setdefault(i,set()).update(tri)
        unseen=set(adj)
        while unseen:
            stack=[unseen.pop()];g=set(stack)
            while stack:
                for n in adj[stack.pop()]&unseen:unseen.remove(n);g.add(n);stack.append(n)
            groups.append((sub,g))
    return groups

def refitted_shirt_and_legs(style,cloth,pants,leather):
    # The clean shirt has no hood/apron. Retarget each rest vertex through its
    # weighted bone anchors, retaining four native weights and continuous UVs.
    src=json.loads((OUT/'Reference/Marcus.json').read_text())
    points=[v3(p) for p in src['vertices']]
    old={b['name']:v3(b['position']) for b in src['skeleton']}
    mapping={i:BONE_IDS[b['name']] for i,b in enumerate(src['skeleton'])}
    selection={}
    for sub,g in components(src,points):
        if '_body' not in src['surfaces'][sub]['name']:continue
        hand=sum(sum(w for b,w in zip(src['weights'][i]['bones'],src['weights'][i]['values']) if any(t in src['skeleton'][b]['name'] for t in (' Hand','Finger'))) for i in g)/len(g)
        lo=min(points[i].z for i in g);hi=max(points[i].z for i in g)
        if hand>.40:continue
        if style!='CafeHost' and lo>1.38 and len(g)<100:continue
        kind='shirt' if lo>.70 and hi>1.1 else 'shoe' if hi<.20 else 'legs' if hi<1.06 else None
        if kind:
            for i in g:selection[i]=kind
    transformed=[]
    for i,pt in enumerate(points):
        offset=Vector((0,0,0));w=src['weights'][i]
        for b,weight in zip(w['bones'],w['values']):
            name=src['skeleton'][b]['name'];offset+=(BONES[name]-old[name])*weight
        q=pt+offset
        # Female companion has a softer waist; skin/face/hands stay native.
        if style=='CafeHost' and abs(q.x)<.20 and .90<q.z<1.36:q.x*=.90
        transformed.append(q)
    result=[]
    for kind,mat in [('shirt',cloth),('legs',pants),('shoe',leather)]:
        tris=[]
        for sub,surf in enumerate(src['surfaces']):
            for k in range(0,len(surf['triangles']),3):
                t=surf['triangles'][k:k+3]
                if selection.get(t[0])==kind:tris.append(t)
        ids=sorted({i for t in tris for i in t});remap={i:n for n,i in enumerate(ids)}
        mesh=bpy.data.meshes.new(style+' continuous '+kind);mesh.from_pydata([transformed[i] for i in ids],[],[[remap[i] for i in t] for t in tris]);mesh.update()
        o=bpy.data.objects.new(mesh.name,mesh);bpy.context.collection.objects.link(o)
        for b in DATA['skeleton']:o.vertex_groups.new(name=b['name'])
        for i,n in remap.items():
            for b,w in zip(src['weights'][i]['bones'],src['weights'][i]['values']):
                if w>0:o.vertex_groups[mapping[b]].add([n],w,'REPLACE')
        uv=mesh.uv_layers.new()
        for face,tri in zip(mesh.polygons,tris):
            for li,i in zip(face.loop_indices,tri):uv.data[li].uv=(src['uv'][i]['x'],src['uv'][i]['y'])
        for v in mesh.vertices:v.co+=v.normal*.004
        finish(o,mesh.name,mat,subdivide=True);result.append(o)
    return result

def custom(character,style):
    global BVH,transfer
    prepare(character,style)
    hip=BONES['Bip01 Pelvis'].z;neck=BONES['Bip01 Neck'].z;eye=BONES['Bip01 REye'].z
    companion=style=='CafeHost';guard=style=='RomanGuard';curator=style=='MuseumMystic'
    citizen=style=='RomanCitizen';commoner=style in ('RomanCommoner','RomanWorker');worker=style=='RomanWorker'
    cloth=tinted(style+' woven cloth',(.14,.26,.23) if companion else (.035,.075,.095) if curator else (.74,.68,.55) if citizen else (.36,.055,.045) if guard else (.72,.67,.57) if commoner else (.57,.45,.29),rough=.86)
    trim=tinted(style+' woven edging',(.07,.12,.14) if companion else (.04,.19,.20) if curator else (.28,.045,.028),rough=.8)
    pants=tinted(style+' lower cloth',(.10,.14,.17) if companion else (.025,.035,.042) if curator else (.085,.06,.04) if citizen or guard or commoner else (.24,.20,.14),rough=.88)
    leather=tinted(style+' soft leather',(.10,.045,.022) if citizen or commoner else (.07,.04,.025) if guard else (.055,.037,.024),rough=.72)
    metal=tinted(style+' brushed bronze',(.30,.22,.12),rough=.54,metal=.6)
    keep=set()
    for sub,g in components(DATA,POINTS):
        if '_body' not in DATA['surfaces'][sub]['name']:continue
        hand=sum(sum(w for b,w in zip(DATA['weights'][i]['bones'],DATA['weights'][i]['values']) if any(t in DATA['skeleton'][b]['name'] for t in (' Hand','Finger'))) for i in g)/len(g)
        if hand>.50:keep.update(g)
    for tri,(sub,ordinal) in zip(FACES,indices_global()):
        body='_body' in DATA['surfaces'][sub]['name']
        uv=[DATA['uv'][i] for i in tri]
        # Exact chef-cap UV islands, including its white rim. Keep native bob.
        centre_u=sum(v['x'] for v in uv)/3;centre_v=sum(v['y'] for v in uv)/3
        hat=companion and not body and (centre_v>.80 or (centre_u>.60 and centre_v<.33))
        if (guard or curator or worker) and not body:
            z=sum(POINTS[i].z for i in tri)/3
            hat=hat or 'opacity' in DATA['surfaces'][sub]['name'] or z>eye+.083
        nativeHand=tri[0] in keep
        if nativeHand:
            centre=sum((POINTS[i] for i in tri),Vector())/3
            side=min(('L','R'),key=lambda side:(centre-BONES['Bip01 '+side+' Hand']).length_squared);hand=BONES['Bip01 '+side+' Hand'];forearm=BONES['Bip01 '+side+' Forearm']
            nativeHand=(centre-hand).dot((hand-forearm).normalized())>-.006
        if (body and not nativeHand) or hat:COVERAGE.append({'submesh':sub,'triangle':ordinal})
    fitted=refitted_shirt_and_legs(style,cloth,pants,leather)
    # Project details onto the new garment, rather than the discarded hoodie/apron.
    verts=[];faces=[];newweights=[]
    for o in fitted:
        off=len(verts);verts.extend(v.co.copy() for v in o.data.vertices);faces.extend(tuple(off+i for i in f.vertices) for f in o.data.polygons)
        for v in o.data.vertices:newweights.append({BONE_IDS[o.vertex_groups[g.group].name]:g.weight for g in v.groups})
    BVH=BVHTree.FromPolygons(verts,faces,all_triangles=False)
    def fitted_transfer(o):
        for b in DATA['skeleton']:o.vertex_groups.new(name=b['name'])
        # Match the BVH face indices to the same newly fitted polygons. Mixing
        # these with the old native face table produces invalid skirt weights.
        for v in o.data.vertices:
            p=o.matrix_world@v.co;hit,normal,face,dist=BVH.find_nearest(p)
            poly=faces[face];nearest=sorted(poly,key=lambda i:(verts[i]-hit).length_squared)[:3]
            factors=[1/max(.0001,(verts[i]-hit).length) for i in nearest];mix={}
            for i,f in zip(nearest,factors):
                for b,w in newweights[i].items():mix[b]=mix.get(b,0)+w*f
            best=sorted(mix.items(),key=lambda pair:pair[1],reverse=True)[:4];total=sum(w for b,w in best)
            for b,w in best:o.vertex_groups[b].add([v.index],w/total,'REPLACE')
    transfer=fitted_transfer
    if companion:
        # Keep the original bob silhouette, close only the removed cap's crown.
        # Espresso like the native bob below it, combed into fine grooves and
        # carried down to the nape at the back so no seam or gap shows.
        hair=tinted('Maya natural dark bob crown',(.020,.014,.010),rough=.48)
        hair.node_tree.nodes.get('Principled BSDF').inputs['Specular IOR Level'].default_value=.30
        # Fitted to the real head: each point is found by casting inward onto
        # the outermost surface (scalp or the native bob), then lifted a little,
        # more on top for volume. Front stops at the brow, back runs to the nape.
        ring=144;rows=18;centre=Vector((0,.040,eye-.030));radius=[];floor=[]
        for j in range(rows+1):
            for i in range(ring):
                angle=i*math.tau/ring;back=max(0.,math.sin(angle));fore=max(0.,-math.sin(angle))
                theta=j/rows*(math.pi/2+.55*back**1.6-.45*fore**1.4)
                d=Vector((.089*math.sin(theta)*math.cos(angle),.108*math.sin(theta)*math.sin(angle),.135*math.cos(theta))).normalized()
                hit,_,_,_=BVH.ray_cast(centre+d*.35,-d,.35)
                base=Vector((.089*math.sin(theta)*math.cos(angle),.108*math.sin(theta)*math.sin(angle),.135*math.cos(theta))).length
                # Stray strand cards must not puff the crown out.
                r=min((hit-centre).length,base*1.08) if hit is not None else base
                skin,_,_,_=BVH.ray_cast(centre,d,.35)
                inner=(skin-centre).length+.002 if skin is not None else 0.
                radius.append([d,max(r,inner),j])
                floor.append(inner)
        for _ in range(9):
            smooth=[]
            for j in range(rows+1):
                for i in range(ring):
                    k=j*ring+i;near=[radius[j*ring+(i+1)%ring][1],radius[j*ring+(i-1)%ring][1]]
                    if j>0:near.append(radius[k-ring][1])
                    if j<rows:near.append(radius[k+ring][1])
                    smooth.append(.5*radius[k][1]+.5*sum(near)/len(near))
            for k,r in enumerate(smooth):radius[k][1]=max(r,floor[k])
        vv=[];ff=[]
        for k,(d,r,j) in enumerate(radius):
            i=k%ring;angle=i*math.tau/ring
            groove=.0008*math.sin(angle*48+.7*math.sin(angle*5))*min(1.,j/3)
            fore=max(0.,-math.sin(angle))
            vv.append(tuple(centre+d*(r+.004+.006*(1-j/rows)+.007*fore*(j/rows)**2+groove)))
        for j in range(rows):
            for i in range(ring):a=j*ring+i;b=j*ring+(i+1)%ring;ff.append((a,b,b+ring,a+ring))
        mesh=bpy.data.meshes.new('Fitted native bob crown');mesh.from_pydata(vv,[],ff);mesh.update()
        crown=bpy.data.objects.new(mesh.name,mesh);bpy.context.collection.objects.link(crown);orient(crown,lambda c:c-centre);finish(crown,crown.name,hair,'Bip01 Head')
        for side in (-1,1):ribbon('Cardigan shaped front edge',[(side*.040,neck-.06),(side*.047,neck-.21),(side*.038,hip+.13)],.012,trim)
        for z in (hip+.18,hip+.26,hip+.34):ellipsoid('Small stitched cardigan button',front(.026,z,.012),(.004,.003,.004),metal)
    elif curator:
        # A tailored curator coat replaces the previous rigid shoulder mantle.
        draped_skirt('Fitted split curator coat',hip-.23,hip+.10,cloth,split=.055)
        for side in (-1,1):ribbon('Curved teal coat lapel',[(side*.045,neck-.05),(side*.092,neck-.16),(side*.034,hip+.17)],.020,trim)
        top=eye+.097;head='Bip01 Head'
        for name,levels,mat in [('Restrained top hat brim',[(top-.025,.14,.125),(top-.015,.142,.127)],leather),('Shaped top hat crown',[(top-.02,.101,.094),(top+.07,.094,.088),(top+.15,.106,.097)],cloth),('Muted teal hat ribbon',[(top-.012,.102,.095),(top+.020,.100,.094)],trim)]:
            o=shell(name,levels,mat);o.vertex_groups.clear();g=o.vertex_groups.new(name=head);g.add(list(range(len(o.data.vertices))),1,'REPLACE')
        ellipsoid('Closed cloth hat top',(0,0,top+.15),(.106,.097,.006),cloth,head)
        for z in (hip+.20,hip+.27,hip+.34):ellipsoid('Curator coat button',front(.025,z,.015),(.004,.003,.004),metal)
    elif style=='RomanCitizen':
        # Ivory wool tunic with deep red clavi, a woven hem, and a wine-red mantle
        # with a gold border wrapped over the left shoulder (Blender -x).
        clavus=tinted(style+' clavus',(.27,.035,.045),rough=.82)
        gold=tinted(style+' gold border',(.48,.32,.09),rough=.6)
        mantle=tinted(style+' mantle wool',(.23,.03,.038),rough=.92)
        skirt=draped_skirt('Draped knee length tunic',hip-.40,hip+.11,cloth,hem=gold,hem_height=.03,waist_ease=.018)
        projection_surface(fitted+[skirt])
        for back in (False,True):
            for side in (-1,1):
                surface_ribbon('Tunic clavus',[(side*.058,neck-.05-(neck-hip+.40-.03)*i/30) for i in range(31)],.024,clavus,back,offset=.004)
        surface_ribbon('Woven neckline',[(-.075+.15*i/10,neck-.035-.03*math.sin(math.pi*i/10)) for i in range(11)],.012,gold)
        conformal_band('Fitted soft leather belt',hip+.09,hip+.125,leather,ease=.026)
        ellipsoid('Bronze belt buckle',front(0,hip+.107,.022),(.016,.006,.012),metal)
        back_cloak('Wine wool cloak',neck-.02,hip-.26,mantle,gold)
        hanging_end('Cloak fall over the left shoulder',-.135,neck-.02,hip-.06,.105,.135,mantle,gold,ease=.018,folds=3,amp=.009,border_width=.014)
        ellipsoid('Bronze cloak brooch',front(-.12,neck-.045,.040),(.024,.010,.024),metal)
        ellipsoid('Brooch boss',front(-.12,neck-.045,.050),(.010,.006,.010),gold)
    elif guard:
        # A legionary: red wool tunic under iron hoop armour (lorica segmentata),
        # chest and shoulder plates, and a studded leather apron below the belt.
        iron=tinted(style+' polished iron',(.40,.41,.42),rough=.36,metal=.85)
        brass=tinted(style+' brass fittings',(.52,.37,.13),rough=.38,metal=.8)
        skirt=draped_skirt('Military tunic skirt',hip-.30,hip+.11,cloth,hem=trim,waist_ease=.018)
        projection_surface(fitted+[skirt])
        z=hip+.095
        for i in range(5):
            conformal_band('Iron armour hoop',z,z+.050,iron,ease=.022+.002*i);z+=.047
        for back in (False,True):
            surface_patch('Iron chest plate',-.135,.135,z-.01,neck-.045,iron,back,offset=.024)
            surface_ribbon('Brass plate edging',[(-.135+.27*i/12,neck-.045) for i in range(13)],.012,brass,back,offset=.03)
        for side in (-1,1):
            for k,(x,w) in enumerate([(.135,.07),(.185,.065),(.232,.06)]):
                shoulder_plate('Iron shoulder plate',side*x,w,iron,offset=.020+.006*k)
        conformal_band('Studded military belt',hip+.075,hip+.115,leather,ease=.03)
        for x in (-.09,-.045,0,.045,.09):ellipsoid('Belt stud',front(x,hip+.095,.036),(.008,.004,.008),brass)
        for x in (-.054,-.018,.018,.054):
            hanging_end('Leather apron strap',x,hip+.075,hip-.17,.022,.022,leather,brass,ease=.026,folds=1,amp=.001,border_width=.0)
            for t in (.3,.6,.9):ellipsoid('Apron stud',front(x,hip+.075-(.245*t),.045),(.006,.004,.006),brass)
        if False:
            head='Bip01 Head'
    else:
        # Townspeople: a plain belted wool tunic (dyed per person at runtime).
        skirt=draped_skirt('Draped knee length tunic',hip-.36,hip+.11,cloth,hem=trim,waist_ease=.018)
        projection_surface(fitted+[skirt])
        conformal_band('Fitted soft leather belt',hip+.09,hip+.125,leather,ease=.026)
        surface_ribbon('Woven neckline',[(-.07+.14*i/10,neck-.035-.028*math.sin(math.pi*i/10)) for i in range(11)],.010,trim)
    hidden={(c['submesh'],c['triangle']) for c in COVERAGE}
    bm=bmesh.new();bm.from_mesh(BODY.data);bm.faces.ensure_lookup_table()
    bmesh.ops.delete(bm,geom=[bm.faces[i] for i,pair in enumerate(indices_global()) if pair in hidden],context='FACES');bm.to_mesh(BODY.data);bm.free()
    result=export(style);render(style)
    receipt={'style':style,'character':character,'triangles':sum(len(p['triangles'])//3 for p in result['parts']),'coveredSourceTriangles':len(COVERAGE),'bones':len(BONE_IDS),'license':'Original authored garments; MIT Rocketbox-derived fitted anatomy','facialSource':'Original facial blendshapes retained by Unity builder','sha256':hashlib.sha256((DEST/(style+'.json')).read_bytes()).hexdigest()}
    (DEST/'receipt.json').write_text(json.dumps(receipt,indent=2));print('FINAL_CAST_READY',json.dumps(receipt),flush=True)

def indices_global():
    return [(sub,i//3) for sub,s in enumerate(DATA['surfaces']) for i in range(0,len(s['triangles']),3)]

selection=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
for char,style in [('Kai','OpeningHero'),('Theo','Professor')]:
    if style in selection:create(char,style)
for char,style in [('Marcus','RomanCitizen'),('Orion','RomanGuard'),('Marcus','RomanCommoner'),('Orion','RomanWorker'),('Maya','CafeHost'),('Orion','MuseumMystic')]:
    if style in selection:custom(char,style)
