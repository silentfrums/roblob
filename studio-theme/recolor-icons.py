import glob,os,sys,colorsys
from functools import lru_cache
from PIL import Image,ImageDraw
S=sys.argv[1];out=S+'/redpack/RobloxCustom'
# original hue -> (new hue, saturation, brightness factor); values in between blend smoothly
K=[(0,2,.74,.95),(25,16,.80,1),(45,34,.72,1),(60,38,.66,1),(95,27,.70,.98),(130,22,.74,.97),(165,12,.62,1),(195,-12,.60,1),(215,-14,.66,1),(265,-38,.52,.95),(300,-30,.50,1),(330,-18,.62,1),(360,2,.74,.95)]
@lru_cache(None)
def m(r,g,b):
    H,s,v=colorsys.rgb_to_hsv(r/255,g/255,b/255);H*=360
    # neutrals become a warm cream, so they sit with the reds
    n=(v,v*.90,v*.865)
    for a,c in zip(K,K[1:]):
        if a[0]<=H<=c[0]:
            t=(H-a[0])/(c[0]-a[0]);h,sm,vm=(a[i]+(c[i]-a[i])*t for i in(1,2,3));break
    q=colorsys.hsv_to_rgb((h%360)/360,min(1,s*sm*1.12),min(1,v*vm))
    w=min(1,s/.25);return tuple(round(255*(n[i]*(1-w)+q[i]*w)) for i in range(3))
def rc(p):
    im=Image.open(p).convert('RGBA');im.putdata([(*m(*x[:3]),x[3]) for x in im.getdata()]);return im
names=sorted(os.path.basename(p)[:-4] for p in glob.glob('Standard/*.png') if '@' not in p)
for z in(16,24,32,48):os.makedirs(f'{out}/s{z}',exist_ok=True)
prev=[]
for n in names:
    if n=='Script':continue
    i3=rc(f'Standard/{n}@3x.png')
    rc(f'Standard/{n}.png').save(f'{out}/s16/{n}.png');rc(f'Standard/{n}@2x.png').save(f'{out}/s32/{n}.png');i3.save(f'{out}/s48/{n}.png')
    i3.resize((max(1,i3.width//2),max(1,i3.height//2)),Image.LANCZOS).save(f'{out}/s24/{n}.png')
show=['Workspace','Players','Lighting','ReplicatedFirst','ReplicatedStorage','ServerScriptService','ServerStorage','StarterGui','StarterPack','StarterPlayer','SoundService','Teams','Script','LocalScript','ModuleScript','Folder','Model','Part','MeshPart','Camera','Terrain','RemoteEvent','RemoteFunction','BindableEvent','Attachment','Weld','ParticleEmitter','PointLight','Sound','Humanoid','Frame','TextLabel','ImageButton','ScreenGui','Animation','IntValue']
show=[n for n in show if n in names]
R=os.path.join(os.environ['LOCALAPPDATA'],'Roblox/CustomIconDirectory/RobloxCustom/s48/Script.png')
W=Image.new('RGBA',(1000,24+(len(show)+3)//4*44),(25,26,31,255));d=ImageDraw.Draw(W)
for i,n in enumerate(show):
    x=10+i%4*248;y=16+i//4*44
    for j,p in enumerate((f'Standard/{n}@3x.png',R if n=='Script' else f'{out}/s48/{n}.png')):
        im=Image.open(p).convert('RGBA').resize((32,32),3);W.paste(im,(x+j*40,y),im)
    d.text((x+86,y+10),n,fill=(220,220,220))
W.save(S+'/compare.png');print(len(names))
