from pathlib import Path
import json, numpy as np
from PIL import Image, ImageSequence, ImageDraw
from scipy import ndimage as ndi
import sys, hashlib
src=Path(sys.argv[1]); dest=Path(sys.argv[2]); dest.mkdir(parents=True,exist_ok=True)
# source, body height in original pixels (flag excluded), body x anchor, floor y, contact index (zero-based), windup, active, recovery
spec={
'idle':('on-test/onizlemeler/78.gif',205,87,219,None),
'walk':('duzeltme-01/kurtbas-yuruyus-kaynak.png',395,222,418,None),
'run':('duzeltme-01/kurtbas-kosu-kaynak.png',413,181,489,None),
'storm':('duzeltme-04/kurtbas-cift-balta-kombo.gif',142,103,219,None),
'leapover':('duzeltme-04/kurtbas-ileri-sicrama.gif',149,78,219,None),
'leapslam':('duzeltme-04/kurtbas-yere-inis.gif',128,80,212,None),
'howl':('duzeltme-04/kurtbas-uluma.gif',195,73,219,(2,1,.05,.3)),
'hurt':('on-test/onizlemeler/84.gif',201,98,220,None),
'dead':('duzeltme-04/kurtbas-diz-cokus.gif',202,97,217,None),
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
  if name=='run' and j>=4: local_floor=465 # second source row has a different baseline
  if name=='leapover' and j in (1,2,3) or name=='leapslam' and j<3: local_floor=bb[3] # physics owns vertical travel
  x=round((bb[0]-anchor)*scale); y=round((bb[1]-local_floor)*scale)
  cells.append((crop,x,y))
 n=len(seq); b=timing(n,contact)
 if name=='storm': b=[round(t/2.2,8) for t in (0,.3,.72,1.14,1.35,1.56,1.72,1.85,1.97,2.08,2.2)]
 assert not b or len(b)==n+1
 clips.append(dict(name=name,start=start,count=n,bounds=b,stride=90 if name=='run' else 65 if name=='walk' else 0))
 report.append(dict(clip=name,source=rel,frames=n,source_sha256=hashlib.sha256(p.read_bytes()).hexdigest(),contact_frame=contact[0]+1 if contact else None, contact_frames=[2,3,4,6] if name=='storm' else None))
# Alias only to own art, avoiding shared captain fallback during non-attack states.
by={c['name']:c for c in clips}
for name,base,offset,count in [('rise','leapover',1,1),('apex','leapover',2,1),('fall','leapover',3,1),('land','leapover',4,1),('slam_ready','leapover',0,1),('flip','leapover',1,3),('block','idle',0,1),('parry','hurt',0,1),('roll','hurt',0,None),('backdash','hurt',0,None),('skid','idle',0,1),('heavy','storm',0,None),('light1','storm',0,None),('shoot','idle',0,1)]:
 c=by[base]; clips.append(dict(name=name,start=c['start']+offset,count=count or c['count'],bounds=[],stride=0))
left=min(x for _,x,y in cells);right=max(x+im.width for im,x,y in cells);top=min(y for _,x,y in cells);bottom=max(y+im.height for im,x,y in cells)
pivotX=8-left;pivotY=8+max(0,bottom);W=pivotX+right+8;H=8-top+pivotY;cols=8;rows=(len(cells)+cols-1)//cols
assert W*cols<=4096 and H*rows<=4096,(W,H,rows)
atlas=Image.new('RGBA',(W*cols,H*rows)); frames=[]
for i,(im,x,y) in enumerate(cells):
 xx=i%cols*W+pivotX+x;yy=i//cols*H+H-pivotY+y;atlas.alpha_composite(im,(xx,yy));
 # Enemy hit detection uses EnemyProfile, not this artwork metadata. Tip is an approximate telegraph point.
 frames.append(dict(bladeRoot=[18,82],bladeTip=[45,135],grip=[18,82],plantedN=-999,plantedF=-999))
atlas.save(dest/'kurtbas.png'); data=dict(frameWidth=W,frameHeight=H,pivotX=pivotX,pivotY=pivotY,columns=cols,pixelsPerUnit=50,frames=frames,clips=clips)
(dest/'kurtbas.json').write_text(json.dumps(data,indent=2),encoding='utf-8')
# Preview every frame against neutral background; no claims of actual Unity rendering.
preview=Image.new('RGB',(8*180,len(spec)*190),'#92969c');d=ImageDraw.Draw(preview)
for row,c in enumerate(clips[:len(spec)]):
 d.text((5,row*190+2),c['name'],fill='black')
 for i in range(c['count']):
  idx=c['start']+i; cell=atlas.crop((idx%cols*W,idx//cols*H,(idx%cols+1)*W,(idx//cols+1)*H));cell.thumbnail((175,165)); preview.paste(cell,(i*180+(180-cell.width)//2,row*190+20),cell)
preview.save(dest.parent.parent.parent.parent/'Review'/'kurtbas-atlas-review.png')
(dest.parent.parent.parent.parent/'Review'/'kurtbas-import-manifest.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
print('atlas',atlas.size,'frames',len(cells),'clips',len(spec),'aliases',len(clips)-len(spec),'cell',W,H,'pivot',pivotX,pivotY)
