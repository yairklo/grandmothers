"""Animated proof from the delivered cells. No interpolation, no game simulation."""
from screens import *
D=Path(__file__).parent
pitch=Image.open(P/'Pitch.png');fx=Image.open(P/'Cues.png');frames=[]
for j in range(6):
 f=Image.new('RGBA',(312,118),'#fff9ea')
 text(f,156,7,'EXTENDED   /   THROW',1)
 for k in range(2):
  p=pitch.crop((90*j,90*k,90*j+90,90*k+90))
  if k:p=ImageOps.mirror(p)
  f.alpha_composite(p,(26+170*k,18))
 frames.append(f.convert('RGB').resize((624,236),0))
frames[0].save(D/'throw.gif',save_all=True,append_images=frames[1:],duration=[50,60,75,90,110,1050],loop=0,disposal=2)
names=['BUSTER','GUARD','FAN','HOP','MAGNET','TIME','THAW','WILD','FLIP','NEW','REFILL','END','RIVAL','TRAIL','BLAST','SELF']
frames=[]
for j in range(4):
 f=Image.new('RGBA',(408,364),'#221f37')
 for i,n in enumerate(names):
  x=102*(i%4);y=91*(i//4)
  d=ImageDraw.Draw(f);d.rectangle((x+2,y+2,x+99,y+88),fill='#565468')
  f.alpha_composite(fx.crop((64*j,64*i,64*j+64,64*i+64)),(x+19,y+4))
  text(f,x+51,y+72,n,1,paper)
 frames.append(f.convert('RGB'))
frames[0].save(D/'cues.gif',save_all=True,append_images=frames[1:],duration=[230]*4,loop=0,disposal=2)
