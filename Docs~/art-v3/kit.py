"""Rebuild editable Unity art from repository originals. No font or remote dependency."""
from PIL import Image,ImageDraw,ImageOps
from pathlib import Path
import hashlib,math
import badges as b
import night
P=Path('Assets/Resources/Art/Crossing')
ink=b.ink;paper=b.paper;sky='#76d9ff';red='#ff5671';yellow='#ffdf45';purple='#b1a9db'
def atlas(name,im,rects):
 path=P/(name+'.png');im.save(path)
 meta=(b.out/'pickups_sheet.png.meta').read_text()
 head=meta.split('    sprites:\n')[0].replace('ed7e477ab5384e40ac4218d9c3bcd6ab',night.uid(path)).replace('spriteMeshType: 1','spriteMeshType: 0').replace('wrapU: 0','wrapU: 1').replace('wrapV: 0','wrapV: 1')
 s=head+'    sprites:\n';ids={}
 for i,(key,x,y,w,h) in enumerate(rects):
  ids[key]=21300000+i*2
  s+=f'''    - serializedVersion: 2
      name: {key}
      rect:
        serializedVersion: 2
        x: {x}
        y: {im.height-y-h}
        width: {w}
        height: {h}
      alignment: 0
      pivot: {{x: 0.5, y: 0.5}}
      border: {{x: 0, y: 0, z: 0, w: 0}}
      outline: []
      physicsShape: []
      tessellationDetail: 0
      bones: []
      spriteID: {night.uid(name+key)}
      internalID: {ids[key]}
      vertices: []
      indices:
      edges: []
      weights: []
'''
 s+='''    outline: []
    physicsShape: []
    bones: []
    spriteID: 5e97eb03825dee720800000000000000
    internalID: 0
    vertices:
    indices:
    edges: []
    weights: []
    secondaryTextures: []
    nameFileIdTable:
'''+''.join(f'      {key}: {v}\n' for key,v in ids.items())+'''  spritePackingTag:
  pSDRemoveMatte: 0
  pSDShowRemoveMatteOption: 1
  userData:
  assetBundleName:
  assetBundleVariant:
'''
 Path(str(path)+'.meta').write_text(s)
def throws():
 a=Image.new('RGBA',(540,180));rects=[]
 for row,team in enumerate(['purple','yellow']):
  def read(n):return Image.open(f'Assets/Sprites/grandma/grandma {team} {n} HD.psd').convert('RGBA')
  src=read('throw');idle=read('idle01')
  # Hand and bag travel as one rigid unit about the shoulder. Preserve face, feet and left arm.
  arm=src.crop((66,36,90,60))
  base=src.copy();d=ImageDraw.Draw(base)
  d.rectangle((66,34,89,89),(0,0,0,0));d.rectangle((62,44,65,59),(0,0,0,0))
  d.line((61,43,61,53),'black',2);d.line((59,54,59,61),'black',2)
  for j,(x,y) in enumerate([(66,36),(66,30),(66,34),(64,42),(62,50),(0,0)]):
   f=base.copy();g=ImageDraw.Draw(f)
   if j==0:f=src
   elif j==5:f=idle
   else:
    p=[(55,56),(60,55),(x+5,y+7)]
    g.line(p,'black',12,joint='curve');g.line(p,src.getpixel((30,64)),7,joint='curve')
    f.alpha_composite(arm,(x,y))
   a.paste(f,(j*90,row*90));rects.append((f'{team}_throw_{j}',j*90,row*90,90,90))
 atlas('Pitch',a,rects)
