from PIL import Image, ImageDraw
S='Assets/Sprites/grandma/grandma %s idle01 HD.psd'
P=4
K=(0,0,0,255)
def base(c):
    i=Image.open(S%c).convert('RGBA').resize((45,45),0); o=Image.new('RGBA',(45+2*P,45+2*P)); o.paste(i,(P+(0 if c=='purple' else -2),P+(0 if c=='purple' else -1)),i); return o
def R(d,x0,y0,x1,y1,c): d.rectangle((x0+P,y0+P,x1+P,y1+P),fill=c)
def box(d,x0,y0,x1,y1,c,hi=None,lo=None):
    R(d,x0+1,y0,x1-1,y1,K); R(d,x0,y0+1,x1,y1-1,K); R(d,x0+1,y0+1,x1-1,y1-1,c)
    if hi: R(d,x0+1,y0+1,x1-1,y0+1,hi)
    if lo: R(d,x0+1,y1-1,x1-1,y1-1,lo)
def cane(d,c):
    w,l='#a0622d','#c98a4b'
    R(d,3,27,8,46-2,K); R(d,0,25,8,30,K); 
    d.rectangle((3+P,31+P,4+P,44+P),fill=(0,0,0,0)); 
    R(d,2,28,4,30,(0,0,0,0)); R(d,1,26,7,27,w); R(d,1,28,1,29,w); R(d,6,26,7,43,w); R(d,6,27,6,42,l)
    R(d,2,28,4,29,(0,0,0,0)); R(d,0,30,2,30,K); R(d,2,28,2,29,K); R(d,5,28,5,44,K)
    R(d,3,30,4,44,(0,0,0,0)); R(d,5,44,8,44,K)
    skin=('#ffeed0','#e1bf93'); box(d,5,31,10,36,skin[0],lo=skin[1])
def shades(d,c):
    R(d,15,17,20,17,K)
    for x in (21,27): R(d,x-1,15,x+5,20,K); R(d,x,16,x+4,19,'#1b1b2b'); R(d,x+1,16,x+1,17,'#ff5fb0'); R(d,x+2,16,x+2,16,'#ffb3dc')
    R(d,20,15,32,15,'#ff5fb0')
def bag(d,c):
    m,h,l=('#ffef13','#fff98a','#efc50f') if c=='purple' else ('#b0a7da','#d6d0f2','#8f86bd')
    R(d,24,27,26,32,K); R(d,33,27,35,32,K); R(d,24,26,35,27,K)
    box(d,18,31,40,44,m,h,l); R(d,19,36,39,36,K); R(d,27,34,31,38,K); R(d,28,35,30,37,'#ffffff'); R(d,20,40,38,40,l)
    box(d,33,28,38,33,'#ffeed0',lo='#e1bf93')
def helmet(d,c):
    m,h,l='#e23b3b','#ff8a7a','#a82020'
    rows=[(19,29),(17,31),(15,33),(14,34),(13,35),(13,35),(12,35),(12,35)]
    for k,(a,b) in enumerate(rows): R(d,a-1,5+k,b+1,5+k,K)
    R(d,19,4,29,4,K)
    for k,(a,b) in enumerate(rows): R(d,a,5+k,b,5+k,m)
    for k,(a,b) in enumerate(rows[4:]): R(d,a,9+k,a+3,9+k,l)
    R(d,23,5,25,12,'#ffffff'); R(d,28,6,30,7,h); R(d,11,13,38,15,K); R(d,12,14,37,14,l)
    R(d,17,16,17,25,K); R(d,18,25,22,26,K)
def rollers(d,c):
    m,h,l='#ff86c2','#ffc4e2','#d94f93'
    for x,y in ((8,9),(10,1),(19,3),(27,7)):
        box(d,x,y,x+8,y+6,m,h,l)
        for k in (2,4,6): R(d,x+k,y+2,x+k,y+4,l)
A=[('classic',None),('cane',cane),('shades',shades),('bag',bag),('helmet',helmet),('rollers',rollers)]
def make(c,f):
    i=base(c)
    if f: f(ImageDraw.Draw(i),c)
    return i
if __name__=='__main__':
    z=6; n=45+2*P; w=n*z
    s=Image.new('RGBA',(w*6,w*2+90),'#9bcf52'); d=ImageDraw.Draw(s); d.rectangle((0,w*2,w*6,w*2+90),fill='#6b6c6f')
    for k,(nme,f) in enumerate(A):
        for r,c in enumerate(('purple','yellow')):
            i=make(c,f)
            if c=='yellow': i=i.transpose(0)
            b=i.resize((w,w),0); s.paste(b,(k*w,r*w),b)
            t=i.resize((round(n*1.4),)*2,Image.LANCZOS); s.paste(t,(k*w+50+r*130,w*2+8),t)
    s.convert('RGB').save('mock.png')
