"""Check sprite contracts. Emit exact Unity rectangles, pivots, RGBA sets and 1:1 samples."""
from pathlib import Path
import json,yaml,hashlib,subprocess
from PIL import Image,ImageDraw,ImageOps
from screens import text
D=Path(__file__).parent
root=Path('Assets/Resources')
R=root/'Art/Restyle'
names=['pickups_sheet','pickup_base','pickup_sparkle','hud_sheet']
paths=[R/(n+'.png') for n in names]+sorted((root/'Art/Crossing').glob('*.png'))+[root/'Night/Dusk.png']
seen=set()
m={}
for path in paths:
 im=Image.open(path).convert('RGBA')
 data=yaml.safe_load(Path(str(path)+'.meta').read_text())
 assert data['guid'] not in seen
 seen.add(data['guid'])
 t=data['TextureImporter'];assert t['textureSettings']['filterMode']==0 and t['mipmaps']['enableMipMap']==0 and t['spritePixelsToUnits']==20
 slices=t['spriteSheet']['sprites']
 table=t['spriteSheet']['nameFileIdTable']
 if slices:
  assert len({s['internalID'] for s in slices})==len(slices)
  assert all(table[s['name']]==s['internalID'] for s in slices)
 cells={}
 for s in slices:
  rect=s['rect'];x,y,w,h=[rect[p] for p in ('x','y','width','height')]
  top=im.height-y-h
  assert min(x,top)>=0 and x+w<=im.width and top+h<=im.height
  f=im.crop((x,top,x+w,top+h));assert f.getbbox()
  cells[s['name']]=[x,y,w,h]
  assert s['pivot']==dict(x=.5,y=.5)
  if path.stem=='Pitch' and s['name'].endswith('_0'):
   team=s['name'].split('_')[0]
   assert f.tobytes()==Image.open(f'Assets/Sprites/grandma/grandma {team} throw HD.psd').convert('RGBA').tobytes()
 if path.stem=='Dusk':
  cells={'pole':[0,174,26,82],'pool':[32,128,128,128],'beam':[160,128,128,128],'shadow':[288,128,128,128],'west':[0,5,96,3],'east':[0,2,96,3],'fill':[102,3,4,4]}
  cells.update({f'water{i}':[i*64,12,64,116] for i in range(4)})
  cells.update({f'rim{i}':[256+90*i,38,90,90] for i in range(2)})
 if path.stem=='Letters':
  from screens import glyphs
  cells={k:[j*6,0,6,8] for j,k in enumerate(glyphs)}
 colors=sorted(bytes(c).hex() for c in set(im.get_flattened_data()) if c[-1])
 m[str(path)]={'size':im.size,'pivot':[.5,.5],'unity_xywh':cells,'rgba':colors,'sha256':hashlib.sha256(path.read_bytes()).hexdigest()}
 print(path,len(cells),len(colors))
(D/'manifest.json').write_text(json.dumps(m,indent=1)+'\n')
# Real dimensions with nearest filtering, no smoothing between adjacent atlas cells.
old=Image.open(D/'badges-original.png');new=Image.open(R/'pickups_sheet.png')
board=Image.new('RGB',(592,286),'#252337');d=ImageDraw.Draw(board)
for j,(label,px,sheet,gray) in enumerate([('LEGACY',23,old,0),('NEW',23,new,0),('MONO',23,new,1),('PHONE',20,new,1),('HUD',32,new,0)]):
 y=35+j*49;text(board,51,y-3,label,1,'white')
 for i in range(9):
  x=114+54*i;bg=['#706769','#23203a','#8dc73f'][i%3]
  d.rectangle((x-26,y-19,x+26,y+19),bg)
  u=i%3*64;v=i//3*64
  icon=sheet.crop((u,v,u+64,v+64)).resize((px,px),0)
  board.paste(icon,(x-px//2,y-px//2),icon)
 if gray:board.paste(ImageOps.grayscale(board.crop((88,y-19,573,y+20))),(88,y-19))
board.save(D/'sizes.png')
