"""Compose a replay of measured WebSocket output against the input movie."""
from PIL import Image, ImageDraw, ImageFont
import json,subprocess as sp,functools
data=json.load(open('results/demo-ws.json'))
src=sp.Popen(['ffmpeg','-loglevel','error','-i','public/demo.mp4','-f','rawvideo','-pix_fmt','rgb24','-'],stdout=sp.PIPE)
out=sp.Popen(['ffmpeg','-y','-loglevel','error','-f','rawvideo','-s','1280x720','-pix_fmt','rgb24','-r','30','-i','-','-c:v','libx264','-preset','veryfast','-crf','17','-pix_fmt','yuv420p','-movflags','+faststart','results/verification.mp4'],stdin=sp.PIPE)
@functools.cache
def font(size):return ImageFont.truetype('/usr/share/fonts/opentype/noto/NotoSansCJK-Bold.ttc',size,index=0)
mint='#c4fa94';white='#faffff';muted='#afcdc6';dark='#103e37'
def label(x,y,text,size=22,color=white):d.text((x,y),text,font=font(size),fill=color,anchor='lt')
for i in range(360):
 t=i/30
 frame=Image.frombytes('RGB',(960,720),src.stdout.read(960*720*3))
 im=Image.new('RGB',(1280,720),dark);im.paste(frame.crop((150,0,810,720)))
 d=ImageDraw.Draw(im)
 d.rounded_rectangle([24,22,182,65],10,fill=dark)
 label(39,32,'CG   %05.2f s'%t,21)
 label(704,40,'Stride   /   足踏み検知テスト',26)
 label(704,105,'生成動画の設定',20,muted)
 label(985,105,'WebSocket 受信値',20,muted)
 rate=120 if 1<=t<5 else 150 if 6.5<=t<10.5 else 0
 rows=[r for r in data if r['video']<=t]
 r=rows[-1] if rows else {'speed':0,'cadence':0}
 for x,s,c,color in [(704,rate*.7/60,rate,white),(985,r['speed'],r['cadence'],mint)]:
    label(x,156,'%.2f'%s,68,color);label(x+160,197,'m/s',23,color)
    label(x,257,('足踏み  %d 歩/分'%round(c) if c else '静止'),22,color)
 label(704,350,'速度の推移   (m/s)',20,muted)
 def X(t):return 728+42*t
 def Y(s):return 588-82*s
 for level in [0,1,2]:
    d.line((728,Y(level),1232,Y(level)),fill='#44675f')
    label(699,Y(level)-9,str(level),15,muted)
 for sec in [0,3,6,9,12]:
    label(X(sec)-5,601,str(sec)+'s',15,muted)
 points=[(0,0),(1,0),(1,1.4),(5,1.4),(5,0),(6.5,0),(6.5,1.75),(10.5,1.75),(10.5,0),(12,0)]
 d.line([(X(a),Y(b)) for a,b in points],fill='#c4d7d1',width=3)
 path=[(728,588)]
 for item in rows:path.extend([(X(item['video']),path[-1][1]),(X(item['video']),Y(item['speed']))])
 path.append((X(t),Y(r['speed'])))
 d.line(path,fill=mint,width=5)
 d.line((X(t),399,X(t),589),fill=mint,width=1)
 label(704,659,'一歩 0.70 m   /   白線は設定値、緑線は受信値',19,muted)
 out.stdin.write(im.tobytes())
out.stdin.close();assert out.wait()==0 and src.wait()==0
