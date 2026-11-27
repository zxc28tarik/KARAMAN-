from pathlib import Path
import json, numpy as np
from PIL import Image, ImageSequence, ImageDraw
from scipy import ndimage as ndi
import sys, hashlib
src=Path(sys.argv[1]); dest=Path(sys.argv[2]); dest.mkdir(parents=True,exist_ok=True)
# source, body height in original pixels (flag excluded), body x anchor, floor y, contact index (zero-based), windup, active, recovery
spec={
'idle':('on-test/onizlemeler/35-kaynak.jpg',308,115,308,None),
'idle_guard':('on-test/onizlemeler/65.gif',212,65,220,None),
'walk':('duzeltme-01/kara-murad-palali-yuruyus-kaynak.png',403,225,415,None),
'walk_guard':('duzeltme-01/kara-murad-gard-yuruyus-kaynak.png',414,230,426,None),
'combo':('duzeltme-01/kara-murad-pala-kombo.gif',135,80,218,None),
'charge':('duzeltme-04/kara-murad-omuz-hucumu.gif',210,100,216,(1,.5,.9,.8)),
'grab':('duzeltme-04/kara-murad-tek-elle.gif',150,83,217,(1,.35,.15,.7)),
'quake':('duzeltme-02/kara-murad-yer-darbesi.gif',177,60,208,(2,.7,.05,.6)),
'throwpala':('duzeltme-02/kara-murad-pala-firlatma.gif',206,115,217,(2,1,.05,.2)),
'fists':('duzeltme-04/kara-murad-yumruk-kombo.gif',134,59,219,None),
'charge_guard':('duzeltme-04/kara-murad-garda-hucum.gif',208,108,216,(1,.4,.9,.3)),
'grab_guard':('duzeltme-04/kara-murad-cift-elle.gif',145,80,214,(1,.3,.15,.6)),
'hurt':('on-test/onizlemeler/73.gif',214,75,219,None),
'hurt_guard':('on-test/onizlemeler/72.gif',216,78,221,None),
'dead':('duzeltme-04/kara-murad-palali-cokus.gif',213,73,216,None),
}
TARGET=208; cells=[]; clips=[]; report=[]
def strip_matte(im):
 a=np.array(im.convert('RGB')).astype(np.int16); bg=np.median(np.concatenate([a[:2].reshape(-1,3),a[-2:].reshape(-1,3),a[:,:2].reshape(-1,3),a[:,-2:].reshape(-1,3)]),axis=0)
 dist=np.max(np.abs(a-bg),axis=2); candidate=dist<=17
 # Flat backdrop can be in enclosed gaps as well; exact/near-exact matte is removed, but retain dark outline shades.
 labels,n=ndi.label(candidate); counts=np.bincount(labels.ravel()); remove=(labels>0)&(counts[labels]>=10)
 alpha=np.where(remove,0,255).astype(np.uint8)
 # Remove isolated backdrop specks, not sparks or attached outlines.
 labels,n=ndi.label(alpha>0); counts=np.bincount(labels.ravel()); alpha[(labels>0)&(counts[labels]<3)]=0
 return Image.fromarray(np.dstack([a.astype(np.uint8),alpha]),'RGBA')
def timing(n,contact):
 if not contact:return []
 k,w,a,r=contact; total=w+a+r; end=min(k+1,n-1)
 # k is the first contact pose; leave at least one recovery drawing.
 b=list(np.linspace(0,w/total,k+1)); b+=list(np.linspace(w/total,(w+a)/total,end-k+1))[1:]; b+=list(np.linspace((w+a)/total,1,n-end+1))[1:]; return [round(float(v),8) for v in b]
for name,(rel,bh,anchor,floor,contact) in spec.items():
 p=src/rel; im=Image.open(p)
 if p.suffix=='.png':
  w,h=im.size; seq=[im.crop((round(i*w/4),round(j*h/2),round((i+1)*w/4),round((j+1)*h/2))).convert('RGBA') for j in range(2) for i in range(4)]
  for f in seq:
   a=np.array(f); a[:,:,3][a[:,:,3]<32]=0
   # Remove small disconnected neighbor fragments at cell edges, not the figure.
   lab,n=ndi.label(a[:,:,3]>0); counts=np.bincount(lab.ravel()); counts[0]=0
   edges=set(np.concatenate([lab[:,0],lab[:,-1],lab[0],lab[-1]])); edges.discard(0)
   for label in edges:
    if counts[label]<counts.max()*.025: a[:,:,3][lab==label]=0
   f.paste(Image.fromarray(a), (0,0))
 else: seq=[strip_matte(f) for f in ImageSequence.Iterator(im)]
 start=len(cells); scale=TARGET/bh
 for j,f in enumerate(seq):
  bb=f.getchannel('A').getbbox(); assert bb and bb[2]>bb[0] and bb[3]>bb[1]
  # Preserve a single scale and x origin across each clip, not per-pose fitting.
  crop=f.crop(bb); crop=crop.resize((max(1,round(crop.width*scale)),max(1,round(crop.height*scale))),Image.Resampling.LANCZOS)
  local_floor=floor
  if name=='walk_guard' and j>=4: local_floor=427
  x=round((bb[0]-anchor)*scale); y=round((bb[1]-local_floor)*scale)
  cells.append((crop,x,y))
 n=len(seq); b=timing(n,contact)
 if name=='combo': b=[round(t/2.3,8) for t in (0,.45,.57,.72,.9,1.55,1.7,1.85,2.,2.15,2.3)]
 if name=='fists': b=[round(t/1.65,8) for t in (0,.25,.45,.67,.85,1.09,1.25,1.45,1.65)]
 if name in ('grab','grab_guard'):
  # The first reaching pose precedes the actual grab; later lifting / slam art is recovery.
  w,a,r=contact[1:]; total=w+a+r; b=[round(v/total,8) for v in [0,w,*np.linspace(w+a,total,n-1)]]
 if name.startswith('charge'):
  w,a,r=contact[1:];total=w+a+r;b=[round(v/total,8) for v in (0,w,w+a*.25,w+a*.6,w+a,w+a+r*.5,total)]
 assert not b or len(b)==n+1
 clips.append(dict(name=name,start=start,count=n,bounds=b,stride=100 if name.startswith('walk') else 0))
 report.append(dict(clip=name,source=rel,frames=n,source_sha256=hashlib.sha256(p.read_bytes()).hexdigest(),contact_frame=contact[0]+1 if contact else None, contact_frames=[2,5,6] if name=='combo' else [2,4,6] if name=='fists' else None))
