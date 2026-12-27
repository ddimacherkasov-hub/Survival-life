"""Значок смены патронов рядом с их количеством: Assets/_Project/Resources/UI/TouchIcons/ammo.png. Запуск из корня проекта: python Tools/ammo_icon.py"""
import math,struct,zlib
N=256;SS=3
def seg(px,py,ax,ay,bx,by):
    vx,vy=bx-ax,by-ay;t=max(0,min(1,((px-ax)*vx+(py-ay)*vy)/(vx*vx+vy*vy)));return math.hypot(px-ax-vx*t,py-ay-vy*t)
def poly(px,py,P):
    d=1e9;ins=False;n=len(P)
    for i in range(n):
        a,b=P[i],P[(i+1)%n];d=min(d,seg(px,py,*a,*b))
        if (a[1]>py)!=(b[1]>py) and px<(b[0]-a[0])*(py-a[1])/(b[1]-a[1])+a[0]: ins=not ins
    return -d if ins else d
R=84;T=11
def arc(px,py,a0,a1):
    a=math.degrees(math.atan2(py,px))%360
    if a0<=a<=a1: return abs(math.hypot(px,py)-R)-T
    return min(math.hypot(px-R*math.cos(math.radians(q)),py-R*math.sin(math.radians(q))) for q in(a0,a1))-T
def head(a):  # треугольник по касательной, против часовой
    r=math.radians(a);c=(R*math.cos(r),R*math.sin(r));t=(-math.sin(r),math.cos(r));n=(math.cos(r),math.sin(r))
    return [(c[0]+n[0]*27-t[0]*4,c[1]+n[1]*27-t[1]*4),(c[0]+t[0]*36,c[1]+t[1]*36),(c[0]-n[0]*27-t[0]*4,c[1]-n[1]*27-t[1]*4)]
def arc2(px,py): return arc(-px,-py,132,208)
H1,H2=head(28),head(208)
W=22
case=[(-W,-62),(W,-62),(W,4),(-W,4)]
tip=[(-W,12)]+[(-W*math.cos(k/10*math.pi/2),12+48*math.sin(k/10*math.pi/2)) for k in range(1,11)]+[(W*math.sin(k/10*math.pi/2),12+48*math.cos(k/10*math.pi/2)) for k in range(1,11)]
def col(px,py):
    d=min(arc2(px,py),arc(px,py,132,208),poly(px,py,H1),poly(px,py,H2),poly(px,py,case),poly(px,py,tip))
    return (249,242,229,255) if d<0 else (13,12,11,255) if d<11 else (0,0,0,0)
rows=[]
for y in range(N):
    row=bytearray(b'\0')
    for x in range(N):
        s=[0,0,0,0]
        for i in range(SS):
            for j in range(SS):
                c=col(x+(i+.5)/SS-128,128-(y+(j+.5)/SS))
                s[0]+=c[0]*c[3];s[1]+=c[1]*c[3];s[2]+=c[2]*c[3];s[3]+=c[3]
        row+=bytes([round(s[k]/s[3]) if s[3] else 13 for k in range(3)]+[round(s[3]/SS/SS)])
    rows.append(bytes(row))
ch=lambda t,d:struct.pack('>I',len(d))+t+d+struct.pack('>I',zlib.crc32(t+d))
open('Assets/_Project/Resources/UI/TouchIcons/ammo.png','wb').write(b'\x89PNG\r\n\x1a\n'+ch(b'IHDR',struct.pack('>IIBBBBB',N,N,8,6,0,0,0))+ch(b'IDAT',zlib.compress(b''.join(rows),9))+ch(b'IEND',b''))
