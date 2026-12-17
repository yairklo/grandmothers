"""Editable 32-unit pixel paths. Preserve existing Unity slice IDs. Run from repo root."""
from PIL import Image,ImageDraw,ImageOps
from pathlib import Path
import math
out=Path('Assets/Resources/Art/Restyle')
ink='#181329';paper='#fff9df';cream='#eec783';white='#ffffff'
def badge(k):
 a=Image.new('RGBA',(32,32));d=ImageDraw.Draw(a)
 def box(x,y,r,b,c):d.rectangle((x,y,r,b),fill=c)
 def oval(x,y,r,b,c):d.ellipse((x,y,r,b),fill=c)
 def poly(p,c):d.polygon(p,fill=c)
 def line(p,c,w=1):d.line(p,fill=c,width=w,joint='curve')
 def star(x,y,r,c):
  poly([(x,y-r),(x+1,y-1),(x+r,y),(x+1,y+1),(x,y+r),(x-1,y+1),(x-r,y),(x-1,y-1)],c)
 if k<5:
  oval(0,0,31,31,ink);oval(2,2,29,29,cream);oval(2,2,29,26,paper)
  line([(6,8),(9,5),(13,4)],white,2)
 elif k==5:
  # Global, cut corners with wings.
  for r,c in [(15,ink),(13,'#6fded0'),(11,ink),(10,'#effffa')]:
   poly([(16-r,16-r//2),(16-r//2,16-r),(15+r//2,16-r),(15+r,16-r//2),(15+r,15+r//2),(15+r//2,15+r),(16-r//2,15+r),(16-r,15+r//2)],c)
 else:
  for r,c in [(15.9,ink),(13.4,'#ff839e'),(11.2,ink)]:
   poly([(round(15.5+math.cos(j*math.pi/12)*r*(1 if j%2==0 else .82)),round(15.5+math.sin(j*math.pi/12)*r*(1 if j%2==0 else .82))) for j in range(24)],c)
 if k==0:
  line([(16,12),(16,8),(19,6),(22,7)],ink,2);star(22,7,4,'#ff781d');box(21,6,22,7,white)
  poly([(7,14),(11,10),(19,10),(23,14),(23,23),(7,23)],ink)
  for x in (9,14,19):
   box(x,14,x+2,21,'#e82937');box(x,14,x,19,'#ff8854')
  box(11,12,18,13,'#fa4646');box(8,16,22,17,ink);box(13,16,17,17,'#ffd126')
 elif k==1:
  poly([(6,8),(11,8),(15,5),(20,8),(25,8),(24,18),(21,23),(15,27),(10,23),(7,18)],ink)
  poly([(8,10),(12,10),(15,8),(19,10),(23,10),(22,17),(20,21),(15,24),(11,21),(9,17)],'#2857b3')
  poly([(8,10),(12,10),(15,8),(15,23),(11,20),(9,16)],'#55cfff')
  line([(10,12),(14,11)],white,2);line([(12,16),(15,19),(20,13)],white,2)
 elif k==2:
  for x,y in [(7,9),(15,6),(24,9)]:
   line([(16,19),(x,y)],ink,2);box(x-2,y-2,x+2,y+2,ink);box(x-1,y-1,x+1,y+1,'#ee5840')
  box(11,14,20,20,ink);box(13,16,18,19,paper)
  poly([(6,24),(7,19),(10,17),(21,17),(24,19),(25,24)],ink)
  poly([(8,22),(9,20),(11,19),(20,19),(22,20),(23,22)],'#ffcd00');box(14,18,17,20,ink)
 elif k==3:
  # Lifted boot and double motion strokes.
  poly([(8,9),(16,6),(19,13),(24,12),(27,15),(27,18),(12,23)],ink)
  poly([(11,10),(15,9),(18,16),(23,14),(25,16),(13,20)],'#ff722a')
  line([(12,11),(16,10)],white,2);line([(15,17),(19,15)],'#ffdf51',2)
  line([(5,15),(9,14)],ink,2);line([(5,20),(10,18)],ink,2);line([(11,26),(20,23)],ink,2)
 elif k==4:
  oval(6,7,25,25,ink);box(6,7,25,16,ink);oval(8,9,23,23,'#ef334b');box(8,9,23,16,'#ef334b')
  oval(12,11,19,19,ink);box(12,7,19,16,ink);oval(14,12,17,17,paper);box(14,6,17,16,paper)
  for x in (8,20):box(x,9,x+3,12,'#82dafa');box(x,13,x+3,14,ink)
  line([(9,16),(10,19),(12,21)],'#ff987d')
 elif k==5:
  box(9,7,22,9,ink);box(9,22,22,24,ink)
  poly([(10,9),(21,9),(21,13),(18,16),(21,19),(21,22),(10,22),(10,19),(13,16),(10,13)],ink)
  poly([(12,10),(19,10),(19,12),(15,16),(12,12)],'#1bb1ab');box(12,10,19,11,white)
  poly([(12,21),(15,17),(19,21)],'#ffd34c')
 elif k==6:
  poly([(7,12),(15,6),(24,11),(24,20),(16,25),(7,21)],'#9aeaff')
  poly([(7,12),(15,6),(24,11),(16,15)],white)
  poly([(16,15),(24,11),(24,20),(16,25)],'#4a93da')
  line([(8,12),(16,16),(23,12)],'#27639b');line([(16,16),(16,24)],white);star(12,16,3,white)
 elif k==7:
  line([(11,24),(18,18),(10,15),(19,10)],white,3)
  poly([(13,8),(22,6),(21,15)],'#ffda47')
  star(10,9,2,'#ff8798')
 else:
  for y,s,c in [(12,1,white),(20,-1,white)]:
   line([(10,y),(21,y)],c,3)
   x=20 if s==1 else 11
   poly([(x-2*s,y-4),(x+4*s,y),(x-2*s,y+4)],c)
 return a.resize((64,64),Image.Resampling.NEAREST)
def main():
 sheet=Image.new('RGBA',(192,192))
 for i in range(9):sheet.paste(badge(i),(64*(i%3),64*(i//3)))
 sheet.save(out/'pickups_sheet.png')
 a=Image.new('RGBA',(64,64));d=ImageDraw.Draw(a)
 d.ellipse((12,45,51,55),fill=(16,11,32,80));d.ellipse((17,46,46,52),fill=(16,11,32,120))
 a.save(out/'pickup_base.png')
if __name__=='__main__': main()