# Alias only to own art, avoiding shared captain fallback during non-attack states.
by={c['name']:c for c in clips}
# Phase-2 death is not present: reuse existing unarmed recoil and kneeling artwork.
# No generated or weapon-bearing death frame is substituted into phase two.
start=len(cells); cells.extend([cells[by['hurt_guard']['start']],cells[by['grab_guard']['start']+5]])
clips.append(dict(name='dead_guard',start=start,count=2,bounds=[],stride=0))
report.append(dict(clip='dead_guard',frames=2,source='existing hurt_guard[0] + grab_guard[5]',provisional=True))
# Reuse existing phase-appropriate clips for secondary states. Recharge differs in duration.
for suffix in ('','_guard'):
 for name,base,offset,count in [('run','walk',0,None),('rise','walk',0,1),('apex','walk',0,1),('fall','walk',0,1),('land','idle',0,1),('block','idle',0,1),('parry','hurt',0,1),('roll','hurt',0,None),('backdash','hurt',0,None),('skid','idle',0,1),('flip','walk',0,1),('shoot','idle',0,1),('light1','combo' if not suffix else 'fists',0,None),('heavy','combo' if not suffix else 'fists',0,None)]:
  c=by[base+suffix] if base in ('walk','idle','hurt') else by[base]
  clips.append(dict(name=name+suffix,start=c['start']+offset,count=count or c['count'],bounds=[],stride=c['stride'] if name=='run' else 0))
c=by['charge_guard'];w,a,r=.35,.9,.8;total=w+a+r
clips.append(dict(name='recharge_guard',start=c['start'],count=c['count'],bounds=[round(v/total,8) for v in (0,w,w+a*.25,w+a*.6,w+a,w+a+r*.5,total)],stride=0))
left=min(x for _,x,y in cells);right=max(x+im.width for im,x,y in cells);top=min(y for _,x,y in cells);bottom=max(y+im.height for im,x,y in cells)
pivotX=8-left;pivotY=8+max(0,bottom);W=pivotX+right+8;H=8-top+pivotY;cols=10;rows=(len(cells)+cols-1)//cols
assert W*cols<=4096 and H*rows<=4096,(W,H,rows)
atlas=Image.new('RGBA',(W*cols,H*rows)); frames=[]
for i,(im,x,y) in enumerate(cells):
 xx=i%cols*W+pivotX+x;yy=i//cols*H+H-pivotY+y;atlas.alpha_composite(im,(xx,yy));
 # Enemy hit detection uses EnemyProfile, not this artwork metadata. Tip is an approximate telegraph point.
 frames.append(dict(bladeRoot=[25,120],bladeTip=[65,190],grip=[25,120],plantedN=-999,plantedF=-999))
atlas.save(dest/'karamurad.png'); data=dict(frameWidth=W,frameHeight=H,pivotX=pivotX,pivotY=pivotY,columns=cols,pixelsPerUnit=50,frames=frames,clips=clips)
(dest/'karamurad.json').write_text(json.dumps(data,indent=2),encoding='utf-8')
# Preview every frame against neutral background; no claims of actual Unity rendering.
preview=Image.new('RGB',(10*180,(len(spec)+1)*220),'#92969c');d=ImageDraw.Draw(preview)
for row,c in enumerate(clips[:len(spec)+1]):
 d.text((5,row*220+2),c['name'],fill='black')
 for i in range(c['count']):
  idx=c['start']+i; cell=atlas.crop((idx%cols*W,idx//cols*H,(idx%cols+1)*W,(idx//cols+1)*H));cell.thumbnail((175,195)); preview.paste(cell,(i*180+(180-cell.width)//2,row*220+20),cell)
preview.save(dest.parent.parent.parent.parent/'Review'/'karamurad-atlas-review.png')
(dest.parent.parent.parent.parent/'Review'/'karamurad-import-manifest.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
print('atlas',atlas.size,'frames',len(cells),'clips',len(spec),'aliases',len(clips)-len(spec),'cell',W,H,'pivot',pivotX,pivotY)
