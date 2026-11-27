from pathlib import Path
import json,numpy as np,sys,hashlib
from PIL import Image,ImageSequence,ImageDraw
from scipy import ndimage as ndi
src=Path(sys.argv[1]); dest=Path(sys.argv[2]); review=dest.parents[3]/'Review'; review.mkdir(exist_ok=True)
# clip, source, approximate standing body height, fixed anchor x and floor y, authored attack boundaries (seconds)
spec={
'idle':('on-test/onizlemeler/04.gif',202,65,220,None),
'walk':('duzeltme-01/buyucu-yuruyus-kaynak.png',388,225,418,None),
'staff':('duzeltme-04/buyucu-asa-kombosu.gif',173,65,217,[0,.15,.3,.75,.86,.93,1.05,1.17,1.3]),
'slam':('duzeltme-02/buyucu-asa-darbe.gif',155,55,218,[0,.22,.5,.62,.82,1.02,1.22]),
'flame':('duzeltme-03/buyucu-zemin-alevi.gif',155,95,218,[0,.3,.65,.9,.95,1.2,1.45]),
'orbs':('duzeltme-02/buyucu-kure-atimi.gif',174,62,219,[0,.3,.65,1,1.05,1.3,1.55]),
 'teleport':('duzeltme-03/buyucu-isinlanma.gif',201,51,219,[0,.12,.24,.35,.4,.6,.75]),
'hurt':('on-test/onizlemeler/06.gif',202,65,220,None),
'dead':('duzeltme-03/buyucu-olum-asa.gif',200,65,215,None),
}
def strip(f):
 a=np.array(f.convert('RGB')).astype(np.int16); bg=np.median(np.concatenate([a[:2].reshape(-1,3),a[-2:].reshape(-1,3),a[:,:2].reshape(-1,3),a[:,-2:].reshape(-1,3)]),axis=0)
 candidate=np.max(abs(a-bg),axis=2)<=14
 labels,_=ndi.label(candidate); counts=np.bincount(labels.ravel()); alpha=np.where((labels>0)&(counts[labels]>=8),0,255).astype('uint8')
 labels,_=ndi.label(alpha>0);counts=np.bincount(labels.ravel());alpha[(labels>0)&(counts[labels]<3)]=0
 return Image.fromarray(np.dstack([a.astype('uint8'),alpha]),'RGBA')
cells=[];clips=[];manifest=[]
for name,(rel,bh,anchor,floor,times) in spec.items():
 p=src/rel;im=Image.open(p)
 if p.suffix=='.png':
  w,h=im.size;seq=[im.crop((round(i*w/4),round(j*h/2),round((i+1)*w/4),round((j+1)*h/2))).convert('RGBA') for j in range(2) for i in range(4)]
  for f in seq:
   a=np.array(f);a[:,:,3][a[:,:,3]<32]=0;f.paste(Image.fromarray(a),(0,0))
 else:seq=[strip(f) for f in ImageSequence.Iterator(im)]
 n=len(seq);scale=130/bh;start=len(cells)
 for j,f in enumerate(seq):
  bb=f.getchannel('A').getbbox();assert bb
  crop=f.crop(bb);crop=crop.resize((max(1,round(crop.width*scale)),max(1,round(crop.height*scale))),Image.Resampling.LANCZOS)
  # Preserve fixed per-clip scale; PNG row 2 has its own ground line.
  localfloor=415 if name=='walk' and j>=4 else floor
  cells.append((crop,round((bb[0]-anchor)*scale),round((bb[1]-localfloor)*scale)))
 b=[round(v/times[-1],9) for v in times] if times else []
 assert not b or len(b)==n+1 and all(a<b for a,b in zip(b,b[1:]))
 clips.append(dict(name=name,start=start,count=n,bounds=b,stride=65 if name=='walk' else 0))
 manifest.append(dict(clip=name,source=rel,frames=n,source_sha256=hashlib.sha256(p.read_bytes()).hexdigest(),timing_seconds=times))
by={c['name']:c for c in clips}
for name,base,offset,count in [('run','walk',0,8),('rise','idle',0,1),('apex','idle',0,1),('fall','idle',0,1),('land','idle',0,1),('skid','idle',0,1),('block','idle',0,1),('parry','hurt',0,1),('roll','teleport',0,6),('backdash','teleport',0,6),('light1','staff',0,8),('heavy','slam',0,6),('shoot','orbs',0,6)]:
 c=by[base];clips.append(dict(name=name,start=c['start']+offset,count=count,bounds=[],stride=65 if name=='run' else 0))
left=min(x for _,x,y in cells);right=max(x+im.width for im,x,y in cells);top=min(y for _,x,y in cells);bottom=max(y+im.height for im,x,y in cells)
px=8-left;py=8+max(0,bottom);W=px+right+8;H=8-top+py;cols=8;rows=(len(cells)+cols-1)//cols
assert W*cols<=4096 and H*rows<=4096
atlas=Image.new('RGBA',(W*cols,H*rows));frames=[]
for i,(im,x,y) in enumerate(cells):
 atlas.alpha_composite(im,(i%cols*W+px+x,i//cols*H+H-py+y));frames.append(dict(bladeRoot=[18,70],bladeTip=[35,125],grip=[18,70],plantedN=-999,plantedF=-999))
atlas.save(dest/'sorcerer.png');(dest/'sorcerer.json').write_text(json.dumps(dict(frameWidth=W,frameHeight=H,pivotX=px,pivotY=py,columns=cols,pixelsPerUnit=50,frames=frames,clips=clips),indent=2))
preview=Image.new('RGB',(1440,190*len(spec)),'#92969c');d=ImageDraw.Draw(preview)
for row,c in enumerate(clips[:len(spec)]):
 d.text((5,row*190+3),c['name'],fill='black')
 for i in range(c['count']):
  idx=c['start']+i;cell=atlas.crop((idx%cols*W,idx//cols*H,(idx%cols+1)*W,(idx//cols+1)*H));cell.thumbnail((175,165));preview.paste(cell,(i*180+(180-cell.width)//2,row*190+20),cell)
preview.save(review/'sorcerer-atlas-review.png');(review/'sorcerer-import-manifest.json').write_text(json.dumps(manifest,indent=2))
print(atlas.size,len(cells),len(spec),W,H,px,py)
