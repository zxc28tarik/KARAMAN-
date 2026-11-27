from pathlib import Path
import json, numpy as np
from PIL import Image, ImageSequence, ImageDraw
from scipy import ndimage as ndi
import sys, hashlib
src=Path(sys.argv[1]); dest=Path(sys.argv[2]); dest.mkdir(parents=True,exist_ok=True)
# source, body height in original pixels (flag excluded), body x anchor, floor y, contact index (zero-based), windup, active, recovery
spec={
'idle':('on-test/onizlemeler/40.gif',205,75,219,None),
'walk':('duzeltme-01/kor-demir-dik-yuruyus-kaynak.png',430,180,479,None),
'axe':('duzeltme-04/kor-demir-balta-indirme.gif',145,78,218,(4,.45,.15,.6)),
'hook':('duzeltme-03/kor-demir-kanca.gif',146,76,218,(2,.4,.15,.6)),
'grenade':('duzeltme-01/kor-demir-humbara.gif',179,78,218,(2,.5,.05,.5)),
'oil':('duzeltme-01/kor-demir-yag-kabi.gif',171,74,218,(3,.7,.05,.6)),
'ignite':('duzeltme-02/kor-demir-ates-pozu.gif',188,91,218,(4,1,.05,.3)),
'hurt':('duzeltme-02/kor-demir-hasar-toparlanma.gif',195,84,218,None),
'dead':('duzeltme-03/kor-demir-dusus.gif',186,85,218,None),
}
TARGET=140; cells=[]; clips=[]; report=[]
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
   a=np.array(f); a[:,:,3][a[:,:,3]<32]=0; f.paste(Image.fromarray(a), (0,0))
 else: seq=[strip_matte(f) for f in ImageSequence.Iterator(im)]
 start=len(cells); scale=TARGET/bh
 for f in seq:
  bb=f.getchannel('A').getbbox(); assert bb and bb[2]>bb[0] and bb[3]>bb[1]
  # Preserve a single scale and x origin across each clip, not per-pose fitting.
  crop=f.crop(bb); crop=crop.resize((max(1,round(crop.width*scale)),max(1,round(crop.height*scale))),Image.Resampling.LANCZOS)
  x=round((bb[0]-anchor)*scale); y=round((bb[1]-floor)*scale)
  cells.append((crop,x,y))
 n=len(seq); b=timing(n,contact); assert not b or len(b)==n+1
 clips.append(dict(name=name,start=start,count=n,bounds=b,stride=65 if name.startswith('walk') else 0))
 report.append(dict(clip=name,source=rel,frames=n,source_sha256=hashlib.sha256(p.read_bytes()).hexdigest(),contact_frame=contact[0]+1 if contact else None))
# Alias only to own art, avoiding shared captain fallback during non-attack states.
by={c['name']:c for c in clips}
for name,base,count in [('run','walk',None),('rise','walk',1),('fall','walk',1),('apex','walk',1),('land','idle',1),('block','idle',1),('parry','hurt',1),('roll','hurt',None),('backdash','hurt',None),('skid','idle',1),('heavy','axe',None),('light1','axe',None),('shoot','grenade',None)]:
 c=by[base];clips.append(dict(name=name,start=c['start'],count=count or c['count'],bounds=[],stride=c['stride'] if name.startswith('run') else 0))
left=min(x for _,x,y in cells);right=max(x+im.width for im,x,y in cells);top=min(y for _,x,y in cells);bottom=max(y+im.height for im,x,y in cells)
pivotX=8-left;pivotY=8+max(0,bottom);W=pivotX+right+8;H=8-top+pivotY;cols=8;rows=(len(cells)+cols-1)//cols
assert W*cols<=4096 and H*rows<=4096,(W,H,rows)
atlas=Image.new('RGBA',(W*cols,H*rows)); frames=[]
for i,(im,x,y) in enumerate(cells):
 xx=i%cols*W+pivotX+x;yy=i//cols*H+H-pivotY+y;atlas.alpha_composite(im,(xx,yy));
 # Enemy hit detection uses EnemyProfile, not this artwork metadata. Tip is an approximate telegraph point.
 frames.append(dict(bladeRoot=[18,82],bladeTip=[45,135],grip=[18,82],plantedN=-999,plantedF=-999))
atlas.save(dest/'kordemir.png'); data=dict(frameWidth=W,frameHeight=H,pivotX=pivotX,pivotY=pivotY,columns=cols,pixelsPerUnit=50,frames=frames,clips=clips)
(dest/'kordemir.json').write_text(json.dumps(data,indent=2),encoding='utf-8')
# Preview every frame against neutral background; no claims of actual Unity rendering.
preview=Image.new('RGB',(8*180,len(spec)*190),'#92969c');d=ImageDraw.Draw(preview)
for row,c in enumerate(clips[:len(spec)]):
 d.text((5,row*190+2),c['name'],fill='black')
 for i in range(c['count']):
  idx=c['start']+i; cell=atlas.crop((idx%cols*W,idx//cols*H,(idx%cols+1)*W,(idx//cols+1)*H));cell.thumbnail((175,165)); preview.paste(cell,(i*180+(180-cell.width)//2,row*190+20),cell)
preview.save(dest.parent.parent.parent.parent/'Review'/'kordemir-atlas-review.png')
(dest.parent.parent.parent.parent/'Review'/'kordemir-import-manifest.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
print('atlas',atlas.size,'frames',len(cells),'clips',len(spec),'aliases',len(clips)-len(spec),'cell',W,H,'pivot',pivotX,pivotY)
