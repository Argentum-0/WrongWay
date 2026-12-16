import bpy, math, os, json
from math import sin, cos, pi, radians as rad
from mathutils import Vector as V, Matrix
from pathlib import Path
root=Path(__file__).resolve().parents[1]
out=root/'Assets/WrongWay/Art/Rally'
review=root/'Builds/RallyReview'
if not bpy.app.background:
    raise RuntimeError('Run with blender --background in a separate process')
out.mkdir(exist_ok=True,parents=True)
review.mkdir(exist_ok=True,parents=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.unit_settings.system='METRIC'
palette=dict(Ivory='f7f4ec',Gold='ffbd00',Rubber='191b20',Carbon='262931',Grille='10161a',Alloy='c1c3c2',Chrome='eff0ec',Slate='64676c',Glass='233742',Reflection='3c5661',Banner='074859',Red='cf1622',Brake='ff3840',Amber='ff7517',Beam='ffe2a0',Blue='124a75',Ink='0b101a',Silver='8a9096')
mats={}
for k,v in palette.items():
    m=bpy.data.materials.new(k)
    rgb=[(int(v[i:i+2],16)/255)**2.2 for i in (0,2,4)]
    m.diffuse_color=(*rgb,1)
    m.use_nodes=True
    bs=m.node_tree.nodes.get('Principled BSDF')
    bs.inputs['Base Color'].default_value=m.diffuse_color
    bs.inputs['Roughness'].default_value=.25 if k in ('Glass','Chrome','Alloy') else .48
    if k=='Beam':
        bs.inputs['Emission Color'].default_value=m.diffuse_color
        bs.inputs['Emission Strength'].default_value=1.4
    mats[k]=m
G='Body'
groups={}
def record(o,c):
    o.data.materials.append(mats[c])
    groups.setdefault(G,[]).append(o)
    return o
def face(pts,c,n):
    pts=list(map(V,pts))
    if (pts[1]-pts[0]).cross(pts[2]-pts[0]).dot(V(n))<0:pts.reverse()
    me=bpy.data.meshes.new(c)
    me.from_pydata(pts,[],[tuple(range(len(pts)))])
    o=bpy.data.objects.new(c,me);scene.collection.objects.link(o)
    return record(o,c)
def box(p,d,c,bev=0,rot=(0,0,0)):
    bpy.ops.mesh.primitive_cube_add(size=1,location=p,rotation=rot)
    o=bpy.context.object
    o.scale=d
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    if bev:
        mod=o.modifiers.new('Edge','BEVEL');mod.width=bev;mod.segments=1
    return record(o,c)
def rod(p,q,r,c,n=16,r2=None):
    p,q=V(p),V(q);d=q-p
    bpy.ops.mesh.primitive_cone_add(vertices=n,radius1=r,radius2=r if r2 is None else r2,depth=d.length,location=(p+q)/2)
    o=bpy.context.object;o.rotation_euler=d.to_track_quat('Z','Y').to_euler()
    return record(o,c)
def ring(p,r,t,c,rot=(pi/2,0,0),n=24):
    bpy.ops.mesh.primitive_torus_add(major_radius=r,minor_radius=t,major_segments=n,minor_segments=6,location=p,rotation=rot)
    return record(bpy.context.object,c)
fonts=[bpy.data.fonts.load('C:/Windows/Fonts/'+f+'.ttf') for f in ('arialbd','arialbi','ARIALNB')]
def label(txt,p,w,h,c,u,v,font=1):
    bpy.ops.object.text_add()
    o=bpy.context.object;o.data.body=txt;o.data.font=fonts[font];o.data.resolution_u=3
    bpy.ops.object.convert(target='MESH')
    o=bpy.context.object
    pts=[V(x) for x in o.bound_box]; mid=(pts[0]+pts[6])*.5
    sx=w/o.dimensions.x;sy=h/o.dimensions.y
    for a in o.data.vertices:
        t=a.co-mid;a.co=V(p)+V(u)*t.x*sx+V(v)*t.y*sy
    record(o,c)
X=(1,0,0);Y=(0,1,0);Z=(0,0,1);NX=(-1,0,0);NY=(0,-1,0)
# Centre tub, chamfered wings and flared sill panels
box((0,-.06,.584),(1.55,3.94,.73),'Ivory',.069)
box((0,-.04,.228),(1.54,3.89,.12),'Carbon',.04)
box((0,-1.707,1.015),(1.81,.7,.125),'Ivory',.025)
for s in [-1,1]:
    U=(s,0,0)
    def side(x,pts,c):face([(s*x,y,z) for y,z in pts],c,U)
    def rect(x,y1,y2,z1,z2,c):side(x,[(y1,z1),(y2,z1),(y2,z2),(y1,z2)],c)
    def text(t,x,y,z,w,h,c='Ink',font=1):label(t,(s*x,y,z),w,h,c,(0,s,0),Z,font)
    box((s*.825,-.018,.61),(.157,1.55,.77),'Ivory',.012)
    rect(.906,-.79,.76,.866,1.012,'Gold')
    rect(.906,-.79,.76,.218,.327,'Gold')
    box((s*.926,-.03,.222),(.148,1.54,.068),'Gold',.009)
    side(1.002,[(-.77,.189),(.744,.189),(.744,.247),(-.77,.247)],'Gold')
    face([(s*.9,-.77,.329),(s*.9,.74,.329),(s*1.0,.74,.252),(s*1.0,-.77,.252)],'Gold',Z)
    rect(.91,-.614,-.605,.317,1,'Slate')
    rect(.91,.643,.652,.313,1,'Slate')
    rect(.909,-.765,.75,.55,.566,'Chrome')
    box((s*.919,-.466,.824),(.033,.17,.028),'Alloy',.006)
    text('2',.923,.199,.603,.218,.442,'Ink',2)
    text('HB Audi Team',1.005,-.005,.218,.795,.05)
    def crest(x,y,z,h):
        side(x,[(y-h*.51,z-h*.45),(y+h*.51,z-h*.45),(y+h*.44,z-h*.61),(y-h*.44,z-h*.61)],'Red')
        side(x,[(y-h*.51,z-h*.455),(y+h*.51,z-h*.455),(y,z+h*.44)],'Red')
        rod((s*x,y,z+h*.44),(s*(x+.003),y,z+h*.44),h*.094,'Red',8)
        rod((s*x,y,z+h*.66),(s*(x+.003),y,z+h*.66),h*.103,'Gold',8)
        text('HB',x+.005,y,z-h*.15,h*.51,h*.4,'Ivory',2)
        text('INTERNATIONAL',x+.005,y,z-h*.525,h*.68,h*.079,'Ivory',0)
    crest(.925,-.321,.606,.34)
    for f in [-1.215,1.215]:
        rear=f<0
        # Open arch with a recessed black wheel well and stepped edge
        top=lambda y: 1.033 if rear else 1.026-(y-.75)*.107
        lo,hi=(-2.045,-.752) if rear else (.747,1.97)
        arch=[(f-.434,.19),(f-.434,.438)]+[(f-.434*cos(i*pi/12),.438+.434*sin(i*pi/12)) for i in range(1,13)]+[(f+.434,.19)]
        for i,((y,z),(yy,zz)) in enumerate(zip(arch,arch[1:])):
            face([(s*.758,y,z),(s*.986,y,z),(s*.986,yy,zz),(s*.758,yy,zz)],'Rubber',(0,f-y,.44-z))
            if abs(yy-y)>.0001:
                side(.986,[(y,z),(yy,zz),(yy,top(yy)),(y,top(y))],'Ivory')
            side(.988,[(y,z),(yy,zz),(f+(yy-f)*1.035,.438+(zz-.438)*1.035),(f+(y-f)*1.035,.438+(z-.438)*1.035)],'Carbon')
        for y,yy in [(lo,f-.434),(f+.434,hi)]:
            side(.986,[(y,.19),(yy,.19),(yy,top(yy)),(y,top(y))],'Ivory')
            rect(.988,y,yy,.19,.317,'Gold')
        face([(s*.986,lo,top(lo)),(s*.986,hi,top(hi)),(s*.768,hi,top(hi)+.056),(s*.768,lo,top(lo)+.056)],'Ivory',Z)
        side(.989,[(lo,top(lo)),(hi,top(hi)),(hi,top(hi)-.117),(lo,top(lo)-.117)],'Gold')
        for y in (lo,hi):
            face([(s*.76,y,.19),(s*.986,y,.19),(s*.986,y,top(y)),(s*.76,y,top(y)+.055)],'Carbon' if (rear and y==hi) else 'Ivory',(0,1 if y==hi else -1,0))
        if rear:
            rect(.991,-2.01,-1.63,.653,.777,'Blue')
            text('MICHELIN',.994,-1.82,.714,.345,.075,'Ivory',0)
            text('BOSCH',.994,-1.825,.545,.329,.082,'Ink',0)
            text('quattro',.994,-1.158,.974,.57,.067)
            box((s*.86,-1.678,.235),(.265,.035,.363),'Rubber',.005,(rad(-9),0,0))
        else:
            text('Castrol',.994,1.799,.858,.27,.071)
            text('PIERBURG',.994,.909,.835,.25,.054,'Ink',0)
            crest(1.01,1.785,.445,.206)
    rect(.99,-.896,-.754,.344,.92,'Carbon')
    for i in range(5):rect(.992,-.885,-.763,.403+i*.096,.418+i*.096,'Grille')
    # Wheels, forged five-spoke rims
    for axle in [-1,1]:
        G=('Front' if axle>0 else 'Rear')+('R' if s>0 else 'L')
        y=axle*1.215
        def hub(x,xx,r,c,r2=None):rod((s*x,y,.429),(s*xx,y,.429),r,c,24,r2)
        hub(.729,.766,.35,'Rubber',.39);hub(.766,.957,.39,'Rubber')
        hub(.957,.989,.39,'Rubber',.355);hub(.99,.999,.282,'Alloy',.268)
        hub(.999,1.003,.243,'Slate');hub(1.004,1.006,.213,'Carbon')
        ring((s*1.006,y,.429),.249,.017,'Chrome',(0,pi/2,0))
        hub(1.006,1.021,.122,'Alloy',.106);hub(1.022,1.032,.062,'Carbon',.058)
        for j in range(5):
            t=2*pi*j/5
            box((s*1.012,y+sin(t)*.159,.429+cos(t)*.159),(.024,.095,.17),'Alloy',.01,(-t,0,0))
            rod((s*1.02,y+sin(t)*.084,.429+cos(t)*.084),(s*1.028,y+sin(t)*.084,.429+cos(t)*.084),.012,'Slate',6)
        G='Body'
# Sloping fastback, pillars and tinted glass
box((0,-.423,1.588),(1.39,1.157,.087),'Ivory',.042)
box((0,-.357,1.009),(1.774,2.07,.101),'Gold',.018)
for s in [-1,1]:
    def cabin(pts,c,off=0):
        face([(s*(.885-(z-1.04)*.371+off),y,z) for y,z in pts],c,(s,0,.37))
    cabin([(-1.639,1.045),(-.993,1.592),(.158,1.592),(.77,1.045)],'Ivory')
    cabin([(-1.59,1.048),(-.976,1.56),(.132,1.56),(.735,1.048)],'Carbon',.005)
    cabin([(-.548,1.081),(-.548,1.518),(.118,1.518),(.641,1.081)],'Glass',.009)
    cabin([(-1.473,1.082),(-.953,1.518),(-.614,1.518),(-.614,1.082)],'Glass',.009)
    cabin([(-1.395,1.098),(-.931,1.487),(-.875,1.487),(-1.335,1.098)],'Slate',.012)
    cabin([(-1.25,1.095),(-.665,1.41),(-.665,1.35),(-1.163,1.095)],'Reflection',.013)
    cabin([(-.522,1.114),(-.522,1.492),(-.38,1.492),(-.199,1.114)],'Carbon',.012)
    cabin([(.255,1.065),(.155,1.51),(.186,1.503),(.285,1.065)],'Carbon',.013)
    cabin([(-1.873,1.043),(-1.028,1.602),(-.933,1.598),(-1.547,1.043)],'Slate',.012)
    cabin([(-1.216,1.478),(-1.033,1.6),(-.94,1.6),(-1.095,1.46)],'Red',.015)
    rod((s*.831,.533,1.088),(s*1.01,.502,1.162),.034,'Carbon',8)
    box((s*1.02,.495,1.184),(.197,.124,.129),'Carbon',.024,(0,0,s*.16))
    box((s*1.012,.433,1.184),(.156,.009,.087),'Silver',.004,(0,0,s*.16))
    rod((s*.839,.742,1.054),(s*.667,.13,1.586),.036,'Ivory',6)
    rod((s*.875,-1.65,1.055),(s*.68,-.98,1.59),.045,'Ivory',6)
face([(-.864,.752,1.05),(.864,.752,1.05),(.682,.14,1.594),(-.682,.14,1.594)],'Glass',(0,1,1))
face([(-.887,-1.687,1.045),(.887,-1.687,1.045),(.686,-.971,1.59),(-.686,-.971,1.59)],'Glass',(0,-1,1))
face([(-.713,.298,1.461),(.713,.298,1.461),(.673,.16,1.584),(-.673,.16,1.584)],'Banner',(0,1,1))
label('HB Audi TEAM',(0,.231,1.525),1.007,.105,'Ivory',NX,(0,-.747,.664))
for x in [-.371,.345]:
    rod((x-.294,.746,1.065),(x+.285,.717,1.096),.011,'Grille',6)
    rod((x+.215,.75,1.06),(x,.738,1.079),.009,'Grille',6)
rod((0,-.59,1.63),(0,-.64,1.956),.009,'Carbon',8,.003)
box((0,-.59,1.638),(.06,.073,.022),'Carbon',.009)
label('2',(0,-.28,1.634),.393,.58,'Ink',NX,NY,0)
# Elevated rear stabilizer and deck
for s in [-1,1]:
    for k in (-.045,.045):
        face([(s*.691+k,y,z) for y,z in [(-2.016,1.06),(-1.94,1.603),(-1.755,1.603),(-1.593,1.06)]],'Ivory',X)
    box((s*.693,-1.874,1.336),(.104,.147,.583),'Ivory',.016,(.14,0,0))
    box((s*.955,-1.929,1.621),(.038,.431,.174),'Ivory',.009,(rad(-11),0,0))
    box((s*.789,-2.055,.806),(.244,.073,.272),'Grille',.015)
    box((s*.789,-2.097,.813),(.213,.029,.245),'Red',.012)
    box((s*.789,-2.119,.868),(.179,.024,.099),'Brake',.007)
    box((s*.935,-2.057,.509),(.108,.028,.569),'Carbon',.01)
    for j in range(12):
        box((s*.935,-2.077,.256+j*.044),(.106,.016,.015),'Grille')
box((0,-1.928,1.599),(1.914,.412,.095),'Ivory',.015,(rad(-10),0,0))
box((0,-2.12,1.68),(1.91,.055,.17),'Ivory',.008)
label('HB Audi TEAM',(0,-2.151,1.679),.986,.084,'Ink',X,Z)
box((0,-2.054,1.707),(1.84,.032,.176),'Ivory',.007,(.47,0,0))
label('HB Audi TEAM',(0,-2.029,1.718),1.04,.093,'Ink',NX,(0,-.453,.892))
box((0,-2.03,.98),(1.73,.122,.162),'Gold',.014)
label('quattro',(.397,-2.095,.988),.467,.079,'Ink',X,Z)
box((0,-2.043,.793),(1.417,.125,.236),'Grille',.02)
box((0,-2.022,.538),(1.789,.205,.245),'Ivory',.031)
box((0,-2.044,.334),(1.65,.181,.153),'Gold',.023)
box((0,-2.081,.27),(1.286,.112,.243),'Carbon',.013)
for j in range(6):box((0,-2.108,.712+j*.029),(1.28,.009,.009),'Carbon')
rod((-.424,-2,.231),(-.424,-2.21,.231),.077,'Alloy',9)
rod((-.424,-2.211,.231),(-.424,-2.213,.231),.058,'Grille',9)
# Hood inclines toward the headlamps. Keep it visible from the cockpit.
G='Bonnet'
def hood(x,y,d=.0):return (x,y,1.096-(y-.69)*.092+d)
def patch(x1,x2,y1,y2,c,d=.002):face([hood(x1,y1,d),hood(x2,y1,d),hood(x2,y2,d),hood(x1,y2,d)],c,Z)
patch(-.8,.8,.665,1.995,'Ivory',0)
for s in (-1,1):
    patch(s*.496,s*.641,.691,1.953,'Alloy')
    patch(s*.496,s*.641,1.211,1.528,'Red',.004)
    patch(s*.658,s*.765,.691,1.39,'Silver')
    for i in range(5):
        y=1.557+i*.052
        face([hood(s*x,y+v,.006) for x,v in [(.515,0),(.698,.059),(.706,.084),(.515,.018)]],'Grille',Z)
    patch(s*.774,s*.782,.693,1.976,'Carbon',.005)
    box(hood(s*.375,.864,.02),(.343,.276,.038),'Alloy',.015,(-.092,0,0))
    for i in range(6):box(hood(s*.375,.77+i*.038,.042),(.285,.013,.009),'Carbon',.002,(-.092,0,0))
label('2',hood(0,1.54,.008),.441,.601,'Ink',NX,(0,-.996,.0916),0)
label('Audi Sport',hood(0,1.064,.009),.409,.08,'Ink',NX,(0,-.996,.0916))
G='Body'
box((0,1.968,.76),(1.851,.164,.408),'Grille',.043)
box((0,2.032,.586),(1.862,.097,.051),'Gold',.017)
box((0,2.012,.47),(1.707,.128,.168),'Carbon',.021)
for j in range(10):box((0,2.055,.637+j*.031),(1.245,.022,.009),'Carbon',.003)
for j in range(4):box((0,2.089,.412+j*.035),(.923,.022,.014),'Grille')
for s in [-1,1]:
    box((s*.748,2.058,.774),(.28,.046,.219),'Carbon',.017)
    box((s*.748,2.087,.774),(.218,.032,.158),'Beam',.012)
    box((s*.728,2.083,.478),(.196,.031,.124),'Amber',.013)
    for x,z in [(.345,.769),(.485,.446)]:
        rod((s*x,2.002,z),(s*x,2.19,z),.137,'Carbon',16)
        rod((s*x,2.179,z),(s*x,2.202,z),.118,'Slate',16)
        rod((s*x,2.205,z),(s*x,2.224,z),.107,'Beam',16,.094)
    face([(s*.986,1.714,.195),(s*.986,1.714,.68),(s*.986,1.977,.483),(s*1.018,2.266,.263)],'Ivory',(s,0,0))
    face([(s*.986,1.714,.68),(s*.986,1.977,.483),(s*1.018,2.266,.263),(s*.838,2.155,.312),(s*.83,1.925,.52)],'Ivory',Z)
box((0,2.02,.207),(2.056,.518,.094),'Gold',.018)
box((0,2.055,.304),(1.982,.405,.101),'Ivory',.023,(-.27,0,0))
label('Audi Sport',(0,2.177,.329),.628,.105,'Ink',NX,(0,-.964,.266))
for i in range(4):
    ring(((i-1.5)*.064,2.083,.801),.042,.007,'Chrome')
    ring(((i-1.5)*.064,-2.131,.799),.042,.007,'Chrome')
# Consolidate by assembly, with the wheel origins exactly on the axles.
bpy.ops.object.select_all(action='DESELECT')
for key,objects in groups.items():
    for o in objects:
        bpy.context.view_layer.objects.active=o
        for mod in list(o.modifiers): bpy.ops.object.modifier_apply(modifier=mod.name)
        o.select_set(True)
    bpy.context.view_layer.objects.active=objects[0]
    bpy.ops.object.join()
    o=bpy.context.object;o.name=key;o.data.name=key
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    # Increase the cabin length between the wheel housings. Keep arches,
    # wheels and rally lamps circular, and widen the stance separately.
    for vertex in o.data.vertices:
        x,y,z=vertex.co
        sign=1 if y>=0 else -1
        vertex.co.x=x*1.115
        if key=='Body' and y>2.15 and .159<abs(x)<.65 and z>.30:
            center=(.345 if z>.61 else .485)*(1 if x>0 else -1)
            vertex.co.x=x+center*.115
        vertex.co.y=y+sign*(.139*min(1,abs(y)/.76)+.071*max(0,abs(y)-1.66))
        vertex.co.z=z-.045*max(0,min(1,(z-1.08)/.52))
    if key not in ('Body','Bonnet'):
        scene.cursor.location=(.953325 if key[-1]=='R' else -.953325,1.354 if key.startswith('Front') else -1.354,.429)
        bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
    bpy.ops.object.select_all(action='DESELECT')
scene.cursor.location=(0,0,0)
bpy.ops.export_scene.fbx(filepath=str(out/'SportQuattro.fbx'),object_types={'MESH'},axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_UNITS',bake_anim=False,add_leaf_bones=False)
(review/'palette.json').write_text(json.dumps(palette))
(review/'palette.txt').write_text('\n'.join(k+' '+v for k,v in palette.items()))
# Studio lights and presentation camera retained in the editable source.
def aim(o,p):o.rotation_euler=(V(p)-o.location).to_track_quat('-Z','Y').to_euler()
mats['Glass'].node_tree.nodes.get('Principled BSDF').inputs['Specular IOR Level'].default_value=.05
mats['Glass'].node_tree.nodes.get('Principled BSDF').inputs['Roughness'].default_value=.54
scene.world=bpy.data.worlds.new('Studio');scene.world.color=(.54,.60,.69)
for p,energy,size in [((4,3,6),460,5),((-4,1,4),420,4),((1,-4,5),520,3)]:
    bpy.ops.object.light_add(type='AREA',location=p);o=bpy.context.object;o.data.energy=energy;o.data.shape='DISK';o.data.size=size;aim(o,(0,0,.7))
bpy.ops.object.camera_add(location=(9.68,6.85,3.43));cam=bpy.context.object;scene.camera=cam;cam.data.lens=69;aim(cam,(0,0,.88))
scene.render.engine='CYCLES';scene.cycles.samples=5;scene.cycles.use_denoising=True
scene.render.resolution_x=1400;scene.render.resolution_y=800;scene.render.resolution_percentage=100
scene.view_settings.view_transform='AgX'
bpy.ops.object.select_all(action='DESELECT')
bpy.context.view_layer.objects.active=bpy.data.objects['Body']
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type!='VIEW_3D': continue
        space=area.spaces.active
        space.shading.type='SOLID'
        space.shading.color_type='MATERIAL'
        space.shading.show_cavity=True
        space.overlay.show_extras=False
        space.overlay.show_relationship_lines=False
        space.overlay.show_cursor=False
        space.lens=65
        view=space.region_3d
        view.view_location=(0,0,.86)
        view.view_distance=6.1
        view.view_rotation=cam.rotation_euler.to_quaternion()
        view.view_perspective='PERSP'
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(root/'Model/SportQuattro.blend'))
bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,.039));record(bpy.context.object,'Slate')
scene.render.filepath=str(review/'Studio.png')
bpy.ops.render.render(write_still=True)

scene.render.resolution_percentage=78
for name,loc in [('Rear',(-6,-7,2.9)),('Side',(9.2,0,1.54)),('Front',(0,7.9,1.78))]:
    cam.data.type='ORTHO'; cam.data.ortho_scale=5.62
    if name=='Side':loc=(10,0,.91)
    if name=='Front':loc=(0,10,.91)
    cam.location=loc;aim(cam,(0,0,.91))
    scene.render.filepath=str(review/(name+'.png'))
    bpy.ops.render.render(write_still=True)
