"""Orthographic 3D studio renderer. Coordinates in metres, Y up, Z towards camera."""
import numpy as np, sys, math, subprocess
from PIL import Image, ImageDraw
from math import sin,cos,pi
W,H=960,720
S=345
fps=30
variant=sys.argv[1] if len(sys.argv)>1 else 'demo'
angle={'demo':.24,'front':0,'oblique':-.62,'slow':.1,'control':.15}.get(variant,.24)
R=np.array([[cos(angle),0,sin(angle)],[0,1,0],[-sin(angle),0,cos(angle)]])
y,x=np.mgrid[:H,:W]
tone=201+31*np.exp(-((x-315)**2+(y-235)**2)/210000)-.032*y
bg=np.stack([tone-7,tone+1,tone+3],axis=2)
bg[525:]+=16
bg[513:525]+=22
bg[524:527]-=39
for i in range(560,730,79):bg[i]-=14
for i in range(-5,6):bg[(y>525)&(abs(x-480-i*(y-300)*.52)<.7)]-=14
for i in range(60,W,204):bg[:513,i]-=10;bg[:513,i+1]+=9
bg-=np.exp(-((x-505)**2/23500+(y-664)**2/650))[:,:,None]*64
bg=bg.astype('uint8')
def ball(a,b,r,c,d=None):
    a,b=R@a,R@b
    mid=(a+b)/2
    u=b-a
    h=np.linalg.norm(u)
    u=u/h
    v=np.cross(u,[0,0,1])
    if np.linalg.norm(v)<.001:v=np.array([1.,0,0])
    v/=np.linalg.norm(v)
    w=np.cross(u,v)
    M=np.outer(u,u)/(h*.5)**2+np.outer(v,v)/r**2+np.outer(w,w)/(d or r)**2
    size=np.sqrt(np.diag(np.linalg.inv(M)))*S+1
    X,Y=480+S*mid[0],667-S*mid[1]
    sl=np.s_[max(0,int(Y-size[1])):int(Y+size[1])+1,max(0,int(X-size[0])):int(X+size[0])+1]
    p=(x[sl]-X)/S;q=(Y-y[sl])/S
    t=-(M[2,0]*p+M[2,1]*q)/M[2,2]
    disc=t*t+(1-M[0,0]*p*p-M[1,1]*q*q-2*M[0,1]*p*q)/M[2,2]
    z=t+np.sqrt(np.maximum(0,disc))
    mask=(disc>=0)&(z+mid[2]>depth[sl])
    depth[sl][mask]=z[mask]+mid[2]
    n=M@np.array([p[mask],q[mask],z[mask]])
    light=np.clip((np.array([-.46,.66,.58])@n)/np.linalg.norm(n,axis=0),-1,1)
    img[sl][mask]=np.clip((.79+.26*light[:,None])*np.array(c)+12*np.maximum(0,light[:,None])**8,0,255)
def oval(a,r,h,c,d=None):
    ball(np.array(a)-[0,h,0],np.array(a)+[0,h,0],r,c,d)
skin=(207,139,95);hair=(46,33,32);shirt=(20,132,142);pants=(38,49,72);shoe=(239,242,235)
def frame(t):
    global img,depth
    img=bg.copy();depth=np.full((H,W),-9.)
    phase=0
    sequence=[(1,5,2),(6.5,10.5,2.5)]
    if variant=='slow':sequence=[(1,7,4/3)]
    if variant=='burst':sequence=[(1,2,2),(2.45,3.45,2),(4,6,2),(6,8,2.5),(8.5,10.5,1.5)]
    for start,end,rate in sequence:
        if start<t<end:phase=(t-start)*rate
    a=sin(pi*phase)
    if variant=='control':a=0
    sway=-.035*a
    bob=.025*a*a
    if variant=='control':bob=-.13*sin(t*2)**2;sway=.1*sin(t*3)
    hip=.93+bob
    oval([sway,hip,0],.176,.146,pants,.127)
    oval([sway,hip+.27,0],.19,.325,shirt,.134)
    oval([sway,hip+.435,0],.235,.137,shirt,.136)
    oval([sway,hip+.56,0],.064,.11,skin)
    oval([sway,hip+.703,.018],.099,.139,skin,.109)
    oval([sway,hip+.784,-.006],.106,.082,hair,.125)
    oval([sway,hip+.692,.127],.014,.022,skin)
    oval([sway,hip+.644,.113],.025,.004,(114,60,47))
    for k in (-1,1):
        oval([sway+k*.039,hip+.718,.118],.009,.005,hair)
        oval([sway+k*.04,hip+.739,.115],.022,.004,hair)
        oval([sway+k*.097,hip+.7,.016],.014,.03,skin)
        lift=max(0,k*a)**1.6
        ankle=np.array([.117*k,.088+lift*.173,.044*lift])
        root=np.array([sway+.095*k,hip,0])
        axis=ankle-root
        normal=np.cross(axis,[1,0,0]); normal/=np.linalg.norm(normal)
        knee=(root+ankle)*.5+normal*math.sqrt(max(.001,.437**2-axis@axis/4))
        def limb(p,q,r,c):
            ball(p+.14*(p-q),q+.14*(q-p),r,c)
        limb(root,knee,.094,pants);oval(knee,.073,.08,pants)
        limb(knee,ankle,.068,pants);oval(ankle,.051,.069,pants)
        oval(ankle+[0,-.027,.056],.063,.06,shoe,.146)
        oval(ankle+[0,-.062,.059],.066,.023,(81,98,110),.15)
        shoulder=np.array([sway+.202*k,hip+.452,0])
        elbow=shoulder+[k*.057,-.303,-k*a*.145-.034]
        hand=elbow+[k*.008,-.245,.126-k*a*.085]
        limb(shoulder,elbow,.057,skin)
        limb(shoulder,(shoulder+elbow)*.5,.073,shirt)
        limb(elbow,hand,.047,skin);oval(hand+[0,-.042,0],.045,.078,skin)
    return img
if __name__=='__main__':
    out=subprocess.Popen(['ffmpeg','-loglevel','error','-y','-f','rawvideo','-pix_fmt','rgb24','-s','960x720','-r','30','-i','-','-vcodec','libx264','-preset','veryfast','-crf','16','-pix_fmt','yuv420p','-movflags','+faststart','public/'+variant+'.mp4'],stdin=subprocess.PIPE)
    for i in range(360):
        im=frame(i/fps)
        if i==37:Image.fromarray(im).save('results/'+variant+'.jpg',quality=95)
        out.stdin.write(im.tobytes())
    out.stdin.close();assert out.wait()==0
