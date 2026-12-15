"""480x270 backplates and sliced controls. Layout positions here double as the live text contract."""
from kit import *

# 5x7 capitals, packed by row. Thrown bag is the same PSD prop as the animation.
glyphs={
'A':'0e11111f111111','B':'1e11111e11111e','C':'0f10101010100f','D':'1e11111111111e','E':'1f10101e10101f','F':'1f10101e101010','G':'0f10101711110f','H':'1111111f111111','I':'1f04040404041f','J':'0702020212120c','K':'11121418141211','L':'1010101010101f','M':'111b1515111111','N':'11191915131311','O':'0e11111111110e','P':'1e11111e101010','Q':'0e11111115120d','R':'1e11111e141211','S':'0f10100e01011e','T':'1f040404040404','U':'1111111111110e','V':'11111111110a04','W':'1111111515150a','X':'11110a040a1111','Y':'11110a04040404','Z':'1f01020408101f','0':'0e11131519110e','1':'040c040404040e','2':'0e11010204081f','3':'1e01010e01011e','4':'02060a121f0202','5':'1f10101e01011e','6':'0e10101e11110e','7':'1f010204080808','8':'0e11110e11110e','9':'0e11110f01010e','-':'0000001f000000','/':'01010204081010',' ':'00000000000000','+':'0004041f040400'}
def text(im,x,y,st,s=1,c=ink):
 d=ImageDraw.Draw(im);x-=((6*len(st)-1)*s)//2
 for k in st:
  for j,bits in enumerate(bytes.fromhex(glyphs[k])):
   for i in range(5):
    if bits & (16>>i):d.rectangle((x+i*s,y+j*s,x+(i+1)*s-1+int(s>=3),y+(j+1)*s-1),fill=c)
  x+=6*s
def actor(im,x,y,side,size=66):
 f=Image.open(f'Assets/Sprites/grandma/grandma {side} idle01 HD.psd').convert('RGBA').resize((size,size),0)
 if side=='yellow':f=ImageOps.mirror(f)
 im.alpha_composite(f,(x-size//2,y-size//2))
def card(d,x,y,w,h,color):
 rect(d,x,y+3,w,h,ink,5);rect(d,x,y,w,h,ink,5);rect(d,x+2,y+2,w-4,h-4,color,4)
def screens():
 back=Image.new('RGBA',(960,540));parts=[]
 for v,name in enumerate(['Touch','Lobby','Win','Loss']):
  im=Image.new('RGBA',(480,270),'#fff9ea');d=ImageDraw.Draw(im)
  for i in range(0,480,16):
   for y in [0,256]:
    d.rectangle((i,y,i+15,y+13),ink);d.rectangle((i+2,y+6,i+10,y+7),paper)
  rect(d,191,23,98,15,ink)
  text(im,240,27,'EXTENDED',1,paper)
  if v!=1:
   for z,side in enumerate(['yellow','purple']):
    # Opposing flags on the same banks as in game.
    flag=Image.open(f'Assets/Sprites/other/{side} flag HD.psd').convert('RGBA')
    flag.thumbnail((40,40),0); im.alpha_composite(flag,((20 if z==0 else 420),40))
  if v==0:
   text(im,240,48,'GRANNY CROSSING',3)
   for x,side in [(87,'purple'),(393,'yellow')]:
    actor(im,x,119,side,84)
   text(im,240,94,'REACH YOUR FLAG',2)
   text(im,240,118,'TAP TO HOP',2);text(im,240,137,'BAG TO THROW',2)

   for i,label in enumerate(['SELF','ALL','RIVAL']):
    x=142+98*i
    im.alpha_composite(b.badge([1,5,6][i]).resize((24,24),0),(x-12,161));text(im,x,188,label,2)
  elif v==1:
   for i,side in enumerate(['purple','yellow']):
    left=35+i*212
    card(d,left,79,198,111,[purple,yellow][i])
    actor(im,left+49,134,side,80);text(im,left+141,92,side.upper(),2)
  else:
   who='purple' if v==2 else 'yellow'
   actor(im,240,131,who,82)
   for x,clr in [(129,purple),(350,yellow)]:
    card(d,x-46,105,92,50,clr)
   for j in range(10):
    x=190+(j*31)%100;y=92+j*6
    if v==2 and abs(x-240)>33:d.rectangle((x,y,x+2,y+3),[purple,'#f89c29'][j%2])
  card(d,145,210,190,33,yellow if v!=3 else purple)
  x=(v%2)*480;y=(v//2)*270
  back.paste(im,(x,y));parts.append((name,x,y,480,270))
  # Dynamic examples belong only on review sheets.
  if v==1:
   text(im,240,51,'ROOM  72H4RK',2)
   for i in range(2):
    text(im,176+i*212,120,['P1  YOU','Y1'][i],2)
    if i:text(im,388,145,'Y2',2)
  if v>1:
   text(im,240,50,['YOU WIN','BOT WINS'][v-2],3)
   for i in range(2):
    text(im,[129,350][i],112,['YOU','BOT'][i]);text(im,[129,350][i],126,str(int(i==v-2)),3)
   text(im,240,182,['PURPLE REACHED THE FLAG','YELLOW REACHED THE FLAG'][v-2])
  text(im,240,220,['START','START ROOM','CONTINUE','PLAY AGAIN'][v],2)
  im.save(Path(__file__).with_name(name+'.png'))
 atlas('Cards',back,parts)
def controls():
 im=Image.new('RGBA',(256,256));d=ImageDraw.Draw(im);r=[]
 for j,c in enumerate([purple,yellow,paper]):
  card(d,0,j*34,70,28,c);r.append((['tag_P','tag_Y','tag_me'][j],0,j*34,70,32))
  if j==2:text(im,35,7+j*34,'YOU',2)
 for i in range(4):
  a=Image.new('RGBA',(48,48));z=ImageDraw.Draw(a);card(z,0,0,48,44,paper)
  z.polygon([(24,8),(10,23),(18,23),(18,35),(29,35),(29,23),(38,23)],ink)
  im.paste(a.rotate(-90*i),(i*48,104));r.append((['up','right','down','left'][i],i*48,104,48,48))
 for i,c in enumerate([purple,yellow]):
  x=80+i*72;card(d,x,0,64,60,c)
  z=Image.open('Assets/Sprites/grandma/grandma '+['purple','yellow'][i]+' throw HD.psd').convert('RGBA')
  d.arc((x+23,11,x+41,35),180,360,ink,4)
  im.alpha_composite(z.crop((66,46,90,60)).resize((42,24),0),(x+11,22))
  r.append((['bag_P','bag_Y'][i],x,0,64,64))
 for i,k in enumerate(['NEW','REFILL','END','RIVAL']):
  x=i%2*128;y=160+i//2*36
  rect(d,x,y,122,32,ink);text(im,x+61,y+9,k,2,[paper,'#77f6df','#ffd178','#ff95ae'][i]);r.append((k,x,y,122,32))
 atlas('Controls',im,r)
def font():
 im=Image.new('RGBA',(246,8))
 for i,k in enumerate(glyphs):text(im,2+i*6,0,k,1,'white')
 night.save(im,P/'Letters.png')
if __name__=='__main__':screens();controls();font()