def fx():
 names='buster guard fan jump pull clock thaw wild flip start renew expire transfer trail blast self'.split()
 a=Image.new('RGBA',(256,1024));rects=[]
 for r,name in enumerate(names):
  for j in range(4):
   p=Image.new('RGBA',(32,32));d=ImageDraw.Draw(p)
   def stroke(points,c,w=1):
    d.line(points,ink,w+2,joint='curve');d.line(points,c,w,joint='curve')
   def spark(x,y,c):d.line((x-2,y,x+2,y),c);d.line((x,y-2,x,y+2),c)
   def arc(radius,start,span,c):
    rect=(16-radius,16-radius,16+radius,16+radius)
    d.arc(rect,start,start+span,ink,3);d.arc(tuple(v+(1 if i<2 else -1) for i,v in enumerate(rect)),start,start+span,c,1)
   if r==0:
    for k in range(3):spark(11+k*5,16-((k+j)%4)*3,[yellow,red,paper][k])
   if r==1:
    for k in range(4):arc(14-(j==0),k*90+7,74,sky)
    spark(24-j,6,paper)
   if r==2:
    for slope in (-1,0,1):stroke([(10+j*2,16+3*slope),(17+j*3,16+7*slope)],yellow,2)
   if r==3:
    for k in range(2):
     x=5+7*k+j*3;stroke([(x-3,22-j*2),(x,19-j*2),(x+3,22-j*2)],paper)
   if r==4:
    for k in range(2):
     x=9+8*k-j*2;stroke([(x,12),(x+4,16),(x,20)],red,2)
   if r==5:
    arc(12,210,300,'#79f5dc');stroke([(16,9),(16,16),(21-j,19)],paper,2)
   if r==6:
    for k in range(4-j):
     x=4+k*6;d.polygon([(x,26),(x+2,16+j*2-(k%2)*5),(x+6,24)],sky,ink);d.line((x+2,23,x+2,19+j),paper)
   if r==7:
    arc(12,15+j*38,70,red);arc(12,115+j*38,35,paper)
   if r==8:
    for y,v in [(12,1),(20,-1)]:
     x=16+v*(j*3-4);stroke([(x-v*6,y),(x+v*5,y)],paper,2);d.polygon([(x,y-4),(x+v*6,y),(x,y+4)],red,ink)
   if r in (9,10,11):
    for k in range(4):
     rad=6+3*j if r==9 else 15-3*j
     arc(rad,10+k*90+(j*16 if r==10 else 0),[50,69,48-j*12][r-9],[paper,'#56f3cf','#ff9d70'][r-9])
   if r==12:
    for k in range(2):
     x=4+8*k+3*j;stroke([(x,12),(x+4,16),(x,20)],'#ff83a6',2)
   if r==13:
    stroke([(7+j,14),(24,14)],paper,2);stroke([(12,19),(20-j,19)],'#f8c565')
   if r==14:
    for k in range(7):
     ang=k*math.pi*2/7;sz=[4,7,4,2][j];v=[3,7,10,12][j]
     x=round(16+math.cos(ang)*v);y=round(16+math.sin(ang)*v)
     d.ellipse((x-sz,y-sz,x+sz,y+sz),['#ffdd67','#ff6c36','#eb573c','#675573'][j],ink)
     if j<3:spark(x,y,'#fff5b2')
    if j<2:d.ellipse((9,9,23,23),'#ffdf53');spark(16,16,'white')
   if r==15:
    for x,dx in [(3,1),(28,-1)]:stroke([(x+dx*5,22),(x,22),(x,27),(x+dx*5,27)],paper,2)
    left=p.crop((2,0,9,32));p.paste((0,0,0,0),(16,0,32,32));p.paste(left.transpose(Image.Transpose.FLIP_LEFT_RIGHT),(23,0)) # both brackets match
   a.paste(p.resize((64,64),0),(64*j,64*r));rects.append((f'{name}_{j}',64*j,64*r,64,64))
 atlas('Cues',a,rects)
def rect(d,x,y,w,h,c,r=3):
 d.polygon([(x+r,y),(x+w-1-r,y),(x+w-1,y+r),(x+w-1,y+h-1-r),(x+w-1-r,y+h-1),(x+r,y+h-1),(x,y+h-1-r),(x,y+r)],c)
def hud():
 im=Image.open(b.out/'hud_sheet.png').convert('RGBA');d=ImageDraw.Draw(im)
 for x,c in [(0,purple),(256,yellow)]:
  d.rectangle((x,96,x+255,223),(0,0,0,0))
  rect(d,x,96,256,128,ink,10);rect(d,x+4,100,248,120,c,7);rect(d,x+10,106,236,108,'#fff8df',4)
 d.rectangle((0,232,255,247),(0,0,0,0));rect(d,0,232,256,16,ink,3);rect(d,4,236,248,8,'#433d53',1)
 im.save(b.out/'hud_sheet.png')
 # Tone down secondary sparkle, keeping the source bounding boxes.
 original=Image.open(Path(__file__).with_name('sparkle-source.png')).convert('RGBA')
 original.putalpha(original.getchannel('A').point(lambda a:round(a*.48)));original.save(b.out/'pickup_sparkle.png')
def main():
 P.mkdir(exist_ok=True);night.folder(P)
 b.main();throws();fx();hud()
if __name__=='__main__':main()
