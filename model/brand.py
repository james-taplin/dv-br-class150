from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
ROOT=Path(__file__).resolve().parents[1]
path=ROOT/'UnityProject/Assets/Class150/Art/Textures/DVRT_Brand.png'
path.parent.mkdir(parents=True,exist_ok=True)
image=Image.new('RGBA',(2400,330),(0,0,0,0));draw=ImageDraw.Draw(image)
red=(207,27,27,255);black=(22,22,22,255)
draw.ellipse((14,27,290,303),outline=red,width=11)
# Red railway roundel cue: simple parallel lines, not an inherited operator name.
for y,width in [(83,151),(107,124),(131,95),(155,68),(179,95),(203,124),(227,151)]:
    x=152-width/2;draw.line((x,y,x+width,y),fill=red,width=9)
fontpath=r'C:\Windows\Fonts\ARIALN.TTF'
def fit(text,width,height):
    for size in range(height,10,-1):
        font=ImageFont.truetype(fontpath,size)
        box=draw.textbbox((0,0),text,font=font)
        if box[2]-box[0]<=width:return font
lines=[('DERAIL VALLEY',33,135),('RAILWAY TRANSPORT',166,132)]
for text,y,height in lines:
    font=fit(text,1970,height)
    box=draw.textbbox((0,0),text,font=font)
    draw.text((355,y-box[1]),text,font=font,fill=black,stroke_width=1)
image.save(path)
print(path)
