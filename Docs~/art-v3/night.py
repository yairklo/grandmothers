"""Build the night sprite atlas from night-design and the original PSD. Run at repo root."""
from pathlib import Path
import os,sys,hashlib
from PIL import Image,ImageDraw
import numpy as np
os.environ['GRANNY_REPO']=os.getcwd()+'/'
sys.path.insert(0,'Docs~/night')
import nightmock as n
P=Path('Assets/Resources/Night')
def uid(name):return hashlib.md5(str(name).encode()).hexdigest()
def save(a,path):
 a.save(path)
 template=Path('Assets/Resources/Art/Restyle/pickup_base.png.meta').read_text()
 template=template.replace('32246c44eefb4660968ec05d2111aa55',uid(path)).replace('spriteMeshType: 1','spriteMeshType: 0').replace('wrapU: 0','wrapU: 1').replace('wrapV: 0','wrapV: 1')
 Path(str(path)+'.meta').write_text("\n".join(l.rstrip() for l in template.splitlines())+"\n")
def folder(p):
 Path(str(p)+'.meta').write_text('fileFormatVersion: 2\nguid: '+uid(p)+'\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData:\n  assetBundleName:\n  assetBundleVariant:\n')
def atlas():
 folder(P)
 a=Image.new('RGBA',(512,256))
 def put(x,y,data):a.paste(Image.fromarray(np.clip(data*255+.5,0,255).astype('uint8')),(x,y))
 put(0,0,n.LAMP)
 # Halo, tapered beam, contact shadow. Quantised alpha in the same grid as the river.
 for i in range(3):
  y,x=np.mgrid[-1:1:128j,-1:1:128j]
  alpha=[np.maximum(0,1-x*x-y*y)**2,
         np.maximum(0,1-(x/(.82-.16*y))**4)*((1+y)/2)**1.65,
         np.clip((1-np.maximum(abs(x)**5,abs(y)**8))*1.5,0,1)][i]
  put(32+i*128,0,np.dstack([np.ones((*x.shape,3)),np.round(alpha*24)/24]))
 # Low broken reflection. No round token silhouette or dark badge outline.
 for i in range(4):
  d=ImageDraw.Draw(a)
  for j in range(28):
   r=np.random.default_rng(300+j)
   w=int(max(1,14*np.sqrt(max(0,1-((j-9)/9)**2))) if j<18 else r.integers(1,7))
   x=32+i*64+round(3*np.sin(i*1.571+j*1.7));y=132+j*4
   if j not in (5,13,18,22,25):d.rectangle((x-w,y,x+w,y+(2 if j<18 else 1)),(255,255,255,int((215-j*5)*(.63+.36*np.cos(j*.75+i*1.571)**2))))
 # Detail mask on top of the actual car. Never replaces its texture or collider.
 c=n.car_sprite('blue');rgb=c[:,:,:3];solid=c[:,:,3]>.7
 for i in range(2):
  m=np.zeros_like(c)
  edge=solid & (rgb.max(2)<.1) & (~np.roll(solid,2,axis=1)|~np.roll(solid,2,axis=0))
  m[edge]=[.53,.76,1,.96]
  m[solid & (abs(rgb-n.WINDOW).max(2)<.04)]=[1,.77,.36,.94]
  bulbs=solid & (abs(rgb-n.LAMPY).max(2)<.04)
  y=np.indices(solid.shape)[0]
  m[bulbs]=[1,.18,.09,1];m[bulbs & ((y<90)==bool(i))]=[1,.99,.84,1]
  put(256+90*i,128,m[1::2,1::2])
 # Gradient pair and white fill.
 for i in range(2):
  for x in range(96):
   d.line((x,248+3*i,x,250+3*i),fill=(255,255,255,round(255*([1-x/95,x/95][i]))))
 d.rectangle((101,248,109,255),'white')
 save(a,P/'Dusk.png')
if __name__=='__main__':atlas()
