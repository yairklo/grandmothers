"""UI proof in native canvas pixels. Compare against #18 hooks before integration."""
from screens import *
D=Path(__file__).parent
def sliced(a,w,h,t):
 im=Image.new('RGBA',(w,h))
 for s,e,l,r in [(0,t,0,t),(t,a.width-t,t,w-t),(a.width-t,a.width,w-t,w)]:
  for u,v,p,q in [(0,t,0,t),(t,a.height-t,t,h-t),(a.height-t,a.height,h-t,h)]:
   im.paste(a.crop((s,u,e,v)).resize((r-l,q-p),0),(l,p))
 return im
def panel(side,items):
 hud=Image.open(b.out/'hud_sheet.png')
 im=sliced(hud.crop((256*side,96,256*side+256,224)),238,20+64*len(items),20)
 for i,(kind,frac,color) in enumerate(items):
  im.alpha_composite(b.badge(kind),(16,10+64*i))
  y=34+64*i
  im.alpha_composite(sliced(hud.crop((0,232,256,248)),140,16,6),(86,y))
  d=ImageDraw.Draw(im);d.rectangle((90,y+4,89+int(132*frac),y+11),color)
  if kind==1:
   for x in [86,98]:
    d.rectangle((x,y+20,x+7,y+27),ink);d.rectangle((x+2,y+22,x+5,y+25),sky)
 return im
if __name__=='__main__':
 board=Image.new('RGBA',(576,238),'#39384d')
 for k,(title,items) in enumerate([('PURPLE',[(1,.75,sky),(3,.33,'#ff8530')]),('YELLOW',[(8,.49,red),(2,.92,yellow)])]):
  text(board,144+k*288,18,title,2,paper);board.alpha_composite(panel(k,items),(25+288*k,52))
  text(board,144+k*288,214,'2 HITS   /   LONG HOPS' if k==0 else 'REVERSED   /   FAN',1,paper)
 board.save(D/'hud.png')
