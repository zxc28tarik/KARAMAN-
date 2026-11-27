from PIL import Image, ImageDraw, ImageFont
from pathlib import Path
import numpy as np, json,hashlib,uuid,shutil,zipfile, os, re
project=Path(__file__).resolve().parents[1]
review=project/'Review';tools=project/'Tools'
review.mkdir(exist_ok=True)
src=review/'musketeer-idle-source.png'
source=review/'musketeer-idle-source.png'
# source file already present in Review
im=Image.open(src).convert('RGB'); full=np.array(im); w,h=im.size
assert w %4 ==0 and h >200
W0=w//4
cell_w,cell_h=116,152; atlas=Image.new('RGBA',(cell_w*4,cell_h),(0,0,0,0));frames=[]
for i in range(4):
    arr=full[:,i*W0:(i+1)*W0,:]
    # remove nearly-white background, retain hat and clean chroma edges
    light=arr.astype(np.int16)
    minc=light.min(axis=2)
    spread=light.max(axis=2)-minc
    # background includes pale grey checkerboard; all channels near 250, neutral color
    strength=np.maximum(0,245-minc)
    alpha=np.minimum(255,strength*42).astype(np.uint8)
    alpha[(minc>=237)&(spread<=8)]=0
    pix=np.dstack((arr,alpha))
    frame=Image.fromarray(pix,'RGBA').resize((cell_w,cell_h),Image.Resampling.LANCZOS)
    # wipe nearly-transparent edge dots from resampling
    r=np.array(frame)
    r[r[:,:,3]<12,3]=0
    frame=Image.fromarray(r,'RGBA')
    assert frame.getchannel('A').getbbox()
    atlas.alpha_composite(frame,(i*cell_w,0))
    frames.append(dict(bladeRoot=[12,60],bladeTip=[52,60],grip=[12,60],plantedN=-999,plantedF=-999))
output=review/'musketeer-idle-atlas.png';atlas.save(output,optimize=True)
json_path=review/'musketeer-idle-atlas.json'
json_path.write_text(json.dumps(dict(frameWidth=cell_w,frameHeight=cell_h,pivotX=44,pivotY=10,columns=4,pixelsPerUnit=50,frames=frames,clips=[dict(name='idle',start=0,count=4,bounds=[],stride=0)]),ensure_ascii=False,indent=2))
# alpha preview with checkerboard underneath; saved GIF animation frames with manual disposal
gif_frames=[]
for i in range(4):
    canvas=Image.new('RGB',(464,608),'#2b2c37')
    frame=atlas.crop((i*cell_w,0,(i+1)*cell_w,cell_h)).resize((464,608),Image.Resampling.NEAREST)
    canvas.paste(frame,(0,0),frame)
    gif_frames.append(canvas)
gif_path=review/'musketeer-idle-preview.gif'
gif_frames[0].save(gif_path,save_all=True,append_images=gif_frames[1:],duration=[230,230,230,230],loop=0,optimize=False)
# GIF resides in Review
# Atlas resides in Review
readme=review/'MUSKETEER_HD07_PROGRESS.md'
readme.write_text('''# Tüfekli Yeniçeri — HD 07 aşamalı çalışma\n\n- 4 karelik **bekleme** (idle) animasyonu özgün görselden ayrıştırıldı.\n- Mavi kaftan, beyaz börk, sakalsız bıyıklı yüz, elde fitilli tüfek.\n- Üretim kaynağı: `musketeer-idle-source.png`. Oyun uyumlu RGBA atlas: `musketeer-idle-atlas.png`, şema: `.json`. GIF: `musketeer-idle-preview.gif`.\n- Orijinal kaynak paketinde Tüfekli için hazır animasyon dizileri bulunmadı. Bu görsel yeni üretildi.\n- **Oyuna henüz bağlanmadı**: `Assets/Resources/Characters/hd/musketeer.*` dosyaları eklenmedi; yalnız idle atlasını devreye almak diğer bütün pozlarda eski Okçu görseline atlama yaratır.\n- Devam edecek hareketler: 8 kare yürüme, 6 kare nişan/ateş, 6 kare doldurma, 5 kare dipçik, 3 kare darbe, 5 kare ölüm (toplam 37 kare / 7 grup).\n- Mevcut `EnemyRole.Musketeer` istatistikleri/saldırıları, diğer karakter kaynakları ve GitHub main bu aşamada değiştirilmedi.\n- Unity Editor testi ve oynanabilir derleme yapılmadı.\n''',encoding='utf-8')
# quality assertions
assert atlas.size==(464,152)
assert len(set([hashlib.sha256(atlas.crop((i*cell_w,0,(i+1)*cell_w,cell_h)).tobytes()).hexdigest() for i in range(4)]))==4
print('source',src.stat().st_size,'atlas',output.stat().st_size,'gif',gif_path.stat().st_size,'frame_size',cell_w,cell_h)
