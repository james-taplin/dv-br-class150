"""Original flat side silhouettes for native rolling-stock/job-order icon slots."""
from pathlib import Path
import hashlib,json
from PIL import Image,ImageDraw,ImageOps

ROOT=Path(__file__).resolve().parents[1]
OUT=ROOT/'UnityProject/Assets/Class150/Icons'
REVIEW=ROOT/'build/icons'
OUT.mkdir(parents=True,exist_ok=True);REVIEW.mkdir(parents=True,exist_ok=True)
S=4
image=Image.new('RGBA',(284*S,100*S),(0,0,0,0));d=ImageDraw.Draw(image)
def rect(box,fill):d.rectangle(tuple(int(v*S) for v in box),fill=fill)
def poly(points,fill):d.polygon([(int(x*S),int(y*S)) for x,y in points],fill=fill)
white=(221,225,222,255);roof=(118,122,123,255);black=(20,24,26,255);red=(174,35,37,255);yellow=(231,184,43,255)
# Padded284x100 canvas, painted vehicle uses the native~188px left-hand area.
poly([(8,31),(14,19),(178,19),(184,25),(184,63),(13,63),(8,56)],white)
poly([(14,19),(20,15),(174,15),(181,20),(181,25),(11,25)],roof)
rect((14,29,181,48),black)
poly([(8,31),(14,25),(17,25),(17,62),(12,62),(8,55)],yellow)
poly([(11,28),(15,26),(15,38),(9,38)],black)
rect((18,30,30,45),(38,44,47,255))
# Red side doors and black window panes are explicit, simple readable features.
for x in (36,137):
 rect((x,27,x+13,62),red);rect((x+3,31,x+10,46),black)
for x0,x1 in ((52,67),(71,86),(90,105),(109,124),(153,168),(172,179)):
 rect((x0,30,x1,46),(35,41,44,255))
for x in (50,68,87,106,125,151,169):rect((x,29,x+2,48),white)
rect((15,61,182,65),(85,91,92,255))
for x0 in (24,146):rect((x0,64,x0+24,69),(36,39,40,255))
for x in (28,40,150,162):d.ellipse(((x-6)*S,66*S,(x+6)*S,78*S),fill=(0,0,0,255))
rect((181,53,188,56),(41,44,45,255));rect((2,53,8,56),(41,44,45,255))
image=image.resize((284,100),Image.Resampling.LANCZOS)
records=[]
for letter in ('a','b'):
 icon=image.copy()
 if letter=='b':
  # Mirror within the native painted area, preserving right-side transparent padding.
  section=ImageOps.mirror(icon.crop((0,0,190,100)));icon=Image.new('RGBA',(284,100),(0,0,0,0));icon.paste(section,(0,0))
 p=OUT/f'dvrt_class150_{letter}_icon.png';icon.save(p)
 records.append({'file':p.name,'size':list(icon.size),'painted_bbox':icon.getbbox(),'pixels_per_unit':100,'sha256':hashlib.sha256(p.read_bytes()).hexdigest()})
paper=Image.new('RGB',(568,300),(237,231,210));draw=ImageDraw.Draw(paper)
for i,r in enumerate(records):
 icon=Image.open(OUT/r['file']);paper.paste(icon,(i*284,25),icon);large=icon.resize((568,200),Image.Resampling.NEAREST)
 # Separate two native-size pages above a two-unit formation at2x below.
 draw.text((i*284+8,8),'CLASS 150 '+('A' if i==0 else 'B'),fill=(25,27,27))
formed=Image.new('RGBA',(380,100));formed.paste(Image.open(OUT/records[0]['file']).crop((0,0,190,100)),(0,0));formed.paste(Image.open(OUT/records[1]['file']).crop((0,0,190,100)),(190,0))
formed=formed.resize((568,150),Image.Resampling.LANCZOS);paper.paste(formed,(0,145),formed)
paper.save(REVIEW/'class150-icon-paper-review.png')
provenance={'method':'Original code-drawn flat polygons and discs in PIL, antialias4x, native-format284x100transparentcanvas/PPU100; no base-game image pixels or source art copied.','source':'model/icons.py','icons':records}
(REVIEW/'icon-provenance.json').write_text(json.dumps(provenance,indent=2)+'\n')
print(json.dumps(provenance,indent=2))
